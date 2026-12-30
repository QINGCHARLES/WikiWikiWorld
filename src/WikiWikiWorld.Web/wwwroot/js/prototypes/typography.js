// Development comparison of article body text. Switches one rendered article between the old and
// new settings, or copies its prose into two columns.
(() =>
{
	const Sample = document.getElementById("typography-sample");
	const Main = Sample.closest("main");
	const Buttons = [...document.querySelectorAll(".typography-picker button")];
	const ProseSelector = "p, h2, h3, h4, ul:not(.categories), ol, dl, blockquote";
	const WideWindow = matchMedia("(min-width: 60rem)");

	// Article pages now arrive with curly quotes, so the old version straightens them.
	const QuotedText = [];
	const Walker = document.createTreeWalker(Sample, NodeFilter.SHOW_TEXT);
	while (Walker.nextNode())
	{
		const Node = Walker.currentNode;
		const Straight = Node.data.replace(/[\u2018\u2019]/g, "'").replace(/[\u201C\u201D]/g, '"');
		if (Node.data !== Straight) QuotedText.push({ Node, Current: Straight, Revised: Node.data });
	}

	/** Applies one version's settings and quotes to the full article. */
	const SetTypography = Version =>
	{
		Sample.dataset.typography = Version;
		for (const Item of QuotedText) Item.Node.data = Item[Version === "revised" ? "Revised" : "Current"];
	};

	// Numbered so a paragraph can be found again in the copies and kept in place when switching.
	const Prose = [...Sample.children].filter(e => e.matches(ProseSelector));
	Prose.forEach((Element, i) => Element.dataset.block = i);

	/** Builds the two columns, one pair of articles per section, from the prose alone. */
	const BuildColumns = () =>
	{
		const Sections = [[]];
		for (const Element of Prose)
		{
			if (Element.matches("h2") && Sections.at(-1).length > 0) Sections.push([]);
			Sections.at(-1).push(Element);
		}

		const Labels = ["Old", "New"].map(Text =>
		{
			const Label = document.createElement("p");
			Label.className = "typography-label";
			Label.textContent = Text;
			return Label;
		});
		const Copies = { current: [], revised: [] };
		for (const Version of ["current", "revised"])
		{
			SetTypography(Version);
			Sections.forEach((Elements, i) =>
			{
				const Copy = document.createElement("article");
				Copy.dataset.typography = Version;
				Copy.dataset.section = i;
				Copy.append(...Elements.map(e => e.cloneNode(true)));
				for (const Element of Copy.querySelectorAll("[id]")) Element.removeAttribute("id");
				for (const Extra of Copy.querySelectorAll("aside, figure, .heading-anchor")) Extra.remove();
				Copies[Version].push(Copy);
			});
		}
		return [...Labels, ...Copies.current.flatMap((Copy, i) => [Copy, Copies.revised[i]])];
	};

	let Columns = null;

	/** Shows a view while keeping the paragraph being read at the same height on screen. */
	const Show = View =>
	{
		if (View === "compare" && !WideWindow.matches) View = "revised";
		const Anchor = [...Main.querySelectorAll("[data-block]")].find(e => e.getBoundingClientRect().bottom > 80);
		const AnchorTop = Anchor?.getBoundingClientRect().top;
		const IsScrolled = scrollY > 0;

		Columns?.forEach(e => e.remove());
		if (View === "compare")
		{
			Columns ??= BuildColumns();
			Main.append(...Columns);
		}
		else
		{
			SetTypography(View);
		}
		Main.dataset.view = View;
		for (const Button of Buttons) Button.setAttribute("aria-pressed", String(Button.value === View));

		if (IsScrolled && Anchor)
		{
			const Match = [...Main.querySelectorAll(`[data-block="${Anchor.dataset.block}"]`)].find(e => e.getClientRects().length > 0);
			if (Match) scrollBy({ top: Match.getBoundingClientRect().top - AnchorTop, behavior: "instant" });
		}

		const Address = new URL(location.href);
		Address.searchParams.set("view", View);
		history.replaceState(null, "", Address);
	};

	for (const Button of Buttons) Button.addEventListener("click", () => Show(Button.value));

	// Copied citation marks have no source list to jump to.
	Main.addEventListener("click", Event =>
	{
		if (Main.dataset.view === "compare" && Event.target.closest('article a[href^="#"]')) Event.preventDefault();
	});
	WideWindow.addEventListener("change", () => { if (Main.dataset.view === "compare") Show("compare"); });

	const Requested = new URLSearchParams(location.search).get("view");
	Show(["compare", "current", "revised"].includes(Requested) ? Requested : "compare");
})();
