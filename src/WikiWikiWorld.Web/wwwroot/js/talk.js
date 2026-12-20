// Ordinary compose links and forms still work without scripting.
const Form = document.querySelector('.talk-composer');
const Dialog = Form.closest('dialog');
const Parent = Form.elements.namedItem('Input.ParentTalkSubjectPostId');
const Title = Form.elements.namedItem('Input.Subject');
const Body = Form.elements.namedItem('Input.Text') ?? Form.elements.namedItem('Input.Message');
const Suggestions = Form.querySelector('#mention-options');
const Draft = Form.querySelector('.draft');
const Tools = Form.querySelector('[role=group]');
const Preview = Form.querySelector('.composer-preview');
const Toggle = Form.querySelector('.preview-toggle');
const PreviewText = Toggle.title;
const LinkDialog = document.querySelector('#link-dialog');
const LinkAddress = LinkDialog.querySelector('#link-address');
const LinkText = LinkDialog.querySelector('#link-text');
const ErrorLabel = Form.querySelector('.composer-error');
const Drafts = new Map();
const View = window.visualViewport;
let Pending;
let Trigger;
// Browsers can drop the message's selection while the link dialog has focus.
let LinkRange;

// The draft stays in the textarea. Only the current username prefix goes to the directory.
const Directory = new URL(Form.dataset.preview, location.href);
Directory.searchParams.set('handler', 'Mentions');

let SearchTimer;
let Search;
let Selected = -1;

function CloseSuggestions() {
	if (!Suggestions) return;
	clearTimeout(SearchTimer);
	Search?.Controller.abort();
	Search = null;
	Selected = -1;
	Body.removeAttribute('aria-activedescendant');
	Suggestions.hidden = true;
	Suggestions.replaceChildren();
}

function CurrentMention() {
	const End = Body.selectionStart;
	if (End !== Body.selectionEnd || document.activeElement !== Body) return null;
	const Before = Body.value.slice(0, End);
	const Match = Before.match(/(?:^|[^\p{L}\p{M}\p{N}._+@/\\-])@([A-Za-z0-9._+-]{0,256})$/u);
	if (!Match || /^\s*>/.test(Before.slice(Before.lastIndexOf('\n') + 1))) return null;
	const After = Body.value.slice(End);
	if (/^[\p{L}\p{M}\p{N}_+@-]|^\.+[\p{L}\p{M}\p{N}_+@-]/u.test(After)) return null;
	return { Prefix: Match[1], Start: End - Match[1].length - 1, End };
}

function Highlight(Index) {
	const Options = Suggestions.children;
	if (Selected >= 0) Options[Selected].ariaSelected = 'false';
	Selected = (Index + Options.length) % Options.length;
	const Option = Options[Selected];
	Option.ariaSelected = 'true';
	Body.setAttribute('aria-activedescendant', Option.id);
	Option.scrollIntoView({ block: 'nearest', inline: 'nearest' });
}

function AcceptMention(Option) {
	const Token = CurrentMention();
	if (!Token || !Option || Token.End !== Search?.End || Token.Prefix !== Search.Prefix) return CloseSuggestions();
	const Space = Token.End === Body.value.length ? ' ' : '';
	const Replacement = Option.textContent + Space;
	if (Body.value.length - (Token.End - Token.Start) + Replacement.length > Body.maxLength) return CloseSuggestions();
	Body.setRangeText(Replacement, Token.Start, Token.End, 'end');
	Body.dispatchEvent(new Event('input', { bubbles: true }));
}

function Suggest() {
	CloseSuggestions();
	const Token = CurrentMention();
	if (!Token) return;
	const Request = { ...Token, Controller: new AbortController() };
	Search = Request;
	const { signal } = Request.Controller;
	SearchTimer = setTimeout(async () => {
		const Url = new URL(Directory);
		Url.searchParams.set('prefix', Token.Prefix);
		try {
			const Response = await fetch(Url, { signal });
			if (!Response.ok) return;
			const Names = await Response.json();
			const Current = CurrentMention();
			if (signal.aborted || Current?.End !== Token.End || Current.Prefix !== Token.Prefix) return;
			for (const Name of Names) {
				const Option = document.createElement('div');
				Option.id = 'mention-' + Suggestions.childElementCount;
				Option.setAttribute('role', 'option');
				Option.textContent = '@' + Name;
				Suggestions.append(Option);
			}
			if (Suggestions.childElementCount) {
				Suggestions.hidden = false;
				Highlight(0);
			}
		} catch {
			// An unavailable or cancelled lookup never blocks entering a name manually.
		} finally {
			if (Search === Request && Suggestions.hidden) CloseSuggestions();
		}
	}, 160);
}

