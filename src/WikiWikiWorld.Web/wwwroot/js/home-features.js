// Home page bands: the "This week in" year slider and the Talk carousel. Both are server-rendered; without this script
// the week shows its first issue and the conversations still swipe.

/** Shows the issue for the year the slider is on. */
function WireYears(Band) {
	const Years = Band.querySelector(".home-years");
	const Slider = Years?.querySelector("input");
	if (!Slider) return;
	const Entries = [...Band.querySelectorAll("article")];

	function ShowYear() {
		const Current = Number(Slider.value);
		Entries.forEach((Entry, i) => Entry.hidden = i !== Current);
		Slider.setAttribute("aria-valuetext", `${Entries[Current].dataset.year}, ${Entries[Current].querySelector("b").textContent}`);
	}

	/** Fetches the other covers as soon as someone reaches for the slider, so dragging does not show gaps. */
	function LoadCovers() {
		for (const Cover of Band.querySelectorAll("img")) Cover.loading = "eager";
	}

	Slider.addEventListener("input", ShowYear);
	Slider.addEventListener("pointerover", LoadCovers, { once: true });
	Slider.addEventListener("focus", LoadCovers, { once: true });
	Years.hidden = false;
	ShowYear();
}

/**
 * Runs the conversations: arrows, dots, and moving on every 8 seconds. The countdown runs only while playing, on
 * screen, and not being pointed at or tabbed through; choosing a conversation yourself stops it. With reduced motion
 * it starts paused and changes without sliding.
 */
function WireTalk(Band) {
	const HoldMs = 8000;
	const Controls = Band.querySelector(".home-talk-controls");
	if (!Controls) return;
	const Track = Band.querySelector(".home-talk-slides");
	const Slides = [...Track.children];
	const Dots = [...Controls.querySelectorAll(".home-talk-dot")];
	const PlayButton = Controls.querySelector(".home-talk-play");
	const Status = Band.querySelector("[role=status]");
	const UiText = JSON.parse(Band.dataset.uiText);
	const LessMotion = matchMedia("(prefers-reduced-motion: reduce)");
	const Direction = getComputedStyle(Track).direction === "rtl" ? -1 : 1;
	let Current = 0;
	let IsMoving = false;
	let IsPlaying = !LessMotion.matches;
	let IsOnScreen = false;
	let HoldTimer = 0;
	let SettleTimer = 0;

	/** Marks one conversation as current; the others cannot take focus. */
	function Mark(Index) {
		Current = Index;
		Dots.forEach((Dot, i) => i === Index ? Dot.setAttribute("aria-current", "true") : Dot.removeAttribute("aria-current"));
		Slides.forEach((Slide, i) => Slide.inert = i !== Index);
	}

	/** Restarts the countdown, or stops it when nothing should move. */
	function Wait() {
		clearTimeout(HoldTimer);
		if (IsPlaying && IsOnScreen && !document.hidden && !Band.matches(":hover, :has(:focus-visible)")) {
			HoldTimer = setTimeout(() => Go(Current + 1), HoldMs);
		}
	}

	/** Moves to a conversation. Going round the end fades instead of rewinding past every slide. */
	function Go(Index) {
		const Next = (Index + Slides.length) % Slides.length;
		const Jumps = LessMotion.matches || Math.abs(Next - Current) > 1;
		const Left = Direction * Next * Track.clientWidth;
		Mark(Next);
		IsMoving = !Jumps;
		Track.scrollTo({ left: Left, behavior: Jumps ? "instant" : "smooth" });
		if (Jumps && !LessMotion.matches) Track.animate({ opacity: [0, 1] }, 350);
		Wait();
	}

	function SetPlaying(Value) {
		IsPlaying = Value;
		Band.dataset.playing = Value;
		PlayButton.setAttribute("aria-label", Value ? UiText.Pause : UiText.Play);
		Wait();
	}

	/** Answers an arrow or a dot, and says where it went. */
	function Choose(Index) {
		SetPlaying(false);
		Go(Index);
		Status.textContent = `${Slides[Current].getAttribute("aria-label")}, ${Slides[Current].querySelector("b").textContent}`;
	}

	for (const Arrow of Controls.querySelectorAll("[data-step]")) {
		Arrow.addEventListener("click", () => Choose(Current + Number(Arrow.dataset.step)));
	}
	Dots.forEach((Dot, i) => Dot.addEventListener("click", () => Choose(i)));
	PlayButton.addEventListener("click", () => SetPlaying(!IsPlaying));

	// A swipe chooses the slide it lands on; scrolling this script started is already marked.
	Track.addEventListener("scroll", () => {
		clearTimeout(SettleTimer);
		SettleTimer = setTimeout(() => {
			const Landed = Math.round(Math.abs(Track.scrollLeft) / Track.clientWidth);
			if (!IsMoving && Landed !== Current) {
				Mark(Landed);
				Wait();
			}
			IsMoving = false;
		}, 140);
	}, { passive: true });
	Track.addEventListener("touchstart", () => {
		IsMoving = false;
		SetPlaying(false);
	}, { passive: true });

	for (const Name of ["pointerenter", "pointerleave", "focusin", "focusout"]) Band.addEventListener(Name, () => setTimeout(Wait));
	document.addEventListener("visibilitychange", Wait);
	new ResizeObserver(() => Track.scrollTo({ left: Direction * Current * Track.clientWidth, behavior: "instant" })).observe(Track);
	new IntersectionObserver(Entries => {
		IsOnScreen = Entries.at(-1).isIntersecting;
		Wait();
	}, { threshold: 0.4 }).observe(Band);

	Controls.hidden = false;
	Mark(0);
	SetPlaying(IsPlaying);
}

const WeekBand = document.querySelector(".home-anniversary");
if (WeekBand) WireYears(WeekBand);
const TalkBand = document.querySelector(".home-talk");
if (TalkBand) WireTalk(TalkBand);
