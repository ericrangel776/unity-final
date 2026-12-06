"""Build the three Elite accessories, one single-mesh .blend each, in Blot model space (docs/specs/m5.4a-misprints.md).

Run headless from the repo root (Blender 5.3); blot.blend must exist (build_blot.py), and it is only read:
    blender -b --factory-startup -P ArtSource/characters/build_accessories.py
Then export each with tools/export_fbx.py to Assets/_Project/Art/Models/Accessories/<name>.fbx.

Art brief (docs/design/story.md, art-direction.md): Face Down, a card-back mask in The House pattern over the face;
Blank Hand, one oversized pure-white (#F2F2FF) blank-card gauntlet; House Edge, gold dealer trim plus a wax-seal brooch.
House card-back #5B1F2E with gold #C9A04A. Budget: 50-150 tris, one material and one 64 px texture each.
The game parents each one to a Blot bone at spawn (CharacterModelRules.AccessoryBone): Face Down and House Edge to
`chest`, Blank Hand to `hand.R`. So each piece sits inside the bone's rigid band of the Blot body (chest: z 0.82-1.12)
or around its fist. Pieces hug the Blot's rest surface, found by ray casts against blot.blend's mesh.
"""

import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent if "__file__" in globals() else Path.cwd()
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))
from misprints import (
    INK,
    _finish,
    clear_scene,
    save_blend,
    save_texture_material,
    script_args,
    stamp_glyph,
    tri_count,
)

BLOT = HERE / "blot.blend"
SIZE = 64
HOUSE = (0x5B / 255, 0x1F / 255, 0x2E / 255)
HOUSE_DARK = (0x3B / 255, 0x14 / 255, 0x1E / 255)
GOLD = (0xC9 / 255, 0xA0 / 255, 0x4A / 255)
GOLD_DARK = (0x8E / 255, 0x6C / 255, 0x2A / 255)
BLANK = (0xF2 / 255, 0xF2 / 255, 0xFF / 255)
BLANK_EDGE = (0xD6 / 255, 0xD6 / 255, 0xE6 / 255)
FULL = (0.0, 0.0, 1.0, 1.0)


def blot_surface() -> BVHTree:
    """A BVH of the Blot's rest mesh in model space, read from blot.blend (which is left untouched)."""
    with bpy.data.libraries.load(str(BLOT), link=False) as (src, dst):
        dst.meshes = [n for n in src.meshes if n == "Blot"]
    me = dst.meshes[0]
    tree = BVHTree.FromPolygons(
        [v.co.copy() for v in me.vertices], [tuple(p.vertices) for p in me.polygons]
    )
    bpy.data.meshes.remove(me)
    return tree


def hit(tree: BVHTree, z: float, angle: float) -> tuple[Vector, Vector]:
    """The body surface straight out from the Blot's axis at height z, `angle` degrees from the front (-Y) toward its
    left (+X): the point and the outward horizontal direction."""
    a = math.radians(angle)
    out = Vector((math.sin(a), -math.cos(a), 0.0))
    origin = Vector((0.0, 0.0, z))
    location, _, _, _ = tree.ray_cast(origin, out, 2.0)
    if location is None:
        raise RuntimeError(f"no Blot surface at z={z}, angle={angle}")
    return location, out


def join(parts: list[bpy.types.Object], name: str) -> bpy.types.Object:
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = bpy.context.active_object
    ob.name = ob.data.name = name
    return ob


