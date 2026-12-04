"""Turn a Quiver Arrow result into a mask-mode masthead SVG, and refuse it if it does not match its input.

  python scripts/finish_arrow_svg.py .local/quiver-logos/arrow-2.5/<sha>/raw.svg --input .local/logo-work/<slug>/arrow-input.png --out .local/logo-work/<slug>/arrow.svg

The input must be the arrow-input.png that scripts/trace_masthead.py wrote: black ink on white, nothing else.
The script keeps only plain filled paths, drops their fills so the site's mask paints them, fits the viewBox
to the rendered ink with 2 px of padding, and compares the result with the input. It refuses strokes, images,
gradients, references and light-filled shapes (all of which break or vanish in mask mode), and any result whose
shapes, counters or outline differ from the input: Arrow redraws rather than traces, so it can invent or drop
detail. It writes <out> and <out>-diff.png (red: ink only in the input, blue: ink only in the result).
"""

from __future__ import annotations

import argparse
import math
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

import cv2
import numpy as np

SvgNamespace = "http://www.w3.org/2000/svg"
EdgeToleranceFraction = 0.005
"""Disagreements this close to the input's outline (as a fraction of its width) are redrawing jitter."""

MaximumFarFraction = 0.002
"""Share of the input's ink that may disagree beyond the tolerance: an added mark, a lost serif or dot."""


def CountHoles(Binary: np.ndarray) -> tuple[int, int]:
	"""Counts ink components and the holes inside them in a 0/255 mask."""
	_, Hierarchy = cv2.findContours(Binary, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_SIMPLE)
	if Hierarchy is None:
		return 0, 0
	Parents = Hierarchy[0][:, 3]
	return int((Parents == -1).sum()), int((Parents != -1).sum())


def IsLight(Fill: str) -> bool:
	"""True for a fill colour lighter than mid-grey, which mask mode would wrongly paint as ink."""
	Fill = Fill.strip().lower()
	if Fill in ("white", "#fff"):
		return True
	Match = re.fullmatch(r"#([0-9a-f]{6})", Fill)
	if Match:
		R, G, B = (int(Match.group(1)[i:i + 2], 16) for i in (0, 2, 4))
		return 0.299 * R + 0.587 * G + 0.114 * B > 128
	return False


def RenderAlpha(SvgPath: Path, Density: int) -> np.ndarray:
	"""Renders an SVG through ImageMagick and returns its alpha channel as 0/255."""
	Png = SvgPath.with_suffix(".render.png")
	subprocess.run(["magick", "-background", "none", "-density", str(Density), str(SvgPath), str(Png)], check=True)
	Alpha = cv2.imread(str(Png), cv2.IMREAD_UNCHANGED)[:, :, 3]
	return (Alpha > 127).astype(np.uint8) * 255


