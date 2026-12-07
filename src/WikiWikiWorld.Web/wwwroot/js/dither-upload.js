const Bayer = [
	0, 32, 8, 40, 2, 34, 10, 42,
	48, 16, 56, 24, 50, 18, 58, 26,
	12, 44, 4, 36, 14, 46, 6, 38,
	60, 28, 52, 20, 62, 30, 54, 22,
	3, 35, 11, 43, 1, 33, 9, 41,
	51, 19, 59, 27, 49, 17, 57, 25,
	15, 47, 7, 39, 13, 45, 5, 37,
	63, 31, 55, 23, 61, 29, 53, 21,
];
const Passes = [
	{ edge: 0, cell: 10, mode: "mono" },
	{ edge: .14, cell: 6, mode: "mono" },
	{ edge: .34, cell: 4, mode: "duotone" },
	{ edge: .54, cell: 3, mode: "palette" },
	{ edge: .74, cell: 2, mode: "rgb" },
	{ edge: .96, cell: 1 },
];
const Clamp = Value => Math.max(0, Math.min(1, Value));
const Threshold = (X, Y) => (Bayer[(Y & 7) * 8 + (X & 7)] + .5) / 64;

function ClosestColor(Palette, Red, Green, Blue, Offset) {
	let Best = Palette[0];
	let BestDistance = Infinity;
	for (const Color of Palette) {
		const Distance = .3 * (Color[0] - Red - Offset) ** 2
			+ .59 * (Color[1] - Green - Offset) ** 2 + .11 * (Color[2] - Blue - Offset) ** 2;
		if (Distance < BestDistance) {
			BestDistance = Distance;
			Best = Color;
		}
	}
	return Best;
}

function MakeLayer(Source, Pass, Palette) {
	const Canvas = document.createElement("canvas");
	Canvas.width = Math.ceil(Source.width / Pass.cell);
	Canvas.height = Math.ceil(Source.height / Pass.cell);
	const Context = Canvas.getContext("2d");
	const Result = Context.createImageData(Canvas.width, Canvas.height);
	const [Ink, Paper] = Palette;
	for (let Y = 0; Y < Canvas.height; Y++) {
		for (let X = 0; X < Canvas.width; X++) {
			const SampleX = Math.min(Source.width - 1, Math.floor((X + .5) * Pass.cell));
			const SampleY = Math.min(Source.height - 1, Math.floor((Y + .5) * Pass.cell));
			const Sample = (SampleY * Source.width + SampleX) * 4;
			const Red = Source.data[Sample];
			const Green = Source.data[Sample + 1];
			const Blue = Source.data[Sample + 2];
			const T = Threshold(X, Y);
			const Target = (Y * Canvas.width + X) * 4;
			if (Pass.mode === "palette") {
				Result.data.set(ClosestColor(Palette, Red, Green, Blue, (T - .5) * 70), Target);
			} else if (Pass.mode === "rgb") {
				for (let Channel = 0; Channel < 3; Channel++) {
					Result.data[Target + Channel] = Math.floor(Source.data[Sample + Channel] / 255 * 5 + T) * 51;
				}
			} else {
				const Luminance = (.299 * Red + .587 * Green + .114 * Blue) / 255;
				const Value = Clamp((Luminance - .32) / .5);
				const Tone = Pass.mode === "mono" ? Number(Value > T) : Math.floor(Value * 3 + T) / 3;
				for (let Channel = 0; Channel < 3; Channel++) {
					Result.data[Target + Channel] = Ink[Channel] + (Paper[Channel] - Ink[Channel]) * Tone;
				}
			}
			Result.data[Target + 3] = Source.data[Sample + 3];
		}
	}
	Context.putImageData(Result, 0, 0);
	return Canvas;
}

