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
 *
 * It goes round without rewinding: a full set of copies sits on each side of the real conversations, which leaves room
 * for quick clicks to pile up. Once the carousel comes to rest on a copy, it moves unseen to the real one.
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
	const Count = Slides.length;
	const MakeCopies = () => Slides.map(Slide => {
		const Copy = Slide.cloneNode(true);
		Copy.inert = true;
		Copy.setAttribute("aria-hidden", "true");
		return Copy;
	});
	let Current = 0;
	let IsMoving = false;
	let Target = Count;
	let GiveUpAt = 0;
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
			HoldTimer = setTimeout(() => Step(1), HoldMs);
		}
	}

	/** Where the carousel is, counted in slides from the start of the first set of copies; the real ones start at Count. */
	function Where() {
		return Math.abs(Track.scrollLeft) / Track.clientWidth;
	}

	/** Places the carousel at once. */
	function Place(Position) {
		Track.scrollTo({ left: Direction * Position * Track.clientWidth, behavior: "instant" });
	}

	/** Slides to a position. Snapping waits until it comes to rest, as it would pull at a move cut short by another. */
	function Slide(Position) {
		IsMoving = true;
		Target = Position;
		GiveUpAt = performance.now() + 2000;
		Track.style.scrollSnapType = "none";
		Track.scrollTo({ left: Direction * Position * Track.clientWidth, behavior: "smooth" });
		WaitForRest();
	}

	/** Moves one conversation on or back, round the end if need be. */
	function Step(Offset) {
		let Next = (IsMoving ? Target : Count + Current) + Offset;
		// Running out of copies: carry on from the same point a full round away, which looks the same.
		if (Next < 1 || Next > Count * 3 - 2) {
			const Round = Next < 1 ? Count : -Count;
			Place(Where() + Round);
			Next += Round;
		}
		Mark((Next + Count) % Count);
		if (LessMotion.matches) Place(Count + Current);
		else Slide(Next);
		Wait();
	}

	/** Moves to a conversation picked by its dot: slides to a neighbour, fades to one further away. */
	function Go(Index) {
		if (Math.abs(Index - Current) === 1) {
			Step(Index - Current);
			return;
		}
		Mark(Index);
		IsMoving = false;
		Place(Count + Index);
		if (!LessMotion.matches) Track.animate({ opacity: [0, 1] }, 350);
		Wait();
	}

	/** Settles once scrolling has stopped: marks where a swipe landed, and swaps a copy for the real conversation. */
	function Rest() {
		// A slow browser can pause partway through a slide; only a slide that never arrives is placed by hand.
		if (IsMoving && Math.abs(Where() - Target) > 0.01 && performance.now() < GiveUpAt) {
			WaitForRest();
			return;
		}
		const Position = IsMoving ? Target : Math.round(Where());
		const Landed = Position % Count;
		if (Landed !== Current) {
			Mark(Landed);
			Wait();
		}
		IsMoving = false;
		if (Math.abs(Where() - Count - Landed) > 0.01) Place(Count + Landed);
		Track.style.scrollSnapType = "";
	}

	function WaitForRest() {
		clearTimeout(SettleTimer);
		SettleTimer = setTimeout(Rest, 140);
	}

	function SetPlaying(Value) {
		IsPlaying = Value;
		Band.dataset.playing = Value;
		PlayButton.setAttribute("aria-label", Value ? UiText.Pause : UiText.Play);
		Wait();
	}

	/** Answers an arrow or a dot, and says where it went. */
	function Choose(Move) {
		SetPlaying(false);
		Move();
		Status.textContent = `${Slides[Current].getAttribute("aria-label")}, ${Slides[Current].querySelector("b").textContent}`;
	}

	for (const Arrow of Controls.querySelectorAll("[data-step]")) {
		Arrow.addEventListener("click", () => Choose(() => Step(Number(Arrow.dataset.step))));
	}
	Dots.forEach((Dot, i) => Dot.addEventListener("click", () => Choose(() => Go(i))));
	PlayButton.addEventListener("click", () => SetPlaying(!IsPlaying));

	// A swipe chooses the slide it lands on; scrolling this script started is already marked.
	Track.addEventListener("scroll", WaitForRest, { passive: true });
	Track.addEventListener("touchstart", () => {
		IsMoving = false;
		Track.style.scrollSnapType = "";
		SetPlaying(false);
	}, { passive: true });

	for (const Name of ["pointerenter", "pointerleave", "focusin", "focusout"]) Band.addEventListener(Name, () => setTimeout(Wait));
	document.addEventListener("visibilitychange", Wait);
	new ResizeObserver(() => Place(Count + Current)).observe(Track);
	new IntersectionObserver(Entries => {
		IsOnScreen = Entries.at(-1).isIntersecting;
		// Every cover is needed soon, and one arriving mid-slide would show a gap.
		if (IsOnScreen) for (const Cover of Track.querySelectorAll("img[loading=lazy]")) Cover.loading = "eager";
		Wait();
	}, { threshold: 0.4 }).observe(Band);

	Track.prepend(...MakeCopies());
	Track.append(...MakeCopies());
	Place(Count);
	Controls.hidden = false;
	Mark(0);
	SetPlaying(IsPlaying);
}

const WeekBand = document.querySelector(".home-anniversary");
if (WeekBand) WireYears(WeekBand);
const TalkBand = document.querySelector(".home-talk");
if (TalkBand) WireTalk(TalkBand);
