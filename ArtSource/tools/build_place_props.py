"""Build one place's props (M5.5, docs/specs/m5.5-environment.md) from ArtSource/environment/places.json.

Usage (from the repo root; Blender 5.3; run build_env_textures.py first):
    blender -b -P ArtSource/tools/build_place_props.py -- <key> [<key> ...]      (or "all")

For each place key it imports the Kenney pieces the place lists, rebuilds them in a fresh file:
- transforms baked, scaled (default x2: Kenney kit units are 1 m wall blocks), origin at the bottom centre;
- materials swapped for the place's own: a textured material gets tiles/<key>_<stem>.png (a palette ramp), the mini
  arcade colour map gets tiles/<key>_colormap.png, and flat kit colours become swatches of tiles/<key>_props.png;
- placed in Unity coordinates (Blender = (-x, -z, y)); obstacles are named OB_*, ledge and table-top decor DC_*.
It then checks the layout rules (below) and fails without saving on any violation, saves
ArtSource/environment/props_<key>.blend and exports Assets/_Project/Art/Models/Environment/Props/<key>_props.fbx.

Obstacle rules (gameplay): outside the central lane |x| < 4.5 (spawns, door, player start), inside the arena,
standing on the floor or on another obstacle, at most 2.2 m tall (the camera looks over them), and every gap to a wall
or another obstacle either closed (<= 0.1 m) or wide enough for the boss (>= 2.5 m). Decor stands on a far wall top
(y = 2, outside the arena), or inside an obstacle's footprint (on a desk), or is flat (a rug).
"""

import math
import random
import re
import sys
import traceback
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from env_places import GRID, KENNEY, ROOT, TILES, camel, load_places, swatch_order
from export_fbx import export
from fbx_common import ExportError

OUT_DIR = ROOT / "Assets/_Project/Art/Models/Environment/Props"
BLEND_DIR = ROOT / "ArtSource/environment"
DEFAULT_SCALE = 2.0
LANE = 4.5
INNER = 11.5
LEDGE_Y = 2.0
MAX_HEIGHT = 2.2
CLOSED = 0.1
OPEN = 2.5
EPS = 0.02
# Which way a kit piece's front points in Unity before rotation: glTF furniture faces +Z, Kenney FBX kits face -Z.
FRONT = {"furniture-kit": 0.0}
FBX_FRONT = 180.0
CELL = 1.0 / GRID
MARGIN = 0.02
TEXELS_PER_M = 32 / 128  # UV units per metre in a 128 px palette at 32 px/m


class LayoutError(Exception):
    pass


def unity_to_blender(x: float, y: float, z: float) -> Vector:
    return Vector((-x, -z, y))


def make_image_material(name: str, image_path: Path) -> bpy.types.Material:
    if not image_path.is_file():
        raise ExportError(f"missing texture {image_path}: run build_env_textures.py")
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = next((n for n in nt.nodes if n.type == "TEX_IMAGE"), None) or nt.nodes.new(
        "ShaderNodeTexImage"
    )
    tex.image = bpy.data.images.load(str(image_path), check_existing=True)
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs[0], bsdf.inputs[0])
    bsdf.inputs["Roughness"].default_value = 1.0
    return mat


def import_piece(kit: str, name: str) -> list[bpy.types.Object]:
    folder = KENNEY / kit / "models"
    before = set(bpy.data.objects)
    glb = folder / f"{name}.glb"
    if glb.is_file():
        bpy.ops.import_scene.gltf(filepath=str(glb))
    else:
        bpy.ops.import_scene.fbx(filepath=str(folder / f"{name}.fbx"))
    return [o for o in bpy.data.objects if o not in before]


