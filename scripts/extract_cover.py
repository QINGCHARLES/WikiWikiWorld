"""Get a complete cover image out of a PDF: every layer, as a reader sees the page.

    python scripts/extract_cover.py "<issue.pdf>" "<cover.jpg>" [--page N]

A PDF cover is often several images plus live text. Pulling out one embedded image with
pdfimages then loses the masthead, cover lines or artwork, so this script always starts from
the rendered page. It keeps the original embedded JPEG only when the page holds exactly one
image AND that image matches the rendered page, so nothing visible is drawn on top of it.
Any doubt means the rendered page is used.

Needs Poppler (pdftoppm, pdfimages) and Pillow.
"""

import argparse
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image, ImageChops

# The pages come from our own archive; Pillow's decompression-bomb guard would reject large scans.
Image.MAX_IMAGE_PIXELS = None

# Long edge of a rendered page: about 200 dpi on a letter-size magazine. A page whose main image
# holds more detail is rendered larger, up to the maximum, so nothing is thrown away.
DefaultLongEdgePx = 2400
MaximumLongEdgePx = 4000

# The comparison page is rendered at twice the image's size and averaged down: at the same size, Poppler's
# scaling noise looks like missing detail. Averaging over small blocks hides JPEG noise but not fine print.
# Measured on archive covers, no block of a plain scan differs by more than 50, while even one small dark
# line of type over a dark photograph does, so a single differing block is enough to reject the image.
CompareScale = 2
CompareBlockPx = 4
CompareDifference = 50


def Run(*Arguments: str) -> str:
    """Run a Poppler tool and return its output; stop with a clear message if it fails."""
    try:
        Result = subprocess.run(Arguments, capture_output=True, text=True, encoding="utf-8", errors="replace")
    except FileNotFoundError:
        sys.exit(f"error: {Arguments[0]} is not installed or not on the PATH (it is part of Poppler)")
    if Result.returncode != 0:
        sys.exit(f"error: {Arguments[0]} failed: {Result.stderr.strip()}")
    return Result.stdout


def Render(Pdf: Path, Page: int, Target: Path, *Size: str, Jpeg: bool = False) -> None:
    """Render one page with all its layers, cut to the crop box as PDF viewers show it."""
    Form = ("-jpeg", "-jpegopt", "quality=95,optimize=y") if Jpeg else ()
    Run("pdftoppm", *Form, "-cropbox", *Size, "-f", str(Page), "-l", str(Page), "-singlefile",
        str(Pdf), str(Target.with_suffix("")))
    if not Target.is_file():
        sys.exit(f"error: page {Page} of {Pdf.name} could not be rendered")


def ListImages(Pdf: Path, Page: int) -> list[tuple[str, int, int, str]]:
    """Return (type, width, height, encoding) for every image drawn on the page."""
    Rows = Run("pdfimages", "-list", "-f", str(Page), "-l", str(Page), str(Pdf)).splitlines()[2:]
    return [(f[2], int(f[3]), int(f[4]), f[8]) for f in (Row.split() for Row in Rows) if len(f) > 8]


def DifferingBlocks(First: Image.Image, Second: Image.Image) -> int:
    """Return how many pixels of two same-sized RGB images differ by more than CompareDifference."""
    Difference = ImageChops.difference(First, Second)
    Red, Green, Blue = Difference.split()
    Histogram = ImageChops.lighter(ImageChops.lighter(Red, Green), Blue).histogram()
    return sum(Histogram[CompareDifference + 1:])


def CompleteOriginal(Pdf: Path, Page: int, Images: list, Work: Path) -> tuple[Path | None, str]:
    """Return the embedded JPEG if it is the whole cover, or None, with the reason."""
    if len(Images) != 1:
        return None, f"the page is made of {len(Images)} images"
    if Images[0][0] != "image" or Images[0][3] != "jpeg":
        return None, "its image is not a plain JPEG"
    Run("pdfimages", "-j", "-f", str(Page), "-l", str(Page), str(Pdf), str(Work / "embedded"))
    Files = list(Work.glob("embedded-*.jpg"))
    if len(Files) != 1:
        return None, "its image is not a plain JPEG"
    with Image.open(Files[0]) as Embedded:
        if Embedded.mode not in ("RGB", "L"):
            return None, f"its image is {Embedded.mode}, not RGB"
        Rendered = Work / "compare.ppm"
        Render(Pdf, Page, Rendered, "-scale-to-x", str(Embedded.width * CompareScale),
            "-scale-to-y", str(Embedded.height * CompareScale))
        with Image.open(Rendered) as Whole:
            if Whole.size != (Embedded.width * CompareScale, Embedded.height * CompareScale):
                return None, "its image could not be compared with the page"
            Blocks = DifferingBlocks(
                Embedded.convert("RGB").reduce(CompareBlockPx),
                Whole.convert("RGB").reduce(CompareBlockPx * CompareScale))
    if Blocks > 0:
        return None, f"its image alone does not match the page: {Blocks} blocks of pixels differ"
    return Files[0], "the page is one image that matches the rendered page"


def Main() -> None:
    """Write the cover and say which method produced it."""
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    Parser = argparse.ArgumentParser(description="Get a complete cover image out of a PDF.")
    Parser.add_argument("pdf", type=Path)
    Parser.add_argument("output", type=Path, help="the .jpg to write")
    Parser.add_argument("--page", type=int, default=1, help="PDF page number of the cover (default 1)")
    Options = Parser.parse_args()
    if not Options.pdf.is_file():
        sys.exit(f"error: no such PDF: {Options.pdf}")
    if Options.output.suffix.lower() != ".jpg":
        sys.exit("error: the output name must end in .jpg")

    Options.output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as Folder:
        Work = Path(Folder)
        Images = ListImages(Options.pdf, Options.page)
        Source, Reason = CompleteOriginal(Options.pdf, Options.page, Images, Work)
        if Source is not None:
            Method = "original image"
        else:
            Method = "rendered page"
            DetailPx = max((max(i[1], i[2]) for i in Images if i[0] == "image"), default=0)
            LongEdgePx = min(max(DefaultLongEdgePx, DetailPx), MaximumLongEdgePx)
            Source = Work / "page.jpg"
            Render(Options.pdf, Options.page, Source, "-scale-to", str(LongEdgePx), Jpeg=True)
        shutil.copyfile(Source, Options.output)
    with Image.open(Options.output) as Cover:
        print(f"{Options.output}: {Cover.width}x{Cover.height}, {Method} ({Reason})")
    if Options.page != 1:
        # A contents page often shows a small copy of the cover captioned "On the cover", so a page
        # chosen from the PDF's text can be the contents page; only looking at the image catches that.
        print(f"note: page {Options.page} is not the PDF's first page. The front cover is normally page 1: "
            "open this image and confirm it is a front cover, not a contents page, advertisement or inside page.")


if __name__ == "__main__":
    Main()
