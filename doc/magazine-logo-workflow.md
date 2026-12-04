# Magazine & Publication Logo Workflow

This guide documents the end-to-end process for sourcing, preparing, validating, uploading, and wiring vector SVG masthead logos for publication articles on Magazedia (`en.magazedia.com`). Follow every step—especially strict XML validation, the clip check, and the side-by-side comparison with the source image—before uploading, then check the live page in a browser after.

---

## 1. How Logos Render on Magazedia

Logo tokens live in an article's `DisplayTitle` field and are parsed by [`DisplayTitleHelper.cs`](../src/WikiWikiWorld.Web/Helpers/DisplayTitleHelper.cs) and styled in [`typography.css`](../src/WikiWikiWorld.Web/wwwroot/css/core/typography.css).

| Mode | `DisplayTitle` syntax | Rendering | When to use |
| --- | --- | --- | --- |
| **Monochrome mask** *(default, preferred)* | `[[Title\|#\|brand-logo]]` | `<span class="title-logo__graphic">` using CSS `mask` in `currentColor` | Almost all mastheads. Automatically adapts to light/dark themes and receives the site's native drop shadow. |
| **Publisher colors** | `[[Title\|#\|brand-logo\|#\|color]]` | Unmasked `<img>` preserving SVG fills | For documented color exceptions. Verify contrast in both themes. |
| **Light / dark pair** | `[[Title\|#\|light-slug\|~\|dark-slug]]` *(comma `,` also works)* | Two `<img>` variants toggled by theme | For a color exception that needs different artwork in each theme. Both files must exist. |

- **Shared brand logos:** Regional editions (e.g. `time-out-new-york` → `time-out-logo`, `zoo-uk` → `zoo-logo`, national editions of *GQ*, *Vogue*, *Playboy*) reuse one `{brand}-logo` file article.
- **Edition/issue multi-line titles:** A logo token can occupy the first line with edition or issue lines underneath, e.g. `[[Playboy|#|playboy-logo]]\nMacedonia\n№ 1\nOctober 2010`.
- **Serving & security:** Uploaded SVGs are served from `/sitefiles/{SiteId}/images/{CanonicalFileId}/{RevisionId}.svg` with `X-Content-Type-Options: nosniff` and `Content-Security-Policy: sandbox; default-src 'none'`.

### Brand vs. Issue Logo Selection

- **Publication / brand pages** always use the publication's **most recent** masthead (the current logo for continuing titles, or the final logo for ceased titles).
  - For a **continuing title**, the publication's own current brand artwork (Section 3, Tier 1) is the answer. Do not trace old print issues for a brand page when the official site has the current mark. Cover-scan tracing (Tier 4) is for defunct titles with no official presence, and for the historical issue logos below.
- **Issue pages** use the **period-accurate masthead** printed on the magazine at the time that issue was published:
  - If the masthead design matches the current brand logo, reuse the publication's `{brand}-logo` file. A change of ink alone can use the same mask.
  - If the publication later renamed or adopted a materially different masthead (e.g. *The Observer Magazine* relaunching as *O Magazine* with a new sunburst **O** mark in April 2026), upload a separate historical logo file (`the-observer-magazine-logo`, or `{brand}-{era}-logo` when the name stayed the same) for issues from that era while keeping the latest logo (`o-magazine-logo`) on the publication page.
  - Use a text heading when a suitable File article is unavailable or the period match cannot be established. Keep the title's edition lines and record any proposed artwork in the Notes for the editor.

### Choosing whether to preserve color

