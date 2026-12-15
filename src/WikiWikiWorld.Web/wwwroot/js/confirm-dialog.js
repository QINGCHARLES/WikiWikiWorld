// Opens a confirmation <dialog> from any link or button marked data-confirm-dialog="<dialog id>", instead of following
// the link or submitting the form. Without this script, or in a browser without modal dialogs, the control does what
// it did before: the link opens the confirmation page and that page's own button submits.
document.addEventListener("click", Event => {
	const Opener = Event.target.closest("[data-confirm-dialog]");
	const Dialog = Opener && document.getElementById(Opener.dataset.confirmDialog);
	// A modified click on a link (new tab or window) keeps its normal behaviour.
	const NewTab = Opener?.matches("a") && (Event.button !== 0 || Event.ctrlKey || Event.metaKey || Event.shiftKey || Event.altKey);
	if (Dialog && typeof Dialog.showModal === "function" && !NewTab) {
		Event.preventDefault();
		// Close the article dropdown, but leave inline sections open so Escape can restore focus to the link.
		Opener.closest("details.dropdown-menu[open]")?.removeAttribute("open");
		Dialog.showModal();
		return;
	}

	// Invoker commands close the dialog natively; this covers browsers without them.
	if (!("command" in HTMLButtonElement.prototype)) {
		const Closer = Event.target.closest("button[commandfor][command='close']");
		document.getElementById(Closer?.getAttribute("commandfor"))?.close();
	}
});
