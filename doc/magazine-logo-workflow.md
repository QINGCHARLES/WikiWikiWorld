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
  - When no File article fits, make one (Section 3, through Tier 5). A text heading is the last resort: use it only when the period match cannot be established, or when Tier 5 has been tried and failed. Keep the title's edition lines and record the artwork still needed in the Notes for the editor.
- **Match each issue's own cover, letter by letter.** Before wiring a historical logo to an issue, put the logo beside that issue's cover and compare the letterforms: the shape of each letter, tails and swashes, weight, inlines and outlines, and any secondary words. A date range in the File article's title is not evidence. One file holds one masthead design. When two issues' covers show different designs, they need two files, or text.
  - Trace the design, not the placement. When a cover's edge or trim cuts into the masthead, complete the cut letters (from vector artwork of the same letters fitted to the trace, or from a curve fitted to the visible edge) instead of copying the flat cut. Leave a cut only where no source shows how the letter ends, and say so in the File article.
  - Compare against the cover file itself: the article's `CoverImage=file:{slug}`, then `GET api/file/{slug}` for its URL. The page's `og:image` is a 1200×630 share card, not the cover.
  - Check an existing file's colours and arrangement as well as its letters. `the-big-issue-2012-logo` kept a white panel that the masked heading painted solid, and `gq-style-2014-logo` set GQ and Style side by side, while the 2014–2016 covers stack a giant G over Q with Style running vertically (it now holds that stack, traced from four covers, and the one-off launch cover of Spring/Summer 2014 has a text heading). `nme-2010-logo` was an outlined NME that no 2010–2015 cover printed; those covers use the current `nme-logo` letters.
- **Never relabel a current mark as historical.** Commons and Wikipedia logos are almost always the current or most recent mark. A file whose artwork matches today's mark is the brand logo, whatever its title says. Example: `gq-1957-logo` (uploaded 4 December 2026) was the modern *GQ* letterforms in black, labelled "1957–1970s", and was wired to the November 1959 cover (a wide, light GQ whose Q has a hanging tail) and the Winter 1974-1975 cover (a heavy GQ with an inline). Neither matched. Winter 1974-1975 now uses `gq-1974-logo`, a geometric redraw (Section 3, Tier 5); November 1959 uses `gq-1959-logo`, traced from a 1600 px bookseller's photograph and cleaned with Arrow.

### Choosing whether to preserve color

1. **Preview the one-color mask first.** The site paints the asset's opaque shapes in the heading color. Black, white, and single-ink wordmarks usually work with the existing file. Check that letter holes, symbols, outlines, and cutouts survive at heading size. Opaque white counts as ink. For example, masking Stern's red square and opaque white star makes a solid square, while Entrepreneur's black wordmark keeps its lettering.
2. **Retain color when it carries identity or detail.** Use `|#|color` for a recognizable emblem such as Stern's red square and white star, a documented edition or era distinction, or essential detail that needs the original contrast. A publication's usual ink color alone is insufficient. For an existing color token without a documented reason, review the mark against the source and mask preview before reusing its color. If the mask damages the mark, use a verified one-color variant, a justified color exception, or a text heading.
3. **Use the heading color for neutral foreground artwork.** Solid black or white lettering or symbols that sit against the article background should follow the heading color. Use the standard mask if the whole mark qualifies and its details survive. When only part qualifies, use a light/dark pair (`[[Title|#|brand-logo-light|~|brand-logo-dark]]`): two plain SVGs that differ only in that part, filled with the site's light heading color in one and its dark heading color in the other (see [Light/dark pairs are a stopgap](#lightdark-pairs-are-a-stopgap)). A mask uses the heading's `currentColor`, but an SVG loaded as an image cannot see it, so write the site's actual palette values into each file. Never theme a single SVG internally with `prefers-color-scheme`, `light-dark()` or `color-scheme`: Safari and every iPhone browser resolve those from the device's dark mode setting, not the page's, so the lettering turns white on a white page. The pair switches from the page's own `color-scheme`, in every browser. Preserve the colors that define an emblem or edition and the fills, outlines, and cutouts that keep its parts distinct. Stern's lettering follows the heading color, while its red square and white star keep their original fills. The white lettering inside LIFE's red box also keeps its original fill.
4. **Make the decision reusable.** Record a color exception or historical variant in the logo's File article description. Give the source, the publication or edition and applicable period, and what the color preserves when relevant. Reuse that decision for issues with the same masthead. Keep original artwork available. For a clean existing mask, change the heading token alone. Check the File article's backlinks before replacing shared artwork, and use a separate verified mask asset when the source file needs different geometry or transparency.
5. **Check the actual heading.** Compare the complete mark with the original at desktop and phone widths and inspect color exceptions in both themes. Use a light/dark pair when the approved color treatment needs different colors in each theme. Keep the publication name in the token's fallback text.

