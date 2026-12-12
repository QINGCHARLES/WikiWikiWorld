// The links also open an inline form on the server when scripting is unavailable.
const Dialog = document.querySelector('.talk-page dialog');
const Parent = Dialog.querySelector('[name="Input.ParentTalkSubjectPostId"]');
const Message = Dialog.querySelector('textarea');
const Drafts = new Map();

function SaveDraft() {
	Drafts.set(Parent?.value, Message.value);
}

if (Dialog.open) {
	Dialog.close();
	Dialog.showModal();
}

Dialog.addEventListener('close', SaveDraft);
Dialog.querySelector('.talk-actions a').addEventListener('click', e => {
	e.preventDefault();
	Dialog.close();
});

for (const Link of document.querySelectorAll('.talk-page a[data-compose]')) {
	Link.addEventListener('click', e => {
		if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
		e.preventDefault();
		if (Parent) Parent.value = new URL(Link.href).searchParams.get('replyto') ?? '';
		Dialog.querySelector('h2').textContent = Link.dataset.compose;
		Message.value = Drafts.get(Parent?.value) ?? '';
		Dialog.showModal();
	});
}
