const Card = document.querySelector(".portrait");
const Dialog = Card.querySelector("dialog");
const Form = Dialog.querySelector("form");
const [Picker, Upload] = Form.querySelectorAll('input[type="file"]');
const [Stage, Profile, Menu] = Form.querySelectorAll("canvas");
const Zoom = Form.querySelector("input[type=range]");
const [Minus, Plus] = Form.querySelectorAll(".magnification button");
const Save = Form.querySelector("[type=submit]");
const ErrorMessage = Dialog.querySelector("[role=alert]");
const PageError = Card.querySelector(":scope > [role=alert]");
let Photo, Drag, CenterX, CenterY, Scale, Side;

function Clamp(Value, Min, Max) {
	return Math.max(Min, Math.min(Max, Value));
}

// Keep the selection in source pixels. The stage follows it when zooming past the visible image.
function Draw() {
	if (!Dialog.open || !Photo) return;
	const Width = Stage.clientWidth;
	const Height = Stage.clientHeight;
	if (!Width || !Height) return;

	Side = Math.min(Photo.width, Photo.height) * 100 / Zoom.value;
	CenterX = Clamp(CenterX, Side / 2, Photo.width - Side / 2);
	CenterY = Clamp(CenterY, Side / 2, Photo.height - Side / 2);
	Scale = Math.min(Width, Height) * .8 / Side;
	const Radius = Side * Scale / 2;
	const X = Clamp(Width / 2 + (CenterX - Photo.width / 2) * Scale, Radius, Width - Radius);
	const Y = Clamp(Height / 2 + (CenterY - Photo.height / 2) * Scale, Radius, Height - Radius);

	Stage.width = Width * devicePixelRatio;
	Stage.height = Height * devicePixelRatio;
	const Context = Stage.getContext("2d");
	Context.scale(devicePixelRatio, devicePixelRatio);
	Context.drawImage(Photo, X - CenterX * Scale, Y - CenterY * Scale, Photo.width * Scale, Photo.height * Scale);
	Context.beginPath();
	Context.arc(X, Y, Radius, 0, Math.PI * 2);
	Context.strokeStyle = "white";
	Context.lineWidth = 2;
	Context.stroke();
	Context.rect(0, 0, Width, Height);
	Context.fillStyle = "rgba(6, 7, 12, .6)";
	Context.fill("evenodd");

	for (const Target of [Profile, Menu]) {
		const Preview = Target.getContext("2d");
		Preview.clearRect(0, 0, Target.width, Target.height);
		Preview.imageSmoothingQuality = "high";
		Preview.drawImage(Photo, CenterX - Side / 2, CenterY - Side / 2, Side, Side, 0, 0, Target.width, Target.height);
	}
	Form.querySelector("output").value = Zoom.value + "%";
	Minus.disabled = Zoom.value === Zoom.min;
	Plus.disabled = Zoom.value === Zoom.max;
}

function Reset() {
	CenterX = Photo.width / 2;
	CenterY = Photo.height / 2;
	Zoom.value = 105;
	Draw();
}

for (const Button of Card.querySelectorAll(".picture-pick")) {
	Button.onclick = () => Picker.click();
}

Picker.onchange = async () => {
	const File = Picker.files[0];
	Picker.value = "";
	if (!File) return;
	PageError.hidden = ErrorMessage.hidden = true;
	try {
		if (!Picker.accept.split(",").includes(File.type)) throw new TypeError();
		const Image = await createImageBitmap(File);
		Photo?.close();
		Photo = Image;
		if (!Dialog.open) Dialog.showModal();
		Reset();
		Stage.focus();
	} catch {
		(Dialog.open ? ErrorMessage : PageError).hidden = false;
	}
};

Stage.onpointerdown = Event => {
	if (!Event.isPrimary) return;
	Stage.setPointerCapture(Event.pointerId);
	Drag = { X: Event.clientX, Y: Event.clientY };
};
Stage.onpointermove = Event => {
	if (!Drag || !Stage.hasPointerCapture(Event.pointerId)) return;
	CenterX += (Event.clientX - Drag.X) / Scale;
	CenterY += (Event.clientY - Drag.Y) / Scale;
	Drag = { X: Event.clientX, Y: Event.clientY };
	Draw();
};
Stage.onlostpointercapture = () => Drag = null;
Stage.onkeydown = Event => {
	const Step = Side * (Event.shiftKey ? .1 : .01);
	switch (Event.key) {
		case "ArrowLeft": CenterX -= Step; break;
		case "ArrowRight": CenterX += Step; break;
		case "ArrowUp": CenterY -= Step; break;
		case "ArrowDown": CenterY += Step; break;
		default: return;
	}
	Event.preventDefault();
	Draw();
};

Zoom.oninput = Draw;
Minus.onclick = () => { Zoom.stepDown(10); Draw(); };
Plus.onclick = () => { Zoom.stepUp(10); Draw(); };
new ResizeObserver(Draw).observe(Stage);
Form.querySelector(".picture-reset").onclick = Reset;
Form.querySelector(".picture-cancel").onclick = () => Dialog.close();
Dialog.onclose = () => {
	Photo?.close();
	Photo = null;
	Save.disabled = false;
};

// Only the square preview is submitted. The original file picker has no form name.
Form.onsubmit = Event => {
	Event.preventDefault();
	Save.disabled = true;
	const Source = Photo;
	Profile.toBlob(Blob => {
		if (!Dialog.open || Photo !== Source) return;
		if (!Blob) {
			ErrorMessage.hidden = false;
			Save.disabled = false;
			return;
		}
		const Files = new DataTransfer();
		Files.items.add(new File([Blob], "picture.png", { type: "image/png" }));
		Upload.files = Files.files;
		Form.submit();
	});
};