### Finding existing mastheads to update

1. Inventory headings that show an unmasked logo, including single-file color tokens and unmasked light/dark pairs. Group their references by current file revision, and record where each file is used.
2. Render the files and flag visible solid black and white regions. Check fills and strokes, including inherited or default black in SVGs. Inspect each candidate against the original. A palette scan finds candidates, and the artwork shows whether the region sits against the page or belongs to a badge, outline, or contrast layer.
3. Record the exact element to change, the features that need their original fills, and representative publication and issue URLs. Compare the original and proposed renders in both themes at heading size before publishing. If the live site lacks one of the themes, test the page forced into that color scheme and record which checks used a preview. Test the device's dark mode as well: an SVG with its own `<style>` block that reacts to the color scheme shows Safari the device's theme, not the page's (Stern's revision 3009 did), so replace it with a pair.

### Light/dark pairs are a stopgap

A pair writes the site's heading colors into its files, so it does not follow a theme change. Until a better method exists, regenerate every pair whenever the heading colors change, including when the dark theme gets its own. Each pair's File article records its lettering colors. As of 5 December 2026 every pair uses `oklch(35.02% 0.005 236.66)` (`#383b3d`, the light heading color) and `oklch(99.4% 0 0)` (`#fdfdfd`, a placeholder until the dark theme exists):

- `stern-logo-light` / `stern-logo-dark`
- `stern-crime-logo-light` / `stern-crime-logo-dark`
- `stern-extra-logo-light` / `stern-extra-logo-dark`
- `stern-fotografie-logo-light` / `stern-fotografie-logo-dark`
- `the-weekly-standard-logo-light` / `the-weekly-standard-logo-dark`

A single file with `fill="currentColor"` lettering, placed with an inline `<svg><use href="file.svg#id">`, does follow the page's color in every browser. Do not ship it without a sanitizing strategy. On 5 December 2026 a test upload shown that way ran its `<foreignObject>` error handler on page load and its `javascript:` link on click in WebKit, and both WebKit and Chromium fetched an outside image from the file. Logos are shown only as `<img>` and CSS masks because those cannot run or fetch anything. No established .NET SVG sanitizer existed at the time.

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
- **The cover on the issue page is not a tracing source.** Magazedia's cover uploads are usually 365–650 px wide, so the masthead is 200–500 px across. At that size counters close up, i-dots and serifs blur, and every trace comes out wavy. All five faulty logos of 4 December 2026 were traced from these uploads.
- **The masthead must be at least 600 px wide in the scan.** `scripts/trace_masthead.py` refuses anything narrower. Find a full-resolution scan instead:
  - **Internet Archive.** Search with the JSON API, which needs no key: `https://archive.org/advancedsearch.php?q=title:(popular mechanics) AND year:1937&fl[]=identifier&fl[]=title&fl[]=date&rows=50&output=json`. `https://archive.org/metadata/{identifier}` lists the item's files. Take a single page out of a `_jp2.zip` without downloading the whole volume: list it with `https://archive.org/download/{identifier}/{name}_jp2.zip/` and fetch the `..._0000.jp2` link it shows (page 0 is usually the front cover), then convert it with `magick page.jp2 page.png`. These scans run to 3000–5000 px wide. The Google Books API has no anonymous quota.
  - **Another issue with the same masthead.** When a cover photo, cover line or sticker covers part of the masthead, use an issue from the same period where it is clear, and say which cover you traced in the File article. The May 1937 *Popular Mechanics* logo is traced from the April 1937 cover, because May's illustration hides the foot of the first M.
  - **Dealer and auction photographs.** Listings for back issues often carry 1200–1600 px photographs, some of them close-ups of the masthead. Search images for the title, year and issue number with `site:ebay.com`, then fetch the image directly from `i.ebayimg.com/images/g/{id}/s-l1600.jpg` (the listing pages themselves refuse scripts). Shopify stores serve originals from their CDN, and Amazon product images from the `._SL1500_.jpg` form of the URL. Do not bypass a Cloudflare or other bot check. Some eBay photographs are squashed into a 1600 × 1600 square: rectify the cover to its true proportions (take them from the cover on the issue page) before measuring anything.
