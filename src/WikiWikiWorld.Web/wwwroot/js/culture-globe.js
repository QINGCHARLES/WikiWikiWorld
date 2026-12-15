// Shorter parallels need fewer covers to keep each issue upright and in proportion.
// Pick the issue per tile so a larger collection can share this same texture and mesh.
function TileCovers(Covers) {
    const Sheet = document.createElement("canvas");
    Sheet.width = 2048;
    Sheet.height = 1024;
    const Context = Sheet.getContext("2d");
    const Rows = 14;
    const HeightPx = Sheet.height / Rows;
    Context.fillStyle = "#081628";
    Context.fillRect(0, 0, Sheet.width, Sheet.height);

    for (let Row = 0; Row < Rows; Row++) {
        const LatitudeRad = Math.PI * (0.5 - (Row + 0.5) / Rows);
        const Columns = Math.round(Sheet.width * Math.cos(LatitudeRad) / (HeightPx * 0.75));
        const WidthPx = Sheet.width / Columns;
        for (let Column = 0; Column < Columns; Column++) {
            const Cover = Covers[(Row + Column) % Covers.length];
            Context.drawImage(Cover, Column * WidthPx, Row * HeightPx, WidthPx * 0.97, HeightPx - 1);
        }
    }

    return Sheet;
}

/** Clip the land mosaic at the coastlines, including partial covers on small islands. */
function MakeWorldMap(Map, Land, Ocean) {
    const Continents = TileCovers(Land);
    const Mask = Continents.getContext("2d");
    Mask.globalCompositeOperation = "destination-in";
    Mask.drawImage(Map, 0, 0);

    const World = TileCovers(Ocean);
    const Context = World.getContext("2d");
    Context.shadowColor = "#000";
    Context.shadowBlur = 4;
    Context.shadowOffsetY = 2;
    Context.drawImage(Continents, 0, 0);

    return World;
}

async function LoadImage(Url) {
    const ImageElement = new Image();
    ImageElement.src = Url;
    await ImageElement.decode();
    return ImageElement;
}