if (Suggestions) {
	Body.setAttribute('aria-autocomplete', 'list');
	Body.setAttribute('aria-controls', Suggestions.id);
	// Formatting and completion also emit input to invalidate previews. Only typing starts a lookup.
	Body.addEventListener('input', e => e.isComposing || !e.isTrusted ? CloseSuggestions() : Suggest());
	Body.addEventListener('click', Suggest);
	Body.addEventListener('blur', CloseSuggestions);
	Body.addEventListener('keydown', e => {
		if (e.isComposing || !Search) return;
		if (e.key === 'Escape') {
			e.preventDefault();
			e.stopPropagation();
			CloseSuggestions();
			return;
		}
		if (['ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageUp', 'PageDown'].includes(e.key)) return CloseSuggestions();
		if (Suggestions.hidden || e.ctrlKey || e.metaKey || e.altKey || e.shiftKey) return;
		if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
			e.preventDefault();
			Highlight(Selected + (e.key === 'ArrowDown' ? 1 : -1));
		} else if (e.key === 'Enter' || e.key === 'Tab') {
			e.preventDefault();
			AcceptMention(Suggestions.children[Selected]);
		}
	});
	Suggestions.addEventListener('mousedown', e => e.preventDefault());
	Suggestions.addEventListener('click', e => AcceptMention(e.target.closest('[role=option]')));
}

// Lock only after native validation succeeds. History restoration can preserve disabled controls.
const SendButtons = Form.querySelectorAll('button[type=submit]');
Form.addEventListener('submit', e => {
	if (e.defaultPrevented) return;
	if (Form.ariaBusy === 'true') return e.preventDefault();
	Form.ariaBusy = 'true';
	for (const Button of SendButtons) Button.disabled = true;
});
window.addEventListener('pageshow', () => {
	Form.removeAttribute('aria-busy');
	for (const Button of SendButtons) Button.disabled = false;
});

function SyncViewport() {
	if (!View || View.scale !== 1) return;
	const Panel = Dialog ?? Form;
	Panel.toggleAttribute('data-compact', View.height < 525 || window.innerHeight - View.height > 120);
	for (const { style } of [Panel, LinkDialog]) {
		style.setProperty('--visible-height', View.height + 'px');
		style.setProperty('--visible-top', View.offsetTop + 'px');
	}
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
	CloseSuggestions();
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

Form.querySelector('.composer-close')?.addEventListener('click', e => {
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
		bold: ['**', '**'], italic: ['*', '*'],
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
	Body.setSelectionRange(Cursor, Start + Replacement.length - Suffix.length);
	Body.dispatchEvent(new Event('input', { bubbles: true }));
}

// Returns a destination the server's Markdown safety rules accept, or an empty string.
function LinkDestination(Value) {
	const Address = Value.trim();
	const Destination = /^(?:(?:https?|ftp):\/\/|mailto:|tel:|[/#])./i.test(Address) ? Address
		// A host typed without a scheme would otherwise become a path on this wiki.
		: /^[^\s/:?#@]+\.[^\s/:?#@.]+(?::\d+)?(?:[/?#]|$)/.test(Address) ? 'https://' + Address : '';
	// These characters can end a Markdown destination early.
	return Destination.replace(/[\s<>\\]/g, c => encodeURIComponent(c)).replaceAll('(', '%28').replaceAll(')', '%29');
}

function CheckLink() {
	const Length = Body.value.length - (LinkRange[1] - LinkRange[0]) + LinkMarkdown().length;
	LinkAddress.setCustomValidity(
		LinkAddress.value && !LinkDestination(LinkAddress.value) ? LinkAddress.dataset.errorText
			: Length > Body.maxLength ? LinkAddress.dataset.lengthText : '');
}

function OpenLink() {
	CloseSuggestions();
	LinkRange = [Body.selectionStart, Body.selectionEnd];
	const Text = Body.value.slice(...LinkRange).replace(/\s+/g, ' ').trim();
	const IsAddress = /^(?:https?:\/\/|www\.)\S+$/i.test(Text);
	LinkAddress.value = IsAddress ? Text : '';
	LinkText.value = IsAddress ? '' : Text;
	CheckLink();
	LinkDialog.showModal();
}

function LinkMarkdown() {
	const Destination = LinkDestination(LinkAddress.value);
	const Text = LinkText.value.trim() || LinkAddress.value.trim();
	// Escape brackets that would end the link text, keeping escapes and emphasis the author already wrote.
	return '[' + Text.replace(/\\.|[[\]]|\\$/g, m => m.length > 1 ? m : '\\' + m) + '](' + Destination + ')';
}

LinkDialog.addEventListener('input', CheckLink);
LinkDialog.addEventListener('submit', e => {
	e.preventDefault();
	// Closing returns focus to the toolbar button, so move it to the message afterwards.
	LinkDialog.close();
	Body.focus();
	Body.setRangeText(LinkMarkdown(), ...LinkRange, 'end');
	Body.dispatchEvent(new Event('input', { bubbles: true }));
});

function UseTool(Tool) {
	if (Tool === 'link') OpenLink();
	else Format(Tool);
}

Tools.addEventListener('click', e => {
	const Tool = e.target.closest('button')?.dataset.tool;
	if (Tool) UseTool(Tool);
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
		UseTool(Tool);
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
View?.addEventListener('scroll', () => {
	if (Dialog || LinkDialog.open) SyncViewport();
});
if (Dialog) {
	if (Dialog.open) {
		Dialog.close();
		Dialog.showModal();
	}
	Dialog.addEventListener('close', () => {
		CloseSuggestions();
		Edit();
	});
} else if (Parent && !Form.hidden) {
	const Link = Parent.value
		? document.getElementById('post-' + Parent.value)?.querySelector(':scope > a[data-compose]')
		: document.querySelector('.talk-exchange > a[data-compose]');
	if (Link) OpenReply(Link);
}