- If no scan of the right period is large enough, go on to Tier 5. Do not upscale a small cover and trace that, and do not send it to Arrow: Arrow then invents the detail the scan lacks.
- **Crop generously, and erase rather than crop.** Leave a clear margin of background around every letter, including descenders, swashes, and italic overhangs. When a cover line, photo or another word sits close to the masthead, keep the wide crop and erase the intruder (`--erase`), or pick it out by ink colour (`--ink`). A tight crop that avoids a neighbour cuts the letters instead: the 2009 *Popular Mechanics* trace lost the tops of its P and l that way. The final SVG's clip check cannot catch this, because the tracer pads whatever it is given. An `--erase` box must not reach into a letter either: the box that removed the "N'S" of "Gentlemen's" from the 1959 *GQ* trace cut a small step into the foot of the Q, which only the Arrow diff revealed. Before tracing, draw the erase boxes on the scan and check that none overlaps the masthead.

### Tier 5 — Rebuilding a Historical Masthead
When Tiers 1–4 give no clean vector and no scan wide enough to trace, rebuild the masthead before falling back to text. In this order:

1. **Clean third-party artwork, checked against the period covers.** Logo fan wikis such as [Logopedia](https://logos.fandom.com) often hold large, clean copies of old mastheads. Their origin is usually unstated and some are redrawn, so treat one as a candidate, never as evidence. Register it word by word against the best period scan and compare it letter by letter with every issue the file will head (Section 1). Correct only what the covers show to differ, such as word spacing, and leave everything else alone. The 1969 *Rolling Stone* logo (`rolling-stone-1969-logo`, 4 December 2026) was made this way: the Logopedia drawing matched the 1969 covers letter for letter, but its two words almost touched, so *Stone* was moved right by the gap the covers show.
2. **A geometric redraw from several covers.** A masthead built from simple geometry (circles, ellipses, straight stems and bars, constant-width inlines) can be redrawn from measurements, which a rough scan gives more reliably than its edges. Fit the curves and straight edges to the best scan, rectified if the photograph is not square-on; take details the scan blurs, such as the spacing of an inline, from another print of the same masthead; and check the proportions against the cover on each issue page. `gq-1974-logo` (4 December 2026) is redrawn this way from a September 1974 cover and the Winter 1974–1975 contents page. Never redraw lettering that is not geometric, such as a script or a hand-drawn ornamental face: that is invention.
3. **Text,** as the last resort. Record what was tried and the artwork still needed in the Notes for the editor.

In every case the File article's description must say which sources were used, how the artwork was checked against the covers, what was changed and why, and any known difference from the print. That description is the only record of how the file was made.

---

## 4. Bitmap-to-SVG Vectorization Pipeline

Trace with [`scripts/trace_masthead.py`](../scripts/trace_masthead.py), not a script of your own. It applies the checks below to every run, and each check matches a fault that reached the live site when agents wrote their own trace scripts.

```powershell
python scripts/trace_masthead.py scan.png --crop X Y W H --ink red --erase X Y W H --out .local/logo-work/{file-slug}
```

`--crop` and `--erase` are in scan pixels. Erase as many boxes as needed. It writes into the `--out` folder:

| File | What it is |
| --- | --- |
| `trace.svg` | A local trace that meets the Section 2 contract, as one even-odd path |
| `arrow-input.png` | The masthead alone, black on white, padded and upscaled to 2048 px: the only acceptable Arrow input |
| `mask.png` | The cleaned mask at scan resolution |
| `compare.png` | The scan crop above the trace at the same width (Section 5, Step 2) |
| `zoom.png` | The four smallest shapes, scan above trace at 4x: dots, small words and their counters |
| `boxes.png` | The scan crop with every `--erase` box drawn over it, so overlaps with letters, serifs or descenders jump out |
| `report.json` | Masthead width, shape and counter counts for mask and trace, specks removed, erase-edge warnings, and any refusal |

It refuses, with exit code 1, when:

- ink touches an edge of the crop, so the crop cuts a letter or holds neighbouring ink;
- the masthead is under 600 px wide in the scan. `--allow-small` lifts this only for a clean official logo file (Section 3, Tier 1), whose edges are sharp at any size, never for a cover scan;
- the rendered trace has a different number of shapes or counters from the mask, so a dot, small letter or counter was lost or merged;
- the rendered trace touches its own canvas edge.

It removes only specks far smaller than a letter (0.2% of the median shape), so an i-dot or full stop is never treated as dirt. It fills only pinholes of that size, so counters stay open.

### Choosing `--ink`

Isolate the masthead's own ink, so that cover lines and photos in other colours drop out without cropping:

| Source appearance | `--ink` |
| --- | --- |
| Black or dark logo on a light ground | `dark` |
| White logo on a dark ground | `light` |
| Red letters, including with a baked-in black 3D shadow | `red` (R − max(G, B), which drops the shadow) |
| Blue letters | `blue` |
| Green letters | `green` |
| Yellow letters with a black outline or shadow | `yellow` |
| Any specific ink, such as cream on maroon or a metallic | `color:#RRGGBB:90`: distance from the ink colour, with a tolerance |

Raise `--threshold` (default 128) when the trace is heavier than the scan. Bleed and the anti-aliased halo then stay out of the letters.

### Manual cleanup

- **Taglines, cover lines, `®` and `™`:** erase them with `--erase`. A small `®` traces as a hollow circle.
- **A letter covered by the cover subject:** trace a cover from the same period where the masthead is clear (Section 3, Tier 4). Do not repaint the missing part from the rest of the letter.
- **A counter lost to resolution, with no larger scan to be found:** a small counter the scan cannot resolve, such as the eye of an e in a secondary word, may be restored from the letter's own geometry: its outline inset by the stroke width, cut at the crossbar. Add it as a new subpath and leave the rest of the artwork alone. Record the repair in the File article. The e's of *People*'s "weekly" were restored this way on 4 December 2026. This applies only to a hole the print certainly has; never invent a part the cover hides or does not show.
- **Two letters that touch:** this is often how they were printed. The shape count then falls by one, which is not a fault.

### Paid fallback — Quiver Arrow 2.5

Arrow redraws the masthead with smooth curves. Use it when the local trace is faithful but its edges are rough or wavy, which is usual for letterpress and halftone print. It cannot add detail the scan does not hold. *Popular Mechanics* 1937 is the reference case: an April 1937 scan, masked with the tracer, then redrawn by Arrow.

1. **Send only `arrow-input.png` from `scripts/trace_masthead.py`.** Arrow draws everything in its input. Given a colour crop holding a cover photo, a dateline and paper texture, it reproduced those as well and exhausted its output tokens halfway through the letters (Rolling Stone, 4 December 2026). [The command](../scripts/vectorize-logo-with-quiver.ps1) now refuses any input that is not black ink on white. A clean mask costs about 7,000 output tokens. Quiver accepts PNG inputs up to 12 MiB and 4096 × 4096 pixels. [Quiver image-to-SVG reference](https://docs.quiver.ai/developers/models/image-to-svg)
2. **Run it.** For a paid run, save a live key with Arrow 2.5 access in the Git-ignored `.local/quiver-api-key.txt`, then run this from the repository root with PowerShell 7.4 or later:

   ```powershell
   pwsh -File scripts/vectorize-logo-with-quiver.ps1 -InputPng .local/logo-work/{file-slug}/arrow-input.png
   ```

   It saves `raw.svg`, and the response with its usage in `run.json`, under `.local/quiver-logos/arrow-2.5/{crop-sha256}/`. Identical PNG bytes reuse the saved result, even if the file was renamed or the key has been removed. The request asks for at most 12,000 output tokens, but that does not bound the bill: a run on 4 December 2026 was billed 16,908. Quiver also bills input usage. A run costs about $0.15 at the published rates. On a request failure or timeout, check Quiver Usage before deciding whether to run again. [Quiver pricing](https://docs.quiver.ai/developers/pricing)
3. **Finish and check it** with [`scripts/finish_arrow_svg.py`](../scripts/finish_arrow_svg.py):

   ```powershell
   python scripts/finish_arrow_svg.py .local/quiver-logos/arrow-2.5/{sha}/raw.svg --input .local/logo-work/{file-slug}/arrow-input.png --out .local/logo-work/{file-slug}/arrow.svg
   ```

   It drops paper-coloured background rectangles and the fills, sets `fill="currentColor"`, and fits the viewBox to the rendered ink plus 2 px. It refuses strokes, images, gradients, transforms and light-filled shapes, which vanish or turn solid in mask mode. It then registers the result on the input and compares them:
   - It refuses when more than 0.2% of the ink differs by more than 0.5% of the masthead's width, which means Arrow added a mark or dropped a serif or dot.
   - It refuses when the number of counters differs.
   - The `-diff.png` it writes shows ink only in the input in red and ink only in Arrow's result in blue. Disagreements beyond the tolerance are black.
4. Compare `arrow.svg`, `trace.svg` and the scan in Section 5 and upload whichever is more faithful. Say in the File article which cover was traced and that Arrow redrew it.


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

**A passing clip check does not prove the letters are whole.** A tracer pads whatever crop it receives, so a letter already cut by the crop passes this check with a clean margin. For traces, the crop-edge check in `scripts/trace_masthead.py` is the one that counts, together with Step 2's comparison against the uncropped cover.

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
- **Zoom in on the smallest parts at 4x or more:** secondary words, i-dots, full stops and their counters. At 760 px the whole masthead fits, but a 2 px counter does not show. The filled e's in *People*'s "weekly" passed a 760 px comparison. `scripts/trace_masthead.py` writes this view as `zoom.png`. Check that the cover's own detail is reproduced, no more and no less: the 2009–2013 *Popular Mechanics* covers print the i of *Mechanics* without a dot, so the trace has none either.
- **Compare with every issue the file will head**, not only the one you traced: put the render above each of those covers' mastheads in one montage. List the file's existing users at `/file:{slug}/links`.
- **Report the evidence.** For each logo, give the path of its comparison image (and `zoom.png`) in your report. A claim such as "counters punched cleanly" without an image behind it is not a check.

When working in batches, put each source/render pair into one montage (`magick montage`, or `-append` with a colored separator strip *outside* the white borders).

### Visual Inspection Checklist
- [ ] **Right publication?** Matches the actual magazine masthead, not a vendor icon, social icon, or same-name TV show / foreign magazine.
- [ ] **Matches the source?** Same stroke weight, letter shapes, and spacing as the uncropped original in the side-by-side image.
- [ ] **Counter holes open?** Letters like `O`, `A`, `B`, `D`, `e`, `g`, `P`, `R`, `0`, `8` have clean holes, not filled solid.
- [ ] **No background box or edge slivers?** No leftover bounding rectangle or 1px scan line along any edge.
- [ ] **No clipped letters?** The clip check passed, and ascenders, descenders, rounded bottoms (`e`, `o`, `s`), and italics are completely intact compared with the source.
- [ ] **No baked-in drop shadow or stray marks?** Shadows stripped cleanly; no stray `®`/`™` circles or tagline fragments.
- [ ] **Crisp edges?** No stair-stepping, wavy or jagged edges. If the edges are rough, find a larger scan (Section 3, Tier 4). If the scan is large and the print itself is rough, use Arrow (Section 4).
- [ ] **Right period for every issue?** The letterforms match the cover of each issue that uses the file (Section 1).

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
  --form "Culture=en" `
  --form "Source=https://example.com/where-the-artwork-came-from" `
  --form "RevisionReason=Why the artwork changed"
```

Pass `Source` again on every file revision. A revision posted without it stores no source, even when the earlier revision had one.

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
| Cleaned native `.svg` is blank or a black rectangle | Fake SVG wrapping `<image xlink:href="data:image/png;base64,...">` | Base64-decode the embedded PNG and trace it with `scripts/trace_masthead.py` |
| Native `.svg` appears empty after stripping `<defs>` | Real vector `<path>` lived inside `<defs>` for a `<clipPath>` | Extract the `<path>` from `<defs>` directly |
| Letter holes (`O`, `A`, `e`) filled solid | `vtracer` separate paths or wrong fill-rule | Trace with `scripts/trace_masthead.py`, which writes one `<path fill-rule="evenodd">` |
| Letters look bloated / fused with shadow | Grayscale trace included baked-in black 3D drop shadow | Isolate the ink first (`--ink red` and similar, Section 4) |
| Thin horizontal line along top/bottom edge | 1px scan border on cropped cover JPEG hidden by montage divider | Trim 1–3px border on scans and always add `-bordercolor white -border 16` to previews |
| Letter cut off flat at the edge (descender, swash, first or last letter) | Source crop too tight, or viewBox fitted by reading path numbers (wrong with relative commands, `transform`, strokes) | Run the Section 5 clip check on a raw render; re-crop with a wide margin, or re-fit the viewBox from a render |
| Letters missing after cleaning a native SVG | Letters drawn with `<use href="#glyph">` / sprite `<symbol>`, and `<use>` was stripped | Inline the referenced paths before stripping `<use>` and `<defs>` |
| Logo shifted or partly outside the frame | A `transform` on a `<g>` or `<path>` was dropped during cleaning | Keep or bake in every `transform` |
| Outline-only shapes render as solid blobs or vanish | Stroke-only paths (`fill="none"` + `stroke`); mask mode renders fills only | Convert strokes to outlines (Stroke to Path) before cleaning |
| Trace renders heavier / bolder than the source | Threshold too low, so the anti-aliased halo and ink bleed became part of the letters | Raise the threshold toward the ink core (e.g. `> 160–200` instead of `> 128`) and re-compare side by side. Fill only small interior holes (halftone or paper-texture pinholes below a minimum area) so the real counters stay open |
| Preview approved, but the live title looks wrong | Preview judged on its own, or only in ImageMagick | Do the side-by-side with the uncropped source (Section 5) and the live browser screenshot (Section 6) |
| Small counters filled solid (the e's in a secondary word such as "weekly") | Traced from a cover where the word is a few pixels high, and checked only at full-masthead size | Trace from a larger scan, and check `zoom.png` at 4x (Section 5, Step 2) |
| Letter tops or bottoms sliced flat, yet the clip check passes | The crop was tightened to avoid a cover line; the tracer then padded the cut letters | Crop wide and `--erase` the neighbour, or pick out the masthead with `--ink`; the tracer refuses ink on the crop edge |
| Wavy, lumpy edges | Traced from a 200–500 px masthead (the on-site cover upload) | Find a scan where the masthead is at least 600 px wide (Section 3, Tier 4); use Arrow on a large, faithful mask if the print itself is rough |
| Arrow stops mid-drawing or returns a picture with background and strokes | It was sent a colour crop with a photo, cover lines or paper texture | Send only `arrow-input.png` from the tracer; the Quiver command refuses anything else |
| Historical logo wired to issues whose covers show a different design | The file's date range in its title was trusted, or the current mark was relabelled | Compare the render with each issue's own cover (Section 1); one design per file; make the missing file (Section 3, Tier 5) before falling back to text |
| Jagged edges after tracing | Source PNG was low-res (<400px wide) | Check parent publisher site, merch store, or media kit for a 1200–2000px PNG |
| `scripts/wiki_api.py` JSON parse fails | Line 1 of stdout is the HTTP status code (`200`) | Split on first newline: `json.loads(out.split("\n", 1)[1])` |
