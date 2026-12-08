"""Build the Ghosting (code: Caster) from scratch: rig, mesh, texture and the 6 stepped clips.

Run in a live session (the Blender MCP) or headless, from the repo root (Blender 5.3):
    blender -b --factory-startup -P ArtSource/characters/build_ghosting.py -- ArtSource/characters/ghosting.blend

Art brief (docs/design/story.md): tall and thin, a robe of folded card, a faint doubled image that floats. The trailing
copy is not modelled: the game draws it (GhostEcho). Budget (docs/design/art-direction.md): 500-800 tris, one 128 px
texture, the shared rig with the `ghosting` preset, every vertex rigidly bound to one bone. The robe hem sits at z=0 at
rest; every clip lifts the whole body 0.15-0.3 m with the root bob, so it floats (docs/specs/m5.4a-misprints.md).
Deterministic: fixed seeds, no other randomness.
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

NAME = "Ghosting"
MATERIAL = "ghosting"
TEXTURE = HERE / "textures" / "ghosting.png"
SEED = 11
BONES = rig.GHOSTING

# UV layout of the 128 px texture.
ROBE_RECT = (0.0, 0.25, 0.625, 1.0)
HEAD_RECT = (
    0.625,
    0.25,
    1.0,
    1.0,
)  # 48 x 96 px, so the face (the front quarter) gets about 12 px
UPPER_RECT = (0.0, 0.0, 0.25, 0.25)
SLEEVE_RECT = (0.25, 0.0, 0.5, 0.25)
HAND_RECT = (0.5, 0.0, 0.75, 0.25)
COLLAR_RECT = (0.75, 0.0, 1.0, 0.25)

# --- mesh --------------------------------------------------------------------------------------------------------
# The robe: a pleated cone of folded card. (z, radius) rings from the hem up to the shoulders.
ROBE_RINGS = [
    (0.0, 0.37),
    (0.28, 0.33),
    (0.58, 0.29),
    (0.88, 0.25),
    (1.12, 0.22),
    (1.36, 0.2),
    (1.56, 0.17),
    (1.66, 0.1),
]
PLEATS = 8  # 16 columns: each pleat is a ridge and a fold
FOLD_DEPTH = 0.84


def _robe_bone(co: Vector) -> str:
    z = co.z
    return "hips" if z < 1.1 else "spine" if z < 1.35 else "chest"


def _robe() -> bpy.types.Object:
    """A pleated cone with a seam column at the back, cylinder-mapped UVs (u around from the back, v up)."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    cols = 2 * PLEATS
    top = ROBE_RINGS[-1][0]
    rings = []
    for ring, (z, r) in enumerate(ROBE_RINGS):
        row = []
        for i in range(cols + 1):  # the seam column is doubled so u can run 0..1
            ang = (
                2 * math.pi * (i % cols) / cols
            )  # the doubled seam column sits on column 0
            fold = 1.0 if i % 2 == 0 else FOLD_DEPTH
            sway = (
                _lump(Vector((ang, z, 0)), 0.02, 1.7, (0.3, 2.1, 0.0))
                if 0 < ring < len(ROBE_RINGS) - 1
                else 0.0
            )
            rr = r * fold + sway
            # u = 0 at the back (+Y), 0.5 at the front (-Y).
            row.append(bm.verts.new((rr * math.sin(ang), rr * math.cos(ang), z)))
        rings.append(row)
    for k in range(len(rings) - 1):
        for i in range(cols):
            f = bm.faces.new(
                (rings[k][i], rings[k][i + 1], rings[k + 1][i + 1], rings[k + 1][i])
            )
            for loop, (ii, kk) in zip(
                f.loops, ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))
            ):
                loop[uvl].uv = (ii / cols, ROBE_RINGS[kk][0] / top)
    for k, v_at in ((0, 0.0), (len(rings) - 1, 1.0)):  # hem and shoulder caps
        z = ROBE_RINGS[k][0]
        centre = bm.verts.new((0, 0, z))
        for i in range(cols):
            tri = (
                (rings[k][i + 1], rings[k][i], centre)
                if k == 0
                else (rings[k][i], rings[k][i + 1], centre)
            )
            f = bm.faces.new(tri)
            for loop in f.loops:
                loop[uvl].uv = (0.5, v_at)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _finish("Robe", bm, _robe_bone, ROBE_RECT, sphere_uv=True)


