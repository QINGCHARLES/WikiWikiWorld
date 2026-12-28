"""Turn a masthead on a cover scan into a mask-mode SVG and a clean Arrow input, with the checks built in.

Every refusal below matches a fault that reached the live site when an agent wrote its own trace script:
letters sliced flat by a tight crop, i-dots removed as specks, small counters filled solid, and wavy edges
from a 300 px wide masthead. See doc/magazine-logo-workflow.md, section 4.

  python scripts/trace_masthead.py SCAN.png --crop X Y W H --ink red --out .local/logo-work/popular-mechanics-1937

The crop is in scan pixels and must leave clear paper round the whole masthead. Remove neighbouring ink
(cover lines, photos, rules) with --erase rectangles in scan pixels, never by cropping into the letters.
The output folder receives:

  mask.png         the cleaned mask at scan resolution (white ink on black)
  arrow-input.png  black ink on white, padded and upscaled, for scripts/vectorize-logo-with-quiver.ps1
  trace.svg        a local OpenCV trace that meets the mask-mode SVG contract
  compare.png      the scan crop above the render of trace.svg at the same width
  zoom.png         the smallest letter parts at 4x, scan above render, to check dots and counters
  boxes.png        the scan crop with --erase boxes drawn over it to spot clipped letters or serifs
  report.json      the measurements below
"""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

import cv2
import numpy as np

MinMastheadWidthPx = 600
"""Narrower mastheads in the scan cannot show their counters, dots and serifs; find a larger scan or use text."""

ArrowLongSidePx = 2048
"""Long side of arrow-input.png; Quiver accepts up to 4096 px."""


def ParseArguments() -> argparse.Namespace:
	"""Reads the command line; see the module docstring for the workflow it serves."""
	Parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
	Parser.add_argument("Scan", type=Path, help="the full cover scan, never an on-site 500 px cover upload")
	Parser.add_argument("--crop", nargs=4, type=int, required=True, metavar=("X", "Y", "W", "H"),
		help="masthead box in scan pixels, with clear paper on every side")
	Parser.add_argument("--ink", required=True,
		help="dark, light, red, blue, green, yellow, or color:#RRGGBB[:TOLERANCE] (default tolerance 90)")
	Parser.add_argument("--erase", nargs=4, type=int, action="append", default=[], metavar=("X", "Y", "W", "H"),
		help="scan-pixel box whose ink is not part of the masthead (repeatable)")
	Parser.add_argument("--threshold", type=int, default=128, help="ink strength cut-off, 0-255 (raise it if the trace is too heavy)")
	Parser.add_argument("--blur", type=float, default=None, help="Gaussian sigma in scan pixels before thresholding (default scales with the masthead)")
	Parser.add_argument("--allow-small", action="store_true",
		help="trace a masthead narrower than 600 px anyway: only for a clean official logo file, never a cover scan")
	Parser.add_argument("--out", type=Path, required=True, help="output folder, e.g. .local/logo-work/<file-slug>")
	return Parser.parse_args()


def InkStrength(Image: np.ndarray, Ink: str) -> np.ndarray:
	"""Returns 0-255 ink strength per pixel for one of the named recipes or a target colour."""
	B, G, R = [Image[:, :, i].astype(np.float32) for i in range(3)]
	Gray = 0.114 * B + 0.587 * G + 0.299 * R
	if Ink == "dark":
		Strength = 255 - Gray
	elif Ink == "light":
		Strength = Gray
	elif Ink == "red":
		Strength = R - np.maximum(G, B)
	elif Ink == "blue":
		Strength = B - np.maximum(R, G * 0.6)
	elif Ink == "green":
		Strength = G - np.maximum(R, B)
	elif Ink == "yellow":
		Strength = (R + G) / 2 - B
	elif Ink.startswith("color:#"):
		Parts = Ink.split(":")
		Hex = Parts[1].lstrip("#")
		Tolerance = float(Parts[2]) if len(Parts) > 2 else 90.0
		Target = [int(Hex[i:i + 2], 16) for i in (0, 2, 4)]
		Distance = np.sqrt((R - Target[0]) ** 2 + (G - Target[1]) ** 2 + (B - Target[2]) ** 2)
		Strength = 255 * (1 - Distance / Tolerance)
	else:
		raise SystemExit(f"Unknown --ink {Ink!r}.")
	if Ink in ("red", "blue", "green", "yellow"):
		# Stretch so that solid ink reaches full strength whatever its saturation.
		Peak = float(np.percentile(Strength, 99.5))
		Strength = Strength * (255.0 / max(Peak, 1.0))
	return np.clip(Strength, 0, 255).astype(np.uint8)


