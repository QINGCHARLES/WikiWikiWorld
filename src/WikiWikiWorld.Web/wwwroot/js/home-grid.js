// Home page: the category pills filter the cover grid, and the grid's last row is kept full while "Show more" remains.
//
// Pills are ordinary links to /?category=…, so without JavaScript each one loads the filtered home page. Here a click
// fetches that page and swaps only the results in place, keeping the pills where they are, and the address follows
// (back and forward work).
//
// The number of columns depends on the viewport, so the server cannot size a batch to fill whole rows; instead the
// cards of an incomplete last row are hidden (data-row-overflow) and shown again, at the start of the next batch, once
// it loads. Phones hold back everything past their limit in the same way. After the last batch everything shows, and without JavaScript the grid simply ends with a short row.
const Results = document.getElementById("home-results");
const Pills = document.querySelector(".home-category-list");
const DownloadsToggle = document.querySelector(".home-downloads-toggle");
const RackHeading = document.getElementById("home-rack-heading");

// Phones show this many covers at a time, so the grid does not scroll on for ever. Matches IndexModel.PhoneBatchSize
// and the two-column width in home.css. The rest of a batch waits, and "Show more" brings it out before fetching.
const PhoneBatchSize = 24;
const PhoneWidth = matchMedia("(width <= 31rem)");

/**
 * Keeps one grid's last row full. Shows every card, then, while another batch exists, hides the cards of the last row
 * when it is incomplete; the first row always stays, so a small first batch never shows nothing. While another batch
 * exists, the last visible row is also marked (data-row-preview) for the half-row fade, unless it is the only row, which,
 * like a single row of an issue's mats, is not faded. Returns a function that stops watching the grid, for when the
 * grid is replaced.
 */
function WatchGrid(Grid) {
	let PhoneLimit = PhoneBatchSize;

	/** Brings out the next covers a phone is holding back, without a request. */
	function ShowHeldBack(Event) {
		if (!Event.target.closest("#home-more :is(a, button)")) return;
		const Held = Grid.querySelectorAll(":scope > .cover-item[data-row-overflow]");
		const HasNextBatch = Grid.querySelector(":scope > #home-more a") !== null;
		PhoneLimit += PhoneBatchSize;
		// Too few left to fill a step: they lead the next batch instead, so the link goes ahead.
		if (!PhoneWidth.matches || !Held.length || (HasNextBatch && Held.length < PhoneBatchSize)) return;
		Event.preventDefault();
		Event.stopImmediatePropagation();
		TrimLastRow();
		Held[0].focus({ preventScroll: true });
	}

	// Captured on the way down, before Datastar's own handler on the link.
	Grid.addEventListener("click", ShowHeldBack, true);

	function TrimLastRow() {
		const Cards = [...Grid.querySelectorAll(":scope > .cover-item")];
		const More = Grid.querySelector(":scope > #home-more");
		const HasMore = Boolean(More?.querySelector("a"));
		const Columns = getComputedStyle(Grid).gridTemplateColumns.split(" ").filter(Boolean).length;
		const Overflow = HasMore && Cards.length > Columns ? Cards.length % Columns : 0;
		const IsHeldBack = PhoneWidth.matches && Cards.length - Overflow > PhoneLimit;
		const VisibleCount = IsHeldBack ? PhoneLimit : Cards.length - Overflow;
		const Fades = HasMore && !PhoneWidth.matches && Columns > 0 && VisibleCount > Columns;
		// After the last batch there is no link to follow, only a button for the covers a phone is still holding back.
		if (More && !HasMore) More.hidden = !IsHeldBack;
		for (const [Index, Card] of Cards.entries()) {
			Card.toggleAttribute("data-row-overflow", Index >= VisibleCount);
			Card.toggleAttribute("data-row-preview", Fades && Index >= VisibleCount - Columns && Index < VisibleCount);
		}
	}

	TrimLastRow();

	// A new batch replaces #home-more with more cards (and a new button, or none after the last batch).
	const Mutations = new MutationObserver(TrimLastRow);
	Mutations.observe(Grid, { childList: true });

	// The column count changes with the grid's width; its height changing (as cards hide) needs no new pass.
	let LastWidth = Grid.clientWidth;
	const Sizes = new ResizeObserver(() => {
		if (Grid.clientWidth === LastWidth) return;
		LastWidth = Grid.clientWidth;
		TrimLastRow();
	});
	Sizes.observe(Grid);

	return () => {
		Mutations.disconnect();
		Sizes.disconnect();
	};
}