1. **Preview the one-color mask first.** The site paints the asset's opaque shapes in the heading color. Black, white, and single-ink wordmarks usually work with the existing file. Check that letter holes, symbols, outlines, and cutouts survive at heading size. Opaque white counts as ink. For example, masking Stern's red square and opaque white star makes a solid square, while Entrepreneur's black wordmark keeps its lettering.
2. **Retain color when it carries identity or detail.** Use `|#|color` for a recognizable emblem such as Stern's red square and white star, a documented edition or era distinction, or essential detail that needs the original contrast. A publication's usual ink color alone is insufficient. For an existing color token without a documented reason, review the mark against the source and mask preview before reusing its color. If the mask damages the mark, use a verified one-color variant, a justified color exception, or a text heading.
3. **Use the heading color for neutral foreground artwork.** Solid black or white lettering or symbols that sit against the article background should follow the heading color. Use the standard mask if the whole mark qualifies and its details survive. When only part qualifies, keep the color token and set that part to the site's light and dark heading colors in the SVG. A mask uses the heading's `currentColor`. An SVG loaded as an image has its own styles, so use the site's actual palette values inside that SVG. Preserve the colors that define an emblem or edition and the fills, outlines, and cutouts that keep its parts distinct. Stern's lettering follows the heading color, while its red square and white star keep their original fills. The white lettering inside LIFE's red box also keeps its original fill.
4. **Make the decision reusable.** Record a color exception or historical variant in the logo's File article description. Give the source, the publication or edition and applicable period, and what the color preserves when relevant. Reuse that decision for issues with the same masthead. Keep original artwork available. For a clean existing mask, change the heading token alone. Check the File article's backlinks before replacing shared artwork, and use a separate verified mask asset when the source file needs different geometry or transparency.
5. **Check the actual heading.** Compare the complete mark with the original at desktop and phone widths and inspect color exceptions in both themes. Use a theme-aware source SVG or a light/dark pair when the approved color treatment needs it. Keep the publication name in the token's fallback text.

### Finding existing mastheads to update

1. Inventory headings that show an unmasked logo, including single-file color tokens and unmasked light/dark pairs. Group their references by current file revision, and record where each file is used.
2. Render the files and flag visible solid black and white regions. Check fills and strokes, including inherited or default black in SVGs. Inspect each candidate against the original. A palette scan finds candidates, and the artwork shows whether the region sits against the page or belongs to a badge, outline, or contrast layer.
3. Record the exact element to change, the features that need their original fills, and representative publication and issue URLs. Compare the original and proposed renders in both themes at heading size before publishing. If the live site lacks one of the themes, test the SVG embedded in that color scheme and record which checks used a preview.

---

## 2. Required SVG Contract (Mask Mode)

Every monochrome mask-mode SVG must satisfy all of the following before upload:

1. **Root `<svg>` attributes:**
   - `xmlns="http://www.w3.org/2000/svg"`
   - Integer `width` and `height` matching the `viewBox` width and height (the server reads these into `--logo-width` and `--logo-height` CSS custom properties)
   - Tightly fitted 4-part `viewBox="x y w h"` (small padding, e.g. 2px)
   - `preserveAspectRatio="xMidYMid meet"`
   - `fill="currentColor"`
2. **Strip non-geometry clutter and broken references:**
   - Remove `<defs>`, `<mask>`, `<clipPath>`, `<style>`, `<title>`, `<desc>`, `<metadata>`, `<sodipodi:namedview>`, XML comments, and `<use>` elements.
   - Remove per-element `fill="..."`, `class="..."`, `id="..."`, `mask="..."`, `clip-path="..."`, and any `inkscape:*`, `sodipodi:*`, or `xlink:*` attributes.
   - **Never strip `<defs>`/`<mask>` without also stripping `mask="url(#...)"` and `clip-path="url(#...)"` attributes**—dangling mask/clip references hide the paths they were attached to.
   - **Before stripping, make sure the geometry survives it:**
     - If letters are drawn with `<use href="#glyph">` or a sprite `<symbol>`, inline the referenced paths first. Removing `<use>` otherwise deletes those letters.
     - Keep (or bake in) every `transform="..."` on `<g>` and `<path>` elements. Losing one moves geometry outside the viewBox, and the logo is cut off.
     - If any part is stroke-only (`fill="none"` with a `stroke`), convert the strokes to outlines first (e.g. Inkscape *Path → Stroke to Path*). In mask mode only fills render.
   - **Fit the viewBox from a render, not by reading path numbers.** Relative commands (`m`, `c`, `l`), transforms, and strokes make number-based bounding boxes wrong, and a too-small viewBox cuts letters off. Enlarge the viewBox generously, render, measure the ink, then tighten it to the ink plus padding. Section 5's clip check confirms the result.
3. **Strict XML validation (mandatory):**
   - Parse the final SVG string with `xml.etree.ElementTree.fromstring(svg_text)`.
   - Browsers reject SVGs with unbound namespace prefixes (such as a leftover `xlink:href` without `xmlns:xlink`), even though ImageMagick may render them without complaining.
