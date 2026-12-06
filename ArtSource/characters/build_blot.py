"""Build the Blot (code: Brute) from scratch: rig, mesh, texture and the 6 stepped clips.

Run in a live session (the Blender MCP) or headless, from the repo root (Blender 5.3):
    blender -b --factory-startup -P ArtSource/characters/build_blot.py -- ArtSource/characters/blot.blend

Art brief (docs/design/story.md): a heavy ink blot, round and crumpled into a fist-like mass, stubby arms; the bulk
silhouette. Budget (docs/design/art-direction.md): 500-800 tris, one 128 px texture, the shared humanoid rig with the
`blot` preset. Every vertex is rigidly bound to one bone. Deterministic: fixed noise seed, no randomness elsewhere.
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
    _flat_feet,
    _lean,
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

NAME = "Blot"
MATERIAL = "blot"
TEXTURE = HERE / "textures" / "blot.png"
SEED = 7

# UV layout of the 128 px texture: the body takes the top three quarters, limbs get swatches in the bottom strip.
BODY_RECT = (0.0, 0.25, 1.0, 1.0)
ARM_RECT = (0.0, 0.0, 0.25, 0.25)
FIST_RECT = (0.25, 0.0, 0.5, 0.25)
LEG_RECT = (0.5, 0.0, 0.75, 0.25)
FOOT_RECT = (0.75, 0.0, 1.0, 0.25)


def _body() -> bpy.types.Object:
    """The crumpled, top-heavy fist: a squashed UV sphere with a knuckle ridge across the upper front."""
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_uvsphere(
        bm, u_segments=16, v_segments=10, radius=1.0, calc_uvs=True
    )
    center = Vector((0, 0, 0.97))
    knuckles = [Vector((x, -0.72, 0.55)).normalized() for x in (-0.5, -0.17, 0.17, 0.5)]
    for v in bm.verts:
        d = v.co.copy()
        top = max(d.z, 0.0)
        widen = (
            1.0 + 0.16 * top - 0.12 * max(-d.z, 0.0)
        )  # heavy on top, tucked underneath
        c = Vector((d.x * 0.62 * widen, d.y * 0.54 * widen, d.z * 0.57))
        c.y -= 0.08 * top * top  # hunched forward (-Y)
        c.z -= 0.06 * max(-d.z, 0.0) ** 2
        knuckle = sum(math.exp(-((d - k).length ** 2) / 0.05) for k in knuckles)
        c += d.normalized() * (0.09 * knuckle + _lump(d, 0.08, 2.4, (3.1, 1.7, 0.4)))
        v.co = center + c

    def bone_of(co: Vector) -> str:
        z = co.z
        return (
            "hips"
            if z < 0.6
            else "spine"
            if z < 0.82
            else "chest"
            if z < 1.12
            else "head"
        )

    return _finish("Body", bm, bone_of, BODY_RECT, sphere_uv=True)


def _limbs(side: str) -> list[bpy.types.Object]:
    s = 1 if side == ".L" else -1
    bones = {
        b: rig.BLOT[b + ".L"]
        for b in ("upper_arm", "forearm", "hand", "thigh", "shin", "foot")
    }

    def at(p) -> tuple[float, float, float]:
        return (p[0] * s, p[1], p[2])

    def one(name: str):
        return lambda co: name + side

    parts = []
    _, sh, el = bones["upper_arm"]
    _, _, wr = bones["forearm"]
    _, _, tip = bones["hand"]
    parts.append(
        _finish(
            "UpperArm" + side,
            _cylinder(at(sh), at(el), 0.13, 0.12),
            one("upper_arm"),
            ARM_RECT,
        )
    )
    parts.append(
        _finish(
            "Forearm" + side,
            _cylinder(at(el), at(wr), 0.12, 0.11),
            one("forearm"),
            ARM_RECT,
        )
    )

    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    fist = (Vector(at(wr)) + Vector(at(tip))) / 2 + Vector((0, -0.02, 0))
    for v in bm.verts:
        d = v.co.copy()
        bump = _lump(d + Vector((s, 0, 0)), 0.03, 2.0, (0.2, 4.0, 1.0))
        v.co = fist + Vector((d.x * 0.18, d.y * 0.17, d.z * 0.19)) + d * bump
    parts.append(_finish("Fist" + side, bm, one("hand"), FIST_RECT))

    _, hip, knee = bones["thigh"]
    _, _, ankle = bones["shin"]
    parts.append(
        _finish(
            "Thigh" + side,
            _cylinder(at(hip), at(knee), 0.11, 0.095),
            one("thigh"),
            LEG_RECT,
        )
    )
    parts.append(
        _finish(
            "Shin" + side,
            _cylinder(at(knee), at(ankle), 0.095, 0.085),
            one("shin"),
            LEG_RECT,
        )
    )

    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_cube(bm, size=1.0)
    foot = Vector(at((ankle[0], -0.07, 0.06)))
    for v in bm.verts:
        v.co = foot + Vector((v.co.x * 0.22, v.co.y * 0.34, v.co.z * 0.12))
    parts.append(_finish("Foot" + side, bm, one("foot"), FOOT_RECT))
    return parts


def build_mesh(armature: bpy.types.Object) -> bpy.types.Object:
    noise.seed_set(SEED)
    parts = [_body(), *_limbs(".L"), *_limbs(".R")]
    return join_and_skin(parts, armature, NAME)


# --- texture -----------------------------------------------------------------------------------------------------
SIZE = 128
WASH = (
    0.45,
    0.43,
    0.58,
)  # mid-value ink wash: hit flash, status and Elite tints multiply over it and still read
# Pixel centre of the face on the body's front (u 0.25, v ~0.61); +x is the Blot's left.
FACE = (32, 78)
FACE_SCALE = 2  # each glyph cell is 2x2 px, so the face survives the low-res screen
SPADE = [  # 13 x 15, top row first
    "......#......",
    ".....###.....",
    "....#####....",
    "...#######...",
    "..#########..",
    ".###########.",
    "#############",
    "#############",
    "#############",
    ".#####.#####.",
    "..###..###...",
    "......#......",
    ".....###.....",
    "....#####....",
    "...#######...",
]
EYES = [
    (4, 6),
    (8, 6),
]  # punched-out card eyes inside the spade, (column, row) from its top-left


def _paint() -> "numpy.ndarray":  # noqa: F821
    """The 128 px texture as an (H, W, 3) sRGB array, row 0 at the bottom (Blender's pixel order)."""
    import numpy as np

    rng = np.random.default_rng(SEED)
    img = np.empty((SIZE, SIZE, 3))
    img[:] = WASH
    ys, xs = np.mgrid[0:SIZE, 0:SIZE]
    body = ys >= SIZE // 4

    # Ink blots: hard-edged blobs (u wraps around the body), with misprinted cyan/magenta fringes.
    field = np.zeros((SIZE, SIZE))
    count = 30
    for i in range(count):  # stratified around the body so the back gets its share
        cx = (i + rng.uniform(0, 1)) * SIZE / count
        cy = rng.uniform(SIZE * 0.28, SIZE * 0.97)
        r = rng.uniform(3.0, 9.0)
        dx = np.minimum(np.abs(xs - cx), SIZE - np.abs(xs - cx))
        field += np.exp(-(dx**2 + (ys - cy) ** 2) / (2 * r * r))
    face_box = (np.abs(xs - FACE[0]) < 18) & (np.abs(ys - FACE[1]) < 18)
    blots = (field > 0.55) & body & ~face_box
    cyan = np.roll(np.roll(blots, -1, axis=1), 1, axis=0) & ~blots & body
    magenta = np.roll(np.roll(blots, 1, axis=1), -1, axis=0) & ~blots & body
    img[cyan] = CYAN
    img[magenta] = MAGENTA
    img[blots] = INK

    # Card-white crumple ridges: short 1 px creases.
    for _ in range(11):
        x, y = rng.uniform(0, SIZE), rng.uniform(SIZE * 0.3, SIZE * 0.95)
        ang, length = rng.uniform(0, np.pi), int(rng.integers(5, 13))
        for t in range(length):
            px, py = int(x + t * np.cos(ang)) % SIZE, int(y + t * np.sin(ang))
            if SIZE // 4 <= py < SIZE and not face_box[py, px]:
                img[py, px] = CARD

    # Knuckle creases across the brow, above the face.
    for x in (25, 32, 39):
        for y in range(99, 109):
            img[y, x + (1 if y > 104 else 0)] = INK

    # The face: a smeared spade over offset cyan and magenta copies, with two card eyes.
    k = FACE_SCALE
    left, top = glyph_origin(SPADE, FACE, k)

    def cell(c: int, r: int, color) -> None:
        stamp_cell(img, left, top, k, c, r, color)

    def stamp(color, ox: int, oy: int, every: int = 1) -> None:
        stamp_glyph(img, SPADE, left, top, k, color, ox, oy, every)

    stamp(CYAN, -3, 2)
    stamp(MAGENTA, 3, -2)
    for smear in (5, 3):  # dithered smear dragged to the Blot's right
        stamp(INK, -smear, 0, every=2)
    stamp(INK, 0, 0)
    for c, r in EYES:
        cell(c, r, CARD)
        cell(c + 1, r, CARD)

    # Limb swatches: darker ink so the body carries the tints; fists get card knuckles, feet a card sole.
    limbs = ~body
    img[limbs] = (0.3, 0.28, 0.4)
    img[(xs >= 32) & (xs < 64) & limbs] = INK
    for x in range(38, 60, 5):
        img[22:24, x : x + 2] = CARD
    img[limbs & (xs >= 64)] = INK
    img[0:5, 96:128] = CARD
    return img


def build_material(blot: bpy.types.Object) -> bpy.types.Material:
    """Paint the texture, save it to textures/blot.png and give the Blot one material using it (nearest filtering)."""
    return save_texture_material(blot, _paint(), MATERIAL, TEXTURE)


# --- animation ---------------------------------------------------------------------------------------------------
# The Blot's arms are too short to go overhead, so its big moves come from the whole body: the mass is the fist.
NEUTRAL: Pose = _sym({"chest": (3, 0, 0), "upper_arm.L": (0, -6, 0)})

IDLE_UP = _sym(
    {
        "chest": (6, 0, 0),
        "head": (-4, 0, 0),
        "upper_arm.L": (4, -9, 0),
        "forearm.L": (-6, 0, 0),
    }
)
IDLE_SWAY = _sym(
    {
        "chest": (3, 0, 0),
        "spine": (0, 3, 0),
        "head": (0, -3, 0),
        "upper_arm.L": (0, -6, 0),
    }
)

WALK_CONTACT: Pose = {
    "spine": (4, 5, 8),
    "chest": (3, 0, 0),
    "thigh.L": (-30, 0, 0),
    "shin.L": (8, 0, 0),
    "thigh.R": (24, 0, 0),
    "shin.R": (20, 0, 0),
    "upper_arm.L": (28, -8, 0),
    "upper_arm.R": (-28, 8, 0),
}
WALK_PASS: Pose = {
    "spine": (4, -3, 0),
    "chest": (3, 0, 0),
    "thigh.R": (-8, 0, 0),
    "shin.R": (40, 0, 0),
    "upper_arm.L": (0, -8, 0),
    "upper_arm.R": (0, 8, 0),
}

WINDUP_CROUCH = _sym(
    {
        **_lean(10, legs=-12),
        "shin.L": (20, 0, 0),
        "spine": (8, 0, 0),
        "upper_arm.L": (-25, -10, 0),
        "forearm.L": (-20, 0, 0),
    }
)
WINDUP_REAR = _sym(
    {
        **_lean(-18),
        "spine": (-12, 0, 0),
        "chest": (-8, 0, 0),
        "head": (-6, 0, 0),
        "upper_arm.L": (55, -25, 0),
        "forearm.L": (50, 0, 0),
    }
)
WINDUP_HOLD = _sym(
    {
        **_lean(-24),
        "spine": (-16, 0, 0),
        "chest": (-12, 0, 0),
        "head": (-10, 0, 0),
        "upper_arm.L": (70, -30, 0),
        "forearm.L": (70, 0, 0),
    }
)

SWING_CONTACT = _sym(
    {
        **_lean(22, legs=10),
        "shin.L": (-8, 0, 0),
        "spine": (22, 0, 0),
        "chest": (14, 0, 0),
        "head": (8, 0, 0),
        "upper_arm.L": (-75, -12, 0),
        "forearm.L": (-15, 0, 0),
    }
)
SWING_THROUGH = _sym(
    {
        **_lean(26, legs=12),
        "shin.L": (-8, 0, 0),
        "spine": (26, 0, 0),
        "chest": (16, 0, 0),
        "head": (10, 0, 0),
        "upper_arm.L": (-55, -18, 0),
    }
)
SWING_RECOVER = _sym(
    {**_lean(8), "spine": (8, 0, 0), "chest": (5, 0, 0), "upper_arm.L": (-20, -10, 0)}
)

HIT_RECOIL = _sym(
    {
        **_lean(-12),
        "spine": (-12, 4, 0),
        "chest": (-8, 0, 0),
        "head": (-18, 6, 0),
        "upper_arm.L": (35, -25, 0),
        "forearm.L": (20, 0, 0),
    }
)
HIT_EASE = _sym(
    {
        **_lean(-6),
        "spine": (-7, 2, 0),
        "chest": (-4, 0, 0),
        "head": (-8, 2, 0),
        "upper_arm.L": (15, -14, 0),
    }
)

DEATH_JOLT = _sym(
    {
        **_lean(-20),
        "spine": (-20, 6, 0),
        "chest": (-14, 0, 0),
        "head": (-26, 8, 0),
        "upper_arm.L": (70, -40, 0),
        "forearm.L": (30, 0, 0),
    }
)
DEATH_BUCKLE = _sym(
    {
        **_lean(20, legs=25),
        "shin.L": (80, 0, 0),
        "spine": (20, -6, 0),
        "chest": (16, 0, 0),
        "head": (18, 0, 0),
        "upper_arm.L": (-10, -45, 0),
    }
)
DEATH_DOWN = _sym(
    {
        **_lean(28, legs=45),
        "shin.L": (110, 0, 0),
        "spine": (30, -8, 0),
        "chest": (20, 0, 0),
        "head": (24, 0, 0),
        "upper_arm.L": (-5, -65, 0),
    }
)

# (frame, pose). The last key ends the clip; loops end on their first pose. The root's vertical bob is not authored:
# each key is grounded (see `_ground`), so up-and-down motion comes from the legs.
KEYS: dict[str, list[tuple[int, Pose]]] = {
    "Idle": [(1, NEUTRAL), (7, IDLE_UP), (13, NEUTRAL), (19, IDLE_SWAY), (25, NEUTRAL)],
    "Walk": [
        (1, WALK_CONTACT),
        (5, WALK_PASS),
        (9, _mirror(WALK_CONTACT)),
        (13, _mirror(WALK_PASS)),
        (17, WALK_CONTACT),
    ],
    # The game drives this one by telegraph progress: the last third (frames 9-13) is the held pose.
    "WindUp": [
        (1, WINDUP_CROUCH),
        (5, WINDUP_REAR),
        (9, WINDUP_HOLD),
        (13, WINDUP_HOLD),
    ],
    # Contact on the first key: the hitbox spawns at Swung, when this clip starts.
    "Swing": [
        (1, SWING_CONTACT),
        (3, SWING_THROUGH),
        (7, SWING_RECOVER),
        (11, NEUTRAL),
    ],
    "Hit": [(1, HIT_RECOIL), (3, HIT_EASE), (5, HIT_EASE), (9, NEUTRAL)],
    # Front-loaded: DeathPop squashes the body away after 0.15 s (about frame 4).
    "Death": [(1, DEATH_JOLT), (3, DEATH_BUCKLE), (5, DEATH_DOWN), (13, DEATH_DOWN)],
}


def build_actions(
    armature: bpy.types.Object, blot: bpy.types.Object
) -> list[bpy.types.Action]:
    """Keys every clip in KEYS, each pose grounded: the root's vertical bob puts the lowest vertex on the floor."""
    actions = []
    for name in rig.CLIPS:
        action = rig.new_action(armature, name)
        for frame, pose in KEYS[name]:
            local = _local(armature, _flat_feet(pose))
            rig.key_pose(armature, action, frame, local)
            rig.key_pose(armature, action, frame, local, bob=-_lowest(blot))
        rig.make_constant(action)
        actions.append(action)
    rest_pose(armature)
    return actions


def build() -> bpy.types.Object:
    clear_scene()
    armature = rig.build_rig("blot")
    blot = build_mesh(armature)
    build_material(blot)
    build_actions(armature, blot)
    return blot


if __name__ == "__main__":
    blot = build()
    print(f"[build_blot] {tri_count(blot)} tris, {len(blot.data.vertices)} verts")
    args = script_args()
    if args:
        save_blend(args[0])
