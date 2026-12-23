"""Finishes the film: grade, type, wordmark, page counter, and the MP4."""
import html
import subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import cv2
import numpy as np

import timeline as tl

WIDTH, HEIGHT = 1080, 1920
CHROME = Path(r"C:\Program Files\Google\Chrome\Application\chrome.exe")
COUNTER_ROW = 96
INK, LIME = "#101213", "#bef34b"      # the homepage's own colours
LIME_BGR = np.array([0x4B, 0xF3, 0xBE], np.float32) / 255
HEADER_HEIGHT = 560


def words(text):
    """HTML for on-screen text. Archivo has no numero sign, so it is built from Archivo's own letters."""
    return html.escape(text).replace("№", "N<i class=no>o</i>")


def draw_type(folder, repo, logo, coloured, issue, headline, address, page_count, leaf_count, titles):
    """Draws every piece of type once, in the site's own font, with headless Chrome."""
    web = repo / "src/WikiWikiWorld.Web/wwwroot"
    folder.mkdir(parents=True, exist_ok=True)
    states = [min(page_count, max(1, 2 * i)) for i in range(leaf_count + 1)]
    rows = "".join(f"<div class=row><b>{n}</b><i>of {page_count} pages</i></div>" for n in states)
    mark = f"<img src='{Path(logo).as_uri()}'>"
    label = f"<span>{words(issue)}</span>"
    layers = {
        "hero": (HEIGHT, f"<div class=hero>{mark}{label}</div>"),
        "tag": (HEIGHT, f"<div class=tag>{mark}{label}</div>"),
        "headline": (HEIGHT, f"<div class=headline>{words(headline)}</div>"),
        "wordmark": (HEIGHT, f"<img class=wordmark src='{(web / 'images/magazedia-wordmark.svg').as_uri()}'>"),
        "tagline": (HEIGHT, "<div class=tagline>The Magazine Encyclopedia</div>"),
        "action": (HEIGHT, "<div class=action>Read about this issue. Download it.</div>"),
        "address": (HEIGHT, f"<div class=address><u>{html.escape(address)}</u></div>"),
        "counter": (COUNTER_ROW * len(states), rows),
    }
    for i, title in enumerate(titles):
        layers[f"title{i}"] = (HEIGHT, f"<div class=title>{words(title)}</div>")
    serif = (web / "fonts/LyonTextWeb-RegularNoTwoItalic.woff2").as_uri()
    font = (web / "fonts/ArchivoVariable-Latin.woff2").as_uri()
    extended = (web / "fonts/ArchivoVariable-LatinExt.woff2").as_uri()   # accents beyond Western Europe
    style = f"""@font-face{{font-family:A;src:url('{font}');font-weight:100 900;font-stretch:62% 125%}}
@font-face{{font-family:AX;src:url('{extended}');font-weight:100 900;font-stretch:62% 125%}}
@font-face{{font-family:L;src:url('{serif}');font-style:italic}}
*{{margin:0;box-sizing:border-box}}body{{width:{WIDTH}px;color:#fff;font-family:A,AX;text-align:center;-webkit-font-smoothing:antialiased}}
div,img{{position:absolute;left:0;width:100%}}
.headline{{color:{LIME};top:1330px;font-size:92px;font-weight:600;letter-spacing:-.03em;padding:0 70px;line-height:1}}
.hero img,.tag img{{position:static;width:auto;object-fit:contain;filter:{"none" if coloured else "brightness(0)"}}}
.hero{{color:{INK};top:276px;height:236px;display:flex;flex-direction:column;align-items:center;justify-content:flex-end;gap:24px}}
.hero img{{height:128px;max-width:760px}}
.hero span{{font-size:70px;font-weight:600;letter-spacing:-.025em;line-height:1;white-space:nowrap}}
.no{{font-size:.62em;font-style:normal;position:relative;top:-.5em;display:inline-block;line-height:.8;padding-bottom:.02em;border-bottom:.1em solid}}
.tag{{top:1258px;color:{INK};height:84px;display:flex;align-items:center;justify-content:center;gap:28px}}
.tag img{{height:78px;max-width:400px}}.tag span{{font-size:52px;font-weight:600;letter-spacing:-.02em;line-height:1;white-space:nowrap}}
.wordmark{{top:262px;left:130px;width:820px}}
.tagline{{top:446px;font:italic 52px/1 L;color:#b7e86c}}
.title{{top:1428px;font-size:72px;font-weight:700;letter-spacing:-.035em;line-height:1;color:{INK};white-space:nowrap}}
.action{{top:1372px;font-size:47px;font-weight:500;letter-spacing:-.015em;line-height:1.2;color:{INK}}}
.address{{top:1458px;font-size:64px;font-weight:700;letter-spacing:-.025em;line-height:1;color:{LIME}}}.address u{{display:inline-block;text-decoration:none;background:{INK};border-radius:99px;padding:25px 54px 31px}}
.row{{position:relative;height:{COUNTER_ROW}px;display:flex;justify-content:center;align-items:baseline;gap:14px;color:{INK}}}
.row b{{font-size:76px;font-weight:700;letter-spacing:-.04em;font-variant-numeric:tabular-nums;width:470px;text-align:right}}
.row i{{font-size:38px;font-style:normal;font-weight:500;width:470px;text-align:left}}"""
    # A long issue name shrinks to one line instead of running off the frame.
    fit = ("<script>document.fonts.ready.then(()=>{const s=document.querySelector('.hero span,.tag span');if(!s)return;"
           "const m=s.previousElementSibling,b=s.parentElement.className=='tag'?932-m.offsetWidth:880;"
           "if(s.offsetWidth>b)s.style.fontSize=parseFloat(getComputedStyle(s).fontSize)*b/s.offsetWidth+'px'})</script>")
    out = {}
    for name, (height, body) in layers.items():
        page, png = folder / f"{name}.html", folder / f"{name}.png"
        page.write_text(f"<!doctype html><meta charset=utf-8><style>{style}</style>{body}{fit}", encoding="utf-8")
        png.unlink(missing_ok=True)
        # Chrome's window can be shorter than the page only when it is very tall, so the
        # counter strip is drawn at its full height in one go.
        subprocess.run([str(CHROME), "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files",
                        "--default-background-color=00000000", "--virtual-time-budget=3000", f"--user-data-dir={folder / 'chrome'}",
                        f"--window-size={WIDTH},{height}", f"--screenshot={png}", page.as_uri()],
                       check=True, capture_output=True, timeout=60)
        image = cv2.imread(str(png), cv2.IMREAD_UNCHANGED)
        if image is None or image.shape != (height, WIDTH, 4) or not image[..., 3].any():
            raise RuntimeError(f"Chrome did not draw the {name} layer")
        out[name] = image.astype(np.float32) / 255
    return out


