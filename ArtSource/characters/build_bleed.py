"""Build the Bleed (code: Rusher) from scratch: rig, mesh, texture and the 6 stepped clips.

Run in a live session (the Blender MCP) or headless, from the repo root (Blender 5.3):
    blender -b --factory-startup -P ArtSource/characters/build_bleed.py -- ArtSource/characters/bleed.blend

Art brief (docs/design/story.md): ink running off the edge, lean and low, almost four-legged, with ink streaks trailing
off its edges; the fast silhouette. Budget (docs/design/art-direction.md): 500-800 tris, one 128 px texture, the shared
rig with the `bleed` preset (a deep hunch; the long arms are its front legs), every vertex rigidly bound to one bone.
Hands and feet are both planted: each key is grounded so the lowest point touches the floor, and the hands and feet are
counter-rotated to stay flat (docs/specs/m5.4a-misprints.md). Deterministic: fixed seeds, no other randomness.
"""

import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector, noise

HERE = Path(__file__).resolve().parent if "__file__" in globals() else Path.cwd()
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))
from misprints import (
    CARD,
    CYAN,
    INK,
    MAGENTA,
    Pose,
    _cylinder,
    _finish,
    _local,
    _lowest,
    _lump,
    _mirror,
    _sym,
    clear_scene,
    glyph_origin,
    join_and_skin,
    rest_pose,
    rig,
    save_blend,
    save_texture_material,
    script_args,
    stamp_cell,
    stamp_glyph,
    tri_count,
)

NAME = "Bleed"
MATERIAL = "bleed"
TEXTURE = HERE / "textures" / "bleed.png"
SEED = 13
BONES = rig.BLEED

# UV layout of the 128 px texture.
BODY_RECT = (0.0, 0.25, 0.625, 1.0)
HEAD_RECT = (0.625, 0.25, 1.0, 1.0)
LIMB_RECT = (0.0, 0.0, 0.25, 0.25)
HAND_RECT = (0.25, 0.0, 0.5, 0.25)
FOOT_RECT = (0.5, 0.0, 0.75, 0.25)
STREAK_RECT = (0.75, 0.0, 1.0, 0.25)

# --- mesh --------------------------------------------------------------------------------------------------------
# The torso is lofted along the hunched spine, rump (+Y) to shoulders (-Y): (centre, half width, half height, bone).
TORSO = [
    ((0, 0.32, 0.4), 0.07, 0.06, "hips"),
    ((0, 0.23, 0.44), 0.13, 0.11, "hips"),
    ((0, 0.08, 0.52), 0.15, 0.13, "hips"),
    ((0, -0.08, 0.61), 0.16, 0.13, "spine"),
    ((0, -0.21, 0.68), 0.14, 0.11, "chest"),
    ((0, -0.29, 0.71), 0.08, 0.07, "chest"),
]
SIDES = 12
X = Vector((1, 0, 0))

# Ink streaks trailing off the back: (base, direction, length, bone).
STREAKS = [
    ((0, -0.12, 0.76), (0, 0.55, 0.85), 0.26, "chest"),
    ((0, 0.01, 0.67), (0, 0.8, 0.6), 0.34, "spine"),
    ((0, 0.17, 0.57), (0, 0.9, 0.45), 0.38, "hips"),
    ((0.09, 0.26, 0.48), (0.35, 0.9, 0.15), 0.26, "hips"),
    ((-0.09, 0.26, 0.48), (-0.35, 0.9, 0.15), 0.26, "hips"),
]