let StopWatching = null;

/** Starts keeping the current results' grid full, if there is one (an empty filter shows only a message). */
function WatchResults() {
	StopWatching?.();
	const Grid = Results?.querySelector(".home-cover-grid");
	StopWatching = Grid ? WatchGrid(Grid) : null;
}

/** Reports whether an address has the "With downloads" filter turned on (?downloads=1 or true). */
function IsDownloadsOnly(Url) {
	const Value = Url.searchParams.get("downloads");
	return Value === "1" || Value?.toLowerCase() === "true";
}

/** Builds the canonical root-relative filter address for a category slug and downloads toggle state. */
function BuildFilterUrl(Category, DownloadsOnly) {
	const Params = new URLSearchParams();
	if (Category) Params.set("category", Category);
	if (DownloadsOnly) Params.set("downloads", "1");
	const Query = Params.toString();
	return Query ? `/?${Query}` : "/";
}

/**
 * Syncs the category pills and "With downloads" toggle with the active address, keeping both links'
 * targets combinable so each filter preserves the other when clicked (and without JavaScript).
 */
function SyncFilterControls(Url) {
	const Category = Url.searchParams.get("category");
	const DownloadsOnly = IsDownloadsOnly(Url);

	for (const Pill of Pills.querySelectorAll("a")) {
		const PillCategory = new URL(Pill.href).searchParams.get("category");
		if (PillCategory === Category) Pill.setAttribute("aria-current", "page");
		else Pill.removeAttribute("aria-current");
		Pill.setAttribute("href", BuildFilterUrl(PillCategory, DownloadsOnly));
	}

	if (DownloadsToggle) {
		DownloadsToggle.setAttribute("aria-checked", DownloadsOnly ? "true" : "false");
		DownloadsToggle.setAttribute("href", BuildFilterUrl(Category, !DownloadsOnly));
	}
}

/**
 * Brings the current pill into view: the strip shows only two rows until expanded (or one scrolling row on phones),
 * so a filter chosen from a link or the address bar could otherwise be highlighted out of sight.
 */
function RevealCurrentPill() {
	const Current = Pills.querySelector('[aria-current="page"]');
	if (!Current) return;
	const Toggle = document.querySelector(".home-categories-toggle");
	const ListBox = Pills.getBoundingClientRect();
	const PillBox = Current.getBoundingClientRect();
	if (Toggle && getComputedStyle(Toggle).display !== "none" && PillBox.bottom > ListBox.bottom) Toggle.open = true;
	if (PillBox.right > ListBox.right || PillBox.left < ListBox.left) {
		Pills.scrollBy({ left: PillBox.left - ListBox.left - ListBox.width / 2 + PillBox.width / 2 });
	}
}

let Loading = null;

/** Decode the incoming covers in view before the fade, without waiting indefinitely for a slow image. */
async function PrepareVisibleCovers(Grid, Incoming) {
	const Layout = getComputedStyle(Grid);
	const Columns = Layout.gridTemplateColumns.split(" ").length;
	const RowHeightPx = Grid.querySelector(".cover-item").offsetHeight + parseFloat(Layout.rowGap);
	const TopPx = Grid.getBoundingClientRect().top;
	const FirstRow = Math.max(0, Math.floor(-TopPx / RowHeightPx));
	const EndRow = Math.ceil((innerHeight - TopPx) / RowHeightPx);
	if (EndRow <= FirstRow) return;

	// The parsed response is detached. Let the live document choose the same responsive source as the grid.
	const Covers = [...Incoming.querySelectorAll(".cover-item img")].slice(FirstRow * Columns, EndRow * Columns);
	const Ready = Covers.map(Cover => {
		const Picture = new Image();
		Picture.sizes = Cover.sizes;
		Picture.srcset = Cover.srcset;
		Picture.src = Cover.src;
		return Picture.decode();
	});
	await Promise.race([Promise.allSettled(Ready), new Promise(Resolve => setTimeout(Resolve, 1200))]);
}

/**
 * Loads the home page at an address and swaps in its results. A failed request falls back to loading the page
 * normally, so the reader always gets there.
 */
