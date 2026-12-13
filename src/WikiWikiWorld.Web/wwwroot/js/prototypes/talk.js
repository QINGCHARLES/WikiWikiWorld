// Posts in the development preview only change the sample discussion in this tab.
const Preview = document.querySelector('.talk-preview');
const Directory = Preview.querySelector('.directory');
const Conversations = Preview.querySelector('.conversations');
const Designs = [...Preview.querySelectorAll('.chooser a')];
const EmptyMode = Preview.querySelector('.chooser button');
const Filters = [...Preview.querySelectorAll('.filters button')];
const Composer = Preview.querySelector('dialog');
const Form = Composer?.querySelector('form') ?? document.querySelector('#writing-form');
const Quote = document.createElement('blockquote');
if (Composer) Form.querySelector('h1').after(Quote);
const Subject = Form.elements.subject;
const Message = Form.elements.message;
const TopicTemplate = Conversations.querySelector('article').cloneNode(true);
const RowTemplate = Directory.firstElementChild.cloneNode(true);
const ReplyTemplate = Conversations.querySelector('.response').cloneNode(true);
TopicTemplate.querySelectorAll('.response, .enclosure, .pin').forEach(Element => Element.remove());
let ReplyTarget;
let Passage;

function Render() {
	const Url = new URL(location.href);
	const Design = Designs.find(a => a.textContent.toLowerCase() === Url.searchParams.get('design')?.toLowerCase()) ?? Designs[0];
	const Changed = Preview.dataset.design !== Design.textContent;
	Preview.dataset.design = Design.textContent;
	for (const Link of Designs) {
		if (Link === Design) Link.setAttribute('aria-current', 'page');
		else Link.removeAttribute('aria-current');
	}

	const Empty = Url.searchParams.has('empty');
	const Rows = [...Directory.children].filter(Row => Row.hasAttribute('data-first-topic') === Empty);
	Preview.querySelector('.empty').hidden = Rows.length > 0;
	EmptyMode.ariaPressed = String(Empty);
	EmptyMode.title = Empty ? 'Show sample discussions' : 'Preview empty page';
	EmptyMode.setAttribute('aria-label', EmptyMode.title);

	const Unanswered = Url.searchParams.has('unanswered') && Rows.some(Row => !document.getElementById(Row.hash.slice(1)).querySelector('.response'));
	Filters[0].ariaPressed = String(!Unanswered);
	Filters[1].ariaPressed = String(Unanswered);
	Filters[0].querySelector('span').textContent = Rows.length;
	let Remaining = 0;
	for (const Row of Directory.children) {
		const Article = document.getElementById(Row.hash.slice(1));
		if (!Rows.includes(Row)) {
			Row.hidden = Article.hidden = true;
			Row.removeAttribute('aria-current');
			continue;
		}
		const Count = Article.querySelectorAll('.response').length;
		if (!Count) Remaining++;
		Row.hidden = Unanswered && Count > 0;
		Row.querySelector('.tally span').textContent = Count;
		Row.querySelector('.visually-hidden').textContent = Count === 1 ? ' reply' : ' replies';
		Article.querySelector('summary span').textContent = Count + (Count === 1 ? ' reply' : ' replies');
	}
	Filters[1].disabled = Remaining === 0;
	Filters[1].querySelector('span').textContent = Remaining;
	const Target = Rows.find(a => !a.hidden && a.hash === Url.hash);
	const Split = Design.textContent === 'Inbox';
	const Selected = Target ?? (Split ? Rows.find(a => !a.hidden) : null);
	const Feed = !Split && Design.textContent !== 'Index';
	Preview.classList.toggle('focused', Boolean(Target) && !Feed);
	for (const Row of Rows) {
		const Article = document.getElementById(Row.hash.slice(1));
		if (Row === Selected) Row.setAttribute('aria-current', 'true');
		else Row.removeAttribute('aria-current');
		Article.hidden = Feed ? Row.hidden : Row !== Selected;
		if (Changed) Article.querySelector('details').open = !Feed;
	}
	Preview.classList.add('ready');
}

function Navigate(Url) {
	history.pushState(null, '', Url);
	Render();
	window.scrollTo(0, 0);
}

