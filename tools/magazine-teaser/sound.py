"""Composes the teaser's score and sound effects with numpy, so there is nothing to license.

An issue can add its own recordings, such as engines for a car magazine, from a cue file.
Every page turn, cut and the closing thud take their time from timeline.py.
"""
import json
import subprocess
import wave

import numpy as np

import timeline as tl

RATE = 48000


def band(signal, low, high, slope=2.0):
    """Zero-phase band-pass with soft edges."""
    spectrum = np.fft.rfft(signal)
    f = np.fft.rfftfreq(len(signal), 1 / RATE) + 1e-6
    shape = 1 / (1 + (low / f) ** (2 * slope)) / (1 + (f / high) ** (2 * slope))
    return np.fft.irfft(spectrum * shape, len(signal))


class Mix:
    """Stereo buffer with a separate send to the reverb."""

    def __init__(self, seconds):
        self.n = int(seconds * RATE)
        self.dry = np.zeros((2, self.n))
        self.wet = np.zeros((2, self.n))

    def add(self, sound, at, gain=1.0, pan=0.0, send=0.0):
        """Places a mono sound; pan runs -1 (left) to 1 (right), or is an array."""
        i = int(at * RATE)
        if i < 0:
            sound, i = sound[-i:], 0
        sound = sound[: max(0, self.n - i)]
        angle = (np.broadcast_to(pan, (np.size(pan),))[: len(sound)] + 1) * np.pi / 4
        pair = np.stack([np.cos(angle) * sound, np.sin(angle) * sound]) * gain
        self.dry[:, i:i + len(sound)] += pair
        self.wet[:, i:i + len(sound)] += pair * send


def tone(freq, seconds, attack, decay, partials=((1, 1.0),), detune=0.0):
    """Additive note with a soft attack and an exponential decay."""
    t = np.arange(int(seconds * RATE)) / RATE
    out = sum(a * np.sin(2 * np.pi * freq * m * (1 + detune * m) * t + m) * np.exp(-t * (m - 1) * 1.2 / decay) for m, a in partials)
    fade = np.minimum(1, (seconds - t) / 0.05)
    return out * np.minimum(1, t / attack) * np.exp(-t / decay) * fade


def pad(freqs, seconds, attack, release, rng):
    """Wide, slowly moving chord."""
    t = np.arange(int(seconds * RATE)) / RATE
    env = np.minimum(1, t / attack) * np.clip((seconds - t) / release, 0, 1)
    sides = []
    for _ in range(2):
        v = np.zeros_like(t)
        for f in freqs:
            for cents in (-6, 0, 7):
                g = f * 2 ** (cents / 1200)
                p = rng.random() * 6.28
                for m, a in ((1, 1), (2, .35), (3, .16), (4, .07)):
                    v += a * np.sin(2 * np.pi * g * m * t + p * m)
        sides.append(v * env / len(freqs) / 3)
    return sides


def whoosh(seconds, peak, low, high, rng):
    """Air that swells to its peak (0..1 of the length) and falls away."""
    n = int(seconds * RATE)
    x = np.linspace(0, 1, n)
    env = np.where(x < peak, (x / peak) ** 3, np.clip((1 - x) / (1 - peak), 0, 1) ** 2)
    return band(rng.standard_normal(n), low, high) * env