def Main() -> int:
	"""Cleans the Arrow SVG, writes the candidate and a diff image, and exits non-zero on any refusal."""
	Parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
	Parser.add_argument("Raw", type=Path, help="raw.svg saved by scripts/vectorize-logo-with-quiver.ps1")
	Parser.add_argument("--input", type=Path, required=True, help="the arrow-input.png that was sent")
	Parser.add_argument("--out", type=Path, required=True, help="where to write the finished SVG")
	Args = Parser.parse_args()

	ET.register_namespace("", SvgNamespace)
	Root = ET.fromstring(Args.Raw.read_bytes())
	Problems: list[str] = []
	Kept: list[ET.Element] = []
	for Element in Root.iter():
		Tag = Element.tag.split("}")[-1]
		if Element is Root:
			continue
		if Tag != "path":
			if Tag in ("rect",) and IsLight(Element.get("fill", "#000")):
				continue  # a paper-coloured background
			Problems.append(f"<{Tag}> is not a plain path; mask mode cannot use it.")
			continue
		Fill = Element.get("fill", "#000")
		if Element.get("stroke") not in (None, "none") or "stroke" in Element.get("style", ""):
			Problems.append("A path is stroked; mask mode paints fills only. The input probably was not a clean mask.")
		if Element.get("transform") or "url(" in Fill:
			Problems.append("A path has a transform or a paint reference; finish it by hand under section 2.")
		if IsLight(Fill):
			Problems.append(f"A path is filled {Fill}; mask mode would paint it as ink. The input probably was not a clean mask.")
		Kept.append(Element)
	if not Kept:
		Problems.append("No paths found.")
	if Problems:
		print("\n".join(sorted(set(Problems))), file=sys.stderr)
		return 1

	MinX, MinY, ViewWidth, ViewHeight = map(float, Root.get("viewBox").replace(",", " ").split())
	Out = ET.Element(f"{{{SvgNamespace}}}svg")
	for Element in Kept:
		Path_ = ET.SubElement(Out, f"{{{SvgNamespace}}}path", {"d": Element.get("d")})
		if Element.get("fill-rule"):
			Path_.set("fill-rule", Element.get("fill-rule"))
	Out.set("viewBox", f"{MinX} {MinY} {ViewWidth} {ViewHeight}")
	Out.set("width", str(ViewWidth))
	Out.set("height", str(ViewHeight))
	ET.ElementTree(Out).write(Args.out, encoding="utf-8")

	# Fit the viewBox to the rendered ink plus 2 units of padding.
	Density = 96 * 8
	Probe = RenderAlpha(Args.out, Density)
	Ys, Xs = np.nonzero(Probe)
	X0 = math.floor(MinX + Xs.min() * ViewWidth / Probe.shape[1]) - 2
	Y0 = math.floor(MinY + Ys.min() * ViewHeight / Probe.shape[0]) - 2
	X1 = math.ceil(MinX + (Xs.max() + 1) * ViewWidth / Probe.shape[1]) + 2
	Y1 = math.ceil(MinY + (Ys.max() + 1) * ViewHeight / Probe.shape[0]) + 2
	Width, Height = X1 - X0, Y1 - Y0
	Out.set("viewBox", f"{X0} {Y0} {Width} {Height}")
	Out.set("width", str(Width))
	Out.set("height", str(Height))
	Out.set("preserveAspectRatio", "xMidYMid meet")
	Out.set("fill", "currentColor")
	ET.indent(Out)
	Text = ET.tostring(Out, encoding="unicode") + "\n"
	ET.fromstring(Text)
	Args.out.write_text(Text, encoding="utf-8")

	Result = RenderAlpha(Args.out, max(96, round(96 * 2400 / Width)))
	if any((Line > 0).any() for Line in (Result[0], Result[-1], Result[:, 0], Result[:, -1])):
		Problems.append("The finished SVG touches its canvas edge.")
	# Arrow redraws the input at a slightly different scale and position, so place the result on the input's
	# ink box and refine that with an affine registration before comparing pixel by pixel.
	Input = cv2.imread(str(Args.input), cv2.IMREAD_GRAYSCALE)
	InputInk = (Input < 128).astype(np.uint8) * 255
	InputHeight, InputWidth = InputInk.shape
	Ys, Xs = np.nonzero(InputInk)
	BoxX, BoxY, BoxW, BoxH = int(Xs.min()), int(Ys.min()), int(Xs.max() - Xs.min() + 1), int(Ys.max() - Ys.min() + 1)
	Ys, Xs = np.nonzero(Result)
	Fitted = cv2.resize(Result[Ys.min():Ys.max() + 1, Xs.min():Xs.max() + 1], (BoxW, BoxH), interpolation=cv2.INTER_AREA)
	Placed = np.zeros_like(InputInk)
	Placed[BoxY:BoxY + BoxH, BoxX:BoxX + BoxW] = Fitted
	Warp = np.eye(2, 3, dtype=np.float32)
	try:
		_, Warp = cv2.findTransformECC(cv2.GaussianBlur(InputInk, (0, 0), 3).astype(np.float32),
			cv2.GaussianBlur(Placed, (0, 0), 3).astype(np.float32), Warp, cv2.MOTION_AFFINE,
			(cv2.TERM_CRITERIA_EPS | cv2.TERM_CRITERIA_COUNT, 200, 1e-6), None, 5)
	except cv2.error:
		Problems.append("The result could not be registered to the input; they differ too much to compare.")
	Placed = cv2.warpAffine(Placed, Warp, (InputWidth, InputHeight), flags=cv2.INTER_LINEAR + cv2.WARP_INVERSE_MAP)
	Placed = (Placed > 127).astype(np.uint8) * 255
	A, B = InputInk, Placed
	Overlap = float(np.logical_and(A, B).sum() / max(np.logical_or(A, B).sum(), 1))
	InputCounts, ResultCounts = CountHoles(A), CountHoles(B)
	Count, _, Stats, Centres = cv2.connectedComponentsWithStats(B, connectivity=8)
	InputLabels = cv2.connectedComponents(A, connectivity=8)[1]
	for i in range(1, Count):
		X, Y = (int(v) for v in Centres[i])
		Area = int(Stats[i, cv2.CC_STAT_AREA])
		if not InputLabels[Stats[i, 1]:Stats[i, 1] + Stats[i, 3], Stats[i, 0]:Stats[i, 0] + Stats[i, 2]].any():
			print(f"Result shape of {Area} px at input ({X}, {Y}) has no ink under it in the input.")
	Diff = np.full((InputHeight, InputWidth, 3), 255, np.uint8)
	Diff[(A > 0) & (B > 0)] = (160, 160, 160)
	Diff[(A > 0) & (B == 0)] = (0, 0, 230)
	Diff[(A == 0) & (B > 0)] = (230, 90, 0)
	DiffPath = Args.out.with_name(Args.out.stem + "-diff.png")
	cv2.imwrite(str(DiffPath), Diff)
	print(f"viewBox {X0} {Y0} {Width} {Height}; overlap {Overlap:.3f}; "
		f"shapes/counters input {InputCounts}, result {ResultCounts}; diff {DiffPath}")
	Tolerance = max(4.0, InputWidth * EdgeToleranceFraction)
	Outline = cv2.Canny(A, 100, 200)
	FromOutline = cv2.distanceTransform(255 - Outline, cv2.DIST_L2, 5)
	Far = ((A > 0) != (B > 0)) & (FromOutline > Tolerance)
	FarFraction = float(Far.sum() / max((A > 0).sum(), 1))
	Diff[Far] = (0, 0, 0)
	cv2.imwrite(str(DiffPath), Diff)
	print(f"ink differing by more than {Tolerance:.0f} px: {FarFraction:.4f} of the input's ink (black in the diff)")
	if FarFraction > MaximumFarFraction:
		Problems.append(f"{FarFraction:.4f} of the ink differs by more than {Tolerance:.0f} px; Arrow has added or dropped detail. Look at the black areas in the diff.")
	if InputCounts[1] != ResultCounts[1]:
		Problems.append("The result has a different number of counters; look at the diff for a filled or invented hole.")
	if InputCounts[0] != ResultCounts[0]:
		print("Shape counts differ: check the diff for a lost dot or added mark (letters that touch in one and not the other also do this).")
	if Problems:
		print("\n".join(Problems), file=sys.stderr)
		return 1
	return 0


if __name__ == "__main__":
	raise SystemExit(Main())
