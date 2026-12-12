// Ordinary compose links and forms still work without scripting.
const Form = document.querySelector('.talk-composer');
const Dialog = Form.closest('dialog');
const Parent = Form.elements.namedItem('Input.ParentTalkSubjectPostId');
const Title = Form.elements.namedItem('Input.Subject');
const Body = Form.elements.namedItem('Input.Text');
const Draft = Form.querySelector('.draft');
const Tools = Form.querySelector('[role=group]');
const Preview = Form.querySelector('.composer-preview');
const Toggle = Form.querySelector('.preview-toggle');
const PreviewText = Toggle.title;
const ErrorLabel = Form.querySelector('.composer-error');
const Drafts = new Map();
const View = window.visualViewport;
let Pending;
let Trigger;

function SyncViewport() {
	if (!View || View.scale !== 1) return;
	const Panel = Dialog ?? Form;
	Panel.toggleAttribute('data-compact', View.height < 525 || window.innerHeight - View.height > 120);
	Panel.style.setProperty('--visible-height', View.height + 'px');
	Panel.style.setProperty('--visible-top', View.offsetTop + 'px');
}

function Edit() {
	Pending?.abort();
	Pending = null;
	ErrorLabel.textContent = '';
	Preview.hidden = true;
	Preview.querySelector('.talk-body').replaceChildren();
	Draft.hidden = Tools.hidden = false;
	Toggle.querySelector('span').textContent = Toggle.ariaLabel = Toggle.title = PreviewText;
}

function CloseReply() {
	Drafts.set(Parent.value, Body.value);
	Edit();
	Form.hidden = true;
	Trigger?.focus({ preventScroll: true });
	Trigger = null;
}

function OpenReply(Link) {
	const Id = new URL(Link.href).searchParams.get('replyto') ?? '';
	if (Trigger && Trigger !== Link) CloseReply();
	if (Parent.value !== Id) {
		Body.value = Drafts.get(Id) ?? '';
		Parent.value = Id;
		Form.querySelector('.validation-summary-errors')?.remove();
	}
	Trigger = Link;
	Form.ariaLabel = Link.dataset.compose;
	for (let Branch = Link.closest('details'); Branch; Branch = Branch.parentElement.closest('details')) {
		Branch.open = true;
	}
	if (Id) Link.after(Form);
	else Link.closest('.talk-exchange').before(Form);
	Form.hidden = false;
	SyncViewport();
	(Preview.hidden ? Body : Preview).focus({ preventScroll: true });
	// In the keyboard-sized viewport leave the remaining space above for the parent post.
	Form.scrollIntoView({ block: Form.hasAttribute('data-compact') ? 'end' : 'center', behavior: 'instant' });
}

Form.querySelector('.composer-close').addEventListener('click', e => {
	e.preventDefault();
	if (Dialog) Dialog.close();
	else CloseReply();
});

const Links = document.querySelectorAll('.talk-page a[data-compose]');
for (const Link of Links) {
	Link.addEventListener('click', e => {
		if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
		e.preventDefault();
		if (Dialog) Dialog.showModal();
		else OpenReply(Link);
	});
}

function Format(Tool) {
	const Start = Body.selectionStart;
	const End = Body.selectionEnd;
	const Text = Body.value.slice(Start, End);
	const [Prefix, Suffix] = {
		bold: ['**', '**'], italic: ['*', '*'], link: ['[', '](https://)'],
		quote: ['> ', ''], list: ['- ', '']
	}[Tool];
	const Value = Text || Tools.querySelector('[data-tool="' + Tool + '"]').title;
	const Block = Tool === 'quote' || Tool === 'list';
	const Lead = Block && Start > 0 && Body.value[Start - 1] !== '\n' ? '\n' : '';
	const Replacement = Lead + Prefix + (Block ? Value.replaceAll('\n', '\n' + Prefix) : Value) + Suffix;
	if (Body.value.length - Text.length + Replacement.length > Body.maxLength) return;
	Body.focus();
	Body.setRangeText(Replacement, Start, End);
	const Cursor = Start + Lead.length + Prefix.length;
	if (Tool === 'link' && Text) Body.setSelectionRange(Cursor + Value.length + 2, Cursor + Value.length + 10);
	else Body.setSelectionRange(Cursor, Start + Replacement.length - Suffix.length);
	Body.dispatchEvent(new Event('input', { bubbles: true }));
}

Tools.addEventListener('click', e => {
	const Tool = e.target.closest('button')?.dataset.tool;
	if (Tool) Format(Tool);
});
Form.addEventListener('keydown', e => {
	if (e.isComposing) return;
	if (e.key === 'Escape' && Parent) return CloseReply();
	if (e.target === Title && e.key === 'Enter') {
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

// Never replace a newer draft with an earlier preview, even after switching recipients.
Form.addEventListener('input', () => {
	if (Pending || ErrorLabel.textContent) Edit();
});
Form.addEventListener('invalid', Edit, true);
Toggle.addEventListener('click', async () => {
	if (!Preview.hidden) {
		Edit();
		Body.focus();
		return;
	}
	if (Pending || !Body.reportValidity()) return;
	const Request = new AbortController();
	Pending = Request;
	ErrorLabel.textContent = '';
	try {
		const Data = new FormData();
		Data.set('__RequestVerificationToken', Form.elements.namedItem('__RequestVerificationToken').value);
		Data.set('Message', Body.value);
		const Response = await fetch(Form.dataset.preview, { method: 'POST', body: Data, signal: Request.signal });
		if (!Response.ok) throw new Error();
		const Markup = await Response.json();
		if (Request.signal.aborted) return;
		if (Title) {
			const Heading = document.createElement('h2');
			Heading.textContent = Title.value.trim();
			Preview.querySelector('h2')?.remove();
			Preview.prepend(Heading);
		}
		// Only the server's sanitized discussion Markdown goes inside this data-ignore boundary.
		Preview.querySelector('.talk-body').innerHTML = Markup;
		Draft.hidden = Tools.hidden = true;
		Preview.hidden = false;
		Preview.scrollTop = 0;
		Toggle.querySelector('span').textContent = Toggle.ariaLabel = Toggle.title = Toggle.dataset.editText;
		Preview.focus({ preventScroll: true });
	} catch {
		if (!Request.signal.aborted) ErrorLabel.textContent = ErrorLabel.dataset.errorText;
	} finally {
		if (Pending === Request) Pending = null;
	}
});

Tools.hidden = Toggle.hidden = false;
SyncViewport();
View?.addEventListener('resize', () => {
	SyncViewport();
	if (Parent && View.scale === 1 && document.activeElement === Body) {
		Form.scrollIntoView({ block: 'nearest', behavior: 'instant' });
	}
});
if (Dialog) View?.addEventListener('scroll', SyncViewport);
if (Dialog) {
	if (Dialog.open) {
		Dialog.close();
		Dialog.showModal();
	}
	Dialog.addEventListener('close', Edit);
} else if (!Form.hidden) {
	const Link = Parent.value
		? document.getElementById('post-' + Parent.value)?.querySelector(':scope > a[data-compose]')
		: document.querySelector('.talk-exchange > a[data-compose]');
	if (Link) OpenReply(Link);
}
