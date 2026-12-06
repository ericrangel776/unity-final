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
from mathutils import Euler, Vector, noise

HERE = Path(__file__).resolve().parent if "__file__" in globals() else Path.cwd()
TOOLS = HERE.parent / "tools"
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))
import rig_humanoid as rig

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


def _lump(
    co: Vector, amp: float, freq: float, off: tuple[float, float, float]
) -> float:
    return noise.noise(co * freq + Vector(off)) * amp


def _finish(
    name: str, bm: bmesh.types.BMesh, bone_of, rect, sphere_uv: bool = False
) -> bpy.types.Object:
    """bmesh -> object: smooth faces, UVs squeezed into `rect`, one vertex group per bone (rigid)."""
    uvl = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
    u0, v0, u1, v1 = rect
    cos = [v.co for v in bm.verts]
    lo = Vector((min(c.x for c in cos), min(c.y for c in cos), min(c.z for c in cos)))
    hi = Vector((max(c.x for c in cos), max(c.y for c in cos), max(c.z for c in cos)))
    for f in bm.faces:
        f.smooth = True
        for loop in f.loops:
            if sphere_uv:
                uv = loop[uvl].uv
                loop[uvl].uv = (u0 + uv.x * (u1 - u0), v0 + uv.y * (v1 - v0))
            else:  # front projection into a swatch
                c = loop.vert.co
                fx = (c.x - lo.x) / max(hi.x - lo.x, 1e-6)
                fz = (c.z - lo.z) / max(hi.z - lo.z, 1e-6)
                loop[uvl].uv = (
                    u0 + (0.1 + 0.8 * fx) * (u1 - u0),
                    v0 + (0.1 + 0.8 * fz) * (v1 - v0),
                )
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    groups: dict[str, list[int]] = {}
    for v in me.vertices:
        groups.setdefault(bone_of(v.co), []).append(v.index)
    for bone, idx in groups.items():
        ob.vertex_groups.new(name=bone).add(idx, 1.0, "REPLACE")
    return ob


def _cylinder(
    a, b, r0: float, r1: float, ext: float = 0.04, sides: int = 6
) -> bmesh.types.BMesh:
    """A capped 6-sided tube from a to b, overlapping each joint by `ext` so bends don't open gaps."""
    bm = bmesh.new()
    a, b = Vector(a), Vector(b)
    axis = (b - a).normalized()
    side = axis.orthogonal().normalized()
    up = axis.cross(side)
    rings = []
    for p, r in ((a - axis * ext, r0), (b + axis * ext, r1)):
        ring = []
        for i in range(sides):
            ang = 2 * math.pi * i / sides
            ring.append(
                bm.verts.new(p + (side * math.cos(ang) + up * math.sin(ang)) * r)
            )
        rings.append(ring)
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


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
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    blot = bpy.context.active_object
    blot.name = blot.data.name = NAME
    blot.parent = armature
    blot.modifiers.new("Armature", "ARMATURE").object = armature
    return blot


# --- texture -----------------------------------------------------------------------------------------------------
SIZE = 128
WASH = (
    0.45,
    0.43,
    0.58,
)  # mid-value ink wash: hit flash, status and Elite tints multiply over it and still read
INK = (0.16, 0.14, 0.24)
CARD = (0.93, 0.9, 0.84)
CYAN = (0.16, 0.71, 0.85)
MAGENTA = (0.85, 0.2, 0.55)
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
    top = FACE[1] + len(SPADE) * k // 2
    left = FACE[0] - len(SPADE[0]) * k // 2

    def cell(c: int, r: int, color, ox: int = 0, oy: int = 0, every: int = 1) -> None:
        for dy in range(k):
            for dx in range(k):
                x, y = left + c * k + dx + ox, top - r * k - dy + oy
                if (x + y) % every == 0:
                    img[y, x % SIZE] = color

    def stamp(color, ox: int, oy: int, every: int = 1) -> None:
        for r, line in enumerate(SPADE):
            for c, ch in enumerate(line):
                if ch == "#":
                    cell(c, r, color, ox, oy, every)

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
    import numpy as np

    rgb = _paint()
    rgba = np.concatenate([rgb, np.ones((SIZE, SIZE, 1))], axis=2)
    image = bpy.data.images.new(MATERIAL, SIZE, SIZE, alpha=False)
    image.pixels.foreach_set(rgba.astype(np.float32).ravel())
    TEXTURE.parent.mkdir(parents=True, exist_ok=True)
    image.filepath_raw = str(TEXTURE)
    image.file_format = "PNG"
    image.save()

    mat = bpy.data.materials.new(MATERIAL)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 1.0
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    tex.interpolation = "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    blot.data.materials.clear()
    blot.data.materials.append(mat)
    return mat