def _torso() -> bpy.types.Object:
    """Rings across the spine line, the UV seam along the belly (u 0); pointed rump, capped shoulders."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    owner: dict[tuple[float, float, float], str] = {}
    centres = [Vector(c) for c, _, _, _ in TORSO]
    rings = []
    for k, (c, w, h, bone) in enumerate(TORSO):
        a = centres[min(k + 1, len(centres) - 1)] - centres[max(k - 1, 0)]
        t = a.normalized()  # along the body, toward the head
        up = t.cross(X).normalized()
        row = []
        for i in range(SIDES + 1):  # the seam column is doubled so u can run 0..1
            ang = -math.pi / 2 + 2 * math.pi * (i % SIDES) / SIDES  # u 0 at the belly
            bump = _lump(Vector((ang, k, 0)), 0.012, 1.3, (1.2, 0.4, 2.0))
            co = (
                centres[k]
                + X * math.cos(ang) * (w + bump)
                + up * math.sin(ang) * (h + bump)
            )
            row.append(bm.verts.new(co))
            owner[tuple(round(x, 5) for x in co)] = bone
        rings.append(row)
    n = len(rings)
    for k in range(n - 1):
        for i in range(SIDES):
            f = bm.faces.new(
                (rings[k][i], rings[k][i + 1], rings[k + 1][i + 1], rings[k + 1][i])
            )
            for loop, (ii, kk) in zip(
                f.loops, ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))
            ):
                loop[uvl].uv = (ii / SIDES, kk / (n - 1))
    tail = centres[0] + (centres[0] - centres[1]).normalized() * 0.09
    for k, tip, v_at in ((0, tail, 0.0), (n - 1, centres[-1], 1.0)):
        centre = bm.verts.new(tip)
        owner[tuple(round(x, 5) for x in tip)] = TORSO[k][3]
        for i in range(SIDES):
            f = bm.faces.new((rings[k][i], rings[k][i + 1], centre))
            for loop in f.loops:
                loop[uvl].uv = (0.5, v_at)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _finish(
        "Torso",
        bm,
        lambda co: owner[tuple(round(x, 5) for x in co)],
        BODY_RECT,
        sphere_uv=True,
    )


def _head() -> bpy.types.Object:
    """Low and long, pushed forward: the face (sphere u 0.25) is the front of the snout."""
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_uvsphere(
        bm, u_segments=10, v_segments=7, radius=1.0, calc_uvs=True
    )
    centre = Vector((0, -0.46, 0.75))
    for v in bm.verts:
        d = v.co.copy()
        c = Vector((d.x * 0.1, d.y * 0.14, d.z * 0.09))
        c.z -= 0.03 * max(-d.y, 0.0)  # the snout dips
        v.co = centre + c
    return _finish("Head", bm, lambda co: "head", HEAD_RECT, sphere_uv=True)


def _spike(
    base: Vector, direction: Vector, length: float, half: float
) -> bmesh.types.BMesh:
    """A 4-sided pyramid from a square base around `base` to a point `length` along `direction`."""
    bm = bmesh.new()
    d = direction.normalized()
    side = d.orthogonal().normalized()
    up = d.cross(side)
    corners = [
        bm.verts.new(base + (side * sx + up * sy) * half)
        for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))
    ]
    tip = bm.verts.new(base + d * length)
    for i in range(4):
        bm.faces.new((corners[i], corners[(i + 1) % 4], tip))
    bm.faces.new(list(reversed(corners)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def _streaks() -> list[bpy.types.Object]:
    return [
        _finish(
            f"Streak{i}",
            _spike(Vector(base), Vector(d), length, 0.035),
            lambda co, b=bone: b,
            STREAK_RECT,
        )
        for i, (base, d, length, bone) in enumerate(STREAKS)
    ]


def _block(centre, half) -> bmesh.types.BMesh:
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_cube(bm, size=2.0)
    for v in bm.verts:
        v.co = Vector(centre) + Vector(
            (v.co.x * half[0], v.co.y * half[1], v.co.z * half[2])
        )
    return bm


def _limbs(side: str) -> list[bpy.types.Object]:
    s = 1 if side == ".L" else -1

    def at(p) -> tuple[float, float, float]:
        return (p[0] * s, p[1], p[2])

    def one(name: str):
        return lambda co: name + side

    _, sh, el = BONES["upper_arm.L"]
    _, _, wr = BONES["forearm.L"]
    _, hip, knee = BONES["thigh.L"]
    _, _, ankle = BONES["shin.L"]
    parts = [
        _finish(
            "UpperArm" + side,
            _cylinder(at(sh), at(el), 0.045, 0.038),
            one("upper_arm"),
            LIMB_RECT,
        ),
        _finish(
            "Forearm" + side,
            _cylinder(at(el), at(wr), 0.038, 0.032),
            one("forearm"),
            LIMB_RECT,
        ),
        _finish(
            "Thigh" + side,
            _cylinder(at(hip), at(knee), 0.06, 0.045),
            one("thigh"),
            LIMB_RECT,
        ),
        _finish(
            "Shin" + side,
            _cylinder(at(knee), at(ankle), 0.042, 0.034),
            one("shin"),
            LIMB_RECT,
        ),
    ]
    # The hand: a wrist stub and a flat, ink-dripping paddle on the floor, with three drips running forward.
    hand = _cylinder(at(wr), at((0.26, -0.45, 0.06)), 0.032, 0.04, ext=0.0)
    hand_parts = [
        _finish("Wrist" + side, hand, one("hand"), HAND_RECT),
        _finish(
            "Paddle" + side,
            _block(at((0.26, -0.48, 0.02)), (0.065, 0.085, 0.02)),
            one("hand"),
            HAND_RECT,
        ),
    ]
    for j, dx in enumerate((-0.045, 0.0, 0.045)):
        drip = _spike(
            Vector(at((0.26 + dx, -0.555, 0.015))),
            Vector((0.0, -1.0, 0.0)),
            0.07 + 0.04 * (j == 1),
            0.015,
        )
        hand_parts.append(_finish(f"Drip{j}" + side, drip, one("hand"), HAND_RECT))
    parts += hand_parts
    parts.append(
        _finish(
            "Foot" + side,
            _block(at((0.15, 0.14, 0.025)), (0.045, 0.08, 0.025)),
            one("foot"),
            FOOT_RECT,
        )
    )
    return parts


def build_mesh(armature: bpy.types.Object) -> bpy.types.Object:
    noise.seed_set(SEED)
    neck = _finish(
        "Neck",
        _cylinder((0, -0.25, 0.68), (0, -0.37, 0.76), 0.06, 0.05),
        lambda co: "neck",
        LIMB_RECT,
    )
    parts = [
        _torso(),
        _head(),
        neck,
        *_streaks(),
        *_limbs(".L"),
        *_limbs(".R"),
    ]
    return join_and_skin(parts, armature, NAME)


# --- texture -----------------------------------------------------------------------------------------------------
SIZE = 128
# Ink-soaked card: darker and warmer than the Blot's wash, still mid-value so the hit flash and status tints read.
WASH = (0.46, 0.41, 0.46)
LIMB = (0.4, 0.36, 0.42)
BELLY = (0.86, 0.83, 0.77)  # the card's pale underside, edged in ink
FACE = (92, 82)
FACE_SCALE = 2
DIAMOND = [  # 9 x 9, top row first: the Bleed's smeared suit mark
    "....#....",
    "...###...",
    "..#####..",
    ".#######.",
    "#########",
    ".#######.",
    "..#####..",
    "...###...",
    "....#....",
]
EYES = [(3, 4), (5, 4)]


def _paint() -> "numpy.ndarray":  # noqa: F821
    """The 128 px texture as an (H, W, 3) sRGB array, row 0 at the bottom (Blender's pixel order)."""
    import numpy as np

    rng = np.random.default_rng(SEED)
    img = np.empty((SIZE, SIZE, 3))
    img[:] = WASH
    ys, xs = np.mgrid[0:SIZE, 0:SIZE]
    body = (ys >= 32) & (xs < 80)

    # u runs around the body from the belly (x 0 and 80) over the back (x 40); v runs rump (y 32) to shoulders.
    belly = body & ((xs < 11) | (xs >= 69))
    img[belly] = BELLY
    edge = body & ((xs == 11) | (xs == 68))

    # Ink streaks run lengthwise over the back and drip off toward the rump and down the flanks.
    ink = edge.copy()
    for _ in range(14):
        x = int(rng.integers(16, 64))
        top = int(rng.integers(96, 128))
        length = int(rng.integers(20, 70))
        width = 1 + int(rng.integers(0, 2))
        for t in range(length):
            y = top - t
            drift = (t // 12) * (
                1 if x >= 40 else -1
            )  # streaks run off the edges as they drip
            for w in range(width):
                xx = x + w + drift
                if 32 <= y < SIZE and 11 < xx < 68:
                    ink[y, xx] = True
        if 32 <= top - length:  # a drop at the end of the run
            ink[top - length - 1, x + (length // 12) * (1 if x >= 40 else -1)] = True
    cyan = np.roll(np.roll(ink, -1, axis=1), 1, axis=0) & body & ~ink
    magenta = np.roll(np.roll(ink, 2, axis=1), -1, axis=0) & body & ~ink
    img[cyan] = CYAN
    img[magenta] = MAGENTA
    img[ink] = INK
    img[body & (ys < 35)] = INK  # the rump end soaked through

    # Head: the wash with ink streaks dragged back over the skull, and the smeared diamond on the snout.
    head = (xs >= 80) & (ys >= 32)
    for x in (100, 106, 113, 119):
        img[head & (xs == x) & (ys >= 40) & (ys < 116)] = INK
    k = FACE_SCALE
    left, top = glyph_origin(DIAMOND, FACE, k)
    stamp_glyph(img, DIAMOND, left, top, k, CYAN, -2, 2)
    stamp_glyph(img, DIAMOND, left, top, k, MAGENTA, 3, -1)
    for smear in (4, 8):  # dragged back along the head, the way it runs
        stamp_glyph(img, DIAMOND, left, top, k, INK, smear, 0, every=2)
    stamp_glyph(img, DIAMOND, left, top, k, INK)
    for c, r in EYES:
        stamp_cell(img, left, top, k, c, r, CARD)

    # Limbs: dark ink-grey with a card stripe at the joint end. Hands: ink paddles with card drips at the tips.
    limb = (xs < 32) & (ys < 32)
    img[limb] = LIMB
    img[limb & (xs % 16 == 4)] = (
        INK  # thin ink runs down each limb, with an offset plate
    )
    img[limb & (xs % 16 == 6)] = MAGENTA
    hand = (xs >= 32) & (xs < 64) & (ys < 32)
    img[hand] = INK
    img[hand & (ys < 6)] = CYAN
    img[hand & (ys < 3)] = MAGENTA
    # Feet: ink with a card sole. Streak spikes: ink with misregistered stripes.
    foot = (xs >= 64) & (xs < 96) & (ys < 32)
    img[foot] = INK
    img[foot & (ys < 6)] = CARD
    streak = (xs >= 96) & (ys < 32)
    img[streak] = INK
    img[streak & (xs % 8 == 0)] = CYAN
    img[streak & (xs % 8 == 3)] = MAGENTA
    return img


def build_material(ob: bpy.types.Object) -> bpy.types.Material:
    """Paint the texture, save it to textures/bleed.png and give the Bleed one material using it."""
    return save_texture_material(ob, _paint(), MATERIAL, TEXTURE)


# --- animation ---------------------------------------------------------------------------------------------------
# Rig-space degrees (see misprints.py). The limbs are written in world pitch: `_plant` subtracts the body's pitch from
# the thighs (hips) and the upper arms (hips + spine + chest), then counter-rotates the feet and hands so they stay flat
# on the floor. Positive X tips the body nose-down and swings a limb back; negative swings it forward.
BODY = ("hips", "spine", "chest")


def _pitch(pose: Pose, bone: str) -> float:
    return pose.get(bone, (0, 0, 0))[0]


def _plant(pose: Pose) -> Pose:
    out = dict(pose)
    hips = _pitch(pose, "hips")
    body = sum(_pitch(pose, b) for b in BODY)
    for side in (".L", ".R"):
        thigh, upper = "thigh" + side, "upper_arm" + side
        tx, ty, tz = pose.get(thigh, (0, 0, 0))
        ux, uy, uz = pose.get(upper, (0, 0, 0))
        out[thigh] = (tx - hips, ty, tz)
        out[upper] = (ux - body, uy, uz)
        if "foot" + side not in pose:
            out["foot" + side] = (-(tx + _pitch(pose, "shin" + side)), 0, 0)
        if "hand" + side not in pose:
            out["hand" + side] = (-(ux + _pitch(pose, "forearm" + side)), 0, 0)
    return out


NEUTRAL: Pose = {"head": (8, 0, 0)}  # head low

IDLE_BREATHE: Pose = {"spine": (-3, 0, 0), "chest": (-3, 0, 0), "head": (4, 0, 0)}
IDLE_TWITCH: Pose = {"head": (14, 0, 22), "neck": (0, 0, 8), "chest": (2, 0, 0)}

# A four-beat lope: the legs and the front legs alternate.
LOPE_REACH: Pose = {
    "hips": (3, 0, 0),
    "spine": (0, 0, 5),
    "head": (6, 0, -4),
    "thigh.L": (-28, 0, 0),
    "thigh.R": (24, 0, 0),
    "shin.R": (20, 0, 0),
    "upper_arm.L": (22, 0, 0),
    "upper_arm.R": (-30, 0, 0),
}
LOPE_GATHER: Pose = {
    "hips": (-4, 0, 0),
    "spine": (-3, 0, 0),
    "head": (10, 0, 0),
    "thigh.L": (-8, 0, 0),
    "thigh.R": (6, 0, 0),
    "shin.R": (45, 0, 0),
    "upper_arm.L": (6, 0, 0),
    "upper_arm.R": (-8, 0, 0),
    "forearm.R": (40, 0, 0),
}

# Coils back on its haunches, one arm raised.
WINDUP_COIL: Pose = {
    "hips": (-10, 0, 0),
    "spine": (-8, 0, 0),
    "chest": (-4, 0, 0),
    "head": (-4, 0, 0),
    "thigh.L": (-12, 0, 0),
    "thigh.R": (-12, 0, 0),
    "shin.L": (18, 0, 0),
    "shin.R": (18, 0, 0),
    "upper_arm.R": (-55, 8, 0),
    "forearm.R": (-20, 0, 0),
}
WINDUP_REAR: Pose = {
    "hips": (-15, 0, 0),
    "spine": (-8, 0, 0),
    "chest": (-6, 0, 0),
    "head": (-10, 0, 0),
    "thigh.L": (-18, 0, 0),
    "thigh.R": (-18, 0, 0),
    "shin.L": (28, 0, 0),
    "shin.R": (28, 0, 0),
    "upper_arm.L": (-10, 0, 0),
    "upper_arm.R": (-115, 14, 0),
    "forearm.R": (-30, 0, 0),
}
WINDUP_HOLD: Pose = {
    "hips": (-20, 0, 0),
    "spine": (-10, 0, 0),
    "chest": (-6, 0, 0),
    "head": (-14, 0, 0),
    "thigh.L": (-22, 0, 0),
    "thigh.R": (-22, 0, 0),
    "shin.L": (34, 0, 0),
    "shin.R": (34, 0, 0),
    "upper_arm.L": (-14, 0, 0),
    "upper_arm.R": (-150, 16, 0),
    "forearm.R": (-25, 0, 0),
}

# A lunging swipe with the raised arm: contact on the first key.
SWING_LUNGE: Pose = {
    "hips": (16, 0, 0),
    "spine": (10, 0, 0),
    "chest": (6, 0, 0),
    "head": (-8, 0, 0),
    "thigh.L": (22, 0, 0),
    "thigh.R": (22, 0, 0),
    "upper_arm.L": (-20, 0, 0),
    "upper_arm.R": (-75, 6, 0),
    "forearm.R": (-10, 0, 0),
}
SWING_THROUGH: Pose = {
    "hips": (20, 0, 0),
    "spine": (12, 0, 0),
    "chest": (8, 0, 0),
    "head": (-4, 0, 0),
    "thigh.L": (24, 0, 0),
    "thigh.R": (24, 0, 0),
    "upper_arm.L": (-22, 0, 0),
    "upper_arm.R": (-35, -6, 0),
    "forearm.R": (10, 0, 0),
}
SWING_RECOVER: Pose = {
    "hips": (6, 0, 0),
    "spine": (4, 0, 0),
    "head": (4, 0, 0),
    "thigh.L": (8, 0, 0),
    "thigh.R": (8, 0, 0),
    "upper_arm.R": (-12, 0, 0),
}

# Knocked back onto its haunches.
HIT_SIT = _sym(
    {
        "hips": (-24, 0, 0),
        "spine": (-14, 0, 0),
        "chest": (-8, 0, 0),
        "head": (-22, 0, 0),
        "thigh.L": (-30, 0, 0),
        "shin.L": (42, 0, 0),
        "upper_arm.L": (-35, -12, 0),
        "forearm.L": (-15, 0, 0),
    }
)
HIT_EASE = _sym(
    {
        "hips": (-10, 0, 0),
        "spine": (-6, 0, 0),
        "head": (-8, 0, 0),
        "thigh.L": (-12, 0, 0),
        "shin.L": (16, 0, 0),
        "upper_arm.L": (-12, -4, 0),
    }
)

# Splays flat, limbs and streaks out.
DEATH_JOLT = _sym(
    {
        "hips": (-16, 0, 0),
        "spine": (-10, 0, 0),
        "head": (-26, 0, 0),
        "thigh.L": (-20, -10, 0),
        "upper_arm.L": (-45, -22, 0),
    }
)
DEATH_DROP = _sym(
    {
        "hips": (8, 0, 0),
        "spine": (8, 0, 0),
        "chest": (6, 0, 0),
        "head": (16, 0, 0),
        "thigh.L": (10, -40, 0),
        "upper_arm.L": (-10, -50, 0),
    }
)
DEATH_SPLAY = _sym(
    {
        "hips": (14, 0, 0),
        "spine": (10, 0, 0),
        "chest": (8, 0, 0),
        "head": (24, 0, 0),
        "thigh.L": (20, -65, 0),
        "shin.L": (-10, 0, 0),
        "upper_arm.L": (5, -72, 0),
        "forearm.L": (-10, 0, 0),
    }
)

# (frame, pose). The last key ends the clip; loops end on their first pose. Every key is grounded.
KEYS: dict[str, list[tuple[int, Pose]]] = {
    "Idle": [
        (1, NEUTRAL),
        (7, IDLE_BREATHE),
        (13, NEUTRAL),
        (17, IDLE_TWITCH),
        (19, NEUTRAL),
        (25, NEUTRAL),
    ],
    "Walk": [
        (1, LOPE_REACH),
        (4, LOPE_GATHER),
        (7, _mirror(LOPE_REACH)),
        (10, _mirror(LOPE_GATHER)),
        (13, LOPE_REACH),
    ],
    # The game drives this one by telegraph progress: the last third (frames 9-13) is the held pose.
    "WindUp": [
        (1, WINDUP_COIL),
        (5, WINDUP_REAR),
        (9, WINDUP_HOLD),
        (13, WINDUP_HOLD),
    ],
    # Contact on the first key: the hitbox spawns at Swung, when this clip starts.
    "Swing": [
        (1, SWING_LUNGE),
        (3, SWING_THROUGH),
        (7, SWING_RECOVER),
        (11, NEUTRAL),
    ],
    "Hit": [(1, HIT_SIT), (3, HIT_EASE), (5, HIT_EASE), (9, NEUTRAL)],
    # Front-loaded: DeathPop squashes the body away after 0.15 s (about frame 4).
    "Death": [(1, DEATH_JOLT), (3, DEATH_DROP), (5, DEATH_SPLAY), (13, DEATH_SPLAY)],
}


def build_actions(
    armature: bpy.types.Object, ob: bpy.types.Object
) -> list[bpy.types.Action]:
    """Keys every clip in KEYS, each pose grounded: the root's vertical bob puts the lowest vertex on the floor."""
    actions = []
    for name in rig.CLIPS:
        action = rig.new_action(armature, name)
        for frame, pose in KEYS[name]:
            local = _local(armature, _plant(pose))
            rig.key_pose(armature, action, frame, local)
            rig.key_pose(armature, action, frame, local, bob=-_lowest(ob))
        rig.make_constant(action)
        actions.append(action)
    rest_pose(armature)
    return actions


def build() -> bpy.types.Object:
    clear_scene()
    armature = rig.build_rig("bleed")
    ob = build_mesh(armature)
    build_material(ob)
    build_actions(armature, ob)
    return ob


if __name__ == "__main__":
    bleed = build()
    print(f"[build_bleed] {tri_count(bleed)} tris, {len(bleed.data.vertices)} verts")
    args = script_args()
    if args:
        save_blend(args[0])
