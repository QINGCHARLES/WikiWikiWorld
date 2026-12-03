// Home page: the category pills filter the cover grid, and the grid's last row is kept full while "Show more" remains.
//
// Pills are ordinary links to /?category=…, so without JavaScript each one loads the filtered home page. Here a click
// fetches that page and swaps only the results in place, keeping the pills where they are, and the address follows
// (back and forward work).
//
// The number of columns depends on the viewport, so the server cannot size a batch to fill whole rows; instead the
// cards of an incomplete last row are hidden (data-row-overflow) and shown again, at the start of the next batch, once
// it loads. After the last batch everything shows, and without JavaScript the grid simply ends with a short row.
const Results = document.getElementById("home-results");
const Pills = document.querySelector(".home-category-list");

/** Reads how many columns a card spans ("span 2" for header cards on wider grids). */
function SpanOf(Card) {
	const Match = /span\s+(\d+)/.exec(getComputedStyle(Card).gridColumnStart);
	return Match ? Number(Match[1]) : 1;
}

/**
 * Keeps one grid's last row full. Shows every card, then, while another batch exists, hides every card from the last
 * incomplete row onwards, until no visible row is incomplete. A row other than the last can be short too: a two-column
 * header card that does not fit beside a single cover moves down, and dense packing leaves the gap empty when only
 * header cards follow. Hiding cards can also reopen a gap one row up that dense packing had filled with one of them,
 * hence the repeated passes. Returns a function that stops watching the grid, for when the grid is replaced.
 */
function WatchGrid(Grid) {
	function TrimLastRow() {
		const Cards = [...Grid.querySelectorAll(":scope > .cover-item")];
		for (const Card of Cards) Card.removeAttribute("data-row-overflow");
		if (!Grid.querySelector(":scope > #home-more") || Cards.length === 0) return;

		const Columns = getComputedStyle(Grid).gridTemplateColumns.split(" ").filter(Boolean).length;
		let Visible = Cards;
		for (;;) {
			const Tops = Visible.map(Card => Math.round(Card.getBoundingClientRect().top));
			const Used = new Map();
			Visible.forEach((Card, i) => Used.set(Tops[i], (Used.get(Tops[i]) ?? 0) + SpanOf(Card)));
			const ShortTops = [...Used].filter(([, Span]) => Span < Columns).map(([Top]) => Top);
			if (ShortTops.length === 0) return;
			// Keep the first row even when it is short, so a small first batch never shows nothing.
			const From = Math.max(...ShortTops);
			if (From === Math.min(...Tops)) return;
			Visible = Visible.filter((Card, i) => {
				if (Tops[i] < From) return true;
				Card.setAttribute("data-row-overflow", "");
				return false;
			});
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

/** Marks the pill for the address as current; the "All" pill (href "/") when no category is selected. */
function MarkCurrentPill(Url) {
	const Category = Url.searchParams.get("category");
	for (const Pill of Pills.querySelectorAll("a")) {
		const PillCategory = new URL(Pill.href).searchParams.get("category");
		if (PillCategory === Category) Pill.setAttribute("aria-current", "page");
		else Pill.removeAttribute("aria-current");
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
		Results.replaceChildren(...NewResults.childNodes);
		MarkCurrentPill(Url);
		WatchResults();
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

if (Results && Pills) {
	WatchResults();
	RevealCurrentPill();

	Pills.addEventListener("click", Event => {
		const Pill = Event.target.closest("a");
		if (!Pill || Event.button !== 0 || Event.ctrlKey || Event.metaKey || Event.shiftKey || Event.altKey) return;
		Event.preventDefault();
		const Url = new URL(Pill.href);
		if (Url.href === location.href) return;
		history.pushState({ HomeFilter: true }, "", Url);
		ShowResults(Url);
	});

	window.addEventListener("popstate", () => ShowResults(new URL(location.href)));
}