def _head() -> bpy.types.Object:
    """A narrow, long head, tipped slightly forward, its face (u 0.25 of the sphere) to the front."""
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_uvsphere(
        bm, u_segments=10, v_segments=7, radius=1.0, calc_uvs=True
    )
    centre = Vector((0, -0.02, 1.88))
    for v in bm.verts:
        d = v.co.copy()
        c = Vector((d.x * 0.12, d.y * 0.11, d.z * 0.21))
        c.y -= 0.03 * max(d.z, 0.0)  # the crown leans forward
        v.co = centre + c
    return _finish("Head", bm, lambda co: "head", HEAD_RECT, sphere_uv=True)


def _collar() -> bpy.types.Object:
    """A stiff card collar standing around the neck."""
    bm = _cylinder((0, 0, 1.6), (0, 0, 1.74), 0.15, 0.12, ext=0.0, sides=8)
    return _finish("Collar", bm, lambda co: "chest", COLLAR_RECT)


def _arm(side: str) -> list[bpy.types.Object]:
    s = 1 if side == ".L" else -1

    def at(p) -> tuple[float, float, float]:
        return (p[0] * s, p[1], p[2])

    _, sh, el = BONES["upper_arm.L"]
    _, _, wr = BONES["forearm.L"]
    _, _, tip = BONES["hand.L"]
    parts = [
        _finish(
            "UpperArm" + side,
            _cylinder(at(sh), at(el), 0.065, 0.06),
            lambda co: "upper_arm" + side,
            UPPER_RECT,
        ),
        # The sleeve flares into a wide cuff that hides the wrist.
        _finish(
            "Sleeve" + side,
            _cylinder(at(el), at(wr), 0.06, 0.11),
            lambda co: "forearm" + side,
            SLEEVE_RECT,
        ),
    ]
    # A long, flat card hand.
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_cube(bm, size=1.0)
    mid = (Vector(at(wr)) + Vector(at(tip))) / 2
    axis = (Vector(at(tip)) - Vector(at(wr))).normalized()
    along = axis.to_track_quat(
        "Z", "Y"
    )  # the card's long side (local Z) follows the hand bone
    for v in bm.verts:
        v.co = mid + along @ Vector((v.co.x * 0.03, v.co.y * 0.075, v.co.z * 0.22))
    parts.append(_finish("Hand" + side, bm, lambda co: "hand" + side, HAND_RECT))
    return parts


def build_mesh(armature: bpy.types.Object) -> bpy.types.Object:
    noise.seed_set(SEED)
    parts = [_robe(), _head(), _collar(), *_arm(".L"), *_arm(".R")]
    return join_and_skin(parts, armature, NAME)


# --- texture -----------------------------------------------------------------------------------------------------
SIZE = 128
# A pale violet-grey card: lighter than the Blot's ink wash (it is the faint one), still mid-value enough that the
# hit flash and status tints read over it.
WASH = (0.66, 0.65, 0.76)
FOLD = (0.5, 0.49, 0.62)  # the shaded side of each pleat
# Face: the head's front (sphere u 0.25) in HEAD_RECT, a little above the middle.
FACE = (92, 84)
FACE_SCALE = 2  # 2x2 px cells, so the mark survives the low-res screen
CLUB = [  # 9 x 9, top row first: the Ghosting's smeared suit mark
    "...###...",
    "..#####..",
    "..#####..",
    "###.#.###",
    "#########",
    "###.#.###",
    "....#....",
    "...###...",
    "..#####..",
]
EYES = [(3, 4), (5, 4)]