4. **Expand compact SVG arc flags:**
   - Some exporters omit spaces between arc flags (`A rx ry rot 00 x y` instead of `A rx ry rot 0 0 x y`). Expand them so browsers and ImageMagick parse arcs identically.
5. **Counter-shapes (letter holes like `O`, `A`, `B`, `e`, `g`, `R`, `P`):**
   - Put all outer and inner contours into a single `<path fill-rule="evenodd" d="..."/>` (or ensure compound paths use `fill-rule="evenodd"`) so inner holes punch through instead of filling solid.

### Reference SVG Cleaner (for Native Vector Sources)

```python
import re
import xml.etree.ElementTree as ET

def expand_compact_arcs(d: str) -> str:
    """Insert spaces between compact SVG arc flags (e.g. '00' -> '0 0')."""
    # Expands flag pairs following rx ry x-axis-rotation inside A/a commands.
    def fix_arc_segment(match: re.Match[str]) -> str:
        cmd = match.group(1)
        body = match.group(2)
        nums = re.findall(r"[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?", body)
        out: list[str] = []
        i = 0
        while i + 5 < len(nums):
            rx, ry, rot = nums[i], nums[i + 1], nums[i + 2]
            f = nums[i + 3]
            if len(f) >= 2 and f[0] in "01" and f[1] in "01":
                fa, fs = f[0], f[1]
                rest = f[2:]
                if rest:
                    x, y = rest, nums[i + 4]
                    i += 5
                else:
                    x, y = nums[i + 4], nums[i + 5]
                    i += 6
            else:
                if i + 6 >= len(nums):
                    break
                fa, fs, x, y = nums[i + 3], nums[i + 4], nums[i + 5], nums[i + 6]
                i += 7
            out.append(f"{rx} {ry} {rot} {fa} {fs} {x} {y}")
        return cmd + " ".join(out) if out else match.group(0)

    return re.sub(r"([Aa])([^MmZzLlHhVvCcSsQqTtAa]+)", fix_arc_segment, d)

def validate_svg_xml(svg_text: str) -> None:
    """Raises ET.ParseError if the SVG is not strict, namespace-clean XML."""
    root = ET.fromstring(svg_text)
    if not root.tag.endswith("svg"):
        raise ValueError(f"Unexpected root element: {root.tag}")
    for attr in ("width", "height", "viewBox"):
        if attr not in root.attrib:
            raise ValueError(f"Missing required root attribute: {attr}")
```

---

## 3. Sourcing Hierarchy (Best → Fallback)

Work through sources in this order. Stop as soon as you have a clean, authentic, high-resolution asset. **Use up every official asset (Tiers 1 and 2) before any cover archaeology (Tier 4).** A clean official PNG beats any traced cover scan.

### Tier 1 — The Publication's Own Website
Fetch the publication's homepage HTML with a normal browser `User-Agent` and check, in this order:

1. **Native SVG** *(best quality, zero tracing)*: direct `.svg` URLs (`logo.svg`, `*_Logo*.svg`, etc.).
2. **Inline SVG**: `<svg>` elements inside `<header>`, or hidden SVG sprite `<symbol id="...logo...">` blocks (common on Taunton Press, Condé Nast, Future PLC, and Raspberry Pi Press sites).
3. **Official raster brand assets**, traced with Section 4:
   - The site header `<img>` logo (check `srcset` for the largest size).
   - `<meta property="og:image">` and `<meta name="twitter:image">`. These are often 1200×630 share cards with a background or photo, so crop to the wordmark. Sometimes they are the clean logo itself.
   - Press-kit, media-kit, or "brand assets" downloads.
   - App icons (`apple-touch-icon`, web manifest icons) only when the masthead is a monogram. They are usually a square badge, not the wordmark.

**Traps to check immediately:**
- **Fake SVGs wrapping a raster image:** Some `.svg` files contain `<image xlink:href="data:image/png;base64,..."/>` inside `<defs>`. Stripping `<defs>` leaves them blank or a solid rectangle. Check the raw file and output size—if it wraps a PNG, base64-decode the embedded PNG and vectorize it (Section 4).
- **`clipPath` SVGs:** Sometimes the actual vector path lives inside `<defs><path id="SVGID_1_" .../>` used as a clip mask for a texture. Extract that `<path>` directly.
- **Vendor/social icons:** Do not trust filenames like `*_logo.svg` blindly (e.g. adblock-recovery vendor logos or inline Instagram icons). Always visually inspect.