class PieceBuilder:
    """Turns kit pieces into place meshes, one per (piece, scale), cached."""

    def __init__(self, key: str, spec: dict):
        self.key = key
        self.spec = spec
        self.swatches = swatch_order(spec)
        self.cache: dict[tuple, bpy.types.Mesh] = {}
        self.mats: dict[str, bpy.types.Material] = {}

    def material(self, kind: str, stem: str = "") -> bpy.types.Material:
        name = f"MAT_{camel(self.key)}_{camel(stem) if kind == 'ramp' else ('Colormap' if kind == 'colormap' else 'Props')}"
        if name not in self.mats:
            file = {
                "ramp": f"{self.key}_{stem}.png",
                "colormap": f"{self.key}_colormap.png",
                "props": f"{self.key}_props.png",
            }[kind]
            self.mats[name] = make_image_material(name, TILES / file)
        return self.mats[name]

    def swatch_index(self, piece: str, material: str) -> int:
        colour = self.spec.get("swatch_overrides", {}).get(piece, {}).get(
            material
        ) or self.spec.get("swatches", {}).get(material)
        if colour is None:
            raise ExportError(
                f"{self.spec['place']}: no swatch for {piece} material '{material}'"
            )
        return self.swatches.index(colour.upper())

    def mesh(self, kit: str, piece: str, scale) -> bpy.types.Mesh:
        s = tuple(scale) if isinstance(scale, (list, tuple)) else (scale, scale, scale)
        key = (kit, piece, s)
        if key in self.cache:
            return self.cache[key]
        objects = [o for o in import_piece(kit, piece) if o.type == "MESH"]
        bpy.context.view_layer.update()
        parts = []
        for o in objects:
            me = o.data.copy()
            me.transform(o.matrix_world)
            parts.append(me)
        # Merge the parts into one bmesh, converting materials face by face.
        bm = bmesh.new()
        target: list[bpy.types.Material] = []
        uv = bm.loops.layers.uv.verify()
        for me in parts:
            names = [re.sub(r"\.\d+$", "", m.name) if m else "" for m in me.materials]
            images = []
            for m in me.materials:
                img = None
                if m and m.node_tree:
                    img = next(
                        (
                            n.image
                            for n in m.node_tree.nodes
                            if n.type == "TEX_IMAGE" and n.image
                        ),
                        None,
                    )
                images.append(
                    Path(bpy.path.abspath(img.filepath)).stem if img else None
                )
            tmp = bmesh.new()
            tmp.from_mesh(me)
            tuv = tmp.loops.layers.uv.verify()
            for f in tmp.faces:
                mi = f.material_index if f.material_index < len(names) else 0
                stem = images[mi] if mi < len(images) else None
                if stem == "colormap":
                    mat = self.material("colormap")
                elif stem:
                    if stem not in self.spec.get("ramps", {}):
                        raise ExportError(
                            f"{self.spec['place']}: {piece} uses texture {stem}.png with no ramp"
                        )
                    mat = self.material("ramp", stem)
                else:
                    mat = self.material("props")
                    i = self.swatch_index(piece, names[mi] if mi < len(names) else "")
                    cx, cy = (
                        (i % GRID) * CELL,
                        1.0 - (i // GRID + 1) * CELL,
                    )  # image row 0 is the top
                    n = f.normal
                    ax = max(range(3), key=lambda k: abs(n[k]))
                    a, b = [k for k in range(3) if k != ax]
                    co = [(l.vert.co[a], l.vert.co[b]) for l in f.loops]
                    mu, mv = min(c[0] for c in co), min(c[1] for c in co)
                    for l, (u, v) in zip(f.loops, co):
                        uu = min(
                            (u - mu) * DEFAULT_SCALE * TEXELS_PER_M, CELL - 2 * MARGIN
                        )
                        vv = min(
                            (v - mv) * DEFAULT_SCALE * TEXELS_PER_M, CELL - 2 * MARGIN
                        )
                        l[tuv].uv = (cx + MARGIN + uu, cy + MARGIN + vv)
                if mat not in target:
                    target.append(mat)
                f.material_index = target.index(mat)
            tmp.to_mesh(me)
            tmp.free()
            # Append into the merged bmesh, keeping each face's (already remapped) material index.
            bm.verts.ensure_lookup_table()
            src = bmesh.new()
            src.from_mesh(me)
            suv = src.loops.layers.uv.verify()
            vmap = [bm.verts.new(v.co) for v in src.verts]
            for f in src.faces:
                try:
                    nf = bm.faces.new([vmap[v.index] for v in f.verts])
                except ValueError:
                    continue  # duplicate face
                nf.material_index = f.material_index
                for nl, sl in zip(nf.loops, f.loops):
                    nl[uv].uv = sl[suv].uv
            src.free()
            bpy.data.meshes.remove(me)
        for o in objects:
            bpy.data.objects.remove(o)
        for o in [o for o in bpy.data.objects if o.type == "EMPTY"]:
            bpy.data.objects.remove(o)
        mesh = bpy.data.meshes.new(
            f"SM_{camel(self.key)}_{camel(piece.replace('-', '_'))}"
        )
        bm.to_mesh(mesh)
        bm.free()
        for m in target:
            mesh.materials.append(
                m
            )  # face indices already point into target (appending doesn't reset them)
        mesh.transform(Matrix.Diagonal((*s, 1.0)))
        vs = [v.co for v in mesh.vertices]
        centre = Vector(
            (
                (max(v.x for v in vs) + min(v.x for v in vs)) / 2,
                (max(v.y for v in vs) + min(v.y for v in vs)) / 2,
                min(v.z for v in vs),
            )
        )
        mesh.transform(Matrix.Translation(-centre))
        mesh.use_fake_user = True
        self.cache[key] = mesh
        return mesh


def unity_bounds(o: bpy.types.Object) -> tuple[Vector, Vector]:
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    us = [Vector((-p.x, p.z, -p.y)) for p in pts]  # Unity (x, y, z)
    lo = Vector((min(u.x for u in us), min(u.y for u in us), min(u.z for u in us)))
    hi = Vector((max(u.x for u in us), max(u.y for u in us), max(u.z for u in us)))
    return lo, hi


def gap_xz(a: tuple[Vector, Vector], b: tuple[Vector, Vector]) -> float:
    dx = max(b[0].x - a[1].x, a[0].x - b[1].x, 0.0)
    dz = max(b[0].z - a[1].z, a[0].z - b[1].z, 0.0)
    if dx == 0.0 and dz == 0.0:
        return 0.0
    return math.hypot(dx, dz)


def check(objects: list[bpy.types.Object]) -> list[str]:
    errors = []
    obstacles = [(o, unity_bounds(o)) for o in objects if o.name.startswith("OB_")]
    decor = [(o, unity_bounds(o)) for o in objects if o.name.startswith("DC_")]
    for o, (lo, hi) in obstacles:
        if lo.x < LANE - EPS and hi.x > -LANE + EPS:
            errors.append(
                f"{o.name} x {lo.x:.2f}..{hi.x:.2f} enters the central lane |x| < {LANE}"
            )
        if (
            lo.x < -INNER - EPS
            or hi.x > INNER + EPS
            or lo.z < -INNER - EPS
            or hi.z > INNER + EPS
        ):
            errors.append(
                f"{o.name} leaves the arena ({lo.x:.2f},{lo.z:.2f})..({hi.x:.2f},{hi.z:.2f})"
            )
        if hi.y > MAX_HEIGHT + EPS:
            errors.append(f"{o.name} is {hi.y:.2f} m tall (max {MAX_HEIGHT})")
        for wall, gap in (
            ("west", lo.x + INNER),
            ("east", INNER - hi.x),
            ("south", lo.z + INNER),
            ("north", INNER - hi.z),
        ):
            if CLOSED < gap < OPEN:
                errors.append(
                    f"{o.name}: {gap:.2f} m gap to the {wall} wall (close it or leave {OPEN} m)"
                )
        if lo.y > EPS and not any(
            p is not o and gap_xz((lo, hi), b) == 0.0 and abs(b[1].y - lo.y) < 0.1
            for p, b in obstacles
        ):
            errors.append(f"{o.name} floats at y {lo.y:.2f}")
    # Touching obstacles (gap <= CLOSED) form one block; the gap between two blocks must be closed or >= OPEN.
    block = list(range(len(obstacles)))

    def root(i: int) -> int:
        while block[i] != i:
            block[i] = block[block[i]]
            i = block[i]
        return i

    for i in range(len(obstacles)):
        for j in range(i + 1, len(obstacles)):
            if gap_xz(obstacles[i][1], obstacles[j][1]) <= CLOSED:
                block[root(i)] = root(j)
    for i in range(len(obstacles)):
        for j in range(i + 1, len(obstacles)):
            if root(i) == root(j):
                continue
            g = gap_xz(obstacles[i][1], obstacles[j][1])
            if g < OPEN:
                errors.append(f"{obstacles[i][0].name} / {obstacles[j][0].name}: {g:.2f} m gap between blocks (need {OPEN} m)")
    for o, (lo, hi) in decor:
        on_ledge = lo.y >= LEDGE_Y - EPS and (
            lo.x >= INNER - EPS
            or hi.x <= -INNER + EPS
            or lo.z >= INNER - EPS
            or hi.z <= -INNER + EPS
        )
        flat = hi.y - lo.y <= 0.05
        on_obstacle = any(
            lo.x >= b[0].x - EPS
            and hi.x <= b[1].x + EPS
            and lo.z >= b[0].z - EPS
            and hi.z <= b[1].z + EPS
            for _, b in obstacles
        )
        if not (on_ledge or flat or on_obstacle):
            errors.append(
                f"{o.name} ({lo.x:.2f},{lo.y:.2f},{lo.z:.2f})..({hi.x:.2f},{hi.y:.2f},{hi.z:.2f}) is decor in the play area"
            )
        if on_ledge and (hi.x <= -INNER + EPS or hi.z <= -INNER + EPS):
            errors.append(
                f"{o.name} is on a near (south/west) wall top: it would block the camera"
            )
    return errors


def build(key: str, spec: dict) -> None:
    bpy.ops.wm.read_homefile(use_empty=True)
    scene = bpy.context.scene
    scene.name = "Props"
    col = bpy.data.collections.new("COL_Props")
    scene.collection.children.link(col)
    builder = PieceBuilder(key, spec)
    placed = []
    counts: dict[str, int] = {}
    for p in spec["props"]:
        kit, piece = p["piece"].split("/")
        mesh = builder.mesh(kit, piece, p.get("scale", DEFAULT_SCALE))
        prefix = "OB_" if p.get("obstacle") else "DC_"
        base = camel(piece.replace("-", "_"))
        counts[prefix + base] = counts.get(prefix + base, 0) + 1
        o = bpy.data.objects.new(f"{prefix}{base}_{counts[prefix + base]:02d}", mesh)
        col.objects.link(o)
        x, z = p["at"]
        o.location = unity_to_blender(x, p.get("y", 0.0), z)
        o.rotation_euler = (
            0.0,
            0.0,
            -math.radians(p.get("face", 0.0) - FRONT.get(kit, FBX_FRONT)),
        )
        placed.append(o)
    bpy.context.view_layer.update()
    errors = check(placed)
    tris = sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in placed)
    n_ob = sum(1 for o in placed if o.name.startswith("OB_"))
    if errors:
        raise LayoutError(f"{spec['place']}:\n  " + "\n  ".join(errors))
    blend = BLEND_DIR / f"props_{key}.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))
    out = OUT_DIR / f"{key}_props.fbx"
    export(out)
    print(
        f"[place_props] {key}: {len(placed)} props ({n_ob} obstacles), {tris} tris -> {blend.name}, {out.name}"
    )


if __name__ == "__main__":
    try:
        args = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
        places = load_places()
        keys = list(places) if args == ["all"] else args
        if not keys:
            raise SystemExit(
                "usage: blender -b -P build_place_props.py -- <key> [<key> ...] | all"
            )
        failed = []
        for k in keys:
            if k not in places:
                raise SystemExit(f"unknown place key {k}; known: {', '.join(places)}")
            random.seed(k)
            try:
                build(k, places[k])
            except LayoutError as e:
                print(f"[place_props] LAYOUT FAILED {e}")
                failed.append(k)
        if failed:
            sys.exit(1)
    except (ExportError, RuntimeError, OSError):
        traceback.print_exc()
        sys.exit(1)