window.addEventListener('popstate', Render);
Preview.addEventListener('click', e => {
	const Control = e.target.closest('a,button');
	if (!Control || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
	const Url = new URL(location.href);
	Url.hash = '';
	if (Designs.includes(Control)) {
		Url.searchParams.set('design', Control.textContent.toLowerCase());
	} else if (Control === EmptyMode) {
		Url.searchParams.delete('unanswered');
		if (Url.searchParams.has('empty')) Url.searchParams.delete('empty');
		else Url.searchParams.set('empty', '1');
	} else if (Filters.includes(Control)) {
		if (Control === Filters[1]) Url.searchParams.set('unanswered', '1');
		else Url.searchParams.delete('unanswered');
	} else if (Control.parentElement === Directory) {
		Url.hash = Control.hash;
	} else if (Control.matches('.new-topic, .reply, .annotate')) {
		Passage = Control.closest('.passage');
		ReplyTarget = Control.matches('.reply') ? Control.closest('.response,article') : null;
		if (!Composer) {
			Form.dispatchEvent(new CustomEvent('write', { detail: { Control, ReplyTarget } }));
			return;
		}
		Quote.hidden = !Passage;
		Quote.textContent = Passage?.querySelector('mark').textContent ?? '';
		const Name = ReplyTarget?.querySelector('strong').textContent;
		Composer.querySelector('h1').textContent = ReplyTarget ? 'Reply to ' + Name : 'New topic';
		Subject.parentElement.hidden = Subject.disabled = Boolean(ReplyTarget);
		Composer.querySelector('.primary').textContent = ReplyTarget ? 'Post reply' : 'Post topic';
		Form.reset();
		for (const Field of [Subject, Message]) Field.setCustomValidity('');
		Composer.showModal();
		if (ReplyTarget) Message.focus();
		return;
	} else if (!Control.matches('.back')) return;

	e.preventDefault();
	Navigate(Url);
	if (Url.hash) document.getElementById(Url.hash.slice(1)).focus({ preventScroll: true });
	if (Control.matches('.back')) Directory.querySelector('a:not([hidden])')?.focus({ preventScroll: true });
});

function SetAuthor(Container) {
	Container.querySelector('.portrait use').setAttribute('href', '#person-5');
	Container.querySelector('.age').textContent = 'Just now';
	Container.querySelector('strong,.by').textContent = 'You';
}

function AddTopic() {
	const Article = TopicTemplate.cloneNode(true);
	Article.id = 'topic-' + Directory.children.length;
	const Context = Article.querySelector('.passage');
	if (Passage) {
		Context.replaceWith(Passage.cloneNode(true));
	} else {
		Context.querySelector('.annotate').remove();
		Context.querySelector('blockquote').textContent = 'General discussion about the article';
		const Link = Context.querySelector('a');
		Link.href = '/the-new-yorker';
		Link.textContent = 'The New Yorker';
	}
	Article.querySelector('h2').textContent = Subject.value.trim();
	Article.querySelector('p').textContent = Message.value.trim();
	SetAuthor(Article);
	Conversations.querySelector('article').before(Article);

	const Row = RowTemplate.cloneNode(true);
	Row.href = '#' + Article.id;
	Row.querySelector('.subject').textContent = Subject.value.trim();
	Row.querySelector('.excerpt').textContent = Message.value.trim();
	SetAuthor(Row);
	Row.toggleAttribute('data-first-topic', EmptyMode.ariaPressed === 'true');
	const Pinned = Directory.querySelector('.pin')?.closest('a');
	if (Pinned) Pinned.after(Row);
	else Directory.prepend(Row);
	return Article;
}

function AddReply() {
	const Reply = ReplyTemplate.cloneNode(true);
	SetAuthor(Reply);
	const Details = ReplyTarget.closest('article').querySelector('details');
	Details.open = true;
	if (ReplyTarget.matches('.response')) {
		Reply.classList.add('child');
		Reply.querySelector('p').textContent = '@' + ReplyTarget.querySelector('strong').textContent + ' ' + Message.value.trim();
		ReplyTarget.after(Reply);
	} else {
		Reply.querySelector('p').textContent = Message.value.trim();
		Details.append(Reply);
	}
	return Reply;
}

function PostSample(Markup) {
	const Post = ReplyTarget ? AddReply() : AddTopic();
	if (Markup) {
		const Body = Post.querySelector('p');
		const Result = document.createElement('div');
		Result.className = 'rendered';
		Result.replaceChildren(Markup);
		Body.replaceWith(Result);
	}
	const Url = new URL(location.href);
	Url.searchParams.delete('unanswered');
	Url.hash = Post.closest('article').id;
	Navigate(Url);
	Post.tabIndex = -1;
	Post.focus({ preventScroll: true });
	Post.scrollIntoView({ block: 'nearest' });
}

if (Composer) {
	Form.querySelector('[type=button]').addEventListener('click', () => Composer.close());
	Form.addEventListener('input', e => e.target.setCustomValidity(e.target.value.trim() ? '' : 'Enter some text.'));
	Form.addEventListener('submit', e => {
		e.preventDefault();
		Composer.close();
		PostSample();
	});
} else {
	Form.addEventListener('sample-post', e => PostSample(e.detail));
}

Render();
