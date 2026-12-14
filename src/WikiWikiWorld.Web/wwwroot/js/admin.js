// Native links, forms and disclosures remain usable if Datastar or this module is unavailable.
function PrepareWorkspace(Workspace) {
	const Sheet = Workspace.querySelector(".admin-sheet");
	for (const Inbox of Workspace.querySelectorAll(".admin-inbox")) {
		const Records = Inbox.querySelectorAll("details.admin-record");
		if (!Records.length) continue;

		const Pane = document.createElement("div");
		Pane.className = "admin-pane";
		Inbox.append(Pane);
		let CurrentButton;
		let CurrentDetail;
		let RestoreSelection = false;

		// Move the actual controls, keeping notes, selections and antiforgery fields intact.
		function Select(Button, Detail) {
			if (CurrentDetail) {
				CurrentDetail.hidden = true;
				CurrentButton.removeAttribute("aria-current");
			}
			CurrentDetail = Detail;
			CurrentButton = Button;
			Detail.hidden = false;
			Button.setAttribute("aria-current", "true");
			Pane.scrollTop = 0;
		}

		for (const Record of Records) {
			const Detail = Record.querySelector(".admin-detail");
			const Button = document.createElement("button");
			Button.type = "button";
			Button.className = "admin-row";
			Button.append(...Record.querySelector("summary").childNodes);
			Record.replaceWith(Button);
			Pane.append(Detail);
			Detail.hidden = true;
			if (!CurrentButton || Record.open) Select(Button, Detail);
			if (Record.open && Inbox.closest(".admin-users")) RestoreSelection = true;

			Button.addEventListener("click", Event => {
				Select(Button, Detail);
				if (Pane.offsetWidth === 0) {
					Button.focus({ preventScroll: true });
					Sheet.append(Detail);
					Sheet.addEventListener("close", () => Pane.append(Detail), { once: true });
					Sheet.showModal();
				} else if (Event.isTrusted && Event.detail === 0) {
					// Keyboard users can tab straight into the chosen record, even on a long page.
					Detail.tabIndex = -1;
					Detail.focus();
				}
			});
		}
		if (RestoreSelection) {
			CurrentButton.focus({ preventScroll: true });
			CurrentButton.scrollIntoView({ block: "nearest", behavior: "instant" });
			if (Pane.offsetWidth === 0) CurrentButton.click();
		}
	}

	for (const Status of Workspace.querySelectorAll(".admin-review-status")) {
		const Reason = Status.form.elements.RejectionReason;
		function UpdateReason() {
			Reason.required = Status.selectedOptions[0].dataset.rejected === "true";
			Reason.parentElement.hidden = !Reason.required && !Reason.value;
		}
		Status.addEventListener("change", UpdateReason);
		UpdateReason();
	}
}

const WorkspaceId = "admin-workspace";
let Pending = null;
let CurrentPage = location.pathname + location.search;

/** Send one request through the site's Datastar instance. Commit the URL only after Razor replaces the workspace. */
function Navigate(Url, Form = null, FromHistory = false) {
	const Workspace = document.getElementById(WorkspaceId);
	if (Pending && !FromHistory) return true;
	Pending?.abort();
	const Controller = new AbortController();
	Pending = Controller;
	const Options = {
		requestCancellation: Controller, retry: "never", retryMaxCount: 0,
		filterSignals: { include: /^$/ }
	};
	if (Form) {
		Form.setAttribute("data-admin-submitting", "");
		Options.contentType = "form";
		Options.selector = "[data-admin-submitting]";
	}

	function Fail() {
		if (Pending !== Controller) return;
		Pending = null;
		Workspace.removeAttribute("aria-busy");
		Form?.removeAttribute("data-admin-submitting");
		if (FromHistory) history.replaceState(null, "", CurrentPage);
		const Container = Workspace.querySelector("dialog[open]") ?? Workspace;
		Workspace.querySelector(".admin-request-error")?.remove();
		const Notice = document.createElement("p");
		Notice.className = "admin-notice admin-request-error";
		Notice.setAttribute("role", "alert");
		Notice.textContent = Workspace.dataset.errorMessage;
		Container.prepend(Notice);
		Notice.scrollIntoView({ block: "nearest" });
	}

	function Complete() {
		if (Pending !== Controller) return;
		const Updated = document.getElementById(WorkspaceId);
		if (!Updated || Updated === Workspace) return Fail();
		Pending = null;
		const Canonical = Updated.dataset.url;
		if (FromHistory || Form) history.replaceState(null, "", Canonical);
		else if (location.pathname + location.search !== Canonical) history.pushState(null, "", Canonical);
		CurrentPage = location.pathname + location.search;
		document.title = Updated.dataset.pageTitle;
		PrepareWorkspace(Updated);
		if (!Updated.querySelector(".admin-users .admin-row:focus, dialog[open]")) {
			Updated.querySelector("#admin-content").focus({ preventScroll: true });
			if (!FromHistory) window.scrollTo({ top: 0, behavior: "instant" });
		}
	}

	const Request = new CustomEvent(Form ? "admin-save" : "admin-load", {
		cancelable: true, detail: { url: Url, options: Options, complete: Complete, fail: Fail }
	});
	// Only take over navigation when the declarative action actually handled the event.
	if (Workspace.dispatchEvent(Request)) {
		Pending = null;
		Form?.removeAttribute("data-admin-submitting");
		return false;
	}
	Workspace.setAttribute("aria-busy", "true");
	return true;
}

PrepareWorkspace(document.getElementById(WorkspaceId));

document.addEventListener("click", Event => {
	if (Event.defaultPrevented || Event.button !== 0 || Event.ctrlKey || Event.metaKey || Event.shiftKey || Event.altKey) return;
	const Link = Event.target.closest("#admin-workspace a[href]:not([target], [download]), #account-menu a[href='/wiki:admin']");
	if (!Link || Link.origin !== location.origin || Link.hash || !/^\/wiki(?::|%3a)admin(?:\/|$)/i.test(Link.pathname)) return;
	if (Navigate(Link.href)) Event.preventDefault();
});

document.addEventListener("submit", Event => {
	const Form = Event.target;
	if (Event.defaultPrevented || !Form.closest("#admin-workspace") || Form.method === "dialog") return;
	const Url = new URL(Event.submitter?.getAttribute("formaction") || Form.action, document.baseURI);
	if (Form.method === "get") Url.search = new URLSearchParams(new FormData(Form));
	if (Navigate(Url.href, Form.method === "post" ? Form : null)) Event.preventDefault();
});

window.addEventListener("popstate", () => {
	// Skip links and other same-document anchors already work natively.
	if (location.pathname + location.search !== CurrentPage) Navigate(location.href, null, true);
});
