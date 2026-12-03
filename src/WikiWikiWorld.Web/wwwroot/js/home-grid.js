// Home page: keeps the cover grid's last row full while "Show more" remains. The number of columns depends on the
// viewport, so the server cannot size a batch to fill whole rows; instead the cards of an incomplete last row are
// hidden (data-row-overflow) and shown again, at the start of the next batch, once it loads. After the last batch
// everything shows, and without JavaScript the grid simply ends with a short row.
const Grid = document.querySelector(".home-cover-grid");

if (Grid) {
	/** Reads how many columns a card spans ("span 2" for header cards on wider grids). */
	function SpanOf(Card) {
		const Match = /span\s+(\d+)/.exec(getComputedStyle(Card).gridColumnStart);
		return Match ? Number(Match[1]) : 1;
	}

	/**
	 * Shows every card, then, while another batch exists, hides every card from the last incomplete row onwards, until
	 * no visible row is incomplete. A row other than the last can be short too: a two-column header card that does not
	 * fit beside a single cover moves down, and dense packing leaves the gap empty when only header cards follow. Hiding
	 * cards can also reopen a gap one row up that dense packing had filled with one of them, hence the repeated passes.
	 */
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
	new MutationObserver(TrimLastRow).observe(Grid, { childList: true });

	// The column count changes with the grid's width; its height changing (as cards hide) needs no new pass.
	let LastWidth = Grid.clientWidth;
	new ResizeObserver(() => {
		if (Grid.clientWidth === LastWidth) return;
		LastWidth = Grid.clientWidth;
		TrimLastRow();
	}).observe(Grid);
}
