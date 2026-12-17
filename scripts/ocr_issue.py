"""Index magazine pages locally with PaddleOCR. See doc/ocr-issue.md for setup."""

import argparse
import hashlib
import json
import os
import re
import subprocess
import sys
import tempfile
import time
from pathlib import Path


Root = Path(__file__).resolve().parents[1]
Environment = Root / ".local" / "ocr-venv"
LongEdgePx = 2000


def Run(*Arguments: str) -> str:
    """Read Poppler output and surface diagnostics if a page could not be processed."""
    Result = subprocess.run(Arguments, capture_output=True, encoding="utf-8", errors="replace")
    if Result.returncode:
        raise RuntimeError(f"{Arguments[0]} failed: {Result.stderr.strip()}")
    return Result.stdout


def Scans(Source: Path) -> list[Path]:
    """Keep page2 before page10 and ignore subdirectories such as crops."""
    def PageOrder(File: Path) -> list:
        """Compare digit runs numerically and preserve a stable tie-breaker."""
        return [int(x) if x.isdigit() else x for x in re.split(r"(\d+)", File.name.casefold())]

    Files = sorted(x for x in Source.iterdir() if x.is_file()
                   and x.suffix.lower() in {".jpeg", ".jpg", ".png", ".webp", ".tiff", ".tif", ".bmp"})
    return sorted(Files, key=PageOrder)


def Fingerprint(File: Path) -> str:
    """Invalidate cached text even if a file is replaced in place."""
    with File.open("rb") as Stream:
        return hashlib.file_digest(Stream, "sha256").hexdigest()


def LoadModel(Size: str):
    """Use the CPU path that works on Windows with PaddlePaddle 3.3.1."""
    from paddleocr import PaddleOCR
    import cv2

    cv2.setNumThreads(1)
    Model = f"PP-OCRv6_{Size}"
    # oneDNN fails in the v6 detector with ConvertPirAttribute2RuntimeAttribute.
    return PaddleOCR(device="cpu", cpu_threads=2, enable_mkldnn=False,
                     text_detection_model_name=Model + "_det",
                     text_recognition_model_name=Model + "_rec",
                     text_recognition_batch_size=4, text_det_limit_type="max",
                     text_det_limit_side_len=1600, use_doc_orientation_classify=False,
                     use_doc_unwarping=False, use_textline_orientation=False)


def Recognize(Model, File: Path) -> dict:
    """Report line locations in the oriented, scaled image for visual verification."""
    import numpy as np
    from PIL import Image, ImageOps

    with Image.open(File) as Scan:
        if getattr(Scan, "n_frames", 1) != 1:
            raise ValueError(f"Split multi-frame scan into individual pages first: {File}")
        Scan.thumbnail((LongEdgePx, LongEdgePx))
        Page = ImageOps.exif_transpose(Scan).convert("RGB")
    Result, = Model.predict(np.asarray(Page)[:, :, ::-1].copy())
    Lines = [
        {"text": Text, "confidence": float(Score), "polygon_px": Polygon.tolist()}
        for Text, Score, Polygon in zip(Result["rec_texts"], Result["rec_scores"],
                                        Result["rec_polys"], strict=True)
    ]
    return {"width_px": Page.width, "height_px": Page.height, "lines": Lines}


def Save(File: Path, Text: str) -> None:
    """Publish complete files so interrupted pages can be retried."""
    with tempfile.NamedTemporaryFile(dir=File.parent, mode="w", encoding="utf-8", delete=False) as Temp:
        Temp.write(Text)
    Path(Temp.name).replace(File)


