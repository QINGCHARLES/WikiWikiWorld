// Compare the same draft and sample replies without navigating away.
const Page = document.querySelector('.messages');
const Choices = Page.querySelectorAll('.talk-tools nav a');
for (const Choice of Choices) {
	Choice.addEventListener('click', e => {
		if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
		e.preventDefault();
		Page.dataset.design = Choice.textContent;
		for (const Link of Choices) Link.removeAttribute('aria-current');
		Choice.setAttribute('aria-current', 'page');
		history.replaceState(null, '', Choice.href);
	});
}

// Keep sample replies in this document only. The preview endpoint never persists a message.
const Composer = document.querySelector('.talk-composer');
Composer.addEventListener('submit', async e => {
	e.preventDefault();
	if (Composer.ariaBusy === 'true') return;
	Composer.ariaBusy = 'true';
	const Send = Composer.querySelector('.send');
	Send.disabled = true;
	const Body = Composer.querySelector('textarea');
	const Data = new FormData(Composer);
	Data.set('Message', Body.value);
	try {
		const Response = await fetch(Composer.dataset.preview, { method: 'POST', body: Data });
		if (!Response.ok) throw new Error();
		const Reply = document.querySelector('article[data-own=true]').cloneNode(true);
		Reply.id = 'message-' + (document.querySelectorAll('.messages article').length + 1);
		Reply.querySelector('.talk-body').innerHTML = await Response.json();
		Reply.querySelector('.talk-permalink').href = '#' + Reply.id;
		const Time = Reply.querySelector('time');
		Time.textContent = 'Just now';
		Time.dateTime = Time.title = new Date().toISOString();
		Composer.before(Reply);
		if (!Composer.querySelector('.composer-preview').hidden) Composer.querySelector('.preview-toggle').click();
		if (Body.value === Data.get('Message')) Body.value = '';
		Body.focus();
	} catch {
		Composer.querySelector('.composer-error').textContent = 'Could not preview your reply.';
	} finally {
		Composer.removeAttribute('aria-busy');
		Send.disabled = false;
	}
}, true);
