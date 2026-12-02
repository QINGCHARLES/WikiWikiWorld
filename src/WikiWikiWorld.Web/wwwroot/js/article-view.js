(function ()
{
	const AnchorResetTimers = new WeakMap();
	let StatusResetTimer = 0;

	// Collapsed height of a long citation list, in rem; matches max-block-size in article.css.
	const CollapsedCitationsRem = 20;
	// Only collapse a list at least this many times its collapsed height, so the button never hides a
	// few lines that would have been quicker to scroll past.
	const CollapseCitationsFactor = 1.8;

	CollapseLongCitationLists();
	window.addEventListener("hashchange", ExpandCitationsForHash);
	FocusRevealedCategories();

	document.addEventListener("click", function (Event)
	{
		if (!(Event.target instanceof Element) ||
			Event.defaultPrevented ||
			Event.button !== 0 ||
			Event.ctrlKey ||
			Event.metaKey ||
			Event.shiftKey ||
			Event.altKey)
		{
			return;
		}

		const HeadingAnchor = Event.target.closest("a.heading-anchor");
		if (HeadingAnchor instanceof HTMLAnchorElement)
		{
			HandleHeadingAnchorClick(Event, HeadingAnchor);
			return;
		}

		const ActivationLink = Event.target.closest(".youtube-embed__play");
		if (ActivationLink instanceof HTMLAnchorElement)
		{
			HandleYouTubeActivation(Event, ActivationLink);
		}
	});

	/**
	 * Clips each article citation list taller than CollapseCitationsFactor × the collapsed height and
	 * adds a "Show all citations" button after it. A list is left open when the page was loaded with
	 * a link to one of its entries, and opens itself when keyboard focus reaches its clipped part.
	 */
	function CollapseLongCitationLists()
	{
		const RootFontPx = Number.parseFloat(getComputedStyle(document.documentElement).fontSize) || 16;
		const CollapsedPx = CollapsedCitationsRem * RootFontPx;
		const Article = document.querySelector("article[data-show-all-citations-text]");
		const ButtonText = Article?.dataset.showAllCitationsText || "Show all citations";
		const IconSprite = Article?.dataset.iconSprite || "/icons.svg";

		for (const Citations of document.querySelectorAll("article .citations"))
		{
			const List = Citations.querySelector(":scope > ol.citation-list");
			const Target = GetHashTarget();
			if (!List || List.scrollHeight < CollapsedPx * CollapseCitationsFactor || (Target && List.contains(Target)))
			{
				continue;
			}

			Citations.dataset.collapsed = "";

			// The shared "show more" design (components/buttons.css): a label span, then the sprite's chevron.
			const Button = document.createElement("button");
			Button.type = "button";
			Button.className = "citations-expand show-more";
			const Label = document.createElement("span");
			Label.textContent = ButtonText;
			const Icon = document.createElementNS("http://www.w3.org/2000/svg", "svg");
			Icon.setAttribute("aria-hidden", "true");
			const Use = document.createElementNS("http://www.w3.org/2000/svg", "use");
			Use.setAttribute("href", IconSprite + "#ChevronDown");
			Icon.append(Use);
			Button.append(Label, Icon);
			Button.addEventListener("click", function ()
			{
				ExpandCitations(Citations, true);
			});
			List.after(Button);

			List.addEventListener("focusin", function (Event)
			{
				if (Event.target instanceof Element &&
					Event.target.getBoundingClientRect().bottom > List.getBoundingClientRect().bottom)
				{
					ExpandCitations(Citations, false);
				}
			});
		}
	}

	/**
	 * "Show N more" under the categories is a one-off disclosure: once open, CSS hides its summary.
	 * When it was opened from the keyboard, focus would fall back to the page, so it moves to the
	 * first category the disclosure revealed, without scrolling, and reading carries on from there.
	 * A keyboard press on a summary arrives as a click with detail 0; mouse and touch clicks leave
	 * focus where the browser puts it.
	 */
	function FocusRevealedCategories()
	{
		for (const Disclosure of document.querySelectorAll("article details.categories-disclosure"))
		{
			let OpenedByKeyboard = false;
			Disclosure.querySelector(":scope > summary")?.addEventListener("click", function (Event)
			{
				OpenedByKeyboard = Event.detail === 0;
			});
			Disclosure.addEventListener("toggle", function ()
			{
				if (Disclosure.open && OpenedByKeyboard)
				{
					Disclosure.querySelector(":scope > .categories a")?.focus({ preventScroll: true });
				}
				OpenedByKeyboard = false;
			});
		}
	}

	/**
	 * Opens a collapsed citation list and removes its button. When the button was pressed, focus
	 * moves to the first entry the fade was cutting off, without scrolling, so keyboard users carry
	 * on reading where the clipped part began instead of being dropped at the top of the page.
	 * @param {HTMLElement} Citations The .citations block to open.
	 * @param {boolean} MoveFocus Whether to move focus off the button being removed.
	 */
	function ExpandCitations(Citations, MoveFocus)
	{
		if (!("collapsed" in Citations.dataset))
		{
			return;
		}

		const List = Citations.querySelector(":scope > ol.citation-list");
		const VisibleBottom = List ? List.getBoundingClientRect().bottom : 0;
		const FirstClipped = MoveFocus && List
			? Array.from(List.children).find(Item => Item.getBoundingClientRect().bottom > VisibleBottom)
			: null;

		delete Citations.dataset.collapsed;
		Citations.querySelector(":scope > button.citations-expand")?.remove();

		if (FirstClipped instanceof HTMLElement)
		{
			FirstClipped.tabIndex = -1;
			FirstClipped.focus({ preventScroll: true });
		}
	}

	/**
	 * Opens the collapsed citation list holding the element the URL fragment names (a †N link was
	 * followed) and scrolls that entry into view, since the browser scrolled to it while clipped.
	 */
	function ExpandCitationsForHash()
	{
		const Target = GetHashTarget();
		const Citations = Target?.closest(".citations[data-collapsed]");
		if (!(Citations instanceof HTMLElement))
		{
			return;
		}

		ExpandCitations(Citations, false);
		Target.scrollIntoView();
	}

	/**
	 * Finds the element named by the current URL fragment.
	 * @returns {Element | null} The element whose id matches the decoded fragment, or null when there
	 * is none or the fragment is malformed.
	 */
	function GetHashTarget()
	{
		if (window.location.hash.length < 2)
		{
			return null;
		}

		try
		{
			return document.getElementById(decodeURIComponent(window.location.hash.slice(1)));
		}
		catch
		{
			return null;
		}
	}

	function HandleHeadingAnchorClick(Event, Anchor)
	{
		const Href = Anchor.getAttribute("href");
		if (!Href || !Href.startsWith("#") || Href.length < 2)
		{
			return;
		}

		if (typeof navigator.clipboard?.writeText !== "function")
		{
			return;
		}

		let TargetUrl;
		try
		{
			TargetUrl = new URL(Href, window.location.href);
		}
		catch
		{
			return;
		}

		Event.preventDefault();
		window.history.replaceState(null, "", TargetUrl.hash);

		const Article = Anchor.closest("article");
		const CopiedText = Article?.dataset.copiedText || "Link copied";
		const CopyFailedText = Article?.dataset.copyFailedText || "Copy failed";

		navigator.clipboard.writeText(TargetUrl.href).then(
			function ()
			{
				MarkAnchorCopied(Anchor, CopiedText);
				AnnounceStatus(CopiedText);
			},
			function ()
			{
				AnnounceStatus(CopyFailedText);
			});
	}

	function MarkAnchorCopied(Anchor, CopiedText)
	{
		const ExistingTimer = AnchorResetTimers.get(Anchor);
		if (ExistingTimer)
		{
			clearTimeout(ExistingTimer);
		}

		Anchor.dataset.copied = "true";
		Anchor.setAttribute("title", CopiedText);

		const TimerId = setTimeout(function ()
		{
			delete Anchor.dataset.copied;
			Anchor.removeAttribute("title");
			AnchorResetTimers.delete(Anchor);
		}, 1500);

		AnchorResetTimers.set(Anchor, TimerId);
	}

	function AnnounceStatus(Message)
	{
		const Status = document.querySelector(".heading-anchor-status");
		if (!Status)
		{
			return;
		}

		Status.textContent = Message;
		clearTimeout(StatusResetTimer);
		StatusResetTimer = setTimeout(function ()
		{
			Status.textContent = "";
		}, 2000);
	}

	function HandleYouTubeActivation(Event, ActivationLink)
	{
		const VideoId = ActivationLink.getAttribute("data-youtube-video-id");
		if (!VideoId || !/^[A-Za-z0-9_-]{11}$/.test(VideoId))
		{
			return;
		}

		const StartSecondsText = ActivationLink.getAttribute("data-youtube-start-seconds");
		const StartSeconds = StartSecondsText && /^\d+$/.test(StartSecondsText)
			? Number.parseInt(StartSecondsText, 10)
			: 0;
		if (!Number.isSafeInteger(StartSeconds) || StartSeconds < 0)
		{
			return;
		}

		Event.preventDefault();

		const TitleElement = ActivationLink.querySelector(".youtube-embed__title");
		const VideoTitle = TitleElement?.textContent?.trim() || "YouTube video";
		const Iframe = document.createElement("iframe");
		const StartParameter = StartSeconds > 0 ? `&start=${StartSeconds}` : "";

		Iframe.className = "youtube-embed__frame";
		Iframe.width = "480";
		Iframe.height = "270";
		Iframe.title = ActivationLink.dataset.frameTitle || `YouTube video: ${VideoTitle}`;
		Iframe.loading = "lazy";
		Iframe.referrerPolicy = "strict-origin-when-cross-origin";
		Iframe.allow = "accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share";
		Iframe.setAttribute("allowfullscreen", "");
		Iframe.src = `https://www.youtube-nocookie.com/embed/${VideoId}?autoplay=1${StartParameter}`;
		Iframe.addEventListener("load", function ()
		{
			Iframe.focus();
		}, { once: true });

		ActivationLink.replaceWith(Iframe);
	}
})();
