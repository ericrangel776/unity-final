"""Helpers shared by the headless FBX exporters (export_fbx.py for props and accessories, export_character.py for
characters).

Scripts run with `blender -b <file> -P tools/<script>.py`, which does not put tools/ on sys.path, so each exporter adds
its own folder before importing this module.
"""

import shutil
from pathlib import Path

import bpy


class ExportError(RuntimeError):
    """The .blend could not be exported."""


def parse_output(argv: list[str], script: str) -> tuple[Path, list[str]]:
    """The .fbx path after `--`, and any arguments after it."""
    args = argv[argv.index("--") + 1 :] if "--" in argv else []
    if not args or Path(args[0]).suffix.lower() != ".fbx":
        raise SystemExit(
            f"usage: blender -b <file.blend> -P {script} -- <out.fbx> [options]"
        )
    return Path(args[0]).resolve(), args[1:]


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


def texture_of(material: bpy.types.Material) -> bpy.types.Image | None:
    if material.node_tree is None:
        return None
    images = [
        n.image for n in material.node_tree.nodes if n.type == "TEX_IMAGE" and n.image
    ]
    return images[0] if images else None


def copy_texture(image: bpy.types.Image, out: Path, material: str) -> Path:
    """Art/Models/<sub>/x.fbx -> Art/Textures/<sub>/<material>.png (<sub> may be nested, e.g. Environment/Props)."""
    models = next((p for p in out.parents if p.name == "Models"), None)
    if models is None:
        raise ExportError(f"{out} is not under an Art/Models folder")
    target = models.parent / "Textures" / out.parent.relative_to(models) / f"{material}.png"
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
