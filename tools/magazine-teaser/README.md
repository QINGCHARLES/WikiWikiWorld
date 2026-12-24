# Magazine teaser videos

Makes a 31-second 1080×1920 teaser (30 fps, H.264, AAC, −14 LUFS) from an issue's PDF, in the homepage's lime and ink: in from the side across the cover, the page edges, a turn that lands flat and holds, a run through every page that slows down for the main features, then the cover under the Magazedia header with "Read about this issue. Download it."

```powershell
python tools/magazine-teaser/teaser.py "M:\path\Issue.pdf" --headline "The debut issue" --feature "40-45=What to Wear Now" --feature "88-97=Robert Downey Jr." --feature "144-151=Marley Everlasting"
```

- `--headline`: one short line over the page-edge shot. Keep it to about 20 characters, and true to the article.
- Over the held cover and on the end card, the magazine's logo sits above each line of the article's display title (`№ 1`, then `March 1980`), one per line as on the site. The issue name and the feature titles use the look of the site's article titles, extra-bold capitals, but in Archivo: the site itself uses each device's system font there. Fix a wrong name in the article, not here. The brand font has no № sign, so `assemble.py` builds it from the font's own letters; never write "No." instead.
- PDFs have no spine scan, so the tool prints one: the logo at the head, then the issue number, volume and date in Helvetica or Arial, on the colour of the cover's bound edge. A logo taller than it is wide stands upright across the spine. It shows in the opening shot and as the last cover swings in.
- From 6.0 to 7.5 seconds the cover is flat, still and free of glare under its title. **Pick that moment as the cover picture when posting**, so every video looks alike on the profile grid. The title and cover stay inside the middle 3:4 that the grid shows. Portrait and landscape covers fit the same box.
- `--feature FIRST-LAST=TITLE`: PDF pages the run slows down for, with the title on screen. FIRST is the left-hand (even) page of the opening spread, which rests longest. About three features of 6 to 10 pages fit; the tool says so if they leave too little time for the rest.
- `--sounds CUES.json`: mix recordings under the score, such as engines for a car magazine. `sound.recordings` describes the file. Use only recordings whose licence allows it (CC0 is safest) and note their sources in the file.
- `--stills 45,200,330,560`: finish only those frames as PNG, to check an issue before the full render.
- `--rest 1`: let the graphics card rest that many seconds after each frame.
- `--clean`: render the frames again. Use it after changing the look, the pages or the features; otherwise finished frames are reused.

The issue needs a cover, a download and a logo on the site; the tool stops if one is missing. The cover is the article's `{{CoverCarousel}}`, and the logo is the one in its display title. For the download, the PDF's SHA-256 must match an active record in `data/app.db` that a current English article shows. Refresh the development database first if the download is new. PDFs need one magazine page per PDF page; split spread scans first.

Look at the pages before publishing: every one of them is on screen, adverts included. Nudity, gore and the like can get an account banned, so raise them before rendering.

## When to add sounds

Music alone is the default. A recording must pass all three tests:

1. **Eyes shut:** would most people name it within a second, without the picture?
2. **On the page:** does the thing shown make that sound itself? A link such as "Jamaica, so waves" does not count.
3. **The real thing:** is it a real recording, not a stand-in for a famous sound we cannot license?

Then the subject sets the amount. Use one kind of sound per video, never a mixture:

- **The whole magazine is about something loud** (cars, motorbikes, trains, guitars): use it throughout, with gaps, and leave the end card to the music.
- **One feature is** (a photo shoot, a sizzling roast): use it on that feature only, for about five seconds.
- **Nothing is** (fashion, film-making, news, interiors): music only.

Listen to the soundtrack without the video before using it.

## Output

Everything lands in `.local/teasers/<article slug>/`. The PDF and the database are only read.

| File | Role |
|-|-|
| `timeline.py` | Shot lengths and the moment each leaf turns |
| `scene.py` | The 3D magazine, lights and cameras (Blender) |
| `sound.py` | Score and effects, synthesised, so there is nothing to license; plus an issue's own recordings |
| `assemble.py` | Type, wordmark, page counter, grade and MP4 |
| `teaser.py` | Checks the download and runs the rest |

Needs Blender 5.2, an NVIDIA RTX card, Chrome, FFmpeg, Poppler, and Python with `numpy` and `opencv-python`. Run one teaser at a time: the page textures of two do not fit on an 11 GB card together.
