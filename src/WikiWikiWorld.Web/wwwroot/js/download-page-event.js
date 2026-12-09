// Adds the page a Download button sits on to its Umami event as a "page" property, so Umami's
// Events > Properties can count downloads per page. The tracker reads the button's
// data-umami-event-* attributes when it is clicked, from a capture listener on document; this
// capture listener on window runs just before it. Only the page path is added, nothing about the visitor.
window.addEventListener("click", function (Event)
{
	if (!(Event.target instanceof Element))
	{
		return;
	}

	const DownloadButton = Event.target.closest("[data-umami-event=\"Download\"]");
	if (DownloadButton === null)
	{
		return;
	}

	let PagePath = location.pathname;
	try
	{
		// Shown decoded, so a slug such as "/cinefex-№-9" reads as written rather than percent-encoded.
		PagePath = decodeURIComponent(PagePath);
	}
	catch
	{
		// A malformed escape sequence keeps the encoded path.
	}

	DownloadButton.setAttribute("data-umami-event-page", PagePath);
}, true);