def CountHoles(Binary: np.ndarray) -> tuple[int, int]:
	"""Counts ink components and the holes inside them (letter counters) in a 0/255 mask."""
	Contours, Hierarchy = cv2.findContours(Binary, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_SIMPLE)
	if Hierarchy is None:
		return 0, 0
	Parents = Hierarchy[0][:, 3]
	return int((Parents == -1).sum()), int((Parents != -1).sum())


def TouchesEdge(Binary: np.ndarray) -> list[str]:
	"""Names the sides of the mask whose outermost pixel row or column carries ink."""
	Sides = {"top": Binary[0, :], "bottom": Binary[-1, :], "left": Binary[:, 0], "right": Binary[:, -1]}
	return [Name for Name, Line in Sides.items() if (Line > 0).any()]


def MaskToSvg(Binary: np.ndarray, Scale: float, Epsilon: float) -> str:
	"""Traces every contour of a padded 0/255 mask into one even-odd path, in units of scan pixels times Scale."""
	Height, Width = Binary.shape
	Contours, _ = cv2.findContours(Binary, cv2.RETR_LIST, cv2.CHAIN_APPROX_NONE)
	Parts: list[str] = []
	for Contour in Contours:
		Points = cv2.approxPolyDP(Contour, Epsilon, True).reshape(-1, 2)
		if len(Points) < 3:
			continue
		Parts.append("M" + "L".join(f"{x / Scale:.1f} {y / Scale:.1f}" for x, y in Points) + "Z")
	W, H = round(Width / Scale), round(Height / Scale)
	return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" '
		f'preserveAspectRatio="xMidYMid meet" fill="currentColor">\n'
		f'  <path fill-rule="evenodd" d="{"".join(Parts)}"/>\n</svg>\n')


def RenderAlpha(SvgPath: Path, PngPath: Path, WidthPx: int) -> np.ndarray:
	"""Renders an SVG with ImageMagick at a given width and returns its alpha channel."""
	subprocess.run(["magick", "-background", "none", "-density", "300", str(SvgPath), "-resize", f"{WidthPx}x", str(PngPath)], check=True)
	return cv2.imread(str(PngPath), cv2.IMREAD_UNCHANGED)[:, :, 3]


