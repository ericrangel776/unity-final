"""Validate a character .blend and export its rig, mesh and clips to one FBX for Unity (docs/specs/m5.3-pipeline-pilot.md).

Usage (from the repo root; Blender 5.3):
    blender -b ArtSource/characters/blot.blend -P ArtSource/tools/export_character.py -- \
        Assets/_Project/Art/Models/Characters/blot.fbx [--tris 500-800]

The .blend must hold one armature built by rig_humanoid.py, one mesh skinned to it with one material and a <=128 px
image texture, and exactly the actions in rig_humanoid.CLIPS. The checks (all reported at once):
- every rig bone present, no extra bones except `weapon`;
- mesh tris within budget, smooth shading (the outline hull needs shared normals), feet on the ground (min z = 0),
  rigid skinning (each vertex on one bone);
- 24 fps; every key Constant; no translation except the root's vertical bob; no scale keys off 1.
The texture is copied to Art/Textures/<sub>/<material>.png, where Unity's ArtMaterialBinder looks for it. The axis
settings are the ones the 2-bone probe proved: front -Y in Blender faces +Z in Unity with Unity's axis bake off.
Exits with code 1 on any failure.
"""

import shutil
import sys
import traceback
from pathlib import Path

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
import rig_humanoid as rig
from fbx_common import ExportError, parse_output, scrub_source_path, unlink_textures

DEFAULT_TRIS = (500, 800)
MAX_TEXTURE = 128
EPS = 1e-4
GROUND_TOLERANCE = 0.01


def parse_tris(extra: list[str]) -> tuple[int, int]:
    if not extra:
        return DEFAULT_TRIS
    if len(extra) != 2 or extra[0] != "--tris":
        raise SystemExit("options: --tris MIN-MAX")
    low, high = (int(x) for x in extra[1].split("-"))
    return low, high


def the_one(kind: str) -> bpy.types.Object:
    found = [o for o in bpy.context.scene.objects if o.type == kind]
    if len(found) != 1:
        raise ExportError(f"expected exactly one {kind} object, found {len(found)}")
    return found[0]


def check_rig(armature: bpy.types.Object, problems: list[str]) -> None:
    names = {b.name for b in armature.data.bones}
    missing = [b for b in rig.required_bones() if b not in names]
    extra = sorted(names - set(rig.required_bones()) - set(rig.OPTIONAL_BONES))
    if missing:
        problems.append(f"missing bones: {missing}")
    if extra:
        problems.append(f"bones outside the shared rig: {extra}")


def check_mesh(
    mesh_obj: bpy.types.Object,
    armature: bpy.types.Object,
    tris: tuple[int, int],
    problems: list[str],
) -> None:
    mesh = mesh_obj.data
    count = sum(len(p.vertices) - 2 for p in mesh.polygons)
    if not tris[0] <= count <= tris[1]:
        problems.append(f"{count} tris, budget {tris[0]}-{tris[1]}")
    if not all(p.use_smooth for p in mesh.polygons):
        problems.append(
            "flat-shaded faces: use smooth shading so the outline hull has no gaps"
        )
    if not any(
        m.type == "ARMATURE" and m.object == armature for m in mesh_obj.modifiers
    ):
        problems.append("the mesh has no Armature modifier on the rig")
    low = min((mesh_obj.matrix_world @ v.co).z for v in mesh.vertices)
    if abs(low) > GROUND_TOLERANCE:
        problems.append(f"feet at z={low:.3f}, expected 0")
    bones = {b.name for b in armature.data.bones}
    groups = {g.index: g.name for g in mesh_obj.vertex_groups}
    loose = 0
    for v in mesh.vertices:
        on = [g for g in v.groups if g.weight > 0 and groups.get(g.group) in bones]
        if len(on) != 1:
            loose += 1
    if loose:
        problems.append(f"{loose} vertices not rigidly skinned to exactly one bone")
    if len(mesh.materials) != 1 or mesh.materials[0] is None:
        problems.append(f"expected one material, found {len(mesh.materials)}")


def texture_of(material: bpy.types.Material) -> bpy.types.Image | None:
    if material.node_tree is None:
        return None
    images = [
        n.image for n in material.node_tree.nodes if n.type == "TEX_IMAGE" and n.image
    ]
    return images[0] if images else None