async function ShowResults(Url) {
	Loading?.abort();
	const Controller = new AbortController();
	Loading = Controller;
	Results.setAttribute("aria-busy", "true");
	try {
		const Response = await fetch(Url, { signal: Controller.signal });
		if (!Response.ok) throw new Error(`HTTP ${Response.status}`);
		const Page = new DOMParser().parseFromString(await Response.text(), "text/html");
		const NewResults = Page.getElementById("home-results");
		if (!NewResults) throw new Error("No #home-results in the response");
		function SwapResults() {
			if (Controller.signal.aborted) return;
			Results.replaceChildren(...NewResults.childNodes);
			const NewHeading = Page.getElementById("home-rack-heading");
			if (RackHeading && NewHeading) RackHeading.textContent = NewHeading.textContent;
			SyncFilterControls(Url);
			WatchResults();
		}
		const Grid = Results.querySelector(".home-cover-grid");
		if (document.startViewTransition && Grid?.querySelector(".cover-item") && NewResults.querySelector(".home-cover-grid")
			&& matchMedia("(prefers-reduced-motion: no-preference)").matches) {
			await PrepareVisibleCovers(Grid, NewResults);
			if (Controller.signal.aborted) return;
			await document.startViewTransition(SwapResults).updateCallbackDone;
		} else {
			SwapResults();
		}
	} catch (Error) {
		if (Error.name === "AbortError") return;
		console.warn("Home filter: loading the page instead", { Url: Url.href, Error });
		location.assign(Url);
	} finally {
		if (Loading === Controller) {
			Loading = null;
			Results.removeAttribute("aria-busy");
		}
	}
}

/**
 * Sends a matted cover's hover label out of whichever edge of its mat has more room in the viewport: the bottom by
 * default (and always without JavaScript), the top when the label would run off the bottom and there is more space
 * above. Runs as the pointer or keyboard focus arrives, before the label's slide starts.
 *
 * Changing edge also changes where the hidden label waits (tucked behind the mat's bottom or top edge). The slide
 * would otherwise start from the old edge's hiding place and drop in from the wrong side, so the label is first
 * snapped to the new hiding place with no transition (data-label-placing, home.css) and then let go.
 */
function PlaceLabel(Event) {
	const Card = Event.target.closest?.(".cover-item");
	const Label = Card?.querySelector(".cover-title");
	if (!Label) return;
	const CardBox = Card.getBoundingClientRect();
	const Below = innerHeight - CardBox.bottom;
	const Above = CardBox.top;
	const OnTop = Below < Label.offsetHeight && Above > Below;
	if (OnTop === Card.hasAttribute("data-label-edge")) return;

	Card.setAttribute("data-label-placing", "");
	if (OnTop) Card.setAttribute("data-label-edge", "top");
	else Card.removeAttribute("data-label-edge");
	getComputedStyle(Label).translate; // Applies the hidden position at the new edge before the transition can start.
	Card.removeAttribute("data-label-placing");
}

// Delegated from the results, which outlive the grids that pills and "Show more" swap in.
Results?.addEventListener("pointerover", PlaceLabel);
Results?.addEventListener("focusin", PlaceLabel);

if (Results && Pills) {
	WatchResults();
	RevealCurrentPill();

	/** Navigates the home filter in place when a pill or the downloads switch is activated. */
	function ApplyFilterLink(Link) {
		const Url = new URL(Link.href);
		if (Url.href === location.href) return;
		history.pushState({ HomeFilter: true }, "", Url);
		ShowResults(Url);
	}

	Pills.addEventListener("click", Event => {
		const Pill = Event.target.closest("a");
		if (!Pill || Event.button !== 0 || Event.ctrlKey || Event.metaKey || Event.shiftKey || Event.altKey) return;
		Event.preventDefault();
		ApplyFilterLink(Pill);
	});

	DownloadsToggle?.addEventListener("click", Event => {
		if (Event.button !== 0 || Event.ctrlKey || Event.metaKey || Event.shiftKey || Event.altKey) return;
		Event.preventDefault();
		ApplyFilterLink(DownloadsToggle);
	});

	// WAI-ARIA switches toggle on Space as well as Enter; links natively handle only Enter.
	DownloadsToggle?.addEventListener("keydown", Event => {
		if (Event.key !== " ") return;
		Event.preventDefault();
		ApplyFilterLink(DownloadsToggle);
	});

	window.addEventListener("popstate", () => ShowResults(new URL(location.href)));
}