def recordings(cue_file):
    """Yields (start second, stereo samples) for each cue, levelled and faded.

    The file holds {"cues": [{"file", "from_s", "to_s", "at_s", "level", "presence_db", "limit", "fade_in_s", "fade_out_s"}]}.
    Files are looked up beside it. Level is the loudness (RMS) of the cue's loudest quarter
    second; the score itself sits near 0.1. Limit softly caps the peaks of sharp sounds such as clicks.
    """
    for cue in json.loads(cue_file.read_text(encoding="utf-8"))["cues"]:
        raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(cue_file.parent / cue["file"]), "-ss", str(cue["from_s"]), "-to", str(cue["to_s"]),
                              "-f", "f32le", "-ac", "2", "-ar", str(RATE), "-"], check=True, capture_output=True).stdout
        sound = np.stack([band(side, 60, 14000) for side in np.frombuffer(raw, np.float32).reshape(-1, 2).T.astype(float)])
        # Phones play almost nothing below 300 Hz, so a deep engine needs its rasp lifted to be heard.
        sound += (10 ** (cue.get("presence_db", 0) / 20) - 1) * np.stack([band(side, 400, 7000, 1.0) for side in sound])
        window = min(RATE // 4, sound.shape[1])
        total = np.insert(np.cumsum((sound ** 2).mean(axis=0)), 0, 0)
        power = (total[window:] - total[:-window]) / window
        t = np.arange(sound.shape[1]) / RATE
        fade = np.clip(t / cue.get("fade_in_s", 0.1), 0, 1) * np.clip((t[-1] - t) / cue.get("fade_out_s", 0.4), 0, 1)
        sound *= np.sin(fade * np.pi / 2) * cue["level"] / np.sqrt(power.max())
        if "limit" in cue:
            sound = cue["limit"] * np.tanh(sound / cue["limit"])
        yield cue["at_s"], sound


def compose(leaf_count, features, path, cue_file=None):
    """Writes the finished 48 kHz stereo WAV, with an issue's own recordings mixed in if it has any."""
    rng = np.random.default_rng(11)
    mix = Mix(tl.DURATION_SECONDS)
    beat = tl.BEAT_SECONDS
    cuts = {name: start for name, start, _ in tl.SHOTS}

    def hz(note):
        return 440 * 2 ** ((note - 69) / 12)

    # Harmony: F major 9 colour, D minor, B flat; home to F on the wordmark.
    chords = [(0.0, 3.2, (41, 53, 60, 64, 67)), (3.0, cuts["riffle"] - 2.8, (38, 53, 57, 60, 64)),
              (cuts["end"], tl.DURATION_SECONDS - cuts["end"], (41, 53, 60, 64, 69))]
    turn = ((46, 53, 57, 62, 65), (48, 55, 58, 64, 67), (50, 57, 60, 65, 69), (43, 55, 58, 62, 65))
    at, i = cuts["riffle"], 0
    while at < tl.SHUT_SECONDS - 0.5:
        length = min(3.0, tl.SHUT_SECONDS - at)
        chords.insert(-1, (at, length + 0.1, turn[i % 4]))
        at, i = at + length, i + 1
    for start, length, notes in chords:
        left, right = pad([hz(n) for n in notes[1:]], length, 0.5 if start else 0.12, 0.6 if start < cuts["end"] else 2.6, rng)
        mix.add(band(left, 90, 2600), start, 0.17, -0.8, 0.5)
        mix.add(band(right, 90, 2600), start, 0.17, 0.8, 0.5)
        mix.add(tone(hz(notes[0]), length, 0.03, 2.2, ((1, 1), (2, .3), (3, .1))), start, 0.24)

    # A muted pluck in eighths; it doubles to sixteenths while the pages race.
    pluck = ((1, 1), (2, .5), (3, .22), (4, .1), (6, .05))
    time, step = 0.0, 0
    starts, durations = tl.leaf_turns(leaf_count, features)
    shown = tl.feature_times(features, starts, durations)
    pattern = (1, 3, 2, 4, 1, 3, 4, 2)
    while time < tl.SHUT_SECONDS - 0.76:
        notes = next(c for c in reversed(chords) if c[0] <= time + 1e-6)[2]
        # Features breathe in eighths; the flicking between them doubles up.
        racing = time >= cuts["riffle"] + 1.0 and not any(a - 0.2 <= time < b for a, b in shown)
        level = (0.05 if time < 3 else 0.085) + (0.035 if racing else 0)
        accent = 1.35 if step % 4 == 0 else 1.0
        mix.add(tone(hz(notes[pattern[step % 8]] + 12), 0.5, 0.002, 0.11, pluck), time, level * accent, 0.55 * np.sin(step * 1.9), 0.45)
        time += beat / 4 if racing else beat / 2
        step += 1

    # Kick: a heartbeat on the bars at first, then every beat.
    n = int(0.4 * RATE)
    t = np.arange(n) / RATE
    kick = np.sin(2 * np.pi * (46 * t + 5.0 * (1 - np.exp(-t * 32)))) * np.exp(-t * 11)
    hits = [0.0, 1.0, 2.0] + list(np.arange(3.0, cuts["riffle"], 0.5)) + list(np.arange(cuts["riffle"] + 1.0, tl.SHUT_SECONDS - 0.74, 0.5))
    for at in hits:
        mix.add(kick, at, 0.50 if at >= 3 else 0.36)

    # A soft bell marks each feature as its opening spread lands.
    for start, _ in shown:
        for k, note in enumerate((77, 84)):
            mix.add(tone(hz(note), 2.0, 0.004, 0.8, ((1, 1), (2, .3), (3.01, .1))), start + k * 0.125, 0.06, -0.3 + k * 0.6, 0.8)

    # Air into every cut.
    for name in ("edge", "hero", "riffle"):
        mix.add(whoosh(0.9, 0.72, 300, 5200, rng), cuts[name] - 0.65, 0.17, np.linspace(-0.7, 0.7, int(0.9 * RATE)), 0.35)
    # The hero lands with a glassy shimmer that follows the light across the cover.
    for i, note in enumerate((77, 81, 84, 88, 91)):
        mix.add(tone(hz(note), 1.6, 0.004, 0.5, ((1, 1), (2.76, .25), (5.4, .08))), cuts["hero"] + 0.25 + i * 0.125, 0.032, -0.6 + i * 0.3, 0.9)

    # Paper. Each leaf is a short brush of filtered noise travelling right to left.
    gaps = np.append(np.diff(starts), 1.0)
    for k in range(leaf_count):
        cover = k in (0, leaf_count - 1)
        length = durations[k] * (0.9 if gaps[k] > 0.12 else 0.45)
        n = int(length * RATE)
        x = np.linspace(0, 1, n)
        rough = band(rng.standard_normal(n), 25, 90)
        rough = 0.6 + 0.4 * np.clip(rough / (np.abs(rough).max() + 1e-9), -1, 1)
        low, high = (260, 3000) if cover else (900 * rng.uniform(.8, 1.3), 7500 * rng.uniform(.8, 1.15))
        noise = band(rng.standard_normal(n), low, high) * rough * np.sin(np.pi * x ** 0.7) ** 2
        noise /= np.abs(noise).max() + 1e-9
        level = 0.30 if cover else 0.10 + 0.13 * min(1, gaps[k] / 0.2)
        mix.add(noise, starts[k] + durations[k] * 0.12, level, np.linspace(0.6, -0.6, n), 0.12)
        # the small slap as it lands
        tick = band(rng.standard_normal(int(0.03 * RATE)), 700, 4500) * np.exp(-np.linspace(0, 7, int(0.03 * RATE)))
        mix.add(tick / np.abs(tick).max(), starts[k] + durations[k] * 0.86, 0.5 * level, -0.35, 0.1)

    # The back cover shuts: weight, then a clap of air, then almost silence.
    n = int(1.4 * RATE)
    t = np.arange(n) / RATE
    thud = np.sin(2 * np.pi * (38 * t + 3.4 * (1 - np.exp(-t * 26)))) * np.exp(-t * 4.2)
    clap = band(rng.standard_normal(n), 180, 2400) * np.exp(-t * 26)
    shut = tl.SHUT_SECONDS - 0.06
    mix.add(thud, shut, 0.85, 0, 0.15)
    mix.add(clap / np.abs(clap).max(), shut, 0.48, 0, 0.55)

    # Home: soft landing, rising bells for the wordmark, one last note for the address.
    end = cuts["end"]
    mix.add(kick, end, 0.5)
    for i, note in enumerate((65, 72, 76, 79, 81, 84)):
        mix.add(tone(hz(note), 3.2, 0.005, 1.1, ((1, 1), (2, .3), (3.01, .12), (5.1, .05))), end + 0.5 + i * 0.125, 0.075, -0.5 + i * 0.2, 0.8)
    mix.add(tone(hz(89), 2.4, 0.005, 1.0, ((1, 1), (2, .25))), end + 2.0, 0.055, 0.2, 0.9)

    # Hall: decaying stereo noise, applied by convolution.
    n = int(2.2 * RATE)
    t = np.arange(n) / RATE
    size = mix.n + n
    out = mix.dry.copy()
    for side in range(2):
        tail = band(rng.standard_normal(n), 220, 5200) * np.exp(-t * 2.9)
        tail /= np.sqrt(np.sum(tail ** 2))
        out[side] += 0.5 * np.fft.irfft(np.fft.rfft(mix.wet[side], size) * np.fft.rfft(tail, size), size)[: mix.n]
    for at, sound in recordings(cue_file) if cue_file else ():
        first = int(at * RATE)
        sound = sound[:, : mix.n - first]
        out[:, first:first + sound.shape[1]] += sound
    clock = np.arange(mix.n) / RATE
    out *= np.clip((tl.DURATION_SECONDS - clock) / 0.7, 0, 1)
    out = np.tanh(out * 1.25)
    out *= 0.89 / np.abs(out).max()
    with wave.open(str(path), "wb") as f:
        f.setnchannels(2)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes((out.T * 32767).astype("<i2").tobytes())
