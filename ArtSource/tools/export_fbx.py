"""Export every mesh in a .blend to one FBX that Unity imports at scale 1, with no root rotation.

Usage (from the repo root; Blender 5.3):
    blender -b ArtSource/environment/prop_chest.blend -P ArtSource/tools/export_fbx.py -- Assets/_Project/Art/Models/Props/prop_chest.fbx

Conventions (docs/design/art-direction.md): 1 unit = 1 m, the base at the origin, the front facing -Y in Blender,
which becomes +Z in Unity. Textures are not referenced in the FBX. Unity binds Art/Textures/<sub>/<material>.png to
Art/Models/<sub>/*.fbx by name. Exits with code 1 on any failure, so a shell or CI can catch it.
"""

import sys
import traceback
from pathlib import Path

import bpy


class ExportError(RuntimeError):
    """The .blend could not be exported."""


def parse_output(argv: list[str]) -> Path:
    args = argv[argv.index("--") + 1 :] if "--" in argv else []
    if len(args) != 1 or Path(args[0]).suffix.lower() != ".fbx":
        raise SystemExit("usage: blender -b <file.blend> -P export_fbx.py -- <out.fbx>")
    return Path(args[0]).resolve()


def unlink_textures() -> None:
    """Keep file paths out of the FBX. Unity binds the texture by name instead (ArtImportRules), so the FBX doesn't
    carry this machine's absolute paths. The exporter only writes images linked into a BSDF, so cutting those links in
    this throwaway headless session is enough. The .blend is never saved here.
    """
    for mat in bpy.data.materials:
        if mat.node_tree is None:
            continue
        for bsdf in (n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"):
            base = bsdf.inputs["Base Color"]
            if base.is_linked:
                base.default_value = (
                    1.0,
                    1.0,
                    1.0,
                    1.0,
                )  # the texture alone sets the colour in Unity
        for link in [
            lk for lk in mat.node_tree.links if lk.from_node.type == "TEX_IMAGE"
        ]:
            mat.node_tree.links.remove(link)


def scrub_source_path(out: Path) -> None:
    """Remove this machine's paths from the written FBX.

    The exporter stores the absolute .blend path in the header (SceneInfo `ApplicationNativeFile`), and that path
    includes the user's home folder. Binary FBX strings are length-prefixed, so the path is overwritten with the bare
    file name, padded with spaces to the same byte length, and every offset stays valid. The export then fails if the
    home folder still appears anywhere in the file.
    """
    data = out.read_bytes()
    source = bpy.data.filepath.encode("utf-8")
    if source:
        name = Path(bpy.data.filepath).name.encode("utf-8")
        data = data.replace(source, name.ljust(len(source), b" "))
    home = str(Path.home())
    for variant in {home, home.replace("\\", "/")}:
        if variant.encode("utf-8") in data:
            raise ExportError(f"the FBX still contains a local path under {variant}")
    out.write_bytes(data)


def export(out: Path) -> int:
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not meshes:
        raise ExportError(f"no mesh objects in {bpy.data.filepath}")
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
        target = parse_output(sys.argv)
        count = export(target)
        print(f"[export_fbx] {count} mesh(es) -> {target}")
    except (ExportError, RuntimeError, OSError):  # bpy operators raise RuntimeError
        traceback.print_exc()
        sys.exit(1)