def lay(frame, layer, opacity, rise=0.0, wipe=None):
    """Blends a layer over the frame, optionally lifted into place or wiped in from the left."""
    if opacity <= 0:
        return
    if rise:
        layer = cv2.warpAffine(layer, np.float32([[1, 0, 0], [0, 1, rise]]), (WIDTH, layer.shape[0]), flags=cv2.INTER_LINEAR)
    alpha = layer[..., 3:] * opacity
    if wipe is not None:
        edge = np.clip((wipe * (WIDTH + 300) - np.arange(WIDTH, dtype=np.float32)) / 260, 0, 1)
        alpha = alpha * edge[None, :, None]
    frame *= 1 - alpha
    frame += layer[..., :3] * alpha


def ease(seconds, start, length):
    """0..1 ease-out from start."""
    x = np.clip((seconds - start) / length, 0, 1)
    return float(1 - (1 - x) ** 3)


def shot_is_dark(seconds, shots):
    """Only the page-edge shot plays on ink; bloom there reads as studio light."""
    return shots["edge"][0] <= seconds < shots["edge"][1]


def end_card(render, seconds):
    """Homepage colours behind the transparent end render: ink header over a lime field."""
    alpha = render[..., 3:] * ease(seconds, 0.0, 0.3)
    card = np.empty((HEIGHT, WIDTH, 3), np.float32)
    card[:] = LIME_BGR
    shadow = cv2.GaussianBlur(alpha[..., 0], (0, 0), 26)
    shadow = cv2.warpAffine(shadow, np.float32([[1, 0, 14], [0, 1, 30]]), (WIDTH, HEIGHT))
    card *= 1 - 0.42 * shadow[..., None]
    drop = int(HEADER_HEIGHT * ease(seconds, 0.1, 0.5))
    card[:drop] = np.array([0x13, 0x12, 0x10], np.float32) / 255
    return card * (1 - alpha) + render[..., :3] * alpha