### Tier 2 — Parent Publisher, Store, and Press Sources
- If the magazine's own site only has a small logo (<600px wide) or returns HTTP 403, check:
  - The **parent publisher's** site or brand portfolio page (often hosts 1200–2000px PNGs).
  - Official **merch/Shopify stores**, media kits, or press pages.

### Tier 3 — Wikimedia Commons & English Wikipedia (API Only)
- Use the MediaWiki API (`action=query&prop=images` and `prop=imageinfo&iiprop=url|size|mime`), **never** raw HTML page scraping (which triggers HTTP 429).
- Batch multiple page titles with `|` in a single API call.
- Always send a descriptive `User-Agent`, e.g.:
  `MagazediaLogoUpload/1.0 (https://en.magazedia.com; contact: admin@magazedia.com)`
- Sleep ~1.3 seconds between file downloads to stay polite and avoid rate limits.
- **Check English Wikipedia, not just Commons:** Enwiki hosts fair-use standalone logo files (`File:*logo*.svg`, `.png`, `.tif`, etc.) that Wikimedia Commons deletes.
- **Verify identity:** Same-name publications and TV shows are common traps (e.g. an Austrian music magazine's `Slamlogo.jpg` vs. basketball *SLAM*, or a 1960s TV show's `Shindiglogo.png` vs. UK music magazine *Shindig!*).

### Tier 4 — High-Resolution Cover Scans *(last resort)*
- Use only for defunct titles with no official presence, or for a historical issue-era logo (Section 1). For a continuing title's brand page, go back to Tiers 1–2.
- Crop the masthead from a high-res cover scan on Internet Archive (`archive.org`) or Wikipedia.
- Prefer clean, high-contrast covers where the masthead is unoccluded.
- **Crop generously.** Leave a clear margin of background around every letter, including descenders, swashes, and italic overhangs. The tracer crops tightly on its own; a tight hand crop is the most common way letters get cut off.

---

## 4. Bitmap-to-SVG Vectorization Pipeline (Python + OpenCV + NumPy)

### Why OpenCV `findContours` Instead of `vtracer`
`vtracer --colormode binary` emits separate white and black `<path>` elements (including background rectangles and disconnected counter-shapes) that frequently break CSS mask mode—producing solid boxes, filled-in letter holes, or missing letters.

Instead, extract a clean binary foreground mask and trace **every** contour with `cv2.findContours(Bin, cv2.RETR_LIST, cv2.CHAIN_APPROX_NONE)` into a **single** `<path fill-rule="evenodd" d="..."/>`. This guarantees topology-correct letter holes every time.

### Step A — Foreground Mask Extraction Recipes

Choose the extraction strategy that matches the source image:

| Source appearance | Mask formula (OpenCV BGR / BGRA `Img`) |
| --- | --- |
| **Transparent PNG** | Use alpha channel `Img[:, :, 3]`. *Watch out:* verify `alpha.min() < 250` and inspect the image—some PNGs have an opaque white background with a single stray transparent corner pixel. |
| **Black logo on white** | `255 - cv2.cvtColor(Img, cv2.COLOR_BGR2GRAY)` |
| **White logo on black** | `cv2.cvtColor(Img, cv2.COLOR_BGR2GRAY)` |
| **Red letters + black 3D drop shadow** | `np.clip(R - np.maximum(G, B), 0, 255)` — strips the baked-in black shadow completely. |
| **Yellow letters + black outline/shadow** | `np.clip((R + G) / 2.0 - B, 0, 255)` |
| **White letters + colored/black outline** | `((B > 225) & (G > 225) & (R > 225) & (A > 200)).astype(np.uint8) * 255` |
| **Cream/pink letters on dark red/maroon** | Green channel `Img[:, :, 1]` gives clean contrast. |
| **Specific ink color on photo/white cover** | Euclidean RGB distance from target ink color: `dist < threshold`. |

### Step B — Upscale, Smooth, Clean, and Trace

