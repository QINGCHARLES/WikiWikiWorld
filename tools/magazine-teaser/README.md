# Magazine teaser videos

Makes a 31-second 1080×1920 teaser (30 fps, H.264, AAC, −14 LUFS) from an issue's PDF, in the homepage's lime and ink: in from the side across the cover, the page edges, a turn that lands flat and holds, a run through every page that slows down for the main features, then the cover under the Magazedia header with "Read about this issue. Download it."

```powershell
python tools/magazine-teaser/teaser.py "M:\path\Issue.pdf" --headline "The debut issue" --feature "40-45=What to Wear Now" --feature "88-97=Robert Downey Jr." --feature "144-151=Marley Everlasting"
```

- `--headline`: one short line over the page-edge shot. Keep it to about 20 characters, and true to the article.
- The type over the held cover and the end card is the magazine's logo, then the rest of the article's title word for word (`№ 1 - March 1980`). Fix a wrong name in the article, not here. The brand font has no № sign, so `assemble.py` builds it from the font's own letters; never write "No." instead.
- From 6.0 to 7.5 seconds the cover is flat, still and free of glare under its title. **Pick that moment as the cover picture when posting**, so every video looks alike on the profile grid. The title and cover stay inside the middle 3:4 that the grid shows. Portrait and landscape covers fit the same box.
- `--feature FIRST-LAST=TITLE`: PDF pages the run slows down for, with the title on screen. FIRST is the left-hand (even) page of the opening spread, which rests longest. About three features of 6 to 10 pages fit; the tool says so if they leave too little time for the rest.
- `--stills 45,200,330,560`: finish only those frames as PNG, to check an issue before the full render.
- `--rest 1`: let the graphics card rest that many seconds after each frame.
- `--clean`: render the frames again. Use it after changing the look, the pages or the features; otherwise finished frames are reused.

The issue needs a cover, a download and a logo on the site; the tool stops if one is missing. The cover is the article's `{{CoverCarousel}}`, and the logo is the one in its display title. For the download, the PDF's SHA-256 must match an active record in `data/app.db` that a current English article shows. Refresh the development database first if the download is new. PDFs need one magazine page per PDF page; split spread scans first.

Look at the pages before publishing: every one of them is on screen, adverts included. Nudity, gore and the like can get an account banned, so raise them before rendering.

Everything lands in `.local/teasers/<article slug>/`. The PDF and the database are only read.

| File | Role |
|-|-|
| `timeline.py` | Shot lengths and the moment each leaf turns |
| `scene.py` | The 3D magazine, lights and cameras (Blender) |
| `sound.py` | Score and effects, synthesised, so there is nothing to license |
| `assemble.py` | Type, wordmark, page counter, grade and MP4 |
| `teaser.py` | Checks the download and runs the rest |

Needs Blender 5.2, an NVIDIA RTX card, Chrome, FFmpeg, Poppler, and Python with `numpy` and `opencv-python`. Run one teaser at a time: the page textures of two do not fit on an 11 GB card together.
