"""Builds the magazine in Blender and renders one shot (or a few test frames).

Run by teaser.py:  blender -b --factory-startup -P scene.py -- job.json --shot riffle
Units: 1 Blender unit is 100 mm. The magazine lies in the XY plane, masthead towards +Y,
spine along x = 0, thickness along +Z.
"""
import argparse
import json
import math
import os
import shutil
import struct
import sys
import time

import bpy
import numpy as np
from mathutils import Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import timeline as tl

SEGMENTS, ROWS = 30, 7          # paper grid across and along the page
COVER_BOX = (100, 680, 980, 1620)    # left, top, right, bottom pixels the held cover fits into
END_COVER_BOX = (100, 560, 980, 1080)   # the same for the end card, between the header and the stacked title
GUTTER = 0.32                   # how far from the spine an open page keeps curving


# ---------------------------------------------------------------- paper
class Magazine:
    """Geometry of every leaf at any second of the film."""

    def __init__(self, job):
        self.width, self.height, self.thickness = tl.magazine_size(job["page_aspect"], len(job["pages"]))
        self.leaves = len(job["pages"]) // 2
        self.sheet = self.thickness / self.leaves
        self.starts, self.durations = tl.leaf_turns(self.leaves, job.get("features", []))
        rng = np.random.default_rng(7)
        self.trim = 1.0 - rng.random(self.leaves) * 0.0022
        self.trim[[0, -1]] = 1.0

    def openness(self, seconds):
        """0 while the magazine is shut on either side, 1 while it lies open."""
        opening = tl.smooth((seconds - self.starts[0]) / self.durations[0])
        closing = tl.smooth((seconds - self.starts[-1]) / self.durations[-1])
        return opening * (1.0 - closing)

    def vertices(self, seconds):
        """All vertices, ordered leaf by leaf: front, back, then the cut edges."""
        n = self.leaves
        k = np.arange(n)
        s = np.linspace(0, 1, SEGMENTS + 1) ** 1.25
        v = np.linspace(0, 1, ROWS)
        opened = self.openness(seconds)
        right = (n - 1 - k) * self.sheet
        left = k * self.sheet

        lag = np.where((k == 0) | (k == n - 1), 0.12, 0.42)[:, None, None]
        twist = np.where((k == 0) | (k == n - 1), 0.03, 0.13)[:, None, None]
        clock = ((seconds - self.starts) / self.durations)[:, None, None]
        p = clock * (1 + lag + twist) - lag * s[None, None, :] - twist * v[None, :, None]
        turn = tl.smooth(p)
        root = tl.smooth(clock[:, 0, 0] * 1.2)

        curve = np.exp(-s * self.width / GUTTER)[None, None, :]
        rest_right = curve * (right * opened / GUTTER)[:, None, None]
        rest_left = math.pi - curve * (left * opened / GUTTER)[:, None, None]
        angle = rest_right * (1 - turn) + rest_left * turn

        ds = np.diff(s)[None, None, :] * self.width * self.trim[:, None, None]
        mid = (angle[..., 1:] + angle[..., :-1]) / 2
        zero = np.zeros((n, ROWS, 1))
        x = np.concatenate([zero, np.cumsum(np.cos(mid) * ds, axis=2)], axis=2)
        z = np.concatenate([zero, np.cumsum(np.sin(mid) * ds, axis=2)], axis=2)
        z += ((1 - opened) * (right * (1 - root) + left * root))[:, None, None]
        y = np.broadcast_to(((v - 0.5) * self.height)[None, :, None], x.shape)

        half = self.sheet * 0.46
        nx, nz = -np.sin(angle) * half, np.cos(angle) * half
        z = z + self.sheet * 0.5
        front = np.stack([x + nx, y, z + nz], axis=-1).reshape(n, -1, 3)
        back = np.stack([x - nx, y, z - nz], axis=-1).reshape(n, -1, 3)
        rim = self.rim_indices()
        out = np.concatenate([front, back, front[:, rim], back[:, rim]], axis=1)
        return out.reshape(-1, 3).astype(np.float32)

    @staticmethod
    def rim_indices():
        """Grid vertices around the foot, fore-edge and head, spine excluded."""
        w = SEGMENTS + 1
        foot = [i for i in range(w)]
        fore = [r * w + SEGMENTS for r in range(ROWS)]
        head = [(ROWS - 1) * w + i for i in range(w)][::-1]
        return np.array(foot + fore + head)

    def build(self, materials, paper):
        """Creates the mesh object with one material per page side."""
        w = SEGMENTS + 1
        grid = w * ROWS
        rim = self.rim_indices()
        per_leaf = 2 * grid + 2 * len(rim)
        faces, slots, uvs = [], [], []
        s = np.linspace(0, 1, w) ** 1.25
        breaks = {w - 1, w + ROWS - 1}
        for k in range(self.leaves):
            base = k * per_leaf
            for side in range(2):
                off = base + side * grid
                for r in range(ROWS - 1):
                    for c in range(SEGMENTS):
                        q = [r * w + c, r * w + c + 1, (r + 1) * w + c + 1, (r + 1) * w + c]
                        # Both sides split along the same diagonal; otherwise a twisted
                        # sheet's back pokes through its front.
                        for tri in (q[:3], [q[0], q[2], q[3]]):
                            if side:
                                tri.reverse()
                            faces.append([off + i for i in tri])
                            slots.append(2 * k + side)
                            for i in tri:
                                u = s[i % w]
                                uvs.append((1 - u if side else u, (i // w) / (ROWS - 1)))
            a, b = base + 2 * grid, base + 2 * grid + len(rim)
            for i in range(len(rim) - 1):
                if i in breaks:
                    continue
                faces.append([a + i, b + i, b + i + 1, a + i + 1])
                slots.append(2 * self.leaves)
                uvs.extend([(0, 0)] * 4)
        mesh = bpy.data.meshes.new("Magazine")
        mesh.from_pydata(self.vertices(0.0).tolist(), [], faces)
        for m in materials + [paper]:
            mesh.materials.append(m)
        mesh.polygons.foreach_set("material_index", slots)
        mesh.polygons.foreach_set("use_smooth", [i < 2 * self.leaves for i in slots])
        layer = mesh.uv_layers.new(name="UV")
        layer.data.foreach_set("uv", np.array(uvs, dtype=np.float32).ravel())
        mesh.update()
        obj = bpy.data.objects.new("Magazine", mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj

    def write_cache(self, path, first, last):
        """Point cache (PC2) of the turning pages, one sample per frame."""
        count = len(self.vertices(0.0))
        with open(path, "wb") as f:
            f.write(struct.pack("<12siiffi", b"POINTCACHE2\0", 1, count, float(first), 1.0, last - first + 1))
            for frame in range(first, last + 1):
                f.write(self.vertices(frame / tl.FPS).tobytes())


# ---------------------------------------------------------------- look
def page_material(path, cover, wave):
    """Printed paper: ink under a varnish, heavier on the cover."""
    m = bpy.data.materials.new(os.path.basename(path))
    m.use_nodes = True
    nodes, links = m.node_tree.nodes, m.node_tree.links
    bsdf = nodes["Principled BSDF"]
    image = nodes.new("ShaderNodeTexImage")
    image.image = bpy.data.images.load(path)
    image.interpolation = "Cubic" if cover else "Linear"
    image.extension = "EXTEND"
    links.new(image.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.45 if cover else 0.5
    bsdf.inputs["Specular IOR Level"].default_value = 0.25
    bsdf.inputs["Coat Weight"].default_value = 1.0 if cover else 0.55
    bsdf.inputs["Coat Roughness"].default_value = 0.055 if cover else 0.2
    bsdf.inputs["Coat IOR"].default_value = 1.5
    if cover:
        # Real card is never optically flat: slow waves make reflections travel.
        coord = nodes.new("ShaderNodeTexCoord")
        noise = nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 1.1
        noise.inputs["Detail"].default_value = 1.0
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 1.0
        bump.inputs["Distance"].default_value = wave
        links.new(coord.outputs["Object"], noise.inputs["Vector"])
        links.new(noise.outputs["Fac"], bump.inputs["Height"])
        links.new(bump.outputs["Normal"], bsdf.inputs["Coat Normal"])
    return m


def plain_material(name, colour, roughness, coat=0.0):
    """Untextured material for paper edges, spine and floor."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*colour, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Coat Weight"].default_value = coat
    return m


def softbox(name, size_x, size_y, colour=(1, 1, 1)):
    """Rectangular studio light, invisible to the camera but not to reflections."""
    data = bpy.data.lights.new(name, "AREA")
    data.shape = "RECTANGLE"
    data.size, data.size_y = size_x, size_y
    data.color = colour
    # Feather the panel towards its edges, so its reflection is a gradient and not a tube.
    data.use_nodes = True
    nodes, links = data.node_tree.nodes, data.node_tree.links
    emission = next(n for n in nodes if n.type == "EMISSION")
    split = nodes.new("ShaderNodeSeparateXYZ")
    links.new(nodes.new("ShaderNodeNewGeometry").outputs["Parametric"], split.inputs[0])
    falloff = None
    for axis in "XY":
        wave = nodes.new("ShaderNodeMath")
        wave.operation = "MULTIPLY"
        wave.inputs[1].default_value = math.pi
        links.new(split.outputs[axis], wave.inputs[0])
        sine = nodes.new("ShaderNodeMath")
        sine.operation = "SINE"
        links.new(wave.outputs[0], sine.inputs[0])
        power = nodes.new("ShaderNodeMath")
        power.operation = "POWER"
        power.inputs[1].default_value = 1.8
        links.new(sine.outputs[0], power.inputs[0])
        if falloff:
            both = nodes.new("ShaderNodeMath")
            both.operation = "MULTIPLY"
            links.new(falloff.outputs[0], both.inputs[0])
            links.new(power.outputs[0], both.inputs[1])
            power = both
        falloff = power
    gain = nodes.new("ShaderNodeMath")
    gain.operation = "MULTIPLY"
    gain.inputs[1].default_value = 3.0
    links.new(falloff.outputs[0], gain.inputs[0])
    links.new(gain.outputs[0], emission.inputs["Strength"])
    obj = bpy.data.objects.new(name, data)
    obj.visible_camera = False
    bpy.context.scene.collection.objects.link(obj)
    return obj


def aim(position, target, roll=0.0):
    """Rotation that points -Z at the target, with an optional roll in radians."""
    quat = (Vector(target) - Vector(position)).to_track_quat("-Z", "Y")
    return quat @ Quaternion((0, 0, 1), roll)


def mix(a, b, t):
    """Linear blend of numbers or tuples."""
    return tuple(x + (y - x) * t for x, y in zip(a, b)) if isinstance(a, tuple) else a + (b - a) * t


def path(keys, t):
    """Smooth (Catmull-Rom) value through [(second, tuple), ...]."""
    times = [k[0] for k in keys]
    t = min(max(t, times[0]), times[-1])
    i = max(0, min(len(keys) - 2, int(np.searchsorted(times, t, "right")) - 1))
    t0, t1 = times[i], times[i + 1]
    p1, p2 = np.array(keys[i][1], float), np.array(keys[i + 1][1], float)
    p0, tp = (np.array(keys[i - 1][1], float), times[i - 1]) if i else (p1, t0)
    p3, tn = (np.array(keys[i + 2][1], float), times[i + 2]) if i + 2 < len(keys) else (p2, t1)
    u, span = (t - t0) / (t1 - t0), t1 - t0
    m1 = (p2 - p0) / max(t1 - tp, 1e-6) * span
    m2 = (p3 - p1) / max(tn - t0, 1e-6) * span
    h = (2*u**3 - 3*u**2 + 1) * p1 + (u**3 - 2*u**2 + u) * m1 + (-2*u**3 + 3*u**2) * p2 + (u**3 - u**2) * m2
    return tuple(h)


# ---------------------------------------------------------------- shots
def fit_cover(box, mag):
    """Camera distance and height that fit the standing cover to a pixel box, for a 50 mm lens."""
    left, top, right, bottom = box
    scale = min((right - left) / mag.width, (bottom - top) / mag.height)     # pixels per unit
    across = 24 / 1080                                                       # sensor width per pixel
    return 50 / across / scale + mag.thickness / 2, ((top + bottom) / 2 - 960) / scale


def shot_state(shot, t, mag):
    """Camera, lights and magazine pose at local shot second t.

    Lights are (position, target, watts); None switches a light off.
    """
    W, H, Z = mag.width, mag.height, mag.thickness
    cx = W / 2
    s = dict(lens=50, fstop=0.5, roll=0.0, pose=((0, 0, 0), (0, 0, 0)), floor=True, key=None, sweep=None, rim=None, halo=0, halo_height=0.1, pool=0)

    if shot == "glide":
        # The magazine stands. The camera stays level with the face and swings in from the
        # spine side: coming up from the foot stretched every chin on the cover.
        u = t / 3.0
        e = u * 0.5 + tl.smooth(u) * 0.5
        side = math.radians(mix(64, 24, e))
        tx, reach = mix(-W / 2 + 0.42, 0.10, e), mix(2.5, 3.3, e)
        s["floor"] = "stand"
        s["pose"] = ((0, 0, 0), (math.radians(90), 0, 0))
        s["target"] = (tx, 0, mix(0.55, 0.36, e))
        s["camera"] = (tx - reach * math.sin(side), -reach * math.cos(side), mix(0.62, 0.30, e))
        s["roll"] = mix(0.05, 0.0, e)
        s["lens"], s["fstop"] = 50, mix(3.0, 0.75, tl.smooth(u * 2))      # the printed spine starts in focus
        gleam = side + math.radians(mix(-34, 40, u))   # crosses the mirror angle midway
        s["key"] = ((-3.2, -4.6, 3.0), (0, 0, 0), 400)
        s["sweep"] = ((tx + 4.2 * math.sin(gleam), -4.2 * math.cos(gleam), 0.6), (tx, 0, 0.3), 120)
        s["rim"] = ((-3.6, 1.6, 1.0), (-W / 2, 0, 0), 170)
        s["pool"] = 4900
    elif shot == "edge":
        u = t / 1.5
        y = mix(-1.05, 0.30, u)
        s["target"] = (W - 0.10, y, Z * 0.75)
        s["camera"] = (W + 0.80, y - 0.95, Z + mix(0.20, 0.30, u))
        s["lens"], s["fstop"] = 50, 0.9
        s["roll"] = mix(0.10, 0.02, u)
        s["key"] = ((W + 2.8, y - 1.6, 1.7), (W, y, 0), 190)
        s["sweep"] = ((cx - 2.2, y + mix(3.0, 1.6, u), 1.7), (W, y, 0), 70)
        s["rim"] = ((W + 2.4, y + 2.2, 0.5), (W, y, 0), 70)
        s["halo"], s["halo_height"] = 330, 0.3
    elif shot == "hero":
        # Turns to face the viewer, catches the light once, then holds dead square. The cover
        # is fitted to one box in the frame, so every video's cover picture lines up.
        u = min(t / (tl.HOLD_SECONDS - tl.frame_range("hero")[0] / tl.FPS), 1.0)
        turning = (1 - u) ** 3
        reach, level = fit_cover(COVER_BOX, mag)                 # level raises the view, never tilts it
        s["floor"] = "stand"
        s["pose"] = ((0, 0, 0), (math.radians(90), 0, -1.35 * turning))
        s["target"] = (0, 0, level)
        s["camera"] = (0, -reach - 0.8 * turning, level)
        s["lens"], s["fstop"] = 50, 2.5
        # At rest every lamp sits well off the mirror angle, so nothing washes out the print.
        s["key"] = ((-5.6, -5.0, 2.4), (0, 0, 0), 900)
        s["sweep"] = ((mix(-5.5, 5.5, tl.smooth(u)), -3.6, 1.2), (0, 0, 0), 230 * (1 - tl.smooth((u - 0.5) / 0.45)))
        s["rim"] = ((5.6, -5.0, 1.2), (0, 0, 0), 520)
        s["pool"] = 4900
    elif shot == "riffle":
        s["target"] = path([(0, (cx, -0.32, 0.05)), (1.4, (0.14, -0.26, 0.10)), (9.0, (0.0, -0.24, 0.12)),
                            (13.4, (-0.17, -0.25, 0.10)), (16.6, (-0.20, -0.26, 0.10)), (18.5, (-cx, -0.32, 0.05))], t)
        s["camera"] = path([(0, (cx + 0.55, -3.0, 3.8)), (1.4, (0.70, -3.0, 5.2)), (9.0, (0.05, -3.05, 5.6)), (13.4, (-0.35, -3.1, 5.75)),
                            (16.6, (-0.70, -3.0, 5.2)), (18.5, (-cx - 0.45, -2.8, 4.0))], t)
        s["roll"] = path([(0, (-0.12,)), (1.4, (-0.16,)), (9.0, (0.0,)), (16.6, (0.14,)), (18.5, (0.10,))], t)[0]
        # Wider pages move the camera back, so any magazine fills the frame alike.
        back = max(1.0, W / 2.28)
        s["camera"] = tuple(a + (c - a) * back for a, c in zip(s["target"], s["camera"]))
        s["pool"] = 1150
        s["lens"], s["fstop"] = 40, 1.6
        s["key"] = ((-0.6, -2.6, 7.0), (0, 0, 0), 680)
        s["sweep"] = ((mix(4.2, -4.2, t / 18.5), 5.4, 4.0), (0, 0, 0), 330)
        s["rim"] = ((4.4, 1.4, 2.2), (0, 0, 0.4), 160)
    else:
        u = t / 5.0
        # The cover swings in, catches the light once, then rests square to the camera. From
        # there every lamp sits well off the mirror angle, so nothing washes out the print.
        turning = max(0.0, 1 - t / 1.7) ** 3
        s["floor"] = False
        s["pose"] = ((0, 0, 0), (math.radians(90), 0, 0.75 * turning))
        reach, level = fit_cover(END_COVER_BOX, mag)
        s["target"] = (0, 0, level)
        s["camera"] = (0, -reach * mix(1.04, 1.0, u), level)
        s["lens"], s["fstop"] = 50, 2.5
        s["key"] = ((-5.6, -5.0, 2.4), (0, 0, 0), 900)
        s["sweep"] = ((mix(-6.0, 6.0, tl.smooth(t / 1.5)), -3.6, 1.4), (0, 0, 0), 230 * (1 - tl.smooth((t - 0.7) / 0.7)))
        s["rim"] = ((5.6, -5.0, 1.2), (0, 0, 0), 520)
    return s


def bake(shot, mag, rig, first, last):
    """Writes camera, lights and pose as one key per frame.

    Each shot is baked on its own, a frame past both ends, so motion blur never
    smears across a cut.
    """
    start = tl.frame_range(shot)[0]
    for frame in range(first - 1, last + 2):
        t = (frame - start) / tl.FPS
        s = shot_state(shot, t, mag)
        cam = rig["camera"]
        cam.location = s["camera"]
        cam.rotation_quaternion = aim(s["camera"], s["target"], s["roll"])
        cam.data.lens = s["lens"]
        cam.data.dof.focus_distance = (Vector(s["target"]) - Vector(s["camera"])).length
        cam.data.dof.aperture_fstop = s["fstop"]
        cam.keyframe_insert("location", frame=frame)
        cam.keyframe_insert("rotation_quaternion", frame=frame)
        cam.data.keyframe_insert("lens", frame=frame)
        cam.data.dof.keyframe_insert("focus_distance", frame=frame)
        cam.data.dof.keyframe_insert("aperture_fstop", frame=frame)
        for name in ("key", "sweep", "rim"):
            position, target, watts = s[name]
            light = rig[name]
            light.location = position
            light.rotation_quaternion = aim(position, target)
            light.data.energy = watts
            light.keyframe_insert("location", frame=frame)
            light.keyframe_insert("rotation_quaternion", frame=frame)
            light.data.keyframe_insert("energy", frame=frame)
        location, rotation = s["pose"]
        rig["pivot"].location = location
        rig["pivot"].rotation_euler = rotation
        rig["pivot"].keyframe_insert("location", frame=frame)
        rig["pivot"].keyframe_insert("rotation_euler", frame=frame)
    floor = shot_state(shot, 0, mag)["floor"]
    rig["floor"].hide_render = not floor
    if floor == "stand":
        rig["floor"].location.z = -mag.height / 2
    r_transparent = shot == "end"
    bpy.context.scene.render.film_transparent = r_transparent   # the end card is laid over flat lime
    rig["halo"].data.energy = shot_state(shot, 0, mag)["halo"]
    rig["halo"].location.z = shot_state(shot, 0, mag)["halo_height"]
    rig["wall"].hide_render = shot in ("riffle", "end")


def main():
    """Parses the arguments, builds the set and renders."""
    parser = argparse.ArgumentParser()
    parser.add_argument("job")
    parser.add_argument("--shot", required=True)
    parser.add_argument("--frames", help="comma separated film frames; default is the whole shot")
    parser.add_argument("--samples", type=int, default=64)
    parser.add_argument("--rest", type=float, default=0.0)
    parser.add_argument("--scale", type=int, default=100)
    parser.add_argument("--out", required=True)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    with open(args.job, encoding="utf-8") as f:
        job = json.load(f)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.edit.keyframe_new_interpolation_type = "LINEAR"
    scene = bpy.context.scene
    mag = Magazine(job)
    first, last = tl.frame_range(args.shot)

    pages = job["pages"]
    moving = args.shot == "riffle"
    # Shut shots only ever show the two outer sides, so skip loading the rest.
    paper = plain_material("Paper", (0.83, 0.82, 0.79), 0.7)
    blank = plain_material("Blank", (0.83, 0.82, 0.79), 0.6)
    materials = []
    for i, p in enumerate(pages):
        outer = i in (0, len(pages) - 1)
        materials.append(page_material(p, outer, 0.010) if outer or moving else blank)
    magazine = mag.build(materials, paper)

    # The spine strip follows the first and last roots, so it folds away when open.
    spine = bpy.data.meshes.new("Spine")
    z = mag.thickness
    spine.from_pydata([(-0.004, -mag.height/2, 0), (-0.004, mag.height/2, 0), (-0.004, mag.height/2, z), (-0.004, -mag.height/2, z)],
                      [], [(0, 1, 2, 3)])
    # The print reads from head to foot, with the tops of its letters towards the front cover.
    spine.uv_layers.new(name="UV").data.foreach_set("uv", [1, 0, 0, 0, 0, 1, 1, 1])
    card = page_material(job["spine"], True, 0)
    bsdf = card.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Coat Weight"].default_value = 0.1      # a glossier spine washes its own print out
    bsdf.inputs["Coat Roughness"].default_value = 0.3
    bsdf.inputs["Specular IOR Level"].default_value = 0.08
    spine.materials.append(card)
    spine_obj = bpy.data.objects.new("Spine", spine)
    scene.collection.objects.link(spine_obj)

    pivot = bpy.data.objects.new("Pivot", None)
    scene.collection.objects.link(pivot)
    if shot_state(args.shot, 0, mag)["floor"] is not True:
        # Standing shots spin about the middle of the magazine, not its spine.
        for o in (magazine, spine_obj):
            o.location = (-mag.width / 2, 0, -z / 2)
    for o in (magazine, spine_obj):
        o.parent = pivot

    if moving:
        cache = os.path.join(bpy.app.tempdir, "riffle.pc2").replace("\\", "/")
        mag.write_cache(cache, first - 2, last + 2)
        mod = magazine.modifiers.new("Turns", "MESH_CACHE")
        mod.cache_format = "PC2"
        mod.filepath = cache
        mod.frame_start = first - 2
        mod.interpolation = "LINEAR"
        for frame in range(first - 1, last + 2):
            spine_obj.scale.z = max(1e-3, 1 - float(mag.openness(frame / tl.FPS)))
            spine_obj.keyframe_insert("scale", frame=frame)

    # Only the page-edge close-up plays on ink; every other set is the brand lime.
    lime, dark = tuple(job["accent_linear_rgb"]), args.shot == "edge"
    floor_mesh = bpy.data.meshes.new("Floor")
    floor_mesh.from_pydata([(-40, -40, -0.002), (40, -40, -0.002), (40, 40, -0.002), (-40, 40, -0.002)], [], [(0, 1, 2, 3)])
    floor_mesh.materials.append(plain_material("Floor", (0.004, 0.0045, 0.005), 0.22) if dark else plain_material("Floor", lime, 0.75 if moving else 0.3))
    floor = bpy.data.objects.new("Floor", floor_mesh)
    scene.collection.objects.link(floor)

    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.sensor_fit = "HORIZONTAL"
    camera.data.sensor_width = 24
    camera.data.clip_start = 0.01
    camera.data.dof.use_dof = True
    camera.data.dof.aperture_blades = 0
    scene.collection.objects.link(camera)
    scene.camera = camera
    wall_mesh = bpy.data.meshes.new("Wall")
    wall_mesh.from_pydata([(-30, 5, -30), (30, 5, -30), (30, 5, 30), (-30, 5, 30)], [], [(0, 1, 2, 3)])
    wall_mesh.materials.append(plain_material("Wall", (0.05, 0.05, 0.05) if dark else lime, 1.0))
    wall = bpy.data.objects.new("Wall", wall_mesh)
    scene.collection.objects.link(wall)
    # A neutral glow behind the dark shot; dim lime light would turn olive.
    halo = softbox("halo", 1.5, 1.5, (0.85, 0.95, 1.0))
    halo.location = (0, 3.2, 0.1)
    halo.rotation_euler = (math.radians(90), 0, 0)
    size = {"glide": (1.1, 5.0), "edge": (3.6, 1.2)}.get(args.shot, (1.5, 5.0))
    rig = dict(camera=camera, pivot=pivot, floor=floor, wall=wall, halo=halo,
               key=softbox("key", 5.0, 5.0) if moving else softbox("key", 3.0, 3.0), sweep=softbox("sweep", *size),
               rim=softbox("rim", 0.5, 3.0, (1, 1, 1)))
    for name, o in rig.items():
        if name in ("camera", "key", "sweep", "rim"):
            o.rotation_mode = "QUATERNION"
    # The floor mirrors the magazine but not the lamps, which would show as round spots.
    lit = bpy.data.collections.new("Lit")
    for o in (magazine, spine_obj) + ((wall,) if dark else ()):
        lit.objects.link(o)
    for name in ("key", "sweep", "rim", "halo"):
        rig[name].light_linking.receiver_collection = lit
    # The open magazine lies on the brand colour; this lights that surface alone.
    pool = softbox("pool", 16.0, 16.0) if moving else softbox("pool", 26.0, 26.0)
    pool.location = (0, 0.6, 6.0) if moving else (3.0, -7.0, 8.0)
    pool.rotation_euler = (0, 0, 0) if moving else (math.radians(48), 0, 0)
    pool.data.energy = shot_state(args.shot, 0, mag)["pool"]
    ground = bpy.data.collections.new("Ground")
    ground.objects.link(floor)
    if not dark:
        ground.objects.link(wall)
        # Otherwise the lime bounces back and tints white paper and the varnish green.
        floor.visible_diffuse = wall.visible_diffuse = False
        floor.visible_glossy = wall.visible_glossy = False
    pool.light_linking.receiver_collection = ground
    bake(args.shot, mag, rig, first, last)

    world = bpy.data.worlds.new("Studio")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.0055, 0.0062, 0.0066, 1)
    scene.world = world

    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "OPTIX"
    scene.render.engine = "CYCLES"
    c = scene.cycles
    c.device = "GPU"
    c.samples = args.samples
    c.use_adaptive_sampling = True
    c.adaptive_threshold = 0.02
    c.use_denoising = True
    c.denoiser = "OPTIX"
    c.denoising_input_passes = "RGB_ALBEDO_NORMAL"
    c.max_bounces, c.diffuse_bounces, c.glossy_bounces = 5, 2, 4
    c.caustics_reflective = c.caustics_refractive = False
    c.sample_clamp_indirect = 4
    r = scene.render
    # Kept data makes the page run faster, but with motion blur it can leave stale, blotchy
    # lighting on a still cover, so the other shots rebuild the scene for every frame.
    r.use_persistent_data = args.shot == "riffle"
    r.use_motion_blur = True
    # Racing pages stay legible with a faster shutter.
    r.motion_blur_shutter = 0.22 if moving else 0.5
    r.resolution_x, r.resolution_y, r.resolution_percentage = 1080, 1920, args.scale
    r.fps = tl.FPS
    r.image_settings.file_format = "PNG"
    r.image_settings.color_depth = "16"
    r.image_settings.compression = 15
    scene.view_settings.view_transform = "Khronos PBR Neutral"
    scene.view_settings.look = "None"

    frames = [int(x) for x in args.frames.split(",")] if args.frames else range(first, last + 1)
    os.makedirs(args.out, exist_ok=True)
    held = round(tl.HOLD_SECONDS * tl.FPS) + 1      # the first frame with no motion left to blur
    for frame in frames:
        target = os.path.join(args.out, f"{frame:04d}.png")
        if not args.frames and os.path.exists(target):
            continue   # a stopped render picks up where it left off
        if args.shot == "hero" and not args.frames and frame > held:
            shutil.copyfile(os.path.join(args.out, f"{held:04d}.png"), target + ".part.png")
            os.replace(target + ".part.png", target)
            continue
        scene.frame_set(frame)
        # Rename only a finished file, so a crash never leaves half a frame to resume from.
        r.filepath = target + ".part.png"
        bpy.ops.render.render(write_still=True)
        os.replace(r.filepath, target)
        time.sleep(args.rest)
        print("FRAME", frame, flush=True)


main()