- **Upscaling:** For small sources (<600px wide), upscale `Scale = 4` to `8` with `cv2.INTER_CUBIC` and apply `cv2.GaussianBlur(..., sigma = Scale * 0.4..0.55)` before thresholding at `> 128`. For large sources (≥1200px wide), keep `Scale = 1` with light blur (`0.35–0.4`).
- **Despeckling:** Remove tiny noise islands with `cv2.connectedComponentsWithStats` (`area < MinArea`).
- **Manual cleanup on the binary mask before tracing:**
  - **Trim 1–3px borders** on cropped cover JPEGs (scans often have a 1px white or dark edge line on row 0).
  - **Erase taglines and `®`/`™` marks:** Small `®`/`™` symbols often lose their inner letter and trace as an ugly hollow circle.
  - **Symmetric letter repair:** When a cover subject slightly occludes a symmetric letter (e.g. hair covering the bottom of an `o`), mirror the clean half onto the occluded pixels before tracing.
- **Edge check on the mask before tracing:** after trimming any scan border, run `ink_touches_edge(Mask)` (Section 5). If any ink touches the outermost row or column, the crop has cut a letter. Go back to the source and re-crop with a wider margin; do not trace it.
- **Contour simplification:** `cv2.approxPolyDP(contour, eps, True)` with `eps` around `0.14–0.25 * Scale` for upscaled sources, or `0.35–0.55` for native 1500–2500px sources.

### Reference OpenCV Tracer

```python
import cv2
import numpy as np

def mask_to_svg(
    Mask: np.ndarray,
    Scale: int = 1,
    BlurSigma: float = 0.4,
    MinAreaPx: int = 20,
    ApproxEps: float = 0.4,
    PaddingPx: int = 2,
) -> str:
    """Converts a single-channel 0..255 foreground mask into a mask-mode SVG."""
    Work = Mask
    if Scale > 1:
        Work = cv2.resize(Work, None, fx=Scale, fy=Scale, interpolation=cv2.INTER_CUBIC)
    if BlurSigma > 0:
        Work = cv2.GaussianBlur(Work, (0, 0), BlurSigma)

    Bin = (Work > 128).astype(np.uint8) * 255

    # Despeckle small connected components
    NumLabels, Labels, Stats, _ = cv2.connectedComponentsWithStats(Bin, connectivity=8)
    Clean = np.zeros_like(Bin)
    for i in range(1, NumLabels):
        if Stats[i, cv2.CC_STAT_AREA] >= MinAreaPx:
            Clean[Labels == i] = 255

    # Tight crop to non-zero pixels
    Ys, Xs = np.where(Clean > 0)
    if len(Xs) == 0:
        raise ValueError("Foreground mask is empty after cleanup.")
    X0, X1 = int(Xs.min()), int(Xs.max()) + 1
    Y0, Y1 = int(Ys.min()), int(Ys.max()) + 1
    Cropped = Clean[Y0:Y1, X0:X1]

    # Pad so contours never touch image borders
    Padded = cv2.copyMakeBorder(
        Cropped, PaddingPx, PaddingPx, PaddingPx, PaddingPx,
        cv2.BORDER_CONSTANT, value=0,
    )
    H, W = Padded.shape

    Contours, _ = cv2.findContours(Padded, cv2.RETR_LIST, cv2.CHAIN_APPROX_NONE)
    PathParts: list[str] = []
    for Contour in Contours:
        Approx = cv2.approxPolyDP(Contour, ApproxEps, True)
        if len(Approx) < 3:
            continue
        Pts = Approx.reshape(-1, 2)
        Seg = f"M{Pts[0, 0]} {Pts[0, 1]}" + "".join(
            f"L{x} {y}" for x, y in Pts[1:]
        ) + "Z"
        PathParts.append(Seg)

    D = "".join(PathParts)
    return (
        f'<svg xmlns="http://www.w3.org/2000/svg" '
        f'width="{W}" height="{H}" viewBox="0 0 {W} {H}" '
        f'preserveAspectRatio="xMidYMid meet" fill="currentColor">\n'
        f'  <path fill-rule="evenodd" d="{D}"/>\n'
        f'</svg>\n'
    )
```

### Paid fallback — Quiver Arrow 2.5

Use Arrow after trying the OpenCV trace when you have a clear, period-correct source but the local SVG still has visibly rough curves or distorted lettering. First compare the foreground mask with the uncropped original. Fix stray marks and recrop if the mask cuts into a letter. Arrow can carry flaws from the crop into the SVG, as it did with the stray stroke beside the M in Mary Beth's Bean Bag World.

