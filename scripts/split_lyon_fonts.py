"""Split the licensed Lyon web fonts into a Latin file and a Greek and Cyrillic file each.

Browsers then download the second file only for pages that use those letters (see the unicode-range
rules in Pages/Shared/_AssetStyles.cshtml, which must match RANGES below).

The licence permits subsetting for web use, but not renaming or other changes: outlines, hinting and
the names stored inside the fonts are kept, and file names only gain a suffix.

Usage: python scripts/split_lyon_fonts.py
Needs fonttools and brotli. Reads the original files from .local/licensed-fonts, writes to
wwwroot/fonts/licensed. Both folders are Git-ignored because this repository is public.
"""

from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / ".local" / "licensed-fonts"
TARGET = ROOT / "src" / "WikiWikiWorld.Web" / "wwwroot" / "fonts" / "licensed"

STYLES = ("LyonText-RegularNo2", "LyonText-RegularNo2Italic", "LyonText-Bold", "LyonText-BoldItalic", "LyonDisplay-Black")

# Combining accents are in both, so an accent always comes from the same file as its letter.
RANGES = {
    "latin": "U+0000-036F, U+1E00-1EFF, U+2000-2BFF, U+FB00-FB06",
    "greek-cyrillic": "U+0300-036F, U+0370-052F, U+1F00-1FFF",
}

# Everything the site's CSS or browsers use. Small capitals and alternate letters are left out.
FEATURES = ["kern", "liga", "calt", "ccmp", "locl", "mark", "mkmk", "lnum", "onum", "tnum", "pnum", "case", "frac", "numr", "dnom", "ordn"]


def parse_range(text: str) -> set[int]:
    """Return the code points in a CSS unicode-range value."""
    points: set[int] = set()
    for part in text.replace("U+", "").split(","):
        first, _, last = part.strip().partition("-")
        points.update(range(int(first, 16), int(last or first, 16) + 1))
    return points


def main() -> None:
    """Write every split file and print how the sizes compare."""
    TARGET.mkdir(parents=True, exist_ok=True)
    for style in STYLES:
        source = SOURCE / f"{style}-Cy-Gr-Web.woff2"
        available = set(TTFont(source).getBestCmap())
        sizes = []
        for name, unicode_range in RANGES.items():
            options = subset.Options(flavor="woff2", layout_features=FEATURES, name_IDs=["*"], name_languages=["*"], name_legacy=True, notdef_outline=True)
            font = subset.load_font(str(source), options)
            subsetter = subset.Subsetter(options)
            subsetter.populate(unicodes=available & parse_range(unicode_range))
            subsetter.subset(font)
            target = TARGET / f"{style}-Cy-Gr-Web.{name}.woff2"
            subset.save_font(font, str(target), options)
            sizes.append(f"{name} {target.stat().st_size:,}")
        print(f"{style}: {source.stat().st_size:,} -> {', '.join(sizes)} bytes")


if __name__ == "__main__":
    main()
