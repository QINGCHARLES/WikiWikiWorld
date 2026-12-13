// Development-only comparison. Share a draft between layouts, but keep each reply separate.
const Demo = document.querySelector('#composer-demo');
const Modal = Demo.querySelector('dialog');
const Panel = Demo.querySelector('.writing');
const Picker = Demo.querySelector('.composer-picker');
const Notice = Demo.querySelector('.demo-status');
const Form = Panel.querySelector('form');
const Title = Form.elements.subject;
const Body = Form.elements.message;
const Quote = Form.querySelector('.quoted');
const Proof = Form.querySelector('.proof');
const Preview = Form.querySelector('.proof-toggle');
// The site's HTML formatter removes empty paragraphs and headings from initial markup.
const Excerpt = document.createElement('p');
const ProofTitle = document.createElement('h2');
Quote.append(Excerpt);
Proof.prepend(ProofTitle);
const ErrorLabel = Form.querySelector('.writing-error');
const Drafts = new Map();
const List = document.querySelector('.talk-preview');
const Sample = document.querySelector('#topic-0');
const Phone = matchMedia('(max-width: 700px)');
const Url = new URL(location.href);
const PhoneToggle = Picker.querySelector('.phone-toggle');
PhoneToggle.ariaPressed = String(Url.searchParams.has('phone'));
let Style = ['inline', 'studio'].includes(Url.searchParams.get('composer')) ? Url.searchParams.get('composer') : 'sheet';
let Target;
let Trigger;
let Pending;
let ToastTimer;

function Announce(Text) {
	clearTimeout(ToastTimer);
	Notice.textContent = Text;
	ToastTimer = setTimeout(() => Notice.textContent = '', 2700);
}

function ShowProof(Show) {
	Proof.hidden = !Show;
	Form.querySelector('.draft').hidden = Show;
	Form.querySelector('.formatting').hidden = Show;
	Preview.ariaPressed = String(Show);
	Preview.querySelector('span').textContent = Show ? 'Edit' : 'Preview';
	Form.querySelector('.writing-scroll').scrollTop = 0;
	if (Show) Proof.focus({ preventScroll: true });
}

function Close(Keep = true) {
	if (!Trigger) return;
	Pending?.abort();
	if (Keep) Drafts.set(Target, [Title.value, Body.value]);
	else Drafts.delete(Target);
	const Previous = Trigger;
	Trigger = null;
	Demo.append(Picker, Notice);
	Modal.append(Panel);
	Modal.close();
	Panel.removeAttribute('data-style');
	Previous.focus({ preventScroll: true });
	Picker.querySelectorAll('[data-task]').forEach(b => b.ariaPressed = 'false');
	if (Keep && (Title.value || Body.value)) Announce('Draft kept in this tab');
}

function SyncViewport() {
	const View = window.visualViewport;
	if (!View || View.scale !== 1) return;
	const Compact = View.height < 525 || window.innerHeight - View.height > 120;
	for (const Element of [Modal, Picker, Panel]) {
		Element.toggleAttribute('data-compact', Compact);
		Element.style.setProperty('--visible-height', View.height + 'px');
		Element.style.setProperty('--visible-top', View.offsetTop + 'px');
	}
}

function Layout() {
	const Small = PhoneToggle.ariaPressed === 'true';
	document.documentElement.toggleAttribute('data-phone', Small);
	Panel.dataset.style = Modal.dataset.style = Style;
	const Mode = Target ? 'reply' : 'topic';
	Picker.querySelectorAll('[data-style]').forEach(b => b.ariaPressed = String(b.dataset.style === Style));
	Picker.querySelectorAll('[data-task]').forEach(b => b.ariaPressed = String(Boolean(Trigger) && b.dataset.task === Mode));
	const Location = new URL(location.href);
	Location.searchParams.set('composer', Style);
	Location.searchParams.set('mode', Mode);
	if (Small) Location.searchParams.set('phone', '1');
	else Location.searchParams.delete('phone');
	history.replaceState(null, '', Location);
	if (!Trigger) return;
	if (Style === 'inline') {
		Demo.append(Picker, Notice);
		Modal.close();
		const Anchor = Target?.matches('article') ? Target.querySelector('.opening') : Target ?? List.querySelector('.tools');
		Anchor.after(Panel);
		if (Target) Panel.scrollIntoView({ block: 'center', behavior: 'instant' });
		else {
			window.scrollTo({ top: 0, behavior: 'instant' });
			Panel.scrollIntoView({ block: 'nearest', behavior: 'instant' });
		}
	} else {
		Modal.append(Panel, Picker, Notice);
		if (!Modal.open) Modal.showModal();
	}
	SyncViewport();
	if (!Phone.matches && !Small) (Proof.hidden ? (Target || Title.value ? Body : Title) : Proof).focus({ preventScroll: true });
}

Form.addEventListener('write', e => {
	if (Trigger) Close();
	({ Control: Trigger, ReplyTarget: Target } = e.detail);
	Notice.textContent = ErrorLabel.textContent = '';
	Form.querySelector('h1').textContent = Target ? 'Reply' : 'New topic';
	Form.querySelector('.bottom-send span').textContent = Target ? 'Post reply' : 'Post topic';
	Title.hidden = Title.disabled = Boolean(Target);
	Body.placeholder = Target ? 'Write a reply…' : 'What would you like to discuss?';
	Quote.hidden = !Target;
	if (Target) {
		Quote.querySelector('strong').textContent = 'Replying to ' + Target.querySelector('.signature strong').textContent;
		Excerpt.textContent = Target.querySelector('.rendered,p')?.textContent.trim() ?? '';
	}
	[Title.value, Body.value] = Drafts.get(Target) ?? ['', ''];
	ShowProof(false);
	Layout();
});