1. Export the isolated masthead as a PNG with breathing room on all sides. Keep the uncropped source and the local SVG for comparison. Quiver accepts PNG inputs up to 12 MiB and 4096 × 4096 pixels. [Quiver image-to-SVG reference](https://docs.quiver.ai/developers/models/image-to-svg)
2. For a paid run, save a live key with Arrow 2.5 access in the Git-ignored `.local/quiver-api-key.txt`. Then run this command from the repository root with PowerShell 7.4 or later.

   ```powershell
   pwsh -File scripts/vectorize-logo-with-quiver.ps1 -InputPng .local/masthead.png
   ```

   [The command](../scripts/vectorize-logo-with-quiver.ps1) saves `raw.svg` and the response and usage in `run.json` under `.local/quiver-logos/arrow-2.5/{crop-sha256}/`. Identical PNG bytes reuse the saved result, even if the file was renamed or the key has been removed. The request has a 12,000 output token cap. Quiver also bills input usage. The Mary Beth test used about $0.14 at the published rates. On a request failure or timeout, check Quiver Usage before deciding whether to run again. [Quiver pricing](https://docs.quiver.ai/developers/pricing)
3. Copy the raw result to a working SVG. Prepare it for the intended display mode using Section 2 where applicable. Remove any background geometry that would become solid ink in mask mode. Compare both traces with the uncropped source and follow Section 5's XML, clipping and visual checks. Preview at phone and desktop heading widths. Use Section 6 to upload the approved candidate. If neither trace is faithful, use a text heading.

---

## 5. Mandatory Visual Verification Before Upload

**Never upload an SVG without rendering it to PNG and inspecting the rendered image.** Looking at the render on its own is not enough: a cut-off letter looks like a clean flat edge, and a trace that is too heavy looks fine until you see the original next to it. Do all three steps below.

### Step 1 — Clip Check (mandatory, automated)

The required 2px padding (Section 2) means the outermost ring of pixels of a correct render is empty. Ink there means the viewBox is too tight, or the source crop was, and the logo is cut off. Render the SVG **raw**, with no `-border` and no `-resize` (both hide the cut), and test the ring:

```python
import subprocess
import cv2
import numpy as np

def ink_touches_edge(Mask: np.ndarray, RingPx: int = 1) -> bool:
    """True if any foreground pixel (> 128) lies in the outermost RingPx rows/columns."""
    Ring = np.concatenate([
        Mask[:RingPx, :].ravel(), Mask[-RingPx:, :].ravel(),
        Mask[:, :RingPx].ravel(), Mask[:, -RingPx:].ravel(),
    ])
    return bool((Ring > 128).any())

def svg_is_clipped(SvgPath: str, RawPngPath: str) -> bool:
    """Renders the SVG at its own canvas size and reports ink touching the canvas edge."""
    subprocess.run(
        ["magick", "-background", "none", "-density", "144", SvgPath, RawPngPath],
        check=True,
    )
    Img = cv2.imread(RawPngPath, cv2.IMREAD_UNCHANGED)
    return ink_touches_edge(Img[:, :, 3])
```

If `svg_is_clipped` returns `True`, do not upload. For a traced logo, re-crop the source with a wider margin (Section 3, Tier 4). For a native SVG, re-fit the viewBox from a render (Section 2).

### Step 2 — Side-by-Side Comparison with the Source (mandatory)

**Compare the Magazedia render with the source image(s).**

- Use the **original, uncropped source** (the full logo file or the full cover), not your own crop. If your crop already cut off a descender, the crop and the render share the cut, and the comparison passes when it should fail.
- Stack the source and the render in **one image at matched scale** (same masthead width), then view it with your image-reading tool:

  ```powershell
  magick source.png -background white -flatten -resize 760x -bordercolor white -border 16 src.png
  magick -background white -density 144 logo.svg -flatten -resize 760x -bordercolor white -border 16 render.png
  magick src.png render.png -background '#e0007a' -splice 0x6 -append compare.png
  ```

- Compare stroke weight, letter tips and serifs, counters, letter spacing, and the extremities (ascenders, descenders, swashes, italic overhangs, the first and last letters). Any difference you can see is a defect to fix before upload.

When working in batches, put each source/render pair into one montage (`magick montage`, or `-append` with a colored separator strip *outside* the white borders).

### Visual Inspection Checklist
- [ ] **Right publication?** Matches the actual magazine masthead, not a vendor icon, social icon, or same-name TV show / foreign magazine.
- [ ] **Matches the source?** Same stroke weight, letter shapes, and spacing as the uncropped original in the side-by-side image.
- [ ] **Counter holes open?** Letters like `O`, `A`, `B`, `D`, `e`, `g`, `P`, `R`, `0`, `8` have clean holes, not filled solid.
- [ ] **No background box or edge slivers?** No leftover bounding rectangle or 1px scan line along any edge.
- [ ] **No clipped letters?** The clip check passed, and ascenders, descenders, rounded bottoms (`e`, `o`, `s`), and italics are completely intact compared with the source.
- [ ] **No baked-in drop shadow or stray marks?** Shadows stripped cleanly; no stray `®`/`™` circles or tagline fragments.
- [ ] **Crisp edges?** No stair-stepping or jagged low-res artifacts (if jagged, look for a higher-res source on the publisher's site before settling).

### Step 3 — Live Page Check (after upload)

ImageMagick is not a browser, and the site adds its own sizing (`1.75em` height cap), drop-shadow filter, and theme color. After wiring the logo, do Section 6's live page check, including the screenshot comparison.

---

## 6. Uploading, Replacing, and Wiring via `scripts/wiki_api.py`

All API calls use `scripts/wiki_api.py` with the `MaggieTheBot` token in `.local/tokens/` (never print or commit tokens).

> **Output quirk:** `scripts/wiki_api.py request prod GET ...` prints the HTTP status code on line 1 (e.g. `200`) and the JSON payload on line 2. In Python, parse `json.loads(output.split("\n", 1)[1])`.

### Create a New Logo File Article
```powershell
python scripts/wiki_api.py request prod POST api/article/{brand}-logo `
  --form "Title={Brand} Logo" `
  --form "Type=File" `
  --form "Text=Vector logo for {Brand} magazine." `
  --form "RevisionReason=Upload {Brand} vector logo" `
  --form "Source={source_url}" `
  --file "File=path/to/logo.svg" `
  --prompts skip
```

### Replace an Existing Logo (New Revision)
Uploads a new file revision under the same slug, automatically bumping the `{RevisionId}` in `/sitefiles/.../{RevisionId}.svg` for cache-busting:

```powershell
python scripts/wiki_api.py request prod POST api/file/{brand}-logo `
  --file "File=path/to/logo.svg" `
  --form "Culture=en"
```

### Wire `DisplayTitle` on the Publication Article
Use `--prompts skip` because DisplayTitle-only updates are mechanical, not article prose rewrites.

1. Fetch the current article:
   ```powershell
   python scripts/wiki_api.py request prod GET api/article/{slug}
   ```
2. Parse the JSON (skipping line 1's status code) and set:
   ```python
   Article["DisplayTitle"] = f"[[{Article['Title']}|#|{file_slug}]]"
   ```
   *(For multi-line edition titles, replace only the publication-name line with the logo token and preserve the remaining lines.)*
3. Write the updated JSON to a temporary UTF-8 file with `ensure_ascii=False`.
4. Save it back:
   ```powershell
   python scripts/wiki_api.py request prod PUT api/article/{slug} --json temp.json --prompts skip
   ```

### Verify the Live Page
Fetch `https://en.magazedia.com/{slug}` with `Cache-Control: no-cache` and confirm the rendered HTML contains:

```html
--logo-url: url('/sitefiles/1/images/.../{RevisionId}.svg'); --logo-width: W; --logo-height: H
```

Verify that `{RevisionId}`, `W`, and `H` match the uploaded SVG.

Then **look at it in a real browser** at desktop and phone widths. Screenshot the rendered title and compare it with the source image, as in Section 5, Step 2. Check that the entire mark is visible and reads at heading size. For **publisher colors** and **light/dark pairs**, screenshot both light and dark themes and check contrast in each.

If you replaced an existing logo revision while the user had the article open in a browser tab, remind them to hard-refresh (`Ctrl+F5`) to clear the cached page.

---

## 7. Windows / PowerShell Notes

- Chain commands with `;` in PowerShell, not `&&`.
- Write non-trivial Python scripts to `.py` files (e.g. in a scratch folder) instead of inline `python -c "..."` strings—PowerShell mangles nested quotes, brackets, and `\n`.
- Standard local toolchain: Python 3.12 (`cv2`, `numpy`) and ImageMagick 7 (`magick`).

---

## 8. Common Pitfalls Quick Reference

| Symptom | Root cause | Fix |
| --- | --- | --- |
| Logo renders in ImageMagick but is invisible in browsers | Unbound XML prefix (e.g. `<use xlink:href="...">` without `xmlns:xlink`) | Strip `<defs>`/`<mask>`/`<use>` and run `ET.fromstring()` on every SVG |
| Half the logo disappears after cleaning | Stripped `<mask id="mask-2">` but left `mask="url(#mask-2)"` on `<g>`/`<path>` | Strip all `mask="..."` and `clip-path="..."` attributes alongside `<defs>` |
| Logo looks fine in ImageMagick but is zoomed/cut off in browsers | The exported SVG carries inline `style="d:path('...')"` with different (unscaled) coordinates; browsers apply the CSS `d` property over the `d="..."` attribute, ImageMagick ignores it | Strip `style="..."` attributes, first moving any `fill-rule:evenodd` into a `fill-rule` attribute, then match `viewBox`/`width`/`height` to the paths you keep |
| Curves scrambled in ImageMagick or browser | Compact SVG arc flags (`00`, `10` without spaces) | Run `expand_compact_arcs()` on path `d` attributes |
| Cleaned native `.svg` is blank or a black rectangle | Fake SVG wrapping `<image xlink:href="data:image/png;base64,...">` | Base64-decode the embedded PNG and trace with OpenCV |
| Native `.svg` appears empty after stripping `<defs>` | Real vector `<path>` lived inside `<defs>` for a `<clipPath>` | Extract the `<path>` from `<defs>` directly |
| Letter holes (`O`, `A`, `e`) filled solid | `vtracer` separate paths or wrong fill-rule | Use OpenCV `findContours(RETR_LIST)` into one `<path fill-rule="evenodd">` |
| Letters look bloated / fused with shadow | Grayscale trace included baked-in black 3D drop shadow | Isolate ink channel first (e.g. `R - max(G, B)` for red letters) |
| Thin horizontal line along top/bottom edge | 1px scan border on cropped cover JPEG hidden by montage divider | Trim 1–3px border on scans and always add `-bordercolor white -border 16` to previews |
| Letter cut off flat at the edge (descender, swash, first or last letter) | Source crop too tight, or viewBox fitted by reading path numbers (wrong with relative commands, `transform`, strokes) | Run the Section 5 clip check on a raw render; re-crop with a wide margin, or re-fit the viewBox from a render |
| Letters missing after cleaning a native SVG | Letters drawn with `<use href="#glyph">` / sprite `<symbol>`, and `<use>` was stripped | Inline the referenced paths before stripping `<use>` and `<defs>` |
| Logo shifted or partly outside the frame | A `transform` on a `<g>` or `<path>` was dropped during cleaning | Keep or bake in every `transform` |
| Outline-only shapes render as solid blobs or vanish | Stroke-only paths (`fill="none"` + `stroke`); mask mode renders fills only | Convert strokes to outlines (Stroke to Path) before cleaning |
| Trace renders heavier / bolder than the source | Threshold too low, so the anti-aliased halo and ink bleed became part of the letters | Raise the threshold toward the ink core (e.g. `> 160–200` instead of `> 128`) and re-compare side by side. Fill only small interior holes (halftone or paper-texture pinholes below a minimum area) so the real counters stay open |
| Preview approved, but the live title looks wrong | Preview judged on its own, or only in ImageMagick | Do the side-by-side with the uncropped source (Section 5) and the live browser screenshot (Section 6) |
| Jagged edges after tracing | Source PNG was low-res (<400px wide) | Check parent publisher site, merch store, or media kit for a 1200–2000px PNG |
| `scripts/wiki_api.py` JSON parse fails | Line 1 of stdout is the HTTP status code (`200`) | Split on first newline: `json.loads(out.split("\n", 1)[1])` |
