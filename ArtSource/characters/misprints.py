"""Shared helpers for the Misprints (docs/specs/m5.4a-misprints.md): the Blot, the Ghosting and the Bleed.

Imported by the build_<character>.py scripts, which put this folder and ArtSource/tools on sys.path:
mesh pieces with rigid one-bone skinning, the shared print palette and glyph stamping, pose helpers in rig space,
grounding and scene reset. Everything is deterministic: noise needs `noise.seed_set` from the caller.
"""

import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Vector, noise

TOOLS = Path(__file__).resolve().parent.parent / "tools"
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))
import rig_humanoid as rig

# --- mesh --------------------------------------------------------------------------------------------------------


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


def join_and_skin(
    parts: list[bpy.types.Object], armature: bpy.types.Object, name: str
) -> bpy.types.Object:
    """Joins the parts into one mesh object named `name`, parented to and deformed by `armature`."""
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = ob.data.name = name
    ob.parent = armature
    ob.modifiers.new("Armature", "ARMATURE").object = armature
    return ob


# --- texture -----------------------------------------------------------------------------------------------------
# The shared print palette (docs/design/art-direction.md): ink, card white and the misregistered cyan/magenta plates.
INK = (0.16, 0.14, 0.24)
CARD = (0.93, 0.9, 0.84)
CYAN = (0.16, 0.71, 0.85)
MAGENTA = (0.85, 0.2, 0.55)

Glyph = list[str]  # rows of "#" (ink) and "." (clear), top row first


def glyph_origin(glyph: Glyph, centre: tuple[int, int], scale: int) -> tuple[int, int]:
    """(left, top) pixel of a glyph drawn `scale` px per cell, centred on `centre` (rows run downward from top)."""
    top = centre[1] + len(glyph) * scale // 2
    left = centre[0] - len(glyph[0]) * scale // 2
    return left, top


def stamp_cell(
    img,
    left: int,
    top: int,
    scale: int,
    c: int,
    r: int,
    color,
    ox: int = 0,
    oy: int = 0,
    every: int = 1,
) -> None:
    """Paints glyph cell (column c, row r) as a scale x scale block; `every` > 1 dithers it. u wraps around."""
    size = img.shape[1]
    for dy in range(scale):
        for dx in range(scale):
            x, y = left + c * scale + dx + ox, top - r * scale - dy + oy
            if (x + y) % every == 0:
                img[y, x % size] = color


def stamp_glyph(
    img,
    glyph: Glyph,
    left: int,
    top: int,
    scale: int,
    color,
    ox: int = 0,
    oy: int = 0,
    every: int = 1,
) -> None:
    """Paints every "#" cell of `glyph`, offset by (ox, oy) px: a misprinted plate is the same glyph, shifted."""
    for r, line in enumerate(glyph):
        for c, ch in enumerate(line):
            if ch == "#":
                stamp_cell(img, left, top, scale, c, r, color, ox, oy, every)


def save_texture_material(
    ob: bpy.types.Object, rgb, material: str, path: Path
) -> bpy.types.Material:
    """Saves an (H, W, 3) sRGB array (row 0 at the bottom) to `path` as PNG and gives `ob` one material using it,
    with nearest filtering."""
    import numpy as np

    h, w = rgb.shape[:2]
    rgba = np.concatenate([rgb, np.ones((h, w, 1))], axis=2)
    image = bpy.data.images.new(material, w, h, alpha=False)
    image.pixels.foreach_set(rgba.astype(np.float32).ravel())
    path.parent.mkdir(parents=True, exist_ok=True)
    image.filepath_raw = str(path)
    image.file_format = "PNG"
    image.save()

    mat = bpy.data.materials.new(material)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 1.0
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    tex.interpolation = "Closest"
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    return mat


# --- poses -------------------------------------------------------------------------------------------------------
# Poses are written in rig space, as if the parent were at rest, in degrees:
# X pitches (an upright bone tilts forward, front is -Y; a hanging limb swings back), Y rolls in the frontal plane
# (negative lifts a .L arm outward), Z twists around vertical. `_local` turns them into each bone's own Euler.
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


def rest_pose(armature: bpy.types.Object) -> None:
    """Unassigns the action and puts every bone back at rest, at frame 1."""
    armature.animation_data.action = None
    for pb in armature.pose.bones:
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
    bpy.context.scene.frame_set(1)


# --- scene -------------------------------------------------------------------------------------------------------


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


def save_blend(out: str) -> None:
    """Saves the current file to `out` with relative paths (no home-folder paths in a committed .blend)."""
    bpy.ops.wm.save_as_mainfile(filepath=str(Path(out).resolve()))
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_mainfile()


def script_args() -> list[str]:
    """The arguments after `--` on Blender's command line."""
    return sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []


def tri_count(ob: bpy.types.Object) -> int:
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)