function Start(Task) {
	if (Trigger) Close();
	if (Task === 'reply') {
		List.querySelector('.filters button').click();
		List.querySelector('a[href="#topic-0"]').click();
		Sample.querySelector('details').open = true;
		Sample.querySelector('.response .reply').click();
	} else {
		if (List.classList.contains('focused')) List.querySelector('.back').click();
		List.querySelector('.new-topic').click();
	}
}

Picker.addEventListener('click', e => {
	const Button = e.target.closest('button');
	if (!Button) return;
	if (Button === PhoneToggle) {
		PhoneToggle.ariaPressed = String(PhoneToggle.ariaPressed !== 'true');
		Layout();
	} else if (Button.dataset.style) {
		Style = Button.dataset.style;
		if (Trigger) Layout();
		else Start(Target ? 'reply' : 'topic');
	} else Start(Button.dataset.task);
});
Form.querySelector('[data-close]').addEventListener('click', () => Close());
Modal.addEventListener('cancel', e => {
	e.preventDefault();
	Close();
});
Form.addEventListener('input', () => ErrorLabel.textContent = '');

function Format(Tool) {
	const Start = Body.selectionStart;
	const End = Body.selectionEnd;
	const Text = Body.value.slice(Start, End);
	const [Prefix, Suffix, Placeholder] = {
		bold: ['**', '**', 'bold text'],
		italic: ['*', '*', 'italic text'],
		link: ['[', '](https://)', 'link text'],
		quote: ['> ', '', 'quoted text'],
		list: ['- ', '', 'list item']
	}[Tool];
	const Value = Text || Placeholder;
	const Block = Tool === 'quote' || Tool === 'list';
	const Lead = Block && Start && Body.value[Start - 1] !== '\n' ? '\n' : '';
	const Replacement = Lead + Prefix + (Block ? Value.replaceAll('\n', '\n' + Prefix) : Value) + Suffix;
	if (Body.value.length - (End - Start) + Replacement.length > Body.maxLength) return;
	Body.focus();
	Body.setRangeText(Replacement, Start, End);
	const Cursor = Start + Lead.length + Prefix.length;
	if (Tool === 'link' && Text) Body.setSelectionRange(Cursor + Value.length + 2, Cursor + Value.length + 10);
	else Body.setSelectionRange(Cursor, Start + Replacement.length - Suffix.length);
	ErrorLabel.textContent = '';
}

Form.querySelector('.formatting').addEventListener('click', e => {
	const Tool = e.target.closest('button')?.dataset.tool;
	if (Tool) Format(Tool);
});
Form.addEventListener('keydown', e => {
	if (e.key === 'Escape' && Style === 'inline') return Close();
	if (e.target === Title && e.key === 'Enter' && !e.isComposing) {
		e.preventDefault();
		Body.focus();
	}
	if (!(e.metaKey || e.ctrlKey) || e.target !== Body) return;
	const Tool = { b: 'bold', i: 'italic', k: 'link' }[e.key.toLowerCase()];
	if (Tool) {
		e.preventDefault();
		Format(Tool);
	}
});

async function Render(Post) {
	if (Pending) return;
	const Empty = !Target && !Title.value.trim() && Post ? Title : !Body.value.trim() ? Body : null;
	if (Empty) {
		ShowProof(false);
		ErrorLabel.textContent = Empty === Title ? 'Give your topic a title.' : 'Write a message first.';
		Empty.focus();
		return;
	}
	const Request = new AbortController();
	Pending = Request;
	try {
		const Data = new FormData(Form);
		Data.delete('subject');
		const Response = await fetch('?handler=Preview', { method: 'POST', body: Data, signal: Request.signal });
		if (!Response.ok) throw new Error();
		const Markup = await Response.text();
		if (Request.signal.aborted || Body.value !== Data.get('message')) return;
		// The local preview endpoint uses the same sanitized Markdown renderer as Talk.
		const Template = document.createElement('template');
		Template.innerHTML = Markup;
		if (Post) {
			Close(false);
			Form.dispatchEvent(new CustomEvent('sample-post', { detail: Template.content }));
			Announce('Added to this preview only');
		} else {
			ProofTitle.textContent = Title.value.trim();
			Proof.querySelector('.rendered').replaceChildren(Template.content);
			ShowProof(true);
		}
	} catch {
		if (!Request.signal.aborted) ErrorLabel.textContent = 'Couldn’t render this draft. Try again.';
	} finally {
		if (Pending === Request) Pending = null;
	}
}

Preview.addEventListener('click', () => {
	if (Proof.hidden) Render(false);
	else {
		ShowProof(false);
		Body.focus();
	}
});
Form.noValidate = true;
Form.addEventListener('submit', e => {
	e.preventDefault();
	Render(true);
});
window.visualViewport?.addEventListener('resize', SyncViewport);
window.visualViewport?.addEventListener('scroll', SyncViewport);
window.addEventListener('popstate', () => Close());
Start(Url.searchParams.get('mode') === 'reply' ? 'reply' : 'topic');