// The only full-resolution source is the decoded image. Ordered dither layers are sampled at display size.
function CreatePreview(Root, Zone, Canvas, Context, Bar, BarContext) {
	const Motion = matchMedia("(prefers-reduced-motion: reduce)");
	let ImageSource;
	let ObjectUrl;
	let Layers = [];
	let Frame;
	let Width = 0;
	let Height = 0;
	let Ink;
	let Mat;
	let Accent;
	let ImageWidth;
	let ImageHeight;
	let Spot;
	let Reveal;
	let LeavingAt;
	let Target = 0;
	let Shown = 0;
	let LastDraw = 0;

	function ReleaseUrl() {
		if (ObjectUrl) URL.revokeObjectURL(ObjectUrl);
		ObjectUrl = undefined;
	}

	function QueueFrame() {
		Frame ??= requestAnimationFrame(Draw);
	}

	function SizeCanvas(Element, DrawingContext, CssWidth, CssHeight, Density) {
		const PixelWidth = Math.max(1, Math.round(CssWidth * Density));
		const PixelHeight = Math.max(1, Math.round(CssHeight * Density));
		if (Element.width !== PixelWidth) Element.width = PixelWidth;
		if (Element.height !== PixelHeight) Element.height = PixelHeight;
		DrawingContext.setTransform(Density, 0, 0, Density, 0, 0);
	}

	function BuildLayers() {
		const NewLayers = Layers = [];
		if (!ImageSource || Width === 0 || Height === 0) return;
		const Scale = Math.min((Width - 16) / ImageSource.naturalWidth, (Height - 16) / ImageSource.naturalHeight);
		ImageWidth = Math.max(1, Math.round(ImageSource.naturalWidth * Scale));
		ImageHeight = Math.max(1, Math.round(ImageSource.naturalHeight * Scale));
		const Sample = document.createElement("canvas");
		Sample.width = ImageWidth;
		Sample.height = ImageHeight;
		const SampleContext = Sample.getContext("2d", { willReadFrequently: true });
		SampleContext.fillStyle = Ink;
		SampleContext.fillRect(0, 0, 1, 1);
		const InkColor = [...SampleContext.getImageData(0, 0, 1, 1).data.slice(0, 3)];
		SampleContext.fillStyle = Mat;
		SampleContext.fillRect(0, 0, Sample.width, Sample.height);
		const PaperColor = [...SampleContext.getImageData(0, 0, 1, 1).data.slice(0, 3)];
		SampleContext.drawImage(ImageSource, 0, 0, ImageWidth, ImageHeight);
		const Pixels = SampleContext.getImageData(0, 0, ImageWidth, ImageHeight);
		const Palette = [InkColor, PaperColor];
		for (const [X, Y] of [[1, 1], [2, 1], [3, 1], [1, 2], [2, 2], [3, 2]]) {
			const Index = (Math.floor(Y * ImageHeight / 4) * ImageWidth + Math.floor(X * ImageWidth / 4)) * 4;
			Palette.push(Pixels.data.slice(Index, Index + 3));
		}
		function NextLayer() {
			if (NewLayers !== Layers) return;
			NewLayers.push(MakeLayer(Pixels, Passes[NewLayers.length], Palette));
			QueueFrame();
			if (NewLayers.length < Passes.length - 1) setTimeout(NextLayer, 0);
		}
		setTimeout(NextLayer, 0);
	}

	function Resize() {
		const NewWidth = Zone.clientWidth;
		const NewHeight = Zone.clientHeight;
		const ZoneStyle = getComputedStyle(Zone);
		const NewInk = ZoneStyle.color;
		const NewMat = ZoneStyle.backgroundColor;
		if (NewWidth !== Width || NewHeight !== Height || NewInk !== Ink || NewMat !== Mat) {
			Width = NewWidth;
			Height = NewHeight;
			Ink = NewInk;
			Mat = NewMat;
			BuildLayers();
		}
		Accent = getComputedStyle(Bar).color;
		const Density = Math.min(2, window.devicePixelRatio || 1);
		SizeCanvas(Canvas, Context, Width, Height, Density);
		SizeCanvas(Bar, BarContext, Bar.clientWidth, 8, Density);
		QueueFrame();
	}

	function DrawImage(Progress, Scanning) {
		const X = (Width - ImageWidth) / 2;
		const Y = (Height - ImageHeight) / 2;
		const Level = Passes.findLastIndex(Pass => Progress >= Pass.edge);
		const Layer = Layers[Math.min(Level, Layers.length - 1)];
		const FullImage = Level === Passes.length - 1;
		if (!FullImage && !Layer) return;
		Context.fillStyle = Mat;
		Context.fillRect(X, Y, ImageWidth, ImageHeight);
		Context.imageSmoothingEnabled = FullImage;
		Context.drawImage(FullImage ? ImageSource : Layer, X, Y, ImageWidth, ImageHeight);
		if (FullImage) return;
		const Next = Layers[Level + 1] ?? (Level === Passes.length - 2 ? ImageSource : null);
		if (!Next) return;
		const Fraction = Clamp((Progress - Passes[Level].edge) / (Passes[Level + 1].edge - Passes[Level].edge));
		const Line = Math.round(Fraction * ImageHeight);
		Context.save();
		Context.beginPath();
		Context.rect(X, Y, ImageWidth, Line);
		Context.clip();
		Context.fillRect(X, Y, ImageWidth, ImageHeight);
		Context.imageSmoothingEnabled = Next === ImageSource;
		Context.drawImage(Next, X, Y, ImageWidth, ImageHeight);
		Context.restore();
		if (Scanning && Line > 0 && Line < ImageHeight) {
			Context.fillStyle = "rgb(255 255 255 / .75)";
			Context.fillRect(X, Y + Line, ImageWidth, 1);
		}
	}

	function Draw(Now) {
		Frame = undefined;
		const State = Root.dataset.state;
		const Uploading = State === "uploading";
		const Reduced = Motion.matches;
		const Elapsed = Math.min(1 / 30, (Now - LastDraw) / 1000);
		LastDraw = Now;
		Shown = Reduced ? Target : Shown + (Target - Shown) * Elapsed * 12;
		if (Math.abs(Target - Shown) < .001) Shown = Target;

		Context.clearRect(0, 0, Width, Height);
		let AnimateImage = false;
		if (ImageSource && ImageWidth && ImageHeight) {
			const RevealFraction = Reveal && !Reduced ? Clamp((Now - Reveal.time) / 350) : 1;
			const LeaveFraction = LeavingAt && !Reduced ? Clamp((Now - LeavingAt) / 500) : 0;
			Context.save();
			if (RevealFraction < 1) {
				Context.beginPath();
				Context.arc(Reveal.x, Reveal.y, Math.hypot(Width, Height) * (1 - (1 - RevealFraction) ** 3), 0, 2 * Math.PI);
				Context.clip();
			}
			Context.globalAlpha = 1 - LeaveFraction;
			const ImageProgress = LeavingAt ? (1 - LeaveFraction) ** 2
				: State === "ready" ? 1 : Shown;
			DrawImage(ImageProgress, Uploading && !Reduced);
			Context.restore();
			AnimateImage = RevealFraction < 1 || Boolean(LeavingAt && LeaveFraction < 1 && !Reduced);
			if (LeavingAt && !AnimateImage) {
				ImageSource = undefined;
				Layers = [];
				LeavingAt = undefined;
			}
		} else if (Spot) {
			Context.fillStyle = Ink;
			for (let Y = Math.max(0, Math.floor((Spot.y - 120) / 4)); Y * 4 < Math.min(Height, Spot.y + 120); Y++) {
				for (let X = Math.max(0, Math.floor((Spot.x - 120) / 4)); X * 4 < Math.min(Width, Spot.x + 120); X++) {
					const Glow = Clamp(1 - Math.hypot(X * 4 - Spot.x, Y * 4 - Spot.y) / 120) ** 1.6 * .85;
					if (Glow > Threshold(X, Y)) Context.fillRect(X * 4, Y * 4, 3, 3);
				}
			}
		}

		const BarWidth = Bar.clientWidth;
		if (BarWidth) {
			BarContext.clearRect(0, 0, BarWidth, 8);
			BarContext.fillStyle = Accent;
			const Head = BarWidth * Shown;
			const Crawl = Uploading && !Reduced ? Math.floor(Now / 62.5) : 0;
			if (Shown === 1) BarContext.fillRect(0, 0, BarWidth, 8);
			else if (Shown > 0) {
				const Solid = Math.max(0, Math.floor((Head - 26) / 2) * 2);
				BarContext.fillRect(0, 0, Solid, 8);
				for (let X = Solid; X < Math.min(BarWidth, Head + 5); X += 2) {
					for (let Y = 0; Y < 4; Y++) {
						if ((Head - X) / 30 + .15 > Threshold(X / 2 - Crawl, Y)) BarContext.fillRect(X, Y * 2, 2, 2);
					}
				}
			}
		}
		if (AnimateImage || Shown !== Target || (Uploading && BarWidth > 0 && !Reduced && Shown > 0)) QueueFrame();
	}

	const Observer = new ResizeObserver(Resize);
	Observer.observe(Zone);
	Observer.observe(Bar);
	Motion.addEventListener("change", QueueFrame);
	window.addEventListener("pagehide", Event => { if (!Event.persisted) ReleaseUrl(); });

	return {
		async show(File, Origin) {
			ReleaseUrl();
			ImageSource = undefined;
			Layers = [];
			LeavingAt = undefined;
			const Url = ObjectUrl = URL.createObjectURL(File);
			const Image = new window.Image();
			try {
				Image.src = Url;
				await Image.decode();
				if (ObjectUrl !== Url) return null;
				if (!Image.naturalWidth || !Image.naturalHeight) return null;
				ImageSource = Image;
				Reveal = { x: Origin?.x ?? Width / 2, y: Origin?.y ?? Height / 2, time: performance.now() };
				BuildLayers();
				QueueFrame();
				return [Image.naturalWidth, Image.naturalHeight];
			} catch {
				if (ObjectUrl === Url) {
					ImageSource = undefined;
					Layers = [];
					QueueFrame();
				}
				return null;
			} finally {
				if (ObjectUrl === Url) ReleaseUrl();
			}
		},
		remove() {
			ReleaseUrl();
			if (ImageSource && !Motion.matches) LeavingAt = performance.now();
			else {
				ImageSource = undefined;
				Layers = [];
			}
			QueueFrame();
		},
		spot(Point) {
			Spot = Point;
			QueueFrame();
		},
		progress(Progress, Snap = false) {
			Target = Progress;
			if (Snap) Shown = Target;
			QueueFrame();
		},
	};
}