def _paint() -> "numpy.ndarray":  # noqa: F821
    """The 128 px texture as an (H, W, 3) sRGB array, row 0 at the bottom (Blender's pixel order)."""
    import numpy as np

    rng = np.random.default_rng(SEED)
    img = np.empty((SIZE, SIZE, 3))
    img[:] = WASH
    ys, xs = np.mgrid[0:SIZE, 0:SIZE]
    robe = (ys >= SIZE // 4) & (xs < 80)

    # Pleats: 16 columns over 80 px; every second one is the shaded fold, with an ink crease on its edge.
    col = (xs * 16) // 80
    img[robe & (col % 2 == 1)] = FOLD
    crease = robe & ((xs * 16) % 80 < 16) & (col % 2 == 0)
    # Hem: a white card border with an ink line above it (the Misprints' shared card edge).
    hem = robe & (ys < 32 + 5)
    hem_line = robe & (ys >= 37) & (ys < 39)

    # Heavy misregistration: every ink line has a cyan copy 2 px left/up and a magenta copy 2 px right/down.
    ink = crease | hem_line
    for _ in range(9):  # a few long torn-card tears running down the robe
        x = int(rng.integers(2, 78))
        y0 = int(rng.integers(50, 120))
        for t in range(int(rng.integers(8, 20))):
            yy = y0 - t
            xx = x + (t // 5) * (1 if x < 40 else -1)
            if 39 <= yy < SIZE and 0 <= xx < 80:
                ink[yy, xx] = True
    cyan = np.roll(np.roll(ink, -2, axis=1), 2, axis=0) & robe & ~ink
    magenta = np.roll(np.roll(ink, 2, axis=1), -2, axis=0) & robe & ~ink
    img[cyan] = CYAN
    img[magenta] = MAGENTA
    img[ink] = INK
    img[hem] = CARD

    # Head: the wash, a card rim at the crown, and the smeared club with offset plates and two card eyes.
    head = (xs >= 80) & (ys >= 32)
    img[head & (ys >= 122)] = CARD
    k = FACE_SCALE
    left, top = glyph_origin(CLUB, FACE, k)
    stamp_glyph(img, CLUB, left, top, k, CYAN, -3, 2)
    stamp_glyph(img, CLUB, left, top, k, MAGENTA, 3, -2)
    for smear in (3, 6, 9):  # dragged downward, like a doubled exposure
        stamp_glyph(img, CLUB, left, top, k, INK, 0, -smear, every=2)
    stamp_glyph(img, CLUB, left, top, k, INK)
    for c, r in EYES:
        stamp_cell(img, left, top, k, c, r, CARD)

    # Collar: ink with a card rim. Sleeves: the fold colour with an ink cuff band and cyan/magenta edges.
    collar = (xs >= 96) & (ys < 32)
    img[collar] = INK
    img[collar & (ys >= 26)] = CARD
    img[(xs < 64) & (ys < 32)] = FOLD
    # The cuff band at the wrist (the bottom of the sleeve swatch), with offset plates.
    sleeve = (xs >= 32) & (xs < 64) & (ys < 32)
    img[sleeve & (ys >= 2) & (ys < 7)] = INK
    img[sleeve & (ys >= 7) & (ys < 8)] = CYAN
    img[sleeve & (ys >= 1) & (ys < 2)] = MAGENTA
    # Hands: plain card with an ink edge.
    hand = (xs >= 64) & (xs < 96) & (ys < 32)
    img[hand] = CARD
    img[hand & ((xs < 67) | (xs >= 93) | (ys < 3) | (ys >= 29))] = INK
    return img


def build_material(ob: bpy.types.Object) -> bpy.types.Material:
    """Paint the texture, save it to textures/ghosting.png and give the Ghosting one material using it."""
    return save_texture_material(ob, _paint(), MATERIAL, TEXTURE)


# --- animation ---------------------------------------------------------------------------------------------------
# Rig-space degrees (see misprints.py). The legs have no mesh: only the robe, arms and head carry the motion, and the
# float height (the hem's lowest point, in metres) is set per key, so it never touches the floor.
NEUTRAL: Pose = _sym({"upper_arm.L": (4, -6, 0), "forearm.L": (-10, 0, 0)})

IDLE_RISE = _sym(
    {
        "spine": (2, 0, 0),
        "head": (-4, 0, 0),
        "upper_arm.L": (0, -10, 0),
        "forearm.L": (-18, 0, 0),
    }
)
IDLE_SWAY = _sym(
    {
        "hips": (0, 4, 0),
        "spine": (0, -3, 0),
        "head": (0, 4, 0),
        "upper_arm.L": (6, -5, 0),
        "forearm.L": (-8, 0, 0),
    }
)

# Gliding: a slight lean (it also plays while retreating), sleeves trailing back.
WALK_A: Pose = {
    "hips": (5, 3, 0),
    "spine": (2, 0, 4),
    "head": (-5, 0, 0),
    "upper_arm.L": (18, -8, 0),
    "upper_arm.R": (12, 8, 0),
    "forearm.L": (6, 0, 0),
    "forearm.R": (2, 0, 0),
}
WALK_B: Pose = {
    "hips": (5, 0, 0),
    "spine": (2, 0, 0),
    "head": (-5, 0, 0),
    "upper_arm.L": (14, -7, 0),
    "upper_arm.R": (14, 7, 0),
    "forearm.L": (4, 0, 0),
    "forearm.R": (4, 0, 0),
}

# A cast gathering: arms rise out and up, the body lifts and leans back.
WINDUP_GATHER = _sym(
    {
        "hips": (-4, 0, 0),
        "chest": (-4, 0, 0),
        "upper_arm.L": (-20, -35, 0),
        "forearm.L": (-30, 0, 0),
    }
)
WINDUP_RISE = _sym(
    {
        "hips": (-8, 0, 0),
        "chest": (-8, 0, 0),
        "head": (-8, 0, 0),
        "upper_arm.L": (-60, -55, 0),
        "forearm.L": (-40, 0, 0),
    }
)
WINDUP_HOLD = _sym(
    {
        "hips": (-10, 0, 0),
        "chest": (-10, 0, 0),
        "head": (-10, 0, 0),
        "upper_arm.L": (-95, -45, 0),
        "forearm.L": (-35, 0, 0),
    }
)

# Both sleeves thrust forward: contact on the first key.
SWING_THRUST = _sym(
    {
        "hips": (10, 0, 0),
        "spine": (6, 0, 0),
        "chest": (6, 0, 0),
        "head": (4, 0, 0),
        "upper_arm.L": (-85, -8, 0),
        "forearm.L": (-4, 0, 0),
    }
)
SWING_FOLLOW = _sym(
    {
        "hips": (12, 0, 0),
        "spine": (8, 0, 0),
        "chest": (8, 0, 0),
        "upper_arm.L": (-75, -14, 0),
        "forearm.L": (-12, 0, 0),
    }
)
SWING_RECOVER = _sym(
    {"hips": (4, 0, 0), "upper_arm.L": (-25, -10, 0), "forearm.L": (-14, 0, 0)}
)

# Snaps back and turns edge-on, like a card seen from the side.
HIT_EDGE = _sym(
    {
        "hips": (-12, 0, 55),
        "spine": (-6, 0, 10),
        "head": (-14, 0, 0),
        "upper_arm.L": (30, -30, 0),
        "forearm.L": (10, 0, 0),
    }
)
HIT_EASE = _sym(
    {
        "hips": (-6, 0, 20),
        "spine": (-3, 0, 4),
        "head": (-6, 0, 0),
        "upper_arm.L": (14, -14, 0),
    }
)

# Folds flat and drops: the robe doubles over from the hips, arms spread like dropped cards.
DEATH_JOLT = _sym(
    {
        "hips": (-14, 0, 20),
        "chest": (-10, 0, 0),
        "head": (-20, 0, 0),
        "upper_arm.L": (40, -60, 0),
    }
)
DEATH_FOLD = _sym(
    {
        "hips": (35, 0, 10),
        "spine": (30, 0, 0),
        "chest": (25, 0, 0),
        "head": (20, 0, 0),
        "upper_arm.L": (-10, -70, 0),
        "forearm.L": (-20, 0, 0),
    }
)
DEATH_FLAT = _sym(
    {
        "hips": (60, 0, 10),
        "spine": (35, 0, 0),
        "chest": (30, 0, 0),
        "head": (20, 0, 0),
        "upper_arm.L": (-5, -80, 0),
        "forearm.L": (-25, 0, 0),
    }
)

# (frame, pose, float height of the lowest point in metres). The last key ends the clip; loops end on their first key.
Key = tuple[int, Pose, float]
KEYS: dict[str, list[Key]] = {
    "Idle": [
        (1, NEUTRAL, 0.2),
        (7, IDLE_RISE, 0.26),
        (13, NEUTRAL, 0.22),
        (19, IDLE_SWAY, 0.17),
        (25, NEUTRAL, 0.2),
    ],
    "Walk": [
        (1, WALK_A, 0.22),
        (5, WALK_B, 0.25),
        (9, _mirror(WALK_A), 0.22),
        (13, WALK_B, 0.19),
        (17, WALK_A, 0.22),
    ],
    # The game drives this one by telegraph progress: the last third (frames 9-13) is the held pose.
    "WindUp": [
        (1, WINDUP_GATHER, 0.22),
        (5, WINDUP_RISE, 0.26),
        (9, WINDUP_HOLD, 0.3),
        (13, WINDUP_HOLD, 0.3),
    ],
    # Contact on the first key: the hitbox spawns at Swung, when this clip starts.
    "Swing": [
        (1, SWING_THRUST, 0.24),
        (3, SWING_FOLLOW, 0.22),
        (7, SWING_RECOVER, 0.2),
        (11, NEUTRAL, 0.2),
    ],
    "Hit": [
        (1, HIT_EDGE, 0.24),
        (3, HIT_EASE, 0.21),
        (5, HIT_EASE, 0.21),
        (9, NEUTRAL, 0.2),
    ],
    # Front-loaded: DeathPop squashes the body away after 0.15 s (about frame 4).
    "Death": [
        (1, DEATH_JOLT, 0.28),
        (3, DEATH_FOLD, 0.18),
        (5, DEATH_FLAT, 0.12),
        (13, DEATH_FLAT, 0.12),
    ],
}


def build_actions(
    armature: bpy.types.Object, ob: bpy.types.Object
) -> list[bpy.types.Action]:
    """Keys every clip in KEYS; the root's vertical bob puts the lowest vertex at that key's float height."""
    actions = []
    for name in rig.CLIPS:
        action = rig.new_action(armature, name)
        for frame, pose, height in KEYS[name]:
            local = _local(armature, pose)
            rig.key_pose(armature, action, frame, local)
            rig.key_pose(armature, action, frame, local, bob=height - _lowest(ob))
        rig.make_constant(action)
        actions.append(action)
    rest_pose(armature)
    return actions


def build() -> bpy.types.Object:
    clear_scene()
    armature = rig.build_rig("ghosting")
    ob = build_mesh(armature)
    build_material(ob)
    build_actions(armature, ob)
    return ob


if __name__ == "__main__":
    ghosting = build()
    print(
        f"[build_ghosting] {tri_count(ghosting)} tris, {len(ghosting.data.vertices)} verts"
    )
    args = script_args()
    if args:
        save_blend(args[0])
