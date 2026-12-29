// Only the production English layout loads this file. Install the filter before loading Umami
// so a blocked or missing local script cannot leave the tracker running without it.
(() => {
	const Script = document.createElement("script");
	Script.src = "https://stats.magazedia.com/core.js";
	Script.dataset.websiteId = document.currentScript.dataset.websiteId;
	Script.dataset.beforeSend = "prepareMagazediaEvent";

	// Search terms occur in the document title as well as in URLs and same-site referrers.
	window.prepareMagazediaEvent = (Type, Payload) => {
		const IsSearch = Address => {
			const Url = new URL(Address, location.origin);
			return /^\/search\/?$/i.test(Url.pathname) || Array.from(Url.searchParams.keys()).some(Key => Key.toLowerCase() === "q");
		};
		if (IsSearch(Payload.url)) {
			Payload.url = location.origin + "/Search";
			Payload.title = "Search";
		}
		if (Payload.referrer && IsSearch(Payload.referrer)) {
			const Source = new URL(Payload.referrer, location.origin);
			Payload.referrer = Source.origin === location.origin ? "/Search" : Source.origin + Source.pathname;
		}
		return Payload;
	};

	Script.addEventListener("load", () => {
		const Heading = document.querySelector(".search-heading[data-results]");
		if (Heading) {
			window.umami?.track("Search results", {
				count: Heading.dataset.results,
				view: Heading.dataset.view
			});
		}
	});
	document.head.append(Script);

	// Use the public source page already recorded by Umami. Never send the destination or link text.
	document.addEventListener("click", Event => {
		const Link = Event.target.closest("article .cover-grid > a, article .issue-neighbors > a");
		if (!Link) return;
		const Placement = Link.rel === "prev" ? "previous" : Link.rel === "next" ? "next" : "grid";
		window.umami?.track("Issue navigation", { placement: Placement });
	}, true);

	// Native toggle also covers keyboard activation. Ignore closures and unrelated disclosures.
	document.addEventListener("toggle", Event => {
		if (Event.target.open && Event.target.matches("article .issue-pages > details")) {
			window.umami?.track("Issue preview");
		}
	}, true);

	// Delegate to include freshly replaced suggestion lists. Tracking must never delay navigation.
	document.addEventListener("click", Event => {
		const Link = Event.target.closest("a[data-result-kind]");
		if (!Link) return;
		const List = Link.closest(".search-results, .search-downloads, #search-suggestions-list");
		if (!List) return;
		const Links = Array.from(List.querySelectorAll("a[data-result-kind]"));
		const Rank = Links.filter(Item => Item.getClientRects().length).indexOf(Link) + 1;
		if (!Rank) return;
		window.umami?.track("Search selection", {
			view: List.id ? "suggestions" : List.classList.contains("search-downloads") ? "downloads" : "results",
			kind: Link.dataset.resultKind,
			position: Rank === 1 ? "1" : Rank <= 3 ? "2-3" : Rank <= 10 ? "4-10" : "11+"
		});
	}, true);
})();
