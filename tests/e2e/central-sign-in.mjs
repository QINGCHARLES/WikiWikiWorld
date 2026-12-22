// End-to-end check of the central login in a real headless Chromium, against locally running sites.
// It registers its own throwaway account, so use a disposable copy of the database. See doc/central-sign-in.md.
//
// Environment: CHROME (browser executable), DATA (the app's data folder), WEB_DLL (built WikiWikiWorld.Web.dll),
// LOGIN, WIKI, WIKI_JA, OTHER_WIKI, ORG (site origins). WIKI must be CentralSignIn__FormsHost and able to send email;
// OTHER_WIKI must have no email sender. ORG must run with SignIn__CheckIntervalSeconds=3.
import { spawn, execFileSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { request } from 'node:https';
import { mkdtempSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { DatabaseSync } from 'node:sqlite';

const { CHROME, DATA, WEB_DLL, LOGIN, WIKI, WIKI_JA, OTHER_WIKI, ORG } = process.env;
const Started = Date.now();
const Sleep = Ms => new Promise(r => setTimeout(r, Ms));
let Failures = 0;

/** Reports one expectation and counts it when it does not hold. */
function Check(Name, Passed, Detail = '') {
	if (!Passed) Failures++;
	console.log(`${Passed ? 'ok  ' : 'FAIL'} ${Name}${Passed ? '' : `  [${Detail}]`}`);
}

/** Waits until a probe returns something truthy. */
async function Until(Probe, What, TimeoutMs = 15000) {
	const End = Date.now() + TimeoutMs;
	for (;;) {
		const Value = await Probe();
		if (Value) return Value;
		if (Date.now() > End) throw new Error(`Timed out waiting for ${What}; at ${await Where()}`);
		await Sleep(100);
	}
}

const Profile = mkdtempSync(join(tmpdir(), 'signin-e2e-'));
const Chrome = spawn(CHROME, ['--headless=new', '--remote-debugging-port=0', `--user-data-dir=${Profile}`, '--no-first-run', 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
const Port = await new Promise(Resolve => {
	let Text = '';
	Chrome.stderr.on('data', d => { Text += d; const m = /ws:\/\/127\.0\.0\.1:(\d+)/.exec(Text); if (m) Resolve(m[1]); });
});
const Target = (await (await fetch(`http://127.0.0.1:${Port}/json`)).json()).find(t => t.type === 'page');
const Socket = new WebSocket(Target.webSocketDebuggerUrl);
await new Promise(r => Socket.addEventListener('open', r));
const Waiting = new Map();
const Visited = [];
let NextId = 1;
Socket.addEventListener('message', e => {
	const Message = JSON.parse(e.data);
	// Each page the browser stopped on; redirects on the way are not reported.
	if (Message.method === 'Page.frameNavigated' && !Message.params.frame.parentId) Visited.push(Message.params.frame.url);
	if (Message.id) { Waiting.get(Message.id)?.(Message); Waiting.delete(Message.id); }
});

/** Sends one DevTools command. */
const Send = (method, params = {}) => new Promise((Resolve, Reject) => {
	const id = NextId++;
	Waiting.set(id, m => m.error ? Reject(new Error(m.error.message)) : Resolve(m.result));
	Socket.send(JSON.stringify({ id, method, params }));
});

/** Runs an expression in the page; undefined while the page is being replaced. */
async function Run(Expression) {
	try {
		const { result } = await Send('Runtime.evaluate', { expression: Expression, returnByValue: true, awaitPromise: true });
		return result.value;
	} catch { return undefined; }
}
const Where = () => Run('location.href');

/** Marks the page so a later navigation can be recognised. */
const Mark = () => Run('window.IsOld = true');
const Settled = What => Until(() => Run('!window.IsOld && document.readyState === "complete" && location.protocol === "https:"'), What);

/** Opens an address and follows its redirects. */
async function Open(Url) { await Mark(); await Send('Page.navigate', { url: Url }); await Settled(Url); }

/** Submits the page's main form after filling in fields by name. */
async function Submit(Fields = {}) {
	await Run(`(() => { for (const [k, v] of Object.entries(${JSON.stringify(Fields)})) { const f = [...document.querySelectorAll('main [name="' + k + '"]')].find(x => x.type !== 'hidden'); if (f.type === 'checkbox') f.checked = v; else f.value = v; } })()`);
	await Mark();
	await Run('document.querySelector("main form.auth-card, main form").requestSubmit()');
	await Settled('the submitted form');
}
const At = async Origin => (await Where())?.startsWith(Origin);
const IsForm = () => Run('!!document.querySelector("main input[type=password]")');
const IsSignedIn = () => Run('!!document.querySelector("#account-menu")');
const Cookies = async () => (await Send('Network.getAllCookies')).cookies;

/** Returns the newest development email's plain text, which is base64-encoded in the file. */
function NewestMail(After) {
	const Folder = join(DATA, 'dev-mail');
	const Files = readdirSync(Folder).map(f => join(Folder, f)).filter(f => statSync(f).mtimeMs >= After).sort((a, b) => statSync(b).mtimeMs - statSync(a).mtimeMs);
	const Body = Files.length ? /text\/plain[^]*?base64\s+([A-Za-z0-9+/=\s]+?)\r?\n--/.exec(readFileSync(Files[0], 'utf8')) : null;
	return Body && Buffer.from(Body[1], 'base64').toString('utf8');
}

const Role = (Verb, Name) => execFileSync('dotnet', [WEB_DLL, Verb, join(DATA, 'app.db'), UserName, Name]);
let UserName = `SsoTest${Date.now()}`;
/** A page address about as long as real ones get: a Japanese title is nine characters per letter once encoded. */
const LongPath = `/Search?q=${encodeURIComponent('雑'.repeat(60))}`;
const NewPassword = () => `Aa1!${randomBytes(12).toString('hex')}`;
let Password = NewPassword();

/** Logs in on the form now showing. */
const LogIn = (Remember = false) => Submit({ 'Input.UserName': UserName, 'Input.Password': Password, 'Input.RememberMe': Remember });
const OrgText = async () => { await Sleep(3200); await Open(`${ORG}/catalogue`); return Run('document.querySelector("main").innerText'); };

/** Fills in the registration form now showing, and returns once the site asks for the emailed code. */
async function Register() {
	await Sleep(3200); // Faster submissions are taken for bots.
	const Since = Date.now();
	await Submit({ 'Input.UserName': UserName, 'Input.Email': `${UserName}@example.invalid`, 'Input.Password': Password, 'Input.ConfirmPassword': Password });
	return Until(() => NewestMail(Since), 'the verification email');
}

/** Enters the emailed code and passes the captcha. */
async function Verify(Mail) {
	await Submit({ Code: /^\s+(\d{6})\s*$/m.exec(Mail)?.[1] });
	await Until(() => Run('(document.querySelector("[name=cf-turnstile-response]")?.value ?? "").length > 0'), 'the captcha');
	await Submit();
}

/** From an unverified login, follows its link, asks for a new email once the old one is old enough, and returns that email. */
async function ResendFromLogin() {
	await Open(await Run('document.querySelector(".auth-alert a").href'));
	Db(c => c.prepare('UPDATE EmailVerifications SET DateCreated = ? WHERE UserId = (SELECT Id FROM Users WHERE UserName = ?)').run('2020-01-01 00:00:00+00:00', UserName));
	const Since = Date.now();
	await Mark();
	await Run('document.querySelector(".auth-more form button").click()');
	await Settled('the resend');
	return Until(() => NewestMail(Since), 'the new email');
}

/** Copies the browser's cookies, for requests that inspect single redirects. */
const CopyJar = async () => (await Cookies()).map(c => ({ name: c.name, value: c.value, domain: c.domain }));

/** Makes one request without following its redirect, updating the jar. Cookies from Blocked are refused, as a browser may do. */
function Get(Url, Jar, Blocked) {
	const { hostname } = new URL(Url);
	const Matches = c => c.domain.startsWith('.') ? `.${hostname}`.endsWith(c.domain) : hostname === c.domain;
	return new Promise((Resolve, Reject) => request(Url, {
		lookup: (_, o, f) => o.all ? f(null, [{ address: '127.0.0.1', family: 4 }]) : f(null, '127.0.0.1', 4), rejectUnauthorized: false,
		headers: { cookie: Jar.filter(Matches).map(c => `${c.name}=${c.value}`).join('; ') },
	}, r => {
		r.resume();
		const Set = (r.headers['set-cookie'] ?? []).map(s => ({ name: s.split('=')[0], value: s.slice(s.indexOf('=') + 1).split(';')[0], domain: /domain=([^;]+)/i.exec(s)?.[1].replace(/^\.?/, '.') ?? hostname }));
		if (!Blocked || new URL(Blocked).hostname !== hostname) {
			for (const c of Set) {
				const Index = Jar.findIndex(o => o.name === c.name && o.domain === c.domain);
				if (Index >= 0) Jar.splice(Index, 1);
				if (c.value) Jar.push(c);
			}
		}
		r.on('end', () => Resolve({ Status: r.statusCode, Next: r.headers.location ? new URL(r.headers.location, Url).href : null, Session: Set.some(c => c.name === 'wiki_session' && c.value), Cleared: Set.some(c => c.name === 'wiki_session' && !c.value) }));
	}).on('error', Reject).end());
}

/** Follows redirects and returns the last address, or a note when they do not end. */
async function Follow(Url, Jar, Blocked) {
	for (let i = 0; i < 25; i++) {
		const { Next } = await Get(Url, Jar, Blocked);
		if (!Next) return Url;
		Url = Next;
	}
	return `loop at ${Url}`;
}

/** Shares WIKI's session up to the last step and returns that step's address, holding an unused code. */
async function GetUnusedCode(Jar) {
	const Start = await Get(`${LOGIN}/connect/session/start?site=${new URL(WIKI).hostname}&returnurl=/Search`, Jar);
	return (await Get(Start.Next, Jar)).Next;
}

try {
	await Send('Network.enable');
	await Send('Page.enable');

	// Everything about registration happens on the wiki.
	await Open(`${WIKI}/Account/Register?returnurl=/Search`);
	Check('Contribute shows the wiki\'s own registration form', await At(`${WIKI}/Account/Register`) && await IsForm(), await Where());
	const Mail = await Register();
	Check('the code is entered on the wiki', await At(`${WIKI}/`) && await Run('!!document.querySelector("#Code")'), await Where());
	Check('the emailed link leads to the wiki', Mail.includes(`${WIKI}/`) && !Mail.includes(LOGIN));
	await Verify(Mail);
	Check('a finished registration returns to the page it began on', await At(`${WIKI}/Search`) && await IsSignedIn(), await Where());

	// One login everywhere.
	await Open(`${WIKI_JA}/Search`);
	Check('the other language edition is logged in without a click', await IsSignedIn());
	await Open(`${OTHER_WIKI}/Search`);
	Check('another site is not logged in until asked', !await IsSignedIn());
	await Open(`${OTHER_WIKI}/Account/Login?returnurl=/Search`);
	Check('another site logs in without showing a form', await At(`${OTHER_WIKI}/Search`) && await IsSignedIn(), await Where());

	// magazedia.org and its two roles.
	await Open(`${ORG}/catalogue`);
	Check('magazedia.org refuses an account without a role', await At(`${ORG}/no-access`), await Where());
	Role('grant-role', 'Catalogue Viewer');
	Check('a viewer may view', /can view the/.test(await OrgText()), await Where());
	Role('grant-role', 'Catalogue Editor');
	Check('an editor may edit', /view and edit/.test(await OrgText()), await Where());
	Role('revoke-role', 'Catalogue Editor');
	Role('revoke-role', 'Catalogue Viewer');
	await OrgText();
	Check('a removed role ends access during the session', await At(`${ORG}/no-access`), await Where());
	Role('grant-role', 'Catalogue Viewer');

	// Logging out.
	await Open(`${WIKI}/Account/Logout`);
	await Submit();
	Check('logging out returns to the wiki', await At(`${WIKI}/`) && !await IsSignedIn(), await Where());
	await Open(`${WIKI_JA}/Search`);
	Check('the other language edition is logged out too', !await IsSignedIn());
	await Open(`${WIKI_JA}/Account/Login?returnurl=/Search`);
	Check('logging in again needs the password, on the same edition', await At(`${WIKI_JA}/Account/Login`) && await IsForm(), await Where());
	Check('the form uses the edition\'s language', await Run('document.documentElement.lang') === 'ja');

	// The form, with a mistake, and sent a second time after it worked.
	const Right = Password;
	Password = 'wrong';
	await LogIn();
	Check('a wrong password stays on the form', await At(`${WIKI_JA}/`) && await IsForm(), await Where());
	Password = Right;
	const UsedForm = await Run('document.querySelector("main form.auth-card").outerHTML');
	await LogIn(true);
	Check('the form returns to the page', await At(`${WIKI_JA}/Search`) && await IsSignedIn(), await Where());
	await Run(`document.querySelector('main').innerHTML = ${JSON.stringify(UsedForm)}; document.querySelector('main form').action = '/Account/Login?returnurl=/Search'`);
	await LogIn(true);
	Check('a repeated login still reaches the page', await At(`${WIKI_JA}/Search`) && await IsSignedIn(), await Where());
	const Sessions = (await Cookies()).filter(c => c.name.startsWith('wiki_session'));
	Check('"Remember me" keeps the wiki and the shared session', Sessions.some(c => !c.session && c.domain.startsWith('.') && WIKI.includes(c.domain)) && Sessions.some(c => !c.session && LOGIN.includes(c.domain)), JSON.stringify(Sessions.map(c => [c.domain, c.session])));
	Check('session cookies are protected', Sessions.every(c => c.httpOnly && c.secure && c.sameSite === 'Lax'));

	// Codes that share a session work once, only in the browser they were made for.
	const Jar = await CopyJar();
	const Finish = await GetUnusedCode(Jar);
	Check('a code is useless in another browser', !(await Get(Finish, [])).Session);
	const Used = await Get(Finish, Jar);
	Check('a code works in its own browser', Used.Session && Used.Next === `${WIKI}/Search`, JSON.stringify(Used));
	Check('a code works once', !(await Get(Finish, Jar)).Session);
	Check('a changed code is refused', !(await Get((await GetUnusedCode(Jar)).slice(0, -3), Jar)).Session);
	const [ExpiringJar, StaleJar] = [await CopyJar(), await CopyJar()];
	const Expiring = await GetUnusedCode(ExpiringJar);
	const ExpiresAt = Date.now() + 61000;

	// Nobody is sent outside our sites, and strangers cannot log anyone out.
	const Site = new URL(WIKI).hostname;
	const Bad = ['https://evil.example/', '//evil.example/', '/\\evil.example/', 'javascript:alert(1)'];
	for (const Path of ['check', 'start', 'finish', 'end'])
		Check(`${Path} refuses an unknown site`, (await Get(`${LOGIN}/connect/session/${Path}?site=evil.example&returnurl=/`, [])).Next === `${LOGIN}/`);
	for (const Url of Bad) {
		const Value = encodeURIComponent(Url);
		const Ends = [await Get(`${LOGIN}/connect/session/finish?site=${Site}&returnurl=${Value}`, []), await Get(`${WIKI}/signin-continue?request=${Value}`, []), await Get(`${WIKI}/signin-handoff?returnurl=${Value}`, [])];
		Check(`${Url} is not followed`, Ends.every(e => e.Next === `${WIKI}/`), JSON.stringify(Ends));
	}
	await Open(`${LOGIN}/connect/session/end?site=${Site}&code=forged`);
	await Open(`${OTHER_WIKI}/Account/Login?returnurl=/Search`);
	Check('a forged logout changes nothing', await At(`${OTHER_WIKI}/Search`) && await IsSignedIn(), await Where());
	const Unknown = await Get(`${LOGIN}/connect/authorize?client_id=wikis&response_type=code&scope=openid&redirect_uri=https%3A%2F%2Fevil.example%2Fsignin-oidc&code_challenge=x&code_challenge_method=S256`, []);
	Check('an unknown return address is refused', Unknown.Status === 400 && !Unknown.Next, JSON.stringify(Unknown));
	for (const [Host, Path] of [[WIKI, '/connect/session/start'], [WIKI, '/connect/authorize'], [LOGIN, '/signin-handoff'], [LOGIN, '/signin-continue'], [LOGIN, '/connect/logout']])
		Check(`${Host === WIKI ? 'a wiki' : 'the SSO site'} does not answer ${Path}`, (await Get(Host + Path, [])).Status === 404);
	const Old = await Get(`${LOGIN}/reset-password:?token=abc&returnurl=/x`, []);
	Check('old SSO addresses lead to the wiki', Old.Next === `${WIKI}/reset-password:?token=abc`, JSON.stringify(Old));

	const Root = await Get(`${WIKI.replace('//en.', '//')}/Account/Login?returnurl=/`, []);
	Check('the language-choice address leads to an edition', Root.Next === `${WIKI}/Account/Login`, JSON.stringify(Root));

	// The SSO site's cookies are lost or blocked.
	const Lost = (await CopyJar()).filter(c => !LOGIN.includes(c.domain) && !ORG.includes(`//${c.domain}`));
	Check('a lost shared session is restored without a form', await Follow(`${ORG}/catalogue`, Lost) === `${ORG}/catalogue`);
	const Blocked = (await CopyJar()).filter(c => !LOGIN.includes(c.domain) && !ORG.includes(`//${c.domain}`));
	Check('blocked cookies end in a failed login, not a loop', await Follow(`${ORG}/catalogue`, Blocked, LOGIN) === `${ORG}/login-failed`);
	Check('blocked cookies do not affect the wiki', await Follow(`${WIKI}/Account/Login?returnurl=/Search`, Blocked, LOGIN) === `${WIKI}/Search`);

	// A password reset ends sessions everywhere, including magazedia.org.
	Check('magazedia.org is still logged in', /can view the/.test(await OrgText()), await Where());
	await Open(`${WIKI}/Account/ForgotPassword`);
	Check('a wiki\'s reset page is its own', await At(`${WIKI}/Account/ForgotPassword`), await Where());
	Db(d => d.prepare('UPDATE EmailVerifications SET DateCreated = ? WHERE UserId = (SELECT Id FROM Users WHERE UserName = ?)').run('2026-01-01 00:00:00.000+00:00', UserName));
	const Stale = await GetUnusedCode(StaleJar);
	const ResetSince = Date.now();
	await Submit({ Identifier: UserName });
	const ResetMail = await Until(() => NewestMail(ResetSince), 'the reset email');
	await Submit({ Code: /^\s+(\d{6})\s*$/m.exec(ResetMail)?.[1] });
	Password = NewPassword();
	await Submit({ NewPassword: Password, ConfirmPassword: Password });
	Check('a reset ends at the wiki\'s login form, with its notice', await At(`${WIKI}/Account/Login`) && await IsForm() && await Run('!!document.querySelector(".auth-notice")'), await Where());
	Check('a reset voids unused codes', !(await Get(Stale, StaleJar)).Session);
	await Open(`${WIKI_JA}/Search`);
	Check('a reset logs the wikis out', !await IsSignedIn());
	await OrgText();
	Check('a reset logs magazedia.org out, to Magazedia\'s form', await At(`${WIKI}/Account/Login`) && await IsForm(), await Where());
	await LogIn();
	Check('the new password logs in to magazedia.org', await At(`${ORG}/catalogue`), await Where());

	// Disabling the account.
	Db(d => d.prepare('UPDATE Users SET IsDisabled = 1 WHERE UserName = ?').run(UserName));
	await OrgText();
	Check('a disabled account loses magazedia.org', await At(`${WIKI}/Account/Login`) && await IsForm(), await Where());
	await LogIn();
	Check('a disabled account cannot log in', await At(`${WIKI}/`) && await IsForm(), await Where());

	// Registering from a site that cannot send email, and from magazedia.org.
	UserName += 'B';
	await Open(`${OTHER_WIKI}/Account/Register?returnurl=/Search`);
	Check('a site without email borrows Magazedia\'s form', await At(`${WIKI}/Account/Register`) && await IsForm(), await Where());
	await Register();
	// They come back later in another browser, with the email expired, and follow the links they are given.
	await Send('Network.clearBrowserCookies');
	await Open(`${OTHER_WIKI}/Account/Login?returnurl=${encodeURIComponent(LongPath)}`);
	await LogIn();
	Check('an unverified login explains itself there', await At(`${OTHER_WIKI}/Account/Login`) && await Run('!!document.querySelector(".auth-alert a")'), await Where());
	await Open(await Run('document.querySelector(".auth-alert a").href'));
	Check('and its link leads to a form that can send a new email', await At(`${WIKI}/Account/Login`) && await IsForm(), await Where());
	console.log('     return address from another wiki, longest path:', new URL(await Where()).searchParams.get('returnurl').length, 'characters');
	await LogIn();
	await Verify(await ResendFromLogin());
	Check('finishing returns to the site and page it began on, logged in', await At(`${OTHER_WIKI}/Search`) && (await Where()).length > LongPath.length && await IsSignedIn(), await Where());

	// The same on Magazedia itself: an account left unverified, and a browser that has forgotten it.
	await Send('Network.clearBrowserCookies');
	UserName += 'C';
	await Open(`${WIKI}/Account/Register`);
	await Register();
	await Send('Network.clearBrowserCookies');
	await Open(`${WIKI}/Account/Login?returnurl=/Search`);
	await LogIn();
	await Verify(await ResendFromLogin());
	Check('an account left unverified can be finished later', await At(`${WIKI}/Search`) && await IsSignedIn(), await Where());

	await Send('Network.clearBrowserCookies');
	UserName += 'D';
	await Open(`${ORG}/catalogue`);
	console.log('     return address from magazedia.org:', new URL(await Where()).searchParams.get('returnurl').length, 'characters');
	await Open(await Run('document.querySelector(".auth-switch a").href'));
	await Verify(await Register());
	Check('registering from magazedia.org returns there', await At(`${ORG}/no-access`), await Where());

	Check('no page was ever shown on the SSO site', !Visited.some(u => u.startsWith(`${LOGIN}/`)), Visited.filter(u => u.startsWith(LOGIN)).join(' '));
	await Open(`${LOGIN}/`);
	Check('its own page has no forms', await Run('document.querySelectorAll("main a").length > 3 && !document.querySelector("main form")'));
	await Sleep(Math.max(0, ExpiresAt - Date.now()));
	Check('a code expires after a minute', !(await Get(Expiring, ExpiringJar)).Session);
} catch (Error) {
	Failures++;
	console.log('FAIL', Error.message);
	console.log(await Run('document.querySelector("main")?.innerText.slice(0, 600)'));
} finally {
	await Send('Browser.close').catch(() => { });
}

/** Changes the disposable database directly, for states no page can create. */
function Db(Change) {
	const Connection = new DatabaseSync(join(DATA, 'app.db'));
	Connection.exec('PRAGMA busy_timeout = 10000');
	try { Change(Connection); } finally { Connection.close(); }
}

console.log(`${Failures ? `${Failures} failed` : 'all passed'} in ${((Date.now() - Started) / 1000).toFixed(0)} s`);
process.exit(Failures ? 1 : 0);
