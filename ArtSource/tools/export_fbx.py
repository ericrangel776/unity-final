"""Export every mesh in a .blend to one FBX that Unity imports at scale 1, with no root rotation.

Usage (from the repo root; Blender 5.3):
    blender -b ArtSource/environment/prop_chest.blend -P ArtSource/tools/export_fbx.py -- Assets/_Project/Art/Models/Props/prop_chest.fbx

Conventions (docs/design/art-direction.md): 1 unit = 1 m, the base at the origin, the front facing -Y in Blender,
which becomes +Z in Unity. Textures are not referenced in the FBX: each material's image texture is copied to
Art/Textures/<sub>/<material>.png, where Unity's ArtMaterialBinder binds it to Art/Models/<sub>/*.fbx by name.
Exits with code 1 on any failure, so a shell or CI can catch it.
"""

import sys
import traceback
from pathlib import Path

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fbx_common import (
    ExportError,
    copy_texture,
    parse_output,
    scrub_source_path,
    texture_of,
    unlink_textures,
)


def export(out: Path) -> int:
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not meshes:
        raise ExportError(f"no mesh objects in {bpy.data.filepath}")
    for material in {m for o in meshes for m in o.data.materials if m is not None}:
        image = texture_of(material)
        if image is not None:
            copy_texture(image, out, material.name)
    unlink_textures()

    out.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(out),
        use_selection=False,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",  # Unity: scale 1 with Convert Units on
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,  # bake the axis change into the mesh: no -90 X root rotation
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_triangles=True,  # triangulate here so the tri count is the same in both tools
        colors_type="SRGB",
        path_mode="STRIP",
        add_leaf_bones=False,
        bake_anim=False,
    )
    if not out.is_file():
        raise ExportError(f"export wrote nothing: {out}")
    scrub_source_path(out)
    return len(meshes)


if __name__ == "__main__":
    try:
        target, extra = parse_output(sys.argv, "export_fbx.py")
        if extra:
            raise SystemExit(
                "usage: blender -b <file.blend> -P export_fbx.py -- <out.fbx>"
            )
        count = export(target)
        print(f"[export_fbx] {count} mesh(es) -> {target}")
    except (ExportError, RuntimeError, OSError):  # bpy operators raise RuntimeError
        traceback.print_exc()
        sys.exit(1)