async function ShowGlobe(Button) {
    const Canvas = document.createElement("canvas");
    const Gl = Canvas.getContext("webgl2", { alpha: true, antialias: true });
    if (!Gl) return;

    const [THREE, Map, Land, Ocean] = await Promise.all([
        import("./vendor/three-0.185.0/three.module.min.js"),
        LoadImage(Button.dataset.map),
        LoadImage(Button.dataset.land),
        LoadImage(Button.dataset.ocean)
    ]);
    const Texture = new THREE.CanvasTexture(MakeWorldMap(Map, [Land], [Ocean]));
    Texture.colorSpace = THREE.SRGBColorSpace;
    Texture.wrapS = THREE.RepeatWrapping;
    Texture.anisotropy = 4;
    const Renderer = new THREE.WebGLRenderer({ canvas: Canvas, context: Gl, alpha: true, antialias: true });
    const Scene = new THREE.Scene();
    const Camera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.1, 5);
    Camera.position.z = 3;
    const Globe = new THREE.Mesh(
        new THREE.SphereGeometry(1, 128, 96),
        new THREE.MeshLambertMaterial({ map: Texture })
    );
    Globe.rotation.set(0.28, -1.49, -0.17, "ZXY");
    const Sun = new THREE.DirectionalLight(0xffffff, Math.PI * 0.75);
    Sun.position.set(-3, 5, 6);
    Scene.add(Globe, Sun, new THREE.AmbientLight(0xffffff, Math.PI * 0.25));

    function Render() {
        Renderer.render(Scene, Camera);
    }

    const Toggle = Button.parentElement.querySelector(".rotation-toggle");
    const ReducedMotion = matchMedia("(prefers-reduced-motion: reduce)");
    let PreviousFrameMs;
    let PointerDown = false;

    // Slow the turn for reduced motion. The toggle stops it completely.
    function Rotate(TimeMs) {
        const RevolutionMs = ReducedMotion.matches ? 180_000 : 120_000;
        const ElapsedMs = TimeMs - (PreviousFrameMs ?? TimeMs);
        PreviousFrameMs = TimeMs;
        Globe.rotation.y -= ElapsedMs * 2 * Math.PI / RevolutionMs;
        Render();
    }

    // Reset the clock when resuming so time spent dragging or in a hidden tab is skipped.
    function UpdateRotation() {
        const Paused = (ReducedMotion.matches && Toggle.ariaPressed === "false")
            || document.hidden || Gl.isContextLost() || PointerDown;
        PreviousFrameMs = undefined;
        Renderer.setAnimationLoop(Paused ? null : Rotate);
    }

    Toggle.addEventListener("click", () => {
        Toggle.ariaPressed = Toggle.ariaPressed === "true" ? "false" : "true";
        UpdateRotation();
    });
    document.addEventListener("visibilitychange", UpdateRotation);

    function SyncControls() {
        Button.hidden = Gl.isContextLost();
        Toggle.hidden = Button.hidden || !ReducedMotion.matches;
        UpdateRotation();
    }

    ReducedMotion.addEventListener("change", SyncControls);
    const SizeObserver = new ResizeObserver(([Entry]) => {
        const SizePx = Math.round(Entry.contentRect.width * Math.min(devicePixelRatio, 2));
        Renderer.setSize(SizePx, SizePx, false);
        Render();
        SyncControls();
    });
    SizeObserver.observe(Button.parentElement);
    Button.append(Canvas);
    Canvas.addEventListener("webglcontextlost", SyncControls);
    Canvas.addEventListener("webglcontextrestored", () => {
        Render();
        SyncControls();
    });

    // Keep the poles upright and use the same limits for drag and keyboard input.
    function SetTilt(AngleRad) {
        Globe.rotation.x = THREE.MathUtils.clamp(AngleRad, -Math.PI / 2, Math.PI / 2);
    }

    let StartXPx, StartYPx;
    let StartLongitudeRad, StartTiltRad;
    let Dragged = false;
    Button.addEventListener("pointerdown", Event => {
        if (!Event.isPrimary || Event.button !== 0) return;
        Button.setPointerCapture(Event.pointerId);
        PointerDown = true;
        UpdateRotation();
        StartXPx = Event.clientX;
        StartYPx = Event.clientY;
        StartLongitudeRad = Globe.rotation.y;
        StartTiltRad = Globe.rotation.x;
        Dragged = false;
    });
    Button.addEventListener("lostpointercapture", () => {
        PointerDown = false;
        UpdateRotation();
    });
    Button.addEventListener("pointermove", Event => {
        if (!Button.hasPointerCapture(Event.pointerId)) return;
        const DeltaXPx = Event.clientX - StartXPx;
        const DeltaYPx = Event.clientY - StartYPx;
        if (!Dragged && Math.hypot(DeltaXPx, DeltaYPx) < 4) return;
        Dragged = true;
        const RadPerPx = Math.PI / Button.clientWidth;
        Globe.rotation.y = StartLongitudeRad + DeltaXPx * RadPerPx;
        SetTilt(StartTiltRad + DeltaYPx * RadPerPx);
        Render();
    });
    Button.addEventListener("click", Event => {
        if (Event.detail && Dragged) return;
        Globe.rotation.y -= Math.PI / 3;
        Render();
    });
    Button.addEventListener("keydown", Event => {
        const StepRad = Math.PI / 12;
        switch (Event.key) {
            case "ArrowLeft": Globe.rotation.y -= StepRad; break;
            case "ArrowRight": Globe.rotation.y += StepRad; break;
            case "ArrowUp": SetTilt(Globe.rotation.x - StepRad); break;
            case "ArrowDown": SetTilt(Globe.rotation.x + StepRad); break;
            default: return;
        }
        Event.preventDefault();
        Render();
    });
}

ShowGlobe(document.querySelector(".cover-globe button[data-map]")).catch(Error => {
    console.warn("Using the static magazine globe.", Error);
});