def check_texture(
    mesh_obj: bpy.types.Object, problems: list[str]
) -> bpy.types.Image | None:
    if len(mesh_obj.data.materials) != 1 or mesh_obj.data.materials[0] is None:
        return None
    image = texture_of(mesh_obj.data.materials[0])
    if image is None:
        problems.append("the material has no image texture")
        return None
    if max(image.size) > MAX_TEXTURE:
        problems.append(
            f"texture {image.size[0]}x{image.size[1]}, max {MAX_TEXTURE} px"
        )
    return image


def check_actions(problems: list[str]) -> None:
    if (
        bpy.context.scene.render.fps != rig.FPS
        or bpy.context.scene.render.fps_base != 1.0
    ):
        problems.append(
            f"scene runs at {bpy.context.scene.render.fps} fps, expected {rig.FPS}"
        )
    names = sorted(a.name for a in bpy.data.actions)
    if names != sorted(rig.CLIPS):
        problems.append(f"actions {names}, expected exactly {sorted(rig.CLIPS)}")
    for action in bpy.data.actions:
        for fc in rig.action_fcurves(action):
            where = f"{action.name}: {fc.data_path}[{fc.array_index}]"
            if any(kp.interpolation != "CONSTANT" for kp in fc.keyframe_points):
                problems.append(f"{where} has keys that are not Constant")
            values = [kp.co[1] for kp in fc.keyframe_points]
            if fc.data_path.endswith(".location"):
                bob = (
                    fc.data_path == 'pose.bones["root"].location'
                    and fc.array_index == 1
                )
                if not bob and any(abs(v) > EPS for v in values):
                    problems.append(f"{where} moves (only the root's vertical bob may)")
            elif fc.data_path.endswith(".scale") and any(
                abs(v - 1) > EPS for v in values
            ):
                problems.append(f"{where} scales")


def copy_texture(image: bpy.types.Image, out: Path, material: str) -> Path:
    """Art/Models/<sub>/x.fbx -> Art/Textures/<sub>/<material>.png."""
    target = out.parents[2] / "Textures" / out.parent.name / f"{material}.png"
    target.parent.mkdir(parents=True, exist_ok=True)
    if image.packed_file is not None:
        target.write_bytes(image.packed_file.data)
    else:
        source = Path(bpy.path.abspath(image.filepath)).resolve()
        if not source.is_file():
            raise ExportError(f"texture file not found: {source}")
        if source != target:
            shutil.copyfile(source, target)
    return target


def export(out: Path, tris: tuple[int, int]) -> str:
    armature = the_one("ARMATURE")
    mesh_obj = the_one("MESH")
    problems: list[str] = []
    check_rig(armature, problems)
    check_mesh(mesh_obj, armature, tris, problems)
    image = check_texture(mesh_obj, problems)
    check_actions(problems)
    if problems:
        raise ExportError("refused:\n  - " + "\n  - ".join(problems))

    material = mesh_obj.data.materials[0].name
    texture = copy_texture(image, out, material)
    unlink_textures()
    if armature.animation_data is not None:
        armature.animation_data.action = (
            None  # export from the rest pose; every action is baked on its own
        )
    out.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(out),
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,  # changes only the mesh node of a skinned character; Unity handles the rest
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        armature_nodetype="NULL",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_triangles=True,
        colors_type="SRGB",
        path_mode="STRIP",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,  # every frame keyed; Unity's constant tangents hold each one
    )
    if not out.is_file():
        raise ExportError(f"export wrote nothing: {out}")
    scrub_source_path(out)
    return f"{len(armature.data.bones)} bones, {len(bpy.data.actions)} clips, texture -> {texture}"


if __name__ == "__main__":
    try:
        target, extra = parse_output(sys.argv, "export_character.py")
        summary = export(target, parse_tris(extra))
        print(f"[export_character] {target}: {summary}")
    except (
        ExportError,
        RuntimeError,
        OSError,
        ValueError,
    ):  # bpy operators raise RuntimeError
        traceback.print_exc()
        sys.exit(1)