def finish(index, image, layers, starts, durations, shown):
    """Applies grade and type to one rendered frame (float BGR, 0..1)."""
    seconds = index / tl.FPS
    shots = {name: (a, b) for name, a, b in tl.SHOTS}
    if seconds >= shots["end"][0]:
        image = end_card(image, seconds - shots["end"][0])
        glow_gain = 0.0
    else:
        image = image[..., :3].copy()
        glow_gain = 0.35 if shot_is_dark(seconds, shots) else 0.12
    small = cv2.resize(image, (WIDTH // 4, HEIGHT // 4), interpolation=cv2.INTER_AREA)
    glow = cv2.GaussianBlur(np.clip(small - 0.72, 0, None), (0, 0), 14)
    image = image + cv2.resize(glow, (WIDTH, HEIGHT), interpolation=cv2.INTER_LINEAR) * glow_gain

    # The lime surface under the back cover becomes the lime field of the end card.
    riffle_end = shots["riffle"][1]
    if riffle_end - 0.2 <= seconds < riffle_end:
        image += (LIME_BGR - image) * ((seconds - riffle_end + 0.2) / 0.2)

    a, b = shots["edge"]
    if a <= seconds < b:
        lay(image, layers["headline"], ease(seconds, a + 0.1, 0.35), 26 * (1 - ease(seconds, a + 0.1, 0.5)))
    # The name waits until the turning cover's corner has swung clear of it.
    a, b = shots["hero"]
    if a <= seconds < b:
        lay(image, layers["hero"], ease(seconds, a + 0.7, 0.4), 26 * (1 - ease(seconds, a + 0.7, 0.6)))
    a, b = shots["riffle"]
    if a <= seconds < b:
        leaving = 1 - float(np.clip((seconds - (b - 0.27)) / 0.2, 0, 1))
        turned = int(np.sum(seconds >= starts + durations * 0.5))
        row = np.zeros((HEIGHT, WIDTH, 4), np.float32)
        top = 1524
        row[top:top + COUNTER_ROW] = layers["counter"][turned * COUNTER_ROW:(turned + 1) * COUNTER_ROW]
        lay(image, row, ease(seconds, tl.OPEN_SECONDS + 0.2, 0.4) * leaving)
        for i, (start, end) in enumerate(shown):
            lay(image, layers[f"title{i}"], ease(seconds, start, 0.35) * (1 - ease(seconds, end - 0.1, 0.25)), 24 * (1 - ease(seconds, start, 0.5)))
    a, b = shots["end"]
    if seconds >= a:
        lay(image, layers["wordmark"], 1.0, wipe=ease(seconds, a + 0.45, 0.9))
        lay(image, layers["tagline"], ease(seconds, a + 0.95, 0.5), 18 * (1 - ease(seconds, a + 0.95, 0.6)))
        lay(image, layers["tag"], ease(seconds, a + 0.55, 0.45), 22 * (1 - ease(seconds, a + 0.55, 0.6)))
        lay(image, layers["action"], ease(seconds, a + 1.2, 0.45), 22 * (1 - ease(seconds, a + 1.2, 0.6)))
        lay(image, layers["address"], ease(seconds, a + 1.6, 0.45), 22 * (1 - ease(seconds, a + 1.6, 0.6)))
    # Fine grain also hides banding in the dark gradients.
    grain = np.random.default_rng(index).standard_normal((HEIGHT, WIDTH, 1)).astype(np.float32)
    return np.clip(image + grain * 0.0055, 0, 1)


def load(path):
    """Reads one 16-bit render as float BGR at film size."""
    image = cv2.imread(str(path), cv2.IMREAD_UNCHANGED)
    if image is None:
        raise FileNotFoundError(path)
    image = image.astype(np.float32) / (65535 if image.dtype == np.uint16 else 255)
    return image if image.shape[1] == WIDTH else cv2.resize(image, (WIDTH, HEIGHT), interpolation=cv2.INTER_CUBIC)


def encode(frames, sound, output, layers, starts, durations, shown):
    """Pipes every finished frame to FFmpeg with the levelled soundtrack."""
    command = ["ffmpeg", "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{WIDTH}x{HEIGHT}", "-r", str(tl.FPS), "-i", "-",
               "-i", str(sound), "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p", "-af", "loudnorm=I=-14:TP=-1.5:LRA=11,aresample=48000",
               "-c:v", "libx264", "-preset", "slow", "-crf", "18", "-maxrate", "7M", "-bufsize", "10M", "-profile:v", "high", "-colorspace", "bt709", "-color_primaries", "bt709",
               "-color_trc", "bt709", "-color_range", "tv", "-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", "-shortest", str(output)]
    ffmpeg = subprocess.Popen(command, stdin=subprocess.PIPE)

    def ready(index):
        done = finish(index, load(frames / f"{index:04d}.png"), layers, starts, durations, shown)
        return (done * 255 + 0.5).astype(np.uint8).tobytes()

    # Small batches keep every core busy without holding the whole film in memory.
    with ThreadPoolExecutor(8) as pool:
        for first in range(0, tl.FRAME_COUNT, 16):
            for data in pool.map(ready, range(first, min(first + 16, tl.FRAME_COUNT))):
                ffmpeg.stdin.write(data)
    ffmpeg.stdin.close()
    if ffmpeg.wait():
        raise RuntimeError("FFmpeg failed")
