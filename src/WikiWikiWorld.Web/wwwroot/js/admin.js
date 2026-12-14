// Without this enhancement, each record is an inline disclosure containing its original form.
const Sheet = document.querySelector(".admin-sheet");
for (const Inbox of document.querySelectorAll(".admin-inbox")) {
	const Records = Inbox.querySelectorAll("details.admin-record");
	if (!Records.length) continue;

	const Pane = document.createElement("div");
	Pane.className = "admin-pane";
	Inbox.append(Pane);
	let CurrentButton;
	let CurrentDetail;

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

		Button.addEventListener("click", Event => {
			Select(Button, Detail);
			if (Pane.offsetWidth === 0) {
				Sheet.append(Detail);
				Sheet.addEventListener("close", () => Pane.append(Detail), { once: true });
				Sheet.showModal();
			} else if (Event.detail === 0) {
				// Keyboard users can tab straight into the chosen record, even on a long page.
				Detail.tabIndex = -1;
				Detail.focus();
			}
		});
	}
}

for (const Status of document.querySelectorAll(".admin-review-status")) {
	const Reason = Status.form.elements.RejectionReason;
	function UpdateReason() {
		Reason.required = Status.selectedOptions[0].hasAttribute("data-rejected");
		Reason.parentElement.hidden = !Reason.required && !Reason.value;
	}
	Status.addEventListener("change", UpdateReason);
	UpdateReason();
}
