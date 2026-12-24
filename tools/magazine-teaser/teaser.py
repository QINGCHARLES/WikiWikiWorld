"""Makes a 9:16 teaser video for one magazine issue.

    python tools/magazine-teaser/teaser.py "<issue>.pdf" --headline "The debut issue" --feature "88-97=Robert Downey Jr."

Only issues with a cover, a download and a logo on the site are accepted: the PDF's SHA-256
has to match an active download record that a current article shows, and that article needs
a cover carousel and its magazine's logo. The database and the PDF are read,
never changed. Renders resume where they stopped; --clean starts the frames again.
"""
import argparse
import hashlib
import json
import re
import shutil
import sqlite3
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import cv2
import numpy as np

import assemble
import sound
import timeline as tl

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
BRAND_LIME = [0.515, 0.896, 0.070]     # #bef34b, linear
BLENDER = Path(r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe")


def find_issue(database, pdf):
    """Returns (title, slug, display title) of the article offering this exact file, or stops."""
    with open(pdf, "rb") as f:
        digest = hashlib.file_digest(f, "sha256").hexdigest()
    with sqlite3.connect(f"{database.as_uri()}?mode=ro", uri=True) as db:
        link = db.execute("SELECT DownloadUrls FROM DownloadUrls WHERE HashSha256 = ? AND DateDeleted IS NULL "
                          "AND COALESCE(DownloadUrls, '') <> ''", (digest,)).fetchone()
        article = db.execute("SELECT Title, UrlSlug, DisplayTitle, instr(Text, '{{CoverCarousel') FROM ArticleRevisions WHERE IsCurrent = 1 AND DateDeleted IS NULL "
                             "AND Culture = 'en' AND instr(Text, ?) > 0", ("{{DownloadsBox " + digest,)).fetchone()
    if not link or not article:
        sys.exit(f"No live download for this file ({digest[:12]}…): "
                 + ("the record exists but no article shows it." if link else "no active download record matches it."))
    if not article[3]:
        sys.exit(f"{article[0]} has no cover on the site, so it gets no teaser.")
    return article[:3]


def name_issue(database, title, display_title):
    """Returns (logo path, keep its colours, title lines), or stops when the magazine has no logo.

    A display title starts "[[Name|#|logo-slug]]". The logo stands for that name;
    the lines are the display title's own below it, or the rest of the article's title.
    As on the site, a lone logo is a one-colour shape unless marked "color", and a light and
    dark pair keeps its colours; the film is dark, so it takes the dark one.
    """
    match = re.match(r"\[\[(.+?)\|#\|(.+?)(?:\|#\|(.+?))?\]\]", display_title or "")
    logo = None
    if match:
        slugs = [s.strip().removeprefix("file:") for s in re.split(r"\|~\||,", match[2])]
        coloured = "color" in match[3] if match[3] else len(slugs) > 1
        with sqlite3.connect(f"{database.as_uri()}?mode=ro", uri=True) as db:
            row = db.execute("SELECT f.SiteId, r.CanonicalFileId, r.Id FROM ArticleRevisions f JOIN FileRevisions r "
                             "ON r.CanonicalFileId = f.CanonicalFileId AND r.IsCurrent = 1 "
                             "WHERE f.IsCurrent = 1 AND f.DateDeleted IS NULL AND f.UrlSlug = ?", (slugs[-1],)).fetchone()
        if row:
            logo = next((database.parent / "sitefiles" / str(row[0])).glob(f"images/{row[1]}/{row[2]}.*"), None)
    if logo is None:
        sys.exit(f"{title} has no logo on the site, so it gets no teaser.")
    label = re.sub(rf"^{re.escape(match[1])}(?: \([^)]*\))?(?: - | |$)", "", title)
    lines = [line.strip() for line in display_title[match.end():].splitlines() if line.strip()]
    return logo, coloured, lines or [label]


def extract_pages(pdf, folder):
    """Renders the PDF: covers at 200 dpi, inner pages 960 px wide."""
    info = subprocess.run(["pdfinfo", str(pdf)], check=True, capture_output=True, text=True, encoding="utf-8", errors="replace").stdout
    count = int(next(line for line in info.splitlines() if line.startswith("Pages:")).split()[1])
    folder.mkdir(parents=True, exist_ok=True)
    pages = [folder / f"{i + 1:04d}.jpg" for i in range(count)]

    def render(i):
        if pages[i].exists():
            return
        size = ["-r", "200"] if i in (0, count - 1) else ["-scale-to-x", "960", "-scale-to-y", "-1"]
        subprocess.run(["pdftoppm", "-jpeg", "-jpegopt", "quality=94", "-singlefile", "-cropbox", "-f", str(i + 1), "-l", str(i + 1),
                        *size, str(pdf), str(pages[i].with_suffix(""))], check=True)

    with ThreadPoolExecutor(8) as pool:
        list(pool.map(render, range(count)))
    return pages


def spine_colour(cover):
    """Commonest colour along the cover's bound edge, 0..1 RGB.

    An average would mix a photo with the border around it into a colour the cover never shows.
    """
    edge = cover[:, :max(4, cover.shape[1] // 100), ::-1].reshape(-1, 3)
    _, group, sizes = np.unique(edge // 32, axis=0, return_inverse=True, return_counts=True)
    return (np.median(edge[group.ravel() == sizes.argmax()], axis=0) / 255).tolist()


def main():
    """Runs the whole pipeline for one PDF."""
    sys.stdout.reconfigure(encoding="utf-8")      # titles contain №, which a Windows code page may lack
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("pdf", type=Path)
    parser.add_argument("--headline", required=True, help="short line over the page-edge shot")
    parser.add_argument("--feature", action="append", default=[], metavar="FIRST-LAST=TITLE",
                        help="PDF pages the run slows down for, from the opening spread's left page; repeat for up to 3 or so")
    parser.add_argument("--sounds", type=Path, metavar="CUES.json", help="recordings to mix under the score; see sound.recordings for the format")
    parser.add_argument("--address", default="magazedia.com")
    parser.add_argument("--database", type=Path, default=REPO / "data/app.db")
    parser.add_argument("--output", type=Path, default=REPO / ".local/teasers")
    parser.add_argument("--samples", type=int, default=48, help="render quality; the fast riffle uses two thirds of it")
    parser.add_argument("--rest", type=float, default=0.0, help="seconds the graphics card rests after each frame")
    parser.add_argument("--stills", help="comma separated film frames: finish only these, as PNG, and skip the video")
    parser.add_argument("--clean", action="store_true", help="discard this issue's rendered frames first")
    args = parser.parse_args()
    features, titles = [], []
    for text in args.feature:
        match = re.fullmatch(r"(\d+)-(\d+)=(.+)", text)
        if not match or int(match[1]) % 2:
            parser.error(f"--feature {text}: write FIRST-LAST=TITLE, where FIRST is a left-hand (even) page")
        features.append((int(match[1]), int(match[2])))
        titles.append(match[3].strip())

    title, slug, display_title = find_issue(args.database.resolve(), args.pdf)
    work = (args.output / slug).resolve()
    logo, coloured, lines = name_issue(args.database.resolve(), title, display_title)
    print(f"{title}\n{work}")
    pages = extract_pages(args.pdf, work / "textures")
    if len(pages) % 2 or len(pages) < 16:
        sys.exit(f"{len(pages)} pages: the magazine needs an even count of 16 or more, one page per PDF page.")
    cover = cv2.imread(str(pages[0]))
    aspect = cover.shape[1] / cover.shape[0]
    if aspect > 1.35:
        sys.exit("The first page is as wide as a spread; spread scans have to be split first.")
    _, page_height, thickness = tl.magazine_size(aspect, len(pages))
    # A real spine carries no edition name, which the site's title shows as a line of its own.
    details = [line for line in lines if f"({line})" not in title]
    spine = assemble.draw_spine(work / "type", logo, coloured, details, spine_colour(cover), page_height / thickness)
    starts, durations = tl.leaf_turns(len(pages) // 2, features)
    shown = tl.feature_times(features, starts, durations)
    job = work / "job.json"
    job.write_text(json.dumps(dict(pages=[p.as_posix() for p in pages], page_aspect=aspect, spine=spine.as_posix(),
                                   accent_linear_rgb=BRAND_LIME, features=features)), encoding="utf-8")

    layers = assemble.draw_type(work / "type", REPO, logo, coloured, lines, args.headline, args.address, len(pages), len(pages) // 2, titles)
    frames = work / ("stills" if args.stills else "frames")
    if args.clean and frames.exists():
        shutil.rmtree(frames)
    wanted = [int(x) for x in args.stills.split(",")] if args.stills else None
    began = time.time()
    # One shot at a time: the riffle alone fills most of an 11 GB graphics card.
    for shot, _, _ in tl.SHOTS:
        samples = args.samples * 2 // 3 if shot == "riffle" else args.samples
        command = [str(BLENDER), "-b", "--factory-startup", "-P", str(HERE / "scene.py"), "--", str(job),
                   "--shot", shot, "--samples", str(samples), "--rest", str(args.rest), "--out", str(frames)]
        if wanted is not None:
            own = [f for f in wanted if tl.shot_at(f) == shot]
            if not own:
                continue
            command += ["--frames", ",".join(map(str, own))]
        else:
            first, last = tl.frame_range(shot)
            if all((frames / f"{f:04d}.png").exists() for f in range(first, last + 1)):
                continue
        run = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", errors="replace")
        if run.returncode or "Traceback" in run.stdout + run.stderr:
            sys.exit((run.stdout + run.stderr)[-3000:])
        print(f"{shot} rendered, {time.time() - began:.0f} s so far", flush=True)

    if wanted is not None:
        for f in wanted:
            done = assemble.finish(f, assemble.load(frames / f"{f:04d}.png"), layers, starts, durations, shown)
            cv2.imwrite(str(frames / f"finished-{f:04d}.png"), (done * 255 + 0.5).astype(np.uint8))
        return
    score = work / "score.wav"
    sound.compose(len(pages) // 2, features, score, args.sounds)
    video = work / f"{slug}-teaser.mp4"
    assemble.encode(frames, score, video, layers, starts, durations, shown)
    print(f"Done: {video} ({time.time() - began:.0f} s)")


if __name__ == "__main__":
    main()