def Main() -> int:
	"""Runs the crop, mask, checks and trace, writing the outputs and exiting non-zero on a refusal."""
	Args = ParseArguments()
	Scan = cv2.imread(str(Args.Scan), cv2.IMREAD_COLOR)
	if Scan is None:
		raise SystemExit(f"Cannot read {Args.Scan}.")
	X, Y, W, H = Args.crop
	if X < 0 or Y < 0 or X + W > Scan.shape[1] or Y + H > Scan.shape[0]:
		raise SystemExit(f"--crop lies outside the {Scan.shape[1]}x{Scan.shape[0]} scan.")
	Crop = Scan[Y:Y + H, X:X + W].copy()
	Strength = InkStrength(Crop, Args.ink)
	Warnings: list[str] = []
	PreEraseInk = (Strength > Args.threshold)
	for EX, EY, EW, EH in Args.erase:
		X0, Y0 = max(EX - X, 0), max(EY - Y, 0)
		X1, Y1 = min(EX - X + EW, W), min(EY - Y + EH, H)
		if X0 >= X1 or Y0 >= Y1:
			continue
		TouchingSides: list[str] = []
		if Y0 > 0 and PreEraseInk[Y0 - 1, X0:X1].any():
			TouchingSides.append("top")
		if Y1 < H and PreEraseInk[Y1, X0:X1].any():
			TouchingSides.append("bottom")
		if X0 > 0 and PreEraseInk[Y0:Y1, X0 - 1].any():
			TouchingSides.append("left")
		if X1 < W and PreEraseInk[Y0:Y1, X1].any():
			TouchingSides.append("right")
		if TouchingSides:
			Warnings.append(f"--erase {[EX, EY, EW, EH]} touches ink on its {', '.join(TouchingSides)} edge: "
				"inspect boxes.png to confirm no letter, serif or descender was clipped.")
		Strength[Y0:Y1, X0:X1] = 0

	Problems: list[str] = []
	Rough = (Strength > Args.threshold).astype(np.uint8) * 255
	Ys, Xs = np.nonzero(Rough)
	if len(Xs) == 0:
		raise SystemExit("No ink found: check --ink, --threshold and --crop.")
	InkWidth = int(Xs.max() - Xs.min() + 1)
	Blur = Args.blur if Args.blur is not None else max(0.6, InkWidth / 2500)
	Smooth = cv2.GaussianBlur(Strength, (0, 0), Blur)
	Binary = (Smooth > Args.threshold).astype(np.uint8) * 255

	Edges = TouchesEdge(Binary)
	if Edges:
		Problems.append(f"Ink touches the crop's {', '.join(Edges)} edge: the crop cuts a letter or holds neighbouring ink. "
			"Widen --crop, and --erase anything that is not the masthead.")

	# Remove print specks, but never anything the size of an i-dot or full stop.
	Count, Labels, Stats, _ = cv2.connectedComponentsWithStats(Binary, connectivity=8)
	Areas = Stats[1:, cv2.CC_STAT_AREA]
	MedianArea = float(np.median(Areas)) if len(Areas) else 0.0
	MinArea = max(4, int(MedianArea * 0.002))
	Keep = np.zeros(Count, bool)
	Keep[1:] = Areas >= MinArea
	Removed = sorted(int(a) for a in Areas[Areas < MinArea])
	Binary = np.where(Keep[Labels], 255, 0).astype(np.uint8)
	# Fill only pinholes far smaller than any counter.
	Inverse = 255 - Binary
	HoleCount, HoleLabels, HoleStats, _ = cv2.connectedComponentsWithStats(Inverse, connectivity=4)
	for i in range(1, HoleCount):
		Left, Top, HW, HH, Area = HoleStats[i]
		Inside = Left > 0 and Top > 0 and Left + HW < Binary.shape[1] and Top + HH < Binary.shape[0]
		if Inside and Area < MinArea:
			Binary[HoleLabels == i] = 255

	Ys, Xs = np.nonzero(Binary)
	InkWidth = int(Xs.max() - Xs.min() + 1)
	if InkWidth < MinMastheadWidthPx and not Args.allow_small:
		Problems.append(f"The masthead is {InkWidth} px wide in this scan; the minimum is {MinMastheadWidthPx}. "
			"Find a larger scan of a cover with this masthead, or use the publication name as text.")
	Components, Holes = CountHoles(Binary)

	Args.out.mkdir(parents=True, exist_ok=True)
	cv2.imwrite(str(Args.out / "mask.png"), Binary)

	# boxes.png: draw every --erase box over the scan crop so overlaps with stems or serifs are obvious.
	BoxesView = Crop.copy()
	Overlay = BoxesView.copy()
	for EX, EY, EW, EH in Args.erase:
		X0, Y0 = max(EX - X, 0), max(EY - Y, 0)
		X1, Y1 = min(EX - X + EW, W), min(EY - Y + EH, H)
		if X0 < X1 and Y0 < Y1:
			cv2.rectangle(Overlay, (X0, Y0), (X1 - 1, Y1 - 1), (224, 0, 122), -1)
	BoxesView = cv2.addWeighted(Overlay, 0.25, BoxesView, 0.75, 0)
	for EX, EY, EW, EH in Args.erase:
		X0, Y0 = max(EX - X, 0), max(EY - Y, 0)
		X1, Y1 = min(EX - X + EW, W), min(EY - Y + EH, H)
		if X0 < X1 and Y0 < Y1:
			cv2.rectangle(BoxesView, (X0, Y0), (X1 - 1, Y1 - 1), (224, 0, 122), 2)
	cv2.imwrite(str(Args.out / "boxes.png"), BoxesView)

	# Arrow input: the ink only, black on white, with 6% margin, upscaled and re-thresholded for clean edges.
	Bounds = (int(Xs.min()), int(Ys.min()), int(Xs.max()) + 1, int(Ys.max()) + 1)
	Ink = Binary[Bounds[1]:Bounds[3], Bounds[0]:Bounds[2]]
	Margin = max(8, round(max(Ink.shape) * 0.06))
	Padded = cv2.copyMakeBorder(Ink, Margin, Margin, Margin, Margin, cv2.BORDER_CONSTANT, value=0)
	Scale = min(ArrowLongSidePx / max(Padded.shape), 4096 / max(Padded.shape))
	Up = cv2.resize(Padded, None, fx=Scale, fy=Scale, interpolation=cv2.INTER_CUBIC)
	Up = cv2.GaussianBlur(Up, (0, 0), max(Scale * 0.45, 0.5))
	Up = (Up > 127).astype(np.uint8) * 255
	cv2.imwrite(str(Args.out / "arrow-input.png"), 255 - Up)

	# Local trace from the same upscaled mask, in units of scan pixels plus a 2 px border.
	TracePad = round(2 * Scale)
	Trim = Margin * Scale - TracePad
	TraceMask = Up[int(Trim):Up.shape[0] - int(Trim), int(Trim):Up.shape[1] - int(Trim)]
	SvgText = MaskToSvg(TraceMask, Scale, Epsilon=max(0.5, Scale * 0.35))
	ET.fromstring(SvgText)
	SvgPath = Args.out / "trace.svg"
	SvgPath.write_text(SvgText, encoding="utf-8")

	# Checks on the trace as a browser would draw it.
	RenderWidth = TraceMask.shape[1]
	Alpha = RenderAlpha(SvgPath, Args.out / "trace-render.png", RenderWidth)
	Rendered = (Alpha > 127).astype(np.uint8) * 255
	TraceComponents, TraceHoles = CountHoles(Rendered)
	if TouchesEdge(Rendered):
		Problems.append("The rendered trace touches its own canvas edge.")
	if (TraceComponents, TraceHoles) != (Components, Holes):
		Problems.append(f"The trace has {TraceComponents} shapes and {TraceHoles} counters; the mask has {Components} and {Holes}. "
			"A dot, small letter or counter was lost or merged.")

	# compare.png: the scan crop above the trace at the same width.
	SourceView = cv2.resize(Crop[Bounds[1]:Bounds[3], Bounds[0]:Bounds[2]], (1200, round(1200 * Ink.shape[0] / Ink.shape[1])), interpolation=cv2.INTER_AREA)
	RenderView = cv2.resize(255 - Rendered[TracePad:Rendered.shape[0] - TracePad, TracePad:Rendered.shape[1] - TracePad], (1200, SourceView.shape[0]), interpolation=cv2.INTER_AREA)
	Strip = np.full((8, 1200, 3), (122, 0, 224), np.uint8)
	cv2.imwrite(str(Args.out / "compare.png"), np.vstack([SourceView, Strip, cv2.cvtColor(RenderView, cv2.COLOR_GRAY2BGR)]))

	# zoom.png: the four smallest shapes and counters at 4x, scan above trace.
	Tiles: list[np.ndarray] = []
	Small = sorted(range(1, Count), key=lambda i: Stats[i, cv2.CC_STAT_AREA])
	Small = [i for i in Small if Keep[i]][:4]
	for i in Small:
		Left, Top, CW, CH = (int(v) for v in Stats[i, :4])
		Pad = max(CW, CH)
		L0, T0 = max(Left - Pad, 0), max(Top - Pad, 0)
		L1, T1 = min(Left + CW + Pad, Binary.shape[1]), min(Top + CH + Pad, Binary.shape[0])
		Source = cv2.resize(Crop[T0:T1, L0:L1], None, fx=4, fy=4, interpolation=cv2.INTER_NEAREST)
		RT0, RL0 = round(T0 * Scale - Trim), round(L0 * Scale - Trim)
		RT1, RL1 = round(T1 * Scale - Trim), round(L1 * Scale - Trim)
		Part = Rendered[max(RT0, 0):max(RT1, 1), max(RL0, 0):max(RL1, 1)]
		Part = cv2.resize(255 - Part, (Source.shape[1], Source.shape[0]), interpolation=cv2.INTER_AREA)
		Tile = np.vstack([Source, np.full((4, Source.shape[1], 3), (122, 0, 224), np.uint8), cv2.cvtColor(Part, cv2.COLOR_GRAY2BGR)])
		if Tile.shape[0] > 700:
			Tile = cv2.resize(Tile, None, fx=700 / Tile.shape[0], fy=700 / Tile.shape[0], interpolation=cv2.INTER_AREA)
		Tiles.append(Tile)
	if Tiles:
		TileHeight = max(t.shape[0] for t in Tiles)
		Tiles = [cv2.copyMakeBorder(t, 0, TileHeight - t.shape[0], 0, 12, cv2.BORDER_CONSTANT, value=(255, 255, 255)) for t in Tiles]
		cv2.imwrite(str(Args.out / "zoom.png"), np.hstack(Tiles))

	Report = {
		"scan": str(Args.Scan), "scan_size": [Scan.shape[1], Scan.shape[0]], "crop": Args.crop, "ink": Args.ink,
		"erase": Args.erase, "threshold": Args.threshold, "blur_sigma": round(Blur, 2),
		"masthead_width_px": InkWidth, "shapes": Components, "counters": Holes,
		"trace_shapes": TraceComponents, "trace_counters": TraceHoles,
		"specks_removed": len(Removed), "largest_speck_removed_px": Removed[-1] if Removed else 0,
		"svg_size": SvgText.split('"')[3:6:2], "warnings": Warnings, "problems": Problems,
	}
	(Args.out / "report.json").write_text(json.dumps(Report, indent=1), encoding="utf-8")
	print(json.dumps(Report, indent=1))
	if Problems:
		print("\nREFUSED: fix the problems above before using trace.svg or arrow-input.png.", file=sys.stderr)
		return 1
	LookAt = f"{Args.out / 'boxes.png'}, {Args.out / 'compare.png'} and {Args.out / 'zoom.png'}" if Args.erase else f"{Args.out / 'compare.png'} and {Args.out / 'zoom.png'}"
	print(f"\nNow look at {LookAt} before going further.")
	return 0


if __name__ == "__main__":
	raise SystemExit(Main())