function EnhanceUpload(Root) {
	const Get = Name => Root.querySelector(`[data-${Name}]`);
	const Form = Root.closest("form");
	const Input = Get("file-input");
	const Zone = Get("zone");
	const Browse = Get("browse");
	const Meta = Get("meta");
	const Status = Get("status");
	const Details = Get("file-details");
	const Progress = Get("progress");
	const Track = Get("progress-track");
	const NoPreview = Get("no-preview");
	const Cancel = Get("cancel-upload");
	const Remove = Get("remove");
	const Retry = Get("retry");
	const PreviewCanvas = Get("preview");
	const Bar = Get("progress-art");
	const Context = PreviewCanvas.getContext("2d");
	const BarContext = Bar.getContext("2d");
	if (!Context || !BarContext || !Form || !window.ResizeObserver) return;
	const Preview = CreatePreview(Root, Zone, PreviewCanvas, Context, Bar, BarContext);
	const ArticleType = Form.elements.namedItem("SelectedType");
	const Copy = Root.dataset;
	const Accept = Input.accept.split(",");
	const Format = new Intl.NumberFormat(document.documentElement.lang || undefined, { maximumFractionDigits: 1 });
	const Size = Bytes => Bytes >= 1024 ** 2 ? `${Format.format(Bytes / 1024 ** 2)} MiB`
		: `${Format.format(Bytes / 1024)} KiB`;
	const Fill = (Template, ...Values) => Template.replace(/\{(\d+)\}/g, (_, Index) => Values[Index]);
	let Selected;
	let Dimensions;
	let Request;
	let Submitter;
	let DisabledFields = [];
	let DragDepth = 0;

	function SetState(State, Message) {
		Root.dataset.state = State;
		Status.textContent = Message;
		Browse.hidden = Boolean(Selected);
		Meta.hidden = !Selected;
	}

	function Summary() {
		return Dimensions ? `${Size(Selected.size)} · ${Dimensions.map(Value => Format.format(Value)).join(" × ")} px`
			: Size(Selected.size);
	}

	function Select(Files, Origin) {
		const File = Files[0];
		if (Request || Selected || !File) return;
		const Name = File.name.toLowerCase();
		const Type = File.type.toLowerCase() === "image/jpg" ? "image/jpeg" : File.type.toLowerCase();
		const Extension = Name.slice(Name.lastIndexOf("."));
		const IsVideo = Extension === ".mp4";
		const Limit = Number(IsVideo ? Copy.maxVideoSize : Copy.maxSize);
		let Error;
		if (Files.length !== 1) Error = Copy.singleFile;
		else if (!File.size) Error = Copy.emptyFile;
		else if (!Accept.includes(Extension) || (!IsVideo && Type && !Accept.includes(Type))) Error = Copy.invalidFile;
		else if (File.size > Limit) Error = IsVideo ? Copy.videoTooLarge : Copy.tooLarge;
		if (Error) {
			SetState("error", Error);
			Browse.setAttribute("aria-invalid", "true");
			Browse.focus();
			return;
		}
		Browse.removeAttribute("aria-invalid");
		Selected = File;
		Dimensions = undefined;
		Get("file-name").textContent = File.name;
		Get("file-name").title = File.name;
		Details.textContent = Summary();
		SetState("ready", Copy.ready);
		Remove.focus({ preventScroll: true });
		if (IsVideo) {
			NoPreview.hidden = false;
			return;
		}
		Preview.show(File, Origin).then(Result => {
			if (Selected !== File) return;
			Dimensions = Result;
			NoPreview.hidden = Boolean(Result);
			if (Root.dataset.state === "ready") Details.textContent = Summary();
		});
	}

	function Clear(Message, FocusBrowse = true) {
		Selected = undefined;
		Input.value = "";
		NoPreview.hidden = Track.hidden = Retry.hidden = true;
		Remove.hidden = false;
		Preview.remove();
		Preview.progress(0, true);
		SetState("empty", Message);
		if (FocusBrowse) Browse.focus();
	}

	function UnlockEditor() {
		Request = undefined;
		for (const Field of DisabledFields) Field.disabled = false;
		DisabledFields = [];
		Cancel.hidden = true;
		Remove.hidden = false;
	}

	function StartUpload(Event) {
		if (Request) { Event.preventDefault(); return; }
		if (!Selected || ArticleType.value !== "File" || Event.defaultPrevented) return;
		const FormDataToSend = new FormData(Form, Event.submitter);
		FormDataToSend.set(Input.name, Selected);
		Event.preventDefault();
		Submitter = Event.submitter;
		const Xhr = Request = new XMLHttpRequest();
		const Action = new URL(Form.action);
		Action.hash = "";
		let Sent = false;
		let Fraction = 0;
		let Rate = 0;
		let LastBytes = 0;
		let LastTime = performance.now();
		const FileSize = Selected.size;

		function Transfer(ProgressFraction, SmoothedRate) {
			Fraction = ProgressFraction;
			Progress.value = Math.floor(Fraction * 100);
			Preview.progress(Fraction);
			const Bytes = Fraction >= .99 ? FileSize : Math.round(FileSize * Fraction);
			const Text = [Fill(Copy.transfer, Size(Bytes), Size(FileSize))];
			if (SmoothedRate > 0 && Bytes < FileSize) {
				Text.push(Fill(Copy.rate, Size(SmoothedRate)), Fill(Copy.eta, Format.format(Math.ceil((FileSize - Bytes) / SmoothedRate))));
			}
			Details.textContent = Text.join(" · ");
		}

		function Fail(Message, CanRetry) {
			if (Request !== Xhr) return;
			Preview.progress(Fraction, true);
			UnlockEditor();
			Retry.hidden = !CanRetry;
			SetState("error", Message);
			(CanRetry ? Retry : Status).focus();
		}

		Xhr.upload.addEventListener("progress", Event => {
			if (Request !== Xhr || !Event.lengthComputable || !Event.total) return;
			const Now = performance.now();
			const Seconds = (Now - LastTime) / 1000;
			const Bytes = FileSize * Event.loaded / Event.total;
			if (Seconds >= .15) {
				const InstantRate = (Bytes - LastBytes) / Seconds;
				Rate = Rate ? Rate * .7 + InstantRate * .3 : InstantRate;
				LastTime = Now;
				LastBytes = Bytes;
			}
			Transfer(Math.min(.99, Event.loaded / Event.total), Rate);
		});
		Xhr.upload.addEventListener("load", () => {
			if (Request !== Xhr) return;
			Sent = true;
			Transfer(.99, 0);
			const HadFocus = document.activeElement === Cancel;
			Cancel.hidden = true;
			SetState("saving", Copy.saving);
			if (HadFocus) Status.focus({ preventScroll: true });
		});
		Xhr.addEventListener("load", () => {
			if (Request !== Xhr) return;
			const Body = Xhr.response;
			const Destination = typeof Body?.Url === "string" && /^\/(?![\/\\])/.test(Body.Url)
				? new URL(Body.Url, Action) : null;
			if (Xhr.status === 200 && Destination?.origin === Action.origin) {
				Transfer(1, 0);
				Details.textContent = Summary();
				SetState("done", `✓ ${Copy.done}`);
				setTimeout(() => window.location.assign(Destination), 550);
			} else if (typeof Body?.Error === "string") {
				Fail(Body.Error, Xhr.status === 422);
			} else if (Xhr.status === 401 || Xhr.status === 403 || Xhr.responseURL !== Action.href) {
				Fail(Copy.sessionError, false);
			} else if (Xhr.status === 413 || Xhr.status === 400) {
				Fail(Copy.requestError, false);
			} else {
				Fail(Copy.saveUnknown, false);
			}
		});
		Xhr.addEventListener("error", () => Fail(Sent ? Copy.saveUnknown : Copy.networkError, !Sent));
		Xhr.addEventListener("timeout", () => Fail(Sent ? Copy.saveUnknown : Copy.timeout, !Sent));
		Xhr.addEventListener("abort", () => Fail(Sent ? Copy.saveUnknown : Copy.networkError, !Sent));

		Retry.hidden = Remove.hidden = true;
		Cancel.hidden = Track.hidden = false;
		DisabledFields = [...Form.elements].filter(Field => !Root.contains(Field) && !Field.disabled);
		for (const Field of DisabledFields) Field.disabled = true;
		SetState("uploading", Copy.uploading);
		Transfer(0, 0);
		Preview.progress(0, true);
		Cancel.focus();
		try {
			Xhr.open("POST", Action.href);
			Xhr.responseType = "json";
			Xhr.timeout = 10 * 60 * 1000;
			Xhr.setRequestHeader("Accept", "application/json");
			Xhr.send(FormDataToSend);
		} catch {
			Fail(Copy.networkError, true);
		}
	}

	function Point(Event) {
		const Bounds = Zone.getBoundingClientRect();
		return { x: Event.clientX - Bounds.left, y: Event.clientY - Bounds.top };
	}

	function Dragging(Active, Origin) {
		Root.toggleAttribute("data-dragging", Active);
		Get("idle-prompt").hidden = Active;
		Get("drop-prompt").hidden = !Active;
		Preview.spot(Origin);
	}

	const HasFiles = Event => Event.dataTransfer.types.includes("Files");
	Browse.addEventListener("click", () => { if (!Browse.hidden) Input.click(); });
	Input.addEventListener("change", () => {
		Select(Input.files);
		Input.value = "";
	});
	Zone.addEventListener("dragenter", Event => { if (HasFiles(Event)) DragDepth++; });
	Zone.addEventListener("dragover", Event => {
		if (!HasFiles(Event)) return;
		Event.preventDefault();
		Event.dataTransfer.dropEffect = Selected || Request ? "none" : "copy";
		if (!Selected && !Request) Dragging(true, Point(Event));
	});
	Zone.addEventListener("dragleave", Event => {
		if (HasFiles(Event) && --DragDepth <= 0) {
			DragDepth = 0;
			Dragging(false);
		}
	});
	Zone.addEventListener("drop", Event => {
		if (!HasFiles(Event)) return;
		Event.preventDefault();
		DragDepth = 0;
		Dragging(false);
		Select(Event.dataTransfer.files, Point(Event));
	});
	Remove.addEventListener("click", () => Clear(Copy.removed));
	Cancel.addEventListener("click", () => {
		if (!Request || Cancel.hidden) return;
		const Xhr = Request;
		UnlockEditor();
		Xhr.abort();
		Clear(Copy.cancelled);
	});
	Retry.addEventListener("click", () => Form.requestSubmit(Submitter ?? undefined));
	Form.addEventListener("submit", StartUpload);
	window.addEventListener("pagehide", Event => {
		if (Event.persisted && Root.dataset.state !== "done") Request?.abort();
	});
	window.addEventListener("pageshow", Event => {
		if (!Event.persisted || Root.dataset.state !== "done") return;
		UnlockEditor();
		Clear("", false);
	});
	Get("upload-ui").hidden = false;
	Status.textContent = "";
	if (Input.files.length) Select(Input.files);
	Input.hidden = true;
}

for (const Widget of document.querySelectorAll("[data-dither-upload]")) EnhanceUpload(Widget);
