// End-to-end check of the central login in a real headless Chromium, against locally running sites.
// It registers its own throwaway account, so use a disposable copy of the database. See doc/central-sign-in.md.
//
// Environment: CHROME (browser executable), DATA (the app's data folder), WEB_DLL (built WikiWikiWorld.Web.dll),
// LOGIN, WIKI, WIKI_JA, OTHER_WIKI, ORG (site origins). The wiki needs a login-site sender, Email__Sites__0__FromAddress;
// ORG must run with SignIn__CheckIntervalSeconds=3.
import { spawn, execFileSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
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
let NextId = 1;
Socket.addEventListener('message', e => {
	const Message = JSON.parse(e.data);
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
const Where = () => Run('location.href.slice(0, 160)');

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
const UserName = `SsoTest${Date.now()}`;
const NewPassword = () => `Aa1!${randomBytes(12).toString('hex')}`;
let Password = NewPassword();

/** Logs in on the form now showing. */
const LogIn = (Remember = false) => Submit({ 'Input.UserName': UserName, 'Input.Password': Password, 'Input.RememberMe': Remember });
const OrgText = async () => { await Sleep(3200); await Open(`${ORG}/catalogue`); return Run('document.querySelector("main").innerText'); };

try {
	await Send('Network.enable');

	// Registration started on a wiki ends back on that wiki.
	await Open(`${WIKI}/Account/Register?returnurl=/Search`);
	Check('Contribute opens registration on the login site', (await At(`${LOGIN}/register%3A`)), await Where());
	await Sleep(3200);
	const MailSince = Date.now();
	await Submit({ 'Input.UserName': UserName, 'Input.Email': `${UserName}@example.invalid`, 'Input.Password': Password, 'Input.ConfirmPassword': Password });
	Check('registration asks for the emailed code', await At(`${LOGIN}/`) && await Run('!!document.querySelector("#Code")'), await Where());
	const Mail = await Until(() => NewestMail(MailSince), 'the verification email');
	await Submit({ Code: /^\s+(\d{6})\s*$/m.exec(Mail)?.[1] });
	await Until(() => Run('(document.querySelector("[name=cf-turnstile-response]")?.value ?? "").length > 0'), 'the captcha');
	await Submit();
	Check('a finished registration returns to the wiki page it began on', await At(`${WIKI}/Search`) && await IsSignedIn(), await Where());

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
	Check('the login site asks for the password again', await At(`${LOGIN}/`) && await IsForm(), await Where());
	Check('the login site uses the wiki\'s language', await Run('document.documentElement.lang') === 'ja');

	// The form, with mistakes and an attempt whose browser state was lost.
	const Right = Password;
	Password = 'wrong';
	await LogIn();
	Check('a wrong password stays on the form', await At(`${LOGIN}/`) && await IsForm(), await Where());
	Password = Right;
	for (const c of (await Cookies()).filter(c => /Correlation|Nonce/.test(c.name))) await Send('Network.deleteCookies', { name: c.name, domain: c.domain, path: c.path });
	await LogIn(true);
	Check('an expired attempt is retried and still returns', await At(`${WIKI_JA}/Search`) && await IsSignedIn(), await Where());
	const Sessions = (await Cookies()).filter(c => c.name.startsWith('wiki_session'));
	Check('"Remember me" keeps the wiki session', Sessions.some(c => !c.session && c.domain.startsWith('.') && WIKI.includes(c.domain)), JSON.stringify(Sessions.map(c => [c.domain, c.session])));
	Check('session cookies are protected', Sessions.every(c => c.httpOnly && c.secure && c.sameSite === 'Lax'));

	// A stranger's link cannot log anyone out, and unknown return addresses are refused.
	await Open(`${LOGIN}/connect/logout`);
	Check('a logout link without proof asks first', await At(`${LOGIN}/Account/Logout`) && await Run('!!document.querySelector("main form button")'), await Where());
	await Open(`${LOGIN}/connect/authorize?client_id=wikis&response_type=code&scope=openid&redirect_uri=https%3A%2F%2Fevil.example%2Fsignin-oidc&code_challenge=x&code_challenge_method=S256`);
	Check('an unknown return address is refused', await At(`${LOGIN}/connect/authorize`), await Where());

	// A password reset ends sessions everywhere, including magazedia.org.
	Check('magazedia.org is still logged in', /can view the/.test(await OrgText()), await Where());
	await Open(`${WIKI}/Account/ForgotPassword`);
	Check('a wiki\'s reset page is on the login site', await At(`${LOGIN}/Account/ForgotPassword`) || await At(`${LOGIN}/forgot-password`), await Where());
	Db(d => d.prepare('UPDATE EmailVerifications SET DateCreated = ? WHERE UserId = (SELECT Id FROM Users WHERE UserName = ?)').run('2026-01-01 00:00:00.000+00:00', UserName));
	const ResetSince = Date.now();
	await Submit({ Identifier: UserName });
	const ResetMail = await Until(() => NewestMail(ResetSince), 'the reset email');
	await Submit({ Code: /^\s+(\d{6})\s*$/m.exec(ResetMail)?.[1] });
	Password = NewPassword();
	await Submit({ NewPassword: Password, ConfirmPassword: Password });
	Check('a reset ends at the login form', await At(`${LOGIN}/`) && await IsForm(), await Where());
	await Open(`${WIKI_JA}/Search`);
	Check('a reset logs the wikis out', !await IsSignedIn());
	await OrgText();
	Check('a reset logs magazedia.org out', await At(`${LOGIN}/`) && await IsForm(), await Where());
	await LogIn();
	Check('the new password logs in to magazedia.org', await At(`${ORG}/catalogue`), await Where());

	// Disabling the account.
	Db(d => d.prepare('UPDATE Users SET IsDisabled = 1 WHERE UserName = ?').run(UserName));
	await OrgText();
	Check('a disabled account loses magazedia.org', await At(`${LOGIN}/`) && await IsForm(), await Where());
	await LogIn();
	Check('a disabled account cannot log in', await At(`${LOGIN}/`) && await IsForm(), await Where());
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
