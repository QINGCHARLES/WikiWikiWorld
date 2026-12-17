# Search a magazine with PaddleOCR

Run from the repository root. Start with a few pages to check the results and timing.

```powershell
python scripts/ocr_issue.py "D:\Issues\Winter.pdf" --first 2 --last 5
python scripts/ocr_issue.py "D:\Issues\Winter.pdf" --first 3 --last 3 --model medium
python scripts/ocr_issue.py "D:\Issues\Winter scans"
```

Omitting both bounds processes the whole issue. The range includes both ends and
counts from 1 in PDF order, regardless of the printed page labels. A folder uses
numeric filename order (page2 before page10), one image per file, with no recursion.
Supported extensions are JPG, JPEG, PNG, WebP, BMP, TIF and TIFF. Split multi-frame
files first. Keep crops and alternate scans outside the input folder.

The command prints its output directory under `.local/issue-ocr/`. Search the
`page-*.txt` files there. Each starts with Paddle's reading, followed by a separately
labelled PDF text layer when present. Even a garbled text layer can be nonempty,
so every selected page gets OCR. Each JSON file includes the source, page number,
model, confidence scores and line polygons in pixels relative to the recorded
image dimensions (long edge up to 2,000 pixels).

Use the text to find passages. Check credits, quotations, column order, printed
page numbers and caption associations on the original pages. Neither model
reconstructs magazine layout. For sideways or very small type, rotate or crop
the original and process that image in a separate folder.

Press Ctrl+C to interrupt and repeat the command to resume. Completed JSON
records are reused. Changing the PDF, scan filename sequence or model selects
a separate directory. Replacing a scan in place refreshes that page when next
selected. After edits, rerun the whole range you plan to search.

## Local setup on Windows

Use Python 3.12 and Poppler (`pdfinfo`, `pdftoppm`, `pdftotext` on PATH for PDFs).
Run these once per checkout if the environment is missing.

```powershell
uv venv --python 3.12 .local/ocr-venv
uv pip install --python .local/ocr-venv/Scripts/python.exe paddlepaddle==3.3.1 paddleocr==3.8.0
```

The script finds that environment automatically. Paddle downloads the selected
model on first use to `%USERPROFILE%\.paddlex\official_models`. Recognition runs
locally. PP-OCRv6 Small is the default. Try Medium on individual difficult pages.
On Windows each run uses below-normal priority, at most two logical processors
and no GPU. Run one issue at a time. The script checks for 4 GiB of available
RAM before each uncached page. This check is not a hard memory limit.

With PaddlePaddle 3.3.1 on the Windows Xeon workstation, oneDNN failed on the
PP-OCRv6 detector with `ConvertPirAttribute2RuntimeAttribute`. Keep it disabled
until both sizes can read a representative page with acceleration enabled.
