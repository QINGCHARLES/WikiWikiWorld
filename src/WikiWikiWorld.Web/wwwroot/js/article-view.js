(function ()
{
	const AnchorResetTimers = new WeakMap();
	let StatusResetTimer = 0;

	// Collapsed height of a long citation list, in rem; matches max-block-size in article.css.
	const CollapsedCitationsRem = 20;
	// Only collapse a list at least this many times its collapsed height, so the button never hides a
	// few lines that would have been quicker to scroll past.
	const CollapseCitationsFactor = 1.8;
	// Collapsed height of a long category list (two and a half rows of pills), in rem; matches
	// max-block-size in components/navigation.css. A list collapses only past about three rows.
	const CollapsedCategoriesRem = 9;
	const CollapseCategoriesFactor = 1.25;

	InitArticleContents();
	for (const Sheet of document.querySelectorAll("article .issue-foldout"))
	{
		if (Sheet.dataset.edge === "both") InitDoubleFoldout(Sheet);
		else InitFoldout(Sheet);
	}
	CollapseLongCitationLists();
	CollapseLongCategoryLists();
	InitFilePanel();
	window.addEventListener("hashchange", ExpandCitationsForHash);

	/** Grow the mat with the hinges until it fills the row, then fit the panels inside it. */
	function InitFoldout(Sheet)
	{
		const Button = Sheet.previousElementSibling;
		const OpensLeft = Sheet.dataset.edge === "left";
		const Direction = OpensLeft ? -1 : 1;
		const Panels = [...Sheet.children];
		if (OpensLeft) Panels.reverse();
		const [Facing, Base, Middle, Tip] = Panels.map(Page => Number(Page.style.getPropertyValue("--w")));
		const Height = Number(Sheet.closest(".issue-pages").style.getPropertyValue("--h"));
		const ReducedMotion = matchMedia("(prefers-reduced-motion: reduce)");
		const Row = Sheet.closest(".issue-pages-row");
		let Progress = 0;
		let Expanded = false;
		let Frame = 0;
		let LastTimeMs = 0;

		function Ease(Fraction)
		{
			return Fraction * Fraction * (3 - 2 * Fraction);
		}

		function Draw()
		{
			// The spine panel stays flat on both sides. The middle crease travels
			// toward the viewer on the front and behind the paper on the reverse.
			const MiddleAngle = Direction * Math.PI * (1 - Ease(Progress));
			const SecondX = Base + Middle * Math.cos(MiddleAngle);
			const SecondZ = Middle * Math.sin(MiddleAngle);
			const Width = Facing + Math.max(Base, SecondX + Tip);
			Sheet.style.setProperty("--spread-w", Width);
			const Scale = Math.min(Sheet.clientHeight / Height, Sheet.clientWidth / (Width + Math.max(0, SecondZ) * 0.45));
			const Spine = Direction * (Facing - Width / 2);

			// Each panel starts at the previous panel's free edge in both X and Z.
			const Hinges = [[-Facing, 0, 0], [0, 0, 0], [Base, 0, MiddleAngle], [SecondX, SecondZ, 0]];
			for (const [Index, Page] of Panels.entries())
			{
				const [X, Z, Rotation] = Hinges[Index];
				const Offset = Spine + Direction * X;
				Page.style.setProperty("--panel-left", "calc(50% + " + Offset * Scale + "px)");
				Page.style.setProperty("--panel-transform",
					"translate3d(" + (OpensLeft ? "-100%" : "0") + ", -50%, " + Z * Scale + "px) rotateY(" + (-Direction * Rotation) + "rad)");
			}
			Sheet.style.setProperty("--spine-offset", Spine * Scale + "px");
			Sheet.style.setProperty("--paper-height", Height * Scale + "px");
			Sheet.style.setProperty("--shade", 0.35 * Math.abs(Math.sin(MiddleAngle)));
			UpdatePreview(Row);
		}

		function Animate(TimeMs)
		{
			const DurationMs = 950;
			const Step = ReducedMotion.matches ? 1 : Math.min(64, TimeMs - LastTimeMs) / DurationMs;
			LastTimeMs = TimeMs;
			Progress = Math.max(0, Math.min(1, Progress + (Expanded ? Step : -Step)));
			Draw();
			Frame = Progress === Number(Expanded) ? 0 : requestAnimationFrame(Animate);
		}

		Button.addEventListener("click", () =>
		{
			Expanded = !Expanded;
			Button.setAttribute("aria-expanded", String(Expanded));
			if (!Frame)
			{
				LastTimeMs = performance.now();
				Frame = requestAnimationFrame(Animate);
			}
		});
		Button.hidden = false;
		Draw();
		// A wrapped fold-out can increase the preview height. Recalculate outside the
		// resize callback so changing the row cannot trigger an observer loop.
		const Observer = new ResizeObserver(() =>
		{
			if (!Frame) requestAnimationFrame(Draw);
		});
		Observer.observe(Row);
		Observer.observe(Sheet);
	}

	/** Grow a six-page mat as either or both three-panel wings unfold from behind the center spread. */
	function InitDoubleFoldout(Sheet)
	{
		const Mat = Sheet.parentElement;
		const LeftButton = Mat.querySelector('.issue-foldout-toggle[data-side="left"]');
		const RightButton = Mat.querySelector('.issue-foldout-toggle[data-side="right"]');
		const Panels = [...Sheet.children];
		const [LeftTip, LeftMid, LeftBase, RightBase, RightMid, RightTip] =
			Panels.map(Page => Number(Page.style.getPropertyValue("--w")));
		const Height = Number(Sheet.closest(".issue-pages").style.getPropertyValue("--h"));
		const ReducedMotion = matchMedia("(prefers-reduced-motion: reduce)");
		const Row = Sheet.closest(".issue-pages-row");
		let LeftProgress = 0;
		let RightProgress = 0;
		let LeftExpanded = false;
		let RightExpanded = false;
		let Frame = 0;
		let LastTimeMs = 0;

		function Ease(Fraction)
		{
			return Fraction * Fraction * (3 - 2 * Fraction);
		}

		function ComputeWing(Base, Mid, Tip, Progress)
		{
			const Angle = Math.PI * (1 - Ease(Progress));
			const SecondX = Base + Mid * Math.cos(Angle);
			const SecondZ = -Mid * Math.sin(Angle);
			// Smoothly hide any overhang when the outer tip panel is wider than the center base panel.
			const RawExtent = Math.max(Base, SecondX + Tip);
			const Extent = Base + (RawExtent - Base) * Math.min(1, Progress * 10);
			return { Angle, SecondX, SecondZ, Extent };
		}

		function Draw()
		{
			const Left = ComputeWing(LeftBase, LeftMid, LeftTip, LeftProgress);
			const Right = ComputeWing(RightBase, RightMid, RightTip, RightProgress);
			const Width = Left.Extent + Right.Extent;
			Sheet.style.setProperty("--spread-w", Width);
			const Scale = Math.min(Sheet.clientHeight / Height, Sheet.clientWidth / Width);
			const Spine = (Left.Extent - Right.Extent) / 2;

			const LeftHinges = [
				[Left.SecondX, Left.SecondZ, 0, LeftProgress === 0],
				[LeftBase, 0, -Left.Angle, LeftProgress === 0],
				[0, 0, 0, false]
			];
			for (const [Index, [X, Z, Rotation, Hidden]] of LeftHinges.entries())
			{
				const Page = Panels[Index];
				Page.style.setProperty("--panel-left", "calc(50% + " + (Spine - X) * Scale + "px)");
				Page.style.setProperty("--panel-transform",
					"translate3d(-100%, -50%, " + Z * Scale + "px) rotateY(" + Rotation + "rad)");
				Page.style.visibility = Hidden ? "hidden" : "";
			}

			const RightHinges = [
				[0, 0, 0, false],
				[RightBase, 0, Right.Angle, RightProgress === 0],
				[Right.SecondX, Right.SecondZ, 0, RightProgress === 0]
			];
			for (const [Index, [X, Z, Rotation, Hidden]] of RightHinges.entries())
			{
				const Page = Panels[Index + 3];
				Page.style.setProperty("--panel-left", "calc(50% + " + (Spine + X) * Scale + "px)");
				Page.style.setProperty("--panel-transform",
					"translate3d(0, -50%, " + Z * Scale + "px) rotateY(" + Rotation + "rad)");
				Page.style.visibility = Hidden ? "hidden" : "";
			}

			const SpineOffset = Spine * Scale + "px";
			Sheet.style.setProperty("--spine-offset", SpineOffset);
			Mat.style.setProperty("--spine-offset", SpineOffset);
			Sheet.style.setProperty("--paper-height", Height * Scale + "px");
			Sheet.style.setProperty("--left-shade", 0.35 * Math.abs(Math.sin(Left.Angle)));
			Sheet.style.setProperty("--right-shade", 0.35 * Math.abs(Math.sin(Right.Angle)));
			UpdatePreview(Row);
		}

		function Animate(TimeMs)
		{
			const DurationMs = 950;
			const Step = ReducedMotion.matches ? 1 : Math.min(64, TimeMs - LastTimeMs) / DurationMs;
			LastTimeMs = TimeMs;
			LeftProgress = Math.max(0, Math.min(1, LeftProgress + (LeftExpanded ? Step : -Step)));
			RightProgress = Math.max(0, Math.min(1, RightProgress + (RightExpanded ? Step : -Step)));
			Draw();
			const LeftDone = LeftProgress === Number(LeftExpanded);
			const RightDone = RightProgress === Number(RightExpanded);
			Frame = LeftDone && RightDone ? 0 : requestAnimationFrame(Animate);
		}

		function StartAnimation()
		{
			if (!Frame)
			{
				LastTimeMs = performance.now();
				Frame = requestAnimationFrame(Animate);
			}
		}

		LeftButton.addEventListener("click", () =>
		{
			LeftExpanded = !LeftExpanded;
			LeftButton.setAttribute("aria-expanded", String(LeftExpanded));
			StartAnimation();
		});
		RightButton.addEventListener("click", () =>
		{
			RightExpanded = !RightExpanded;
			RightButton.setAttribute("aria-expanded", String(RightExpanded));
			StartAnimation();
		});
		LeftButton.hidden = false;
		RightButton.hidden = false;
		Draw();
		const Observer = new ResizeObserver(() =>
		{
			if (!Frame) requestAnimationFrame(Draw);
		});
		Observer.observe(Row);
		Observer.observe(Sheet);
	}

	/** Keep open mats above the fade when widening one changes the gallery's line breaks. */
	function UpdatePreview(Row)
	{
		const Disclosure = Row.nextElementSibling;
		if (!Disclosure) return;
		const Toggles = Row.querySelectorAll(".issue-foldout-toggle");
		if (Disclosure.open)
		{
			for (const Toggle of Toggles) Toggle.inert = false;
			return;
		}

		const Top = Row.getBoundingClientRect().top;
		let PreviewDepthPixels = 0;
		for (const Toggle of Toggles)
		{
			if (Toggle.getAttribute("aria-expanded") === "true")
			{
				PreviewDepthPixels = Math.max(PreviewDepthPixels, Toggle.getBoundingClientRect().bottom - Top);
			}
		}
		Row.style.setProperty("--preview-depth", PreviewDepthPixels + "px");
		const Bottom = Row.getBoundingClientRect().bottom;
		for (const Toggle of Toggles)
		{
			Toggle.inert = Toggle.getBoundingClientRect().bottom > Bottom + 1;
		}
	}

	/** Keep the server's full link list usable without scripting. A topic with children
	 * opens one shared row containing the parent link and all its subsection links. */
	function InitArticleContents()
	{
		const Nav = document.querySelector("article > nav.article-contents");
		if (!Nav) return;

		const Peek = Nav.firstElementChild;
		const Topics = Peek.firstElementChild;
		const More = Nav.lastElementChild;
		const Items = [...Topics.children];
		let Selected = null;

		function CloseTopic()
		{
			if (!Selected) return;
			Selected.Button.setAttribute("aria-expanded", "false");
			Selected.Links.hidden = true;
			Selected = null;
		}

		for (const Item of Items)
		{
			const Links = Item.querySelector("ul");
			if (!Links) continue;

			const Parent = Item.firstElementChild;
			const Button = document.createElement("button");
			Button.type = "button";
			Button.textContent = Parent.textContent;
			Button.setAttribute("aria-expanded", "false");
			Parent.replaceWith(Button);
			const First = document.createElement("li");
			First.append(Parent);
			Links.prepend(First);
			Links.hidden = true;
			More.before(Links);
			Button.addEventListener("click", () =>
			{
				const WasOpen = Selected?.Button === Button;
				CloseTopic();
				if (WasOpen) return;

				Selected = { Button, Links };
				Button.setAttribute("aria-expanded", "true");
				Links.hidden = false;
			});
		}
		Nav.setAttribute("data-topics", "");

		// Measure the actual second row so wrapping, text zoom and font loading all agree.
		function MeasureRows()
		{
			const FirstTop = Items[0].offsetTop;
			const Second = Items.find(Item => Item.offsetTop > FirstTop);
			More.hidden = !Second;
			Peek.toggleAttribute("data-clipped", !!Second);
			if (Second)
			{
				Peek.style.setProperty("--row-start", Second.offsetTop + "px");
				Peek.style.setProperty("--peek-height", (Second.offsetTop + Second.offsetHeight * 0.56) + "px");
			}
			for (const Item of Items)
			{
				Item.inert = Item.offsetTop > FirstTop;
			}
			if (Selected?.Button.parentElement.inert) CloseTopic();
		}

		const Observer = new ResizeObserver(MeasureRows);
		Observer.observe(Topics);
		MeasureRows();

		function Expand()
		{
			const Next = Topics.querySelector("[inert] > :first-child");
			const MoveFocus = document.activeElement === More;
			Observer.disconnect();
			Peek.removeAttribute("data-clipped");
			for (const Item of Items) Item.inert = false;
			More.remove();
			if (MoveFocus) Next?.focus({ preventScroll: true });
		}

		More.addEventListener("click", Expand);
		Peek.addEventListener("click", Event =>
		{
			if (Event.target === Peek && Peek.hasAttribute("data-clipped")) Expand();
		});
	}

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
			return;
		}

		const PostLink = Event.target.closest("a.post-embed__open");
		if (PostLink instanceof HTMLAnchorElement)
		{
			HandleInstagramActivation(Event, PostLink);
			return;
		}

		const VideoLink = Event.target.closest("a.video-embed__play");
		if (VideoLink instanceof HTMLAnchorElement && VideoLink.dataset.inlineUnavailable !== "true")
		{
			HandleVideoActivation(Event, VideoLink);
		}
	});

	/**
	 * Loads the original video in the poster's place and starts playback within the user gesture.
	 * The header follows playback state. A media error restores the original link for direct access.
	 */
	function HandleVideoActivation(Event, VideoLink)
	{
		const Player = document.createElement("video");
		if (!Player.canPlayType("video/mp4")) return;

		const Frame = VideoLink.closest(".video-embed__frame");
		const ShowHeader = () => Frame?.removeAttribute("data-playing");
		Event.preventDefault();
		Player.className = "video-embed__player";
		Player.width = 640;
		Player.height = 360;
		Player.controls = true;
		Player.playsInline = true;
		Player.tabIndex = 0;
		Player.setAttribute("aria-label", VideoLink.getAttribute("aria-label"));
		Player.poster = VideoLink.querySelector("img").src;
		Player.addEventListener("play", () => Frame?.setAttribute("data-playing", "true"));
		Player.addEventListener("pause", ShowHeader);
		Player.addEventListener("ended", ShowHeader);
		Player.addEventListener("error", () =>
		{
			ShowHeader();
			VideoLink.dataset.inlineUnavailable = "true";
			Player.replaceWith(VideoLink);
			VideoLink.focus();
		}, { once: true });
		Player.src = VideoLink.href;
		VideoLink.replaceWith(Player);
		Player.focus();
		Player.play().catch(() => {
			// Native controls let the reader retry if the browser blocks scripted playback.
		});
	}

	/**
	 * Clips each article citation list taller than CollapseCitationsFactor × the collapsed height and
	 * adds a "Show all citations" button after it. A list is left open when the page was loaded with
	 * a link to one of its entries, and opens itself when keyboard focus reaches its clipped part.
	 */
	function CollapseLongCitationLists()
	{
		const Article = document.querySelector("article[data-show-all-citations-text]");
		const ButtonText = Article?.dataset.showAllCitationsText || "Show all citations";
		const Target = GetHashTarget();

		for (const Citations of document.querySelectorAll("article .citations"))
		{
			const List = Citations.querySelector(":scope > ol.citation-list");
			if (List && !(Target && List.contains(Target)))
			{
				CollapseLongList(Citations, List, "citations-expand", ButtonText, CollapsedCitationsRem, CollapseCitationsFactor);
			}
		}
	}

	/**
	 * Clips each article category list taller than about three rows of pills to two and a half rows
	 * and adds a "Show all categories" button after it, the same treatment as a long citation list.
	 */
	function CollapseLongCategoryLists()
	{
		const Article = document.querySelector("article[data-show-all-categories-text]");
		const ButtonText = Article?.dataset.showAllCategoriesText || "Show all categories";

		for (const Categories of document.querySelectorAll("article .article-categories"))
		{
			const List = Categories.querySelector(":scope > ul.categories");
			if (List)
			{
				CollapseLongList(Categories, List, "categories-expand", ButtonText, CollapsedCategoriesRem, CollapseCategoriesFactor);
			}
		}
	}

	/**
	 * Marks a block collapsed when its list is at least Factor × CollapsedRem tall, so CSS clips the list
	 * and fades its edge, and adds the shared "show more" button (components/buttons.css) after the list.
	 * The block opens when the button is pressed or when keyboard focus reaches the clipped part.
	 * @param {HTMLElement} Block The element that carries data-collapsed and holds the list and button.
	 * @param {HTMLElement} List The list to clip.
	 * @param {string} ButtonClass The class that names this list's button, such as "citations-expand".
	 * @param {string} ButtonText The button's localized label.
	 * @param {number} CollapsedRem The clipped height in rem, matching the CSS.
	 * @param {number} Factor How many times the clipped height the list must be before it is clipped.
	 */
	function CollapseLongList(Block, List, ButtonClass, ButtonText, CollapsedRem, Factor)
	{
		const RootFontPx = Number.parseFloat(getComputedStyle(document.documentElement).fontSize) || 16;
		if (List.scrollHeight < CollapsedRem * RootFontPx * Factor)
		{
			return;
		}

		const IconSprite = document.querySelector("article[data-icon-sprite]")?.dataset.iconSprite || "/icons.svg";
		Block.dataset.collapsed = "";

		// The shared "show more" design (components/buttons.css): a label span, then the sprite's chevron.
		const Button = document.createElement("button");
		Button.type = "button";
		Button.className = ButtonClass + " show-more";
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
			ExpandList(Block, List, Button, true);
		});
		List.after(Button);

		List.addEventListener("focusin", function (Event)
		{
			if (Event.target instanceof Element &&
				Event.target.getBoundingClientRect().bottom > List.getBoundingClientRect().bottom)
			{
				ExpandList(Block, List, Button, false);
			}
		});
	}

	/**
	 * Opens a collapsed list and removes its button. When the button was pressed, focus moves to the
	 * first item the fade was cutting off, without scrolling, so keyboard users carry on reading where
	 * the clipped part began instead of being dropped at the top of the page.
	 * @param {HTMLElement} Block The collapsed block.
	 * @param {HTMLElement} List Its list.
	 * @param {HTMLElement} Button Its "show all" button.
	 * @param {boolean} MoveFocus Whether to move focus off the button being removed.
	 */
	function ExpandList(Block, List, Button, MoveFocus)
	{
		if (!("collapsed" in Block.dataset))
		{
			return;
		}

		const VisibleBottom = List.getBoundingClientRect().bottom;
		const FirstClipped = MoveFocus
			? Array.from(List.children).find(Item => Item.getBoundingClientRect().bottom > VisibleBottom)
			: null;

		delete Block.dataset.collapsed;
		Button.remove();

		// A category item holds a link, which takes focus itself; a citation entry is made focusable.
		const FocusTarget = FirstClipped?.querySelector(":scope > a") ?? FirstClipped;
		if (FocusTarget instanceof HTMLElement)
		{
			if (FocusTarget === FirstClipped) FocusTarget.tabIndex = -1;
			FocusTarget.focus({ preventScroll: true });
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

		const List = Citations.querySelector(":scope > ol.citation-list");
		const Button = Citations.querySelector(":scope > button.citations-expand");
		if (List instanceof HTMLElement && Button instanceof HTMLElement)
		{
			ExpandList(Citations, List, Button, false);
		}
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

	/** The origin of Instagram's embed frames and of the height messages they post. */
	const InstagramOrigin = "https://www.instagram.com";

	/** Whether the listener that sizes Instagram frames from their height messages is installed. */
	let InstagramSizingInstalled = false;

	/**
	 * Replaces an {{Instagram}} placeholder with Instagram's embed frame. Nothing loads from Instagram before this
	 * click; without JavaScript the placeholder is a plain link to the post.
	 * @param {MouseEvent} Event The click on the placeholder.
	 * @param {HTMLAnchorElement} PostLink The placeholder link carrying the validated post path.
	 */
	function HandleInstagramActivation(Event, PostLink)
	{
		const PostPath = PostLink.getAttribute("data-post-path");
		if (!PostPath || !/^(?:p|reel)\/[A-Za-z0-9_-]{5,64}$/.test(PostPath))
		{
			return;
		}

		Event.preventDefault();
		InstallInstagramSizing();

		const TitleElement = PostLink.querySelector(".post-embed__title");
		const PostTitle = TitleElement?.textContent?.trim() || "Instagram post";
		const Iframe = document.createElement("iframe");

		Iframe.className = "post-embed__frame";
		Iframe.title = PostLink.dataset.frameTitle || `Instagram post: ${PostTitle}`;
		Iframe.referrerPolicy = "strict-origin-when-cross-origin";
		Iframe.allow = "autoplay; clipboard-write; encrypted-media; picture-in-picture; web-share";
		Iframe.setAttribute("allowfullscreen", "");
		Iframe.setAttribute("scrolling", "no");
		Iframe.src = `${InstagramOrigin}/${PostPath}/embed/`;
		Iframe.addEventListener("load", function ()
		{
			Iframe.focus();
		}, { once: true });

		PostLink.replaceWith(Iframe);
	}

	/**
	 * Sizes each loaded Instagram frame to the height its content reports. Instagram's frames post
	 * {"type":"MEASURE","details":{"height":N}} as a JSON string; only messages from Instagram's origin that come from
	 * one of this page's Instagram frames are used, and the frame keeps its CSS height until one arrives.
	 */
	function InstallInstagramSizing()
	{
		if (InstagramSizingInstalled)
		{
			return;
		}

		InstagramSizingInstalled = true;
		window.addEventListener("message", function (Message)
		{
			if (Message.origin !== InstagramOrigin || typeof Message.data !== "string")
			{
				return;
			}

			const Frame = Array.from(document.querySelectorAll("iframe.post-embed__frame"))
				.find(Candidate => Candidate.contentWindow === Message.source);
			if (!(Frame instanceof HTMLIFrameElement))
			{
				return;
			}

			let Data;
			try
			{
				Data = JSON.parse(Message.data);
			}
			catch
			{
				return;
			}

			const HeightPixels = Data?.type === "MEASURE" ? Data.details?.height : undefined;
			if (Number.isFinite(HeightPixels) && HeightPixels >= 100 && HeightPixels <= 5000)
			{
				Frame.style.blockSize = `${Math.ceil(HeightPixels)}px`;
			}
		});
	}

	/**
	 * Enhances the File article view with a backdrop matte toggle (Mat / Light / Dark / Checker)
	 * and, when multiple file versions exist, live preview switching from the File History list.
	 * Without JavaScript the toggle and hint stay hidden and every link opens the original file.
	 */
	function InitFilePanel()
	{
		const Panel = document.getElementById("file-info-panel");
		if (!Panel)
		{
			return;
		}

		const Plate = Panel.querySelector(".file-plate");
		const MatteControls = Panel.querySelector(".file-matte-toggle");
		if (Plate instanceof HTMLElement && MatteControls instanceof HTMLElement)
		{
			MatteControls.hidden = false;
			const Buttons = Array.from(MatteControls.querySelectorAll("button[data-file-matte]"));
			for (const Button of Buttons)
			{
				Button.addEventListener("click", function ()
				{
					const Matte = Button.dataset.fileMatte || "mat";
					Plate.dataset.matte = Matte;
					for (const Other of Buttons)
					{
						Other.setAttribute("aria-pressed", Other === Button ? "true" : "false");
					}
				});
			}
		}

		const HistoryRows = Array.from(document.querySelectorAll("#file-history-panel [data-file-rev-item='true']"));
		if (HistoryRows.length < 2)
		{
			return;
		}

		const Hint = document.querySelector("#file-history-panel .file-history-hint");
		if (Hint instanceof HTMLElement)
		{
			Hint.hidden = false;
		}

		const PreviewImg = Panel.querySelector(".file-plate-link img");
		const PreviewVideo = Plate?.querySelector("video");
		const PreviewLink = Panel.querySelector(".file-plate-link");
		const FullLink = Panel.querySelector(".file-details-full-link");
		const CaptionEl = Panel.querySelector(".file-plate-caption");
		const DimensionsEl = Panel.querySelector("[data-file-spec='dimensions']");
		const FormatEl = Panel.querySelector("[data-file-spec='format']");
		const SizeEl = Panel.querySelector("[data-file-spec='size']");

		/**
		 * Updates the top file preview stage and details card to show the selected history row.
		 * @param {HTMLElement} Row The selected file history list item.
		 */
		function SelectRevisionRow(Row)
		{
			const Url = Row.dataset.revUrl;
			if (!Url)
			{
				return;
			}

			if (PreviewVideo instanceof HTMLVideoElement && Row.dataset.revPoster)
			{
				if (PreviewVideo.getAttribute("src") !== Url)
				{
					PreviewVideo.pause();
					PreviewVideo.poster = Row.dataset.revPoster;
					PreviewVideo.src = Url;
				}
				PreviewVideo.setAttribute("aria-label", Row.dataset.revAlt);
			}
			else if (PreviewImg instanceof HTMLImageElement)
			{
				UpdateImagePreview(Row, Url);
			}
			else
			{
				return;
			}

			for (const Other of HistoryRows)
			{
				Other.dataset.active = Other === Row ? "true" : "false";
			}

			if (FullLink instanceof HTMLAnchorElement)
			{
				FullLink.href = Url;
			}
			if (CaptionEl && Row.dataset.revCaption)
			{
				CaptionEl.textContent = Row.dataset.revCaption;
			}
			if (DimensionsEl && Row.dataset.revDimensions)
			{
				DimensionsEl.textContent = Row.dataset.revDimensions;
			}
			if (FormatEl && Row.dataset.revFormat)
			{
				FormatEl.textContent = Row.dataset.revFormat;
			}
			if (SizeEl && Row.dataset.revSize)
			{
				SizeEl.textContent = Row.dataset.revSize;
			}
		}

		/**
		 * Updates the image-specific source, responsive sizes, and original link.
		 * @param {HTMLElement} Row The selected file history list item.
		 * @param {string} Url The original image URL.
		 */
		function UpdateImagePreview(Row, Url)
		{
			PreviewImg.src = Url;
			if (Row.dataset.revSrcset)
			{
				PreviewImg.srcset = Row.dataset.revSrcset;
			}
			else
			{
				PreviewImg.removeAttribute("srcset");
			}

			const Width = Number.parseInt(Row.dataset.revWidth || "", 10);
			const Height = Number.parseInt(Row.dataset.revHeight || "", 10);
			if (Number.isFinite(Width) && Width > 0 && Number.isFinite(Height) && Height > 0)
			{
				PreviewImg.width = Width;
				PreviewImg.height = Height;
				PreviewImg.style.setProperty("--file-width", String(Width));
				PreviewImg.style.setProperty("--file-height", String(Height));
			}
			else
			{
				PreviewImg.removeAttribute("width");
				PreviewImg.removeAttribute("height");
				PreviewImg.style.removeProperty("--file-width");
				PreviewImg.style.removeProperty("--file-height");
			}

			if (Row.dataset.revAlt)
			{
				PreviewImg.alt = Row.dataset.revAlt;
			}
			if (PreviewLink instanceof HTMLAnchorElement)
			{
				PreviewLink.href = Url;
			}
		}

		for (const Row of HistoryRows)
		{
			if (!(Row instanceof HTMLElement))
			{
				continue;
			}

			Row.dataset.fileRevInteractive = "true";
			Row.tabIndex = 0;

			Row.addEventListener("click", function (Event)
			{
				if (Event.target instanceof Element && Event.target.closest("a, button"))
				{
					return;
				}
				SelectRevisionRow(Row);
			});

			Row.addEventListener("keydown", function (Event)
			{
				if (Event.target instanceof Element && Event.target.closest("a, button"))
				{
					return;
				}
				if (Event.key === "Enter" || Event.key === " ")
				{
					Event.preventDefault();
					SelectRevisionRow(Row);
				}
			});
		}
	}
})();