def Index(Options: argparse.Namespace) -> None:
    """Process one page at a time, reusing results across overlapping page ranges."""
    import psutil

    Process = psutil.Process()
    if sys.platform == "win32":
        Process.nice(psutil.BELOW_NORMAL_PRIORITY_CLASS)
        # Leave space between processors to avoid adjacent hyperthreads on this Xeon.
        Process.cpu_affinity(Process.cpu_affinity()[:4:2])

    Source = Options.source.resolve(strict=True)
    Pdf = Source.is_file() and Source.suffix.lower() == ".pdf"
    if Pdf:
        Match = re.search(r"^Pages:\s+(\d+)", Run("pdfinfo", str(Source)), re.MULTILINE)
        if not Match:
            raise ValueError("Could not read PDF page count.")
        Count = int(Match[1])
        Digest = Fingerprint(Source)
    elif Source.is_dir():
        Files = Scans(Source)
        Count = len(Files)
        # A changed page sequence must not leave old page numbers in search results.
        Manifest = [str(Source), *[x.name for x in Files]]
        Digest = hashlib.sha256(json.dumps(Manifest).encode()).hexdigest()
    else:
        raise ValueError("Supply a PDF or a folder of scans.")
    Last = Options.last if Options.last is not None else Count
    if not Count or not 1 <= Options.first <= Last <= Count:
        raise ValueError(f"Invalid page range for {Count} pages.")

    Output = Root / ".local" / "issue-ocr" / f"{Source.stem[:48]}-{Digest[:16]}" / Options.model
    Output.mkdir(parents=True, exist_ok=True)
    print(f"{Count} pages. Output: {Output}", flush=True)
    Model = None
    for Number in range(Options.first, Last + 1):
        Start = time.monotonic()
        File = Source if Pdf else Files[Number - 1]
        Key = {"version": 1, "page": Number, "source": File.name,
               "sha256": Digest if Pdf else Fingerprint(File), "model": f"PP-OCRv6_{Options.model}"}
        Record = Output / f"page-{Number:04}.json"
        Data = json.loads(Record.read_text(encoding="utf-8")) if Record.exists() else {}
        Cached = Data.get("input") == Key
        if not Cached:
            if psutil.virtual_memory().available < 4 * 1024**3:
                raise RuntimeError("Less than 4 GiB RAM available. Rerun later to resume.")
            print(f"Reading page {Number}...", flush=True)
            if Model is None:
                Model = LoadModel(Options.model)
            Embedded = ""
            with tempfile.TemporaryDirectory() as Work:
                if Pdf:
                    Pages = ("-f", str(Number), "-l", str(Number))
                    Embedded = Run("pdftotext", *Pages, "-layout", "-enc", "UTF-8", str(Source), "-").strip()
                    Prefix = Path(Work) / "page"
                    Run("pdftoppm", *Pages, "-singlefile", "-scale-to", str(LongEdgePx),
                        "-png", str(Source), str(Prefix))
                    File = Prefix.with_suffix(".png")
                Data = {"input": Key, "embedded_text": Embedded, **Recognize(Model, File)}
            Save(Record, json.dumps(Data, ensure_ascii=False, indent=2))
        Text = "\n".join(x["text"] for x in Data["lines"])
        if Data["embedded_text"]:
            Text += "\n\n[PDF text layer]\n" + Data["embedded_text"]
        Search = Record.with_suffix(".txt")
        Contents = f"[Page {Number} | {Key['model']}]\n{Text}\n"
        if not Search.exists() or Search.read_text(encoding="utf-8") != Contents:
            Save(Search, Contents)
        Status = "cached" if Cached else f"{time.monotonic() - Start:.1f}s"
        print(f"Page {Number}: {len(Data['lines'])} lines ({Status})", flush=True)
    if sys.platform == "win32":
        print(f"Peak working set: {Process.memory_info().peak_wset / 1024**2:.0f} MiB")


def Main() -> None:
    """Use the repository-local CPU environment without changing the caller's Python."""
    Parser = argparse.ArgumentParser(description=__doc__)
    Parser.add_argument("source", type=Path)
    Parser.add_argument("--first", type=int, default=1, help="First page, one-based")
    Parser.add_argument("--last", type=int, help="Last page, inclusive")
    Parser.add_argument("--model", choices=["small", "medium"], default="small")
    Options = Parser.parse_args()
    Python = Environment / ("Scripts/python.exe" if os.name == "nt" else "bin/python")
    if Python.exists() and Path(sys.prefix) != Environment:
        sys.exit(subprocess.call([str(Python), __file__, *sys.argv[1:]]))
    for Name in ("OMP_NUM_THREADS", "MKL_NUM_THREADS", "OPENBLAS_NUM_THREADS"):
        os.environ[Name] = "1"
    os.environ.setdefault("HF_HUB_DISABLE_XET", "1")
    Index(Options)


if __name__ == "__main__":
    try:
        Main()
    except KeyboardInterrupt:
        sys.exit(130)
    except (OSError, ValueError, RuntimeError, ImportError) as Error:
        sys.exit(f"OCR failed: {Error}")