# --- animation ---------------------------------------------------------------------------------------------------
# Poses are written in rig space, as if the parent were at rest, in degrees:
# X pitches (an upright bone tilts forward, front is -Y; a hanging limb swings back), Y rolls in the frontal plane
# (negative lifts a .L arm outward), Z twists around vertical. `_local` turns them into each bone's own Euler.
# The Blot's arms are too short to go overhead, so its big moves come from the whole body: the mass is the fist.
Pose = dict[str, tuple[float, float, float]]


def _mirror(pose: Pose) -> Pose:
    """Left-right mirror: swap .L/.R and flip roll and twist."""
    out: Pose = {}
    for bone, (x, y, z) in pose.items():
        side = rig.mirrored(bone) if bone.endswith(".L") else bone.replace(".R", ".L")
        out[side] = (x, -y, -z)
    return out


def _sym(pose: Pose) -> Pose:
    """Adds the mirrored .R entry for every .L entry."""
    out = dict(pose)
    for bone, (x, y, z) in pose.items():
        if bone.endswith(".L"):
            out[rig.mirrored(bone)] = (x, -y, -z)
    return out


def _lean(hips: float, legs: float = 0.0) -> Pose:
    """Tilt the whole mass from the hips; the thighs counter-rotate so the feet stay planted (plus `legs` of bend)."""
    return {
        "hips": (hips, 0, 0),
        "thigh.L": (-hips - legs, 0, 0),
        "thigh.R": (-hips - legs, 0, 0),
    }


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


def _flat_feet(pose: Pose) -> Pose:
    """Counter-rotates each foot by the leg chain's pitch (hips + thigh + shin) so it stays level on the floor."""
    out = dict(pose)
    hips = pose.get("hips", (0, 0, 0))[0]
    for side in (".L", ".R"):
        foot = "foot" + side
        if foot not in pose:
            chain = (
                hips
                + pose.get("thigh" + side, (0, 0, 0))[0]
                + pose.get("shin" + side, (0, 0, 0))[0]
            )
            out[foot] = (-chain, 0, 0)
    return out


def _lowest(blot: bpy.types.Object) -> float:
    """World z of the posed mesh's lowest vertex at the current frame."""
    bpy.context.view_layer.update()
    evaluated = blot.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = evaluated.to_mesh()
    try:
        return min((blot.matrix_world @ v.co).z for v in mesh.vertices)
    finally:
        evaluated.to_mesh_clear()


def _local(
    armature: bpy.types.Object, pose: Pose
) -> dict[str, tuple[float, float, float]]:
    """Rig-space Euler degrees -> each bone's local XYZ Euler degrees (rest^-1 * R * rest)."""
    out = {}
    for bone, angles in pose.items():
        rest = armature.data.bones[bone].matrix_local.to_quaternion()
        world = Euler(tuple(math.radians(a) for a in angles), "XYZ").to_quaternion()
        local = (rest.inverted() @ world @ rest).to_euler("XYZ")
        out[bone] = tuple(math.degrees(a) for a in local)
    return out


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
    armature.animation_data.action = None
    for pb in armature.pose.bones:  # back to the rest pose
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
    bpy.context.scene.frame_set(1)
    return actions


def clear_scene() -> None:
    """Empty the current file without resetting preferences (read_factory_settings would drop the MCP add-on)."""
    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for coll in (
        bpy.data.meshes,
        bpy.data.armatures,
        bpy.data.materials,
        bpy.data.actions,
        bpy.data.images,
        bpy.data.cameras,
        bpy.data.lights,
    ):
        for block in list(coll):
            coll.remove(block)
    scene = bpy.context.scene
    scene.render.fps, scene.render.fps_base = rig.FPS, 1.0


def build() -> bpy.types.Object:
    clear_scene()
    armature = rig.build_rig("blot")
    blot = build_mesh(armature)
    build_material(blot)
    build_actions(armature, blot)
    return blot


if __name__ == "__main__":
    blot = build()
    tris = sum(len(p.vertices) - 2 for p in blot.data.polygons)
    print(f"[build_blot] {tris} tris, {len(blot.data.vertices)} verts")
    args = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    if args:
        bpy.ops.wm.save_as_mainfile(filepath=str(Path(args[0]).resolve()))
        bpy.ops.file.make_paths_relative()  # no home-folder paths in the committed .blend
        bpy.ops.wm.save_mainfile()