def _loft_sections(
    bm: bmesh.types.BMesh, sections: list[list[Vector]], closed: bool
) -> None:
    """Quads between consecutive cross-sections (each a loop of points); open ends are capped."""
    loops = [[bm.verts.new(p) for p in s] for s in sections]
    n = len(loops[0])
    for k in range(len(loops) - 1):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((loops[k][i], loops[k][j], loops[k + 1][j], loops[k + 1][i]))
    if not closed:
        bm.faces.new(loops[0])
        bm.faces.new(list(reversed(loops[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


# --- Face Down ---------------------------------------------------------------------------------------------------
MASK_ANGLES = (
    -42.0,
    42.0,
)  # the face is about 26 px of 128 around the body: +-37 degrees
MASK_HEIGHTS = (
    0.68,
    1.2,
)  # the spade's rows land between z 0.65 and 1.22 (chest band and its edges)
MASK_COLS, MASK_ROWS = 4, 5


def face_down(tree: BVHTree) -> bpy.types.Object:
    """A curved card slab over the face: front and back sheets following the body, joined by a rim."""
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    front, back = [], []
    for r in range(MASK_ROWS + 1):
        z = MASK_HEIGHTS[0] + (MASK_HEIGHTS[1] - MASK_HEIGHTS[0]) * r / MASK_ROWS
        fr, br = [], []
        for c in range(MASK_COLS + 1):
            a = MASK_ANGLES[0] + (MASK_ANGLES[1] - MASK_ANGLES[0]) * c / MASK_COLS
            p, out = hit(tree, z, a)
            fr.append(bm.verts.new(p + out * 0.055))
            br.append(bm.verts.new(p + out * 0.025))
        front.append(fr)
        back.append(br)
    for grid, flip in ((front, False), (back, True)):
        for r in range(MASK_ROWS):
            for c in range(MASK_COLS):
                quad = [grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]]
                bm.faces.new(list(reversed(quad)) if flip else quad)
    edge = (
        [(0, c) for c in range(MASK_COLS)]
        + [(r, MASK_COLS) for r in range(MASK_ROWS)]
        + [(MASK_ROWS, c) for c in range(MASK_COLS, 0, -1)]
        + [(r, 0) for r in range(MASK_ROWS, 0, -1)]
    )
    for i, (r, c) in enumerate(edge):
        r2, c2 = edge[(i + 1) % len(edge)]
        bm.faces.new((front[r][c], back[r][c], back[r2][c2], front[r2][c2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return join([_finish("Mask", bm, lambda co: "chest", FULL)], "elite_face_down")


def paint_face_down() -> "numpy.ndarray":  # noqa: F821
    """The House card back: oxblood, a gold border, a diamond lattice and a gold diamond in the middle."""
    import numpy as np

    img = np.empty((SIZE, SIZE, 3))
    img[:] = HOUSE
    ys, xs = np.mgrid[0:SIZE, 0:SIZE]
    # The front projection uses 0.1-0.9 of the square: the card edge is at 6 px.
    inner = (xs >= 6) & (xs < 58) & (ys >= 6) & (ys < 58)
    img[~inner] = GOLD
    img[inner & ((xs + ys) % 8 == 0)] = HOUSE_DARK
    img[inner & ((xs - ys) % 8 == 0)] = HOUSE_DARK
    img[inner & ((xs == 9) | (xs == 54) | (ys == 9) | (ys == 54))] = GOLD
    diamond = (np.abs(xs - 31.5) + np.abs(ys - 31.5)) <= 9
    img[diamond] = GOLD
    img[(np.abs(xs - 31.5) + np.abs(ys - 31.5)) <= 4] = HOUSE
    return img


# --- Blank Hand --------------------------------------------------------------------------------------------------
# The Blot's right fist (build_blot: between hand.R's head and tail, radius about 0.19).
FIST = Vector((-0.75, -0.02, 0.54))
GAUNTLET = [(0.3, 0.2), (0.5, 0.25), (0.68, 0.23), (0.76, 0.27)]  # (z, radius) rings
GAUNTLET_SIDES = 8


def blank_hand() -> bpy.types.Object:
    """An oversized faceted mitt of blank card around the fist and wrist, flared at the cuff."""
    sections = []
    for z, r in GAUNTLET:
        ring = []
        for i in range(GAUNTLET_SIDES):
            a = 2 * math.pi * (i + 0.5) / GAUNTLET_SIDES
            ring.append(Vector((FIST.x + r * math.cos(a), FIST.y + r * math.sin(a), z)))
        sections.append(ring)
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    _loft_sections(bm, sections, closed=False)
    return join(
        [_finish("Gauntlet", bm, lambda co: "hand.R", FULL)], "elite_blank_hand"
    )


def paint_blank_hand() -> "numpy.ndarray":  # noqa: F821
    """Pure blank card: the one near-white in combat, with faint card edges."""
    import numpy as np

    img = np.empty((SIZE, SIZE, 3))
    img[:] = BLANK
    ys, xs = np.mgrid[0:SIZE, 0:SIZE]
    img[(xs % 16 == 0) | (ys % 21 == 0)] = BLANK_EDGE
    return img


# --- House Edge --------------------------------------------------------------------------------------------------
BAND_Z = 0.98  # the middle of the chest band
BAND_HALF = 0.05
BAND_ANGLES = (50.0, 310.0)  # the sides and back: the front is the face
BAND_SEGMENTS = 12
BROOCH_ANGLE = 50.0  # on the Blot's left chest, at the band's front end
BROOCH_RADIUS = 0.1
BROOCH_SIDES = 8


def house_edge(tree: BVHTree) -> bpy.types.Object:
    """A gold trim band around the sides and back at chest height, and a wax-seal brooch where it ends at the front."""
    sections = []
    for k in range(BAND_SEGMENTS + 1):
        a = BAND_ANGLES[0] + (BAND_ANGLES[1] - BAND_ANGLES[0]) * k / BAND_SEGMENTS
        p, out = hit(tree, BAND_Z, a)
        base = Vector((p.x, p.y, BAND_Z))
        sections.append(
            [
                base + out * 0.02 + Vector((0, 0, -BAND_HALF)),
                base + out * 0.065 + Vector((0, 0, -BAND_HALF)),
                base + out * 0.065 + Vector((0, 0, BAND_HALF)),
                base + out * 0.02 + Vector((0, 0, BAND_HALF)),
            ]
        )
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    _loft_sections(bm, sections, closed=False)
    band = _finish("Band", bm, lambda co: "chest", (0.0, 0.0, 0.5, 1.0))

    p, out = hit(tree, BAND_Z, BROOCH_ANGLE)
    side = Vector((0, 0, 1)).cross(out).normalized()
    rings = []
    for depth in (0.04, 0.09):
        ring = []
        for i in range(BROOCH_SIDES):
            a = 2 * math.pi * (i + 0.5) / BROOCH_SIDES
            ring.append(
                p
                + out * depth
                + side * math.cos(a) * BROOCH_RADIUS
                + Vector((0, 0, math.sin(a) * BROOCH_RADIUS))
            )
        rings.append(ring)
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    _loft_sections(bm, rings, closed=False)
    seal = _finish("Seal", bm, lambda co: "chest", (0.5, 0.0, 1.0, 1.0))
    return join([band, seal], "elite_house_edge")


SEAL_MARK = [  # 7 x 7: the House diamond pressed into the wax
    "...#...",
    "..###..",
    ".#####.",
    "#######",
    ".#####.",
    "..###..",
    "...#...",
]


def paint_house_edge() -> "numpy.ndarray":  # noqa: F821
    """Left half: engraved gold trim. Right half: the wax seal, oxblood with a gold rim and a pressed diamond."""
    import numpy as np

    img = np.empty((SIZE, SIZE, 3))
    img[:] = GOLD
    ys, xs = np.mgrid[0:SIZE, 0:SIZE]
    trim = xs < 32
    img[trim & (ys % 10 < 2)] = GOLD_DARK
    img[trim & ((ys < 8) | (ys >= 56))] = INK  # the band's top and bottom edges
    seal = xs >= 32
    d = np.hypot(xs - 47.5, ys - 31.5)
    img[seal] = HOUSE_DARK
    img[seal & (d < 24)] = HOUSE
    img[seal & (d >= 20) & (d < 24)] = GOLD
    stamp_glyph(img, SEAL_MARK, 41, 38, 2, GOLD)
    return img


# --- build -------------------------------------------------------------------------------------------------------
ACCESSORIES = {
    "elite_face_down": (face_down, paint_face_down),
    "elite_blank_hand": (lambda tree: blank_hand(), paint_blank_hand),
    "elite_house_edge": (house_edge, paint_house_edge),
}


def build(out_dir: Path) -> dict[str, int]:
    tree = blot_surface()
    tris = {}
    for name, (make, paint) in ACCESSORIES.items():
        clear_scene()
        ob = make(tree)
        save_texture_material(ob, paint(), name, HERE / "textures" / f"{name}.png")
        tris[name] = tri_count(ob)
        save_blend(str(out_dir / f"{name}.blend"))
    return tris


if __name__ == "__main__":
    args = script_args()
    for name, count in build(Path(args[0]) if args else HERE).items():
        print(f"[build_accessories] {name}: {count} tris")
