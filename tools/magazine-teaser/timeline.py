"""The clock every part of the teaser shares: shots, page turns and beats.

Blender (scene.py), the score (sound.py) and the final assembly (assemble.py) all read
their timings from here, so a page turn is seen and heard at the same moment.
120 beats a minute, so one beat is half a second.
"""
import numpy as np

FPS = 30
BEAT_SECONDS = 0.5

# name, start second, end second. Shots tile the film without gaps.
SHOTS = [
    ("glide", 0.0, 3.0),      # in from the spine side, across the cover
    ("edge", 3.0, 4.5),       # macro along the page edges
    ("hero", 4.5, 7.5),       # the magazine turns to face the viewer, then holds
    ("riffle", 7.5, 26.0),    # opens, runs through every page, shuts
    ("end", 26.0, 31.0),      # cover, wordmark and call to action
]
DURATION_SECONDS = SHOTS[-1][2]
FRAME_COUNT = round(DURATION_SECONDS * FPS)

# From here to the end of the hero shot nothing moves: the cover is square to the camera
# under its title. That frame is every video's cover picture on social media.
HOLD_SECONDS = 6.0
OPEN_SECONDS = 7.75
SHUT_SECONDS = 25.5


def magazine_size(page_aspect, page_count):
    """Width, height and thickness of the shut 3D magazine.

    A landscape magazine keeps a portrait one's cover area, so it still fits a 9:16 frame.
    """
    height = 2.76 if page_aspect <= 1 else (6.3 / page_aspect) ** 0.5
    leaves = page_count // 2
    return height * page_aspect, height, max(0.0011, 0.055 / leaves) * leaves


def smooth(x):
    """Ease in and out (smootherstep), clamped to 0..1."""
    x = np.clip(x, 0.0, 1.0)
    return x * x * x * (x * (x * 6 - 15) + 10)


def shot_at(frame):
    """Name of the shot that owns a film frame."""
    seconds = frame / FPS
    for name, start, end in SHOTS:
        if start - 1e-6 <= seconds < end - 1e-6:
            return name
    return SHOTS[-1][0]


def frame_range(name):
    """First and last film frame (inclusive) of a shot."""
    for shot, start, end in SHOTS:
        if shot == name:
            return round(start * FPS), round(end * FPS) - 1
    raise KeyError(name)


def feature_leaves(feature):
    """First and last leaf that turn away from a feature's (first page, last page)."""
    return feature[0] // 2, feature[1] // 2


def leaf_turns(leaf_count, features=()):
    """Start second and duration of each leaf's turn, front cover first, back cover last.

    The run flicks through the magazine, rests on the opening spread of each feature, turns
    that feature's pages slowly, then picks up again. A leaf's gap is how long the spread
    in front of it stays, counted from the turn before.
    """
    inner = leaf_count - 2
    i = np.arange(inner)
    gaps = 0.30 * np.exp(-i / 1.6) + 0.10 * np.exp(-(inner - 1 - i) / 1.5)
    durations = 0.44 + 0.28 * np.exp(-i / 2.5)
    fixed = np.zeros(inner, bool)
    for feature in features:
        opener, last = feature_leaves(feature)
        if not 2 <= opener <= last < leaf_count - 2:
            raise ValueError(f"Feature {feature} is too close to a cover")
        gaps[opener - 1:last] = 0.75
        gaps[opener - 1] = 1.35
        durations[opener - 2:last] = 0.66
        fixed[opener - 1:last] = True
    first, last_start = OPEN_SECONDS + 0.55, SHUT_SECONDS - 0.95
    gaps[0] = 0.0
    free = ~fixed
    free[0] = False
    race = (last_start - first - gaps.sum()) / free.sum()
    if race < 0.03:
        raise ValueError("The features leave too little time for the other pages; shorten one")
    gaps[free] += race
    starts = first + np.cumsum(gaps)
    starts = np.concatenate([[OPEN_SECONDS], starts, [SHUT_SECONDS - 0.72]])
    durations = np.concatenate([[0.95], durations, [0.72]])
    # A later leaf must never overtake an earlier one, or the paper would intersect.
    ends = np.maximum.accumulate(starts + durations)
    return starts, ends - starts


def feature_times(features, starts, durations):
    """When each feature is on show: from its opener landing to its last leaf leaving."""
    times = []
    for feature in features:
        opener, last = feature_leaves(feature)
        times.append((starts[opener - 1] + durations[opener - 1] * 0.45, starts[last] + durations[last] * 0.45))
    return times
