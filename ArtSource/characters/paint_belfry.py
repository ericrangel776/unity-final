# Belfry: UV, bake from the base (colour + AO), hand-paint the parts the base doesn't have, write the 256 px atlas.
# Run inside Blender on ArtSource/characters/belfry.blend:  exec(open(path).read())
import math
import os
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

O = bpy.data.objects
sc = bpy.context.scene
B = O["Belfry"]
me = B.data
SRC = ("SRC_BELL", "SRC_SHAFT", "SRC_HEAD", "SRC_ROOF")
OUT_PNG = str(Path(bpy.data.filepath).resolve().parent / "textures" / "belfry.png")
S = 1024
TAG_CHAIN, TAG_SEAL, TAG_INNER, TAG_CLAPPER = 1, 2, 3, 4
nface = (Matrix.Rotation(math.radians(-25), 3, "X") @ Vector((0, -1, 0))).normalized()


def hx(h):
    return np.array([int(h[i : i + 2], 16) / 255 for i in (0, 2, 4)], dtype=np.float32)


gi = {g.index: g.name for g in B.vertex_groups}


def ensure_object_mode():
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------- 1. UVs
def unwrap():
    ensure_object_mode()
    for o in bpy.context.selected_objects:
        o.select_set(False)
    B.hide_set(False)
    B.select_set(True)
    bpy.context.view_layer.objects.active = B
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    trees = []
    for n in SRC:
        s = O[n]
        sb = bmesh.new()
        sb.from_mesh(s.data)
        sb.transform(s.matrix_world)
        trees.append(
            (
                BVHTree.FromBMesh(sb),
                [s.data.materials[f.material_index].name for f in sb.faces],
            )
        )
        sb.free()
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(
        angle_limit=math.radians(60),
        island_margin=0.0,
        area_weight=0.0,
        correct_aspect=True,
        scale_to_bounds=False,
    )
    bpy.ops.object.mode_set(mode="OBJECT")
    inner = O["BLK_INNER"]
    ivs = {
        tuple(round(c, 4) for c in (inner.matrix_world @ v.co))
        for v in inner.data.vertices
    }
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.active
    dl = bm.verts.layers.deform.active
    tag = bm.faces.layers.int["paint"]
    for f in bm.faces:
        part = gi[max(f.verts[0][dl].items(), key=lambda kv: kv[1])[0]]
        t = f[tag]
        c = f.calc_center_median()
        if t == TAG_CHAIN:
            s = 2.0
        elif t == TAG_SEAL:
            s = 2.2
        elif t == TAG_INNER:
            s = 0.35
        elif t == TAG_CLAPPER:
            s = 0.7
        elif part == "face":
            s = (
                3.5
                if f.normal.dot(nface) > 0.9
                else (0.3 if f.normal.dot(nface) < -0.9 else 1.2)
            )
        elif part.startswith("hand"):
            s = 2.2 if f.normal.dot(nface) > 0.5 else 1.0
        elif part == "bell":
            s = 1.2
        elif all(tuple(round(x, 4) for x in v.co) in ivs for v in f.verts):
            s = 0.3
        else:
            best = None
            for tr, mats in trees:
                hit = tr.find_nearest(c)
                if hit[0] is not None and (best is None or hit[3] < best[1]):
                    best = (mats[hit[2]], hit[3])
            m = best[0] if best and best[1] < 0.06 else "Stone"
            s = 0.45 if "Wood" in m else 1.0
        if s != 1.0:
            for l in f.loops:
                l[uv].uv = l[uv].uv * s
    bm.to_mesh(me)
    bm.free()
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(
        rotate=True, margin=0.005, scale=True, shape_method="CONCAVE"
    )
    bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------- 2. bake
def bake():
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    keep = {"Belfry", *SRC}
    was = {o.name: o.hide_render for o in sc.objects}
    for o in sc.objects:
        o.hide_render = o.name not in keep
    for n in SRC:
        O[n].hide_set(False)
    flags = (
        "visible_camera",
        "visible_diffuse",
        "visible_glossy",
        "visible_transmission",
        "visible_volume_scatter",
        "visible_shadow",
    )
    for a in flags:
        setattr(B, a, False)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for n in SRC:
        O[n].select_set(True)
    B.select_set(True)
    bpy.context.view_layer.objects.active = B
    mat = me.materials[0]
    tex = mat.node_tree.nodes["BAKE_TARGET"]
    mat.node_tree.nodes.active = tex
    bk = sc.render.bake
    bk.use_selected_to_active = True
    bk.cage_extrusion = 0.05
    bk.max_ray_distance = 0.12
    bk.margin = 8
    bk.use_clear = True
    sc.world.light_settings.distance = 0.6
    out = {}
    try:
        for name, typ, spp in (
            ("belfry_bake_col", "DIFFUSE", 4),
            ("belfry_bake_ao", "AO", 64),
        ):
            img = bpy.data.images.get(name) or bpy.data.images.new(
                name, S, S, alpha=False
            )
            tex.image = img
            sc.cycles.samples = spp
            if typ == "DIFFUSE":
                bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"})
            else:
                bpy.ops.object.bake(type="AO")
            out[name] = np.array(img.pixels[:], dtype=np.float32).reshape(S, S, 4)
    finally:
        for a in flags:
            setattr(B, a, True)
        for n, v in was.items():
            O[n].hide_render = v
        for n in SRC:
            O[n].hide_set(True)
            O[n].hide_render = True
    return out["belfry_bake_col"][:, :, :3], out["belfry_bake_ao"][:, :, 0]


# ---------------------------------------------------------------- 3. paint
IV, BR, BRD, INK = hx("EFE6D2"), hx("B8913A"), hx("7E5E22"), hx("3A3328")
IRON, IRONL, IROND = hx("4A4A50"), hx("8A8A92"), hx("2A2A2E")
G, GD, GL = hx("1E5A3C"), hx("123A26"), hx("5FAE7C")
LIGHT = np.array([-0.55, -0.6, 0.58])
LIGHT /= np.linalg.norm(LIGHT)


def paint(out):
    painted = np.zeros((S, S), bool)
    bm = bmesh.new()
    bm.from_mesh(me)
    uvl = bm.loops.layers.uv.active
    dl = bm.verts.layers.deform.active
    tag = bm.faces.layers.int["paint"]
    front = [
        f
        for f in bm.faces
        if gi[max(f.verts[0][dl].items(), key=lambda kv: kv[1])[0]] == "face"
        and f.normal.dot(nface) > 0.9
    ]
    fv = {v for f in front for v in f.verts}
    fc = sum((v.co for v in fv), Vector()) / len(fv)
    R = max((v.co - fc).length for v in fv)
    up = (Vector((0, 0, 1)) - nface * nface.z).normalized()
    right = up.cross(nface).normalized()
    fcn, upn, rn = np.array(fc), np.array(up), np.array(right)

    def raster(tri, fn, grow=0.02):
        uv = np.array([[l[uvl].uv.x * S, l[uvl].uv.y * S] for l in tri])
        P = np.array([list(l.vert.co) for l in tri])
        N = np.array([list(l.vert.normal) for l in tri])
        x0, y0 = np.floor(uv.min(0)).astype(int) - 1
        x1, y1 = np.ceil(uv.max(0)).astype(int) + 1
        x0, y0 = max(x0, 0), max(y0, 0)
        x1, y1 = min(x1, S - 1), min(y1, S - 1)
        if x1 < x0 or y1 < y0:
            return
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        (ax, ay), (bx, by), (cx, cy) = uv
        d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(d) < 1e-9:
            return
        w0 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / d
        w1 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / d
        w2 = 1 - w0 - w1
        m = (w0 >= -grow) & (w1 >= -grow) & (w2 >= -grow)
        if not m.any():
            return
        pos = w0[..., None] * P[0] + w1[..., None] * P[1] + w2[..., None] * P[2]
        nrm = w0[..., None] * N[0] + w1[..., None] * N[1] + w2[..., None] * N[2]
        nrm /= np.maximum(np.linalg.norm(nrm, axis=-1, keepdims=True), 1e-6)
        rgb = fn(pos, nrm)
        yy, xx = np.nonzero(m)
        out[yy + y0, xx + x0] = rgb[m]
        painted[yy + y0, xx + x0] = True

    def flat(c):
        return lambda p, n: np.broadcast_to(c, p.shape).copy()

    def lit(c, lo=0.72, hi=0.42):
        return lambda p, n: np.clip(
            c * (lo + hi * np.clip(n @ LIGHT, 0, 1))[..., None], 0, 1
        )

    def dial(pos, n):
        d = pos - fcn
        u = d @ upn
        r = d @ rn
        rad = np.hypot(u, r) / R
        ang = (np.degrees(np.arctan2(r, u)) + 360) % 360
        shade = (
            1.0 - 0.12 * np.clip((rad - 0.6) / 0.4, 0, 1) + 0.05 * np.clip(u / R, 0, 1)
        )
        c = IV * shade[..., None]
        near = np.abs(((ang + 15) % 30) - 15)
        major = np.round(ang / 30) % 3 == 0
        tick = (
            (near < np.where(major, 4.2, 2.2))
            & (rad > np.where(major, 0.66, 0.76))
            & (rad < 0.9)
        )
        c[tick] = INK
        rim = rad >= 0.9
        c[rim] = BR * (0.9 + 0.12 * np.clip(u / R, -1, 1))[rim][..., None]
        c[rad < 0.11] = BRD
        return c

    def hand_front(pos, n):
        t = np.clip(np.linalg.norm(pos - fcn, axis=-1) / 1.9, 0, 1)
        return np.clip(BR[None, None, :] * (0.9 + 0.35 * t[..., None]), 0, 1)

    def bell(pos, n):
        lam = np.clip(n @ LIGHT, 0, 1)
        z = pos[..., 2]
        shade = 0.72 + 0.42 * lam
        shade = np.where(z < 0.09, 0.62 + 0.2 * lam, shade)
        shade = np.where((z > 0.70) & (z < 0.80), shade * 1.12, shade)
        return np.clip(BR * shade[..., None], 0, 1)

    def inner(pos, n):
        z = pos[..., 2]
        return np.clip(
            BRD * (0.35 + 0.5 * np.clip(1 - z / 0.66, 0, 1))[..., None], 0, 1
        )

    def strap_fn(f):
        # chain links along the strap's long axis; across-width coordinate from the centre line
        vs = [v.co for v in f.verts]
        e = max(
            ((vs[i], vs[(i + 1) % len(vs)]) for i in range(len(vs))),
            key=lambda ab: (ab[1] - ab[0]).length,
        )
        dirv = (e[1] - e[0]).normalized()
        c = f.calc_center_median()
        perp = f.normal.cross(dirv).normalized()
        half = max(abs((v - c).dot(perp)) for v in vs) or 1
        D, Pp, C = np.array(dirv), np.array(perp), np.array(c)

        def fn(pos, n):
            s = (pos - C) @ D
            w = np.abs((pos - C) @ Pp) / half
            k = np.floor(s / 0.085).astype(int) % 2
            t = (s / 0.085) % 1
            col = np.broadcast_to(IRON, pos.shape).copy()
            ring = (k == 0) & (w > 0.35)
            bar = (k == 1) & (w < 0.32)
            col[ring | bar] = IRONL
            col[(k == 0) & (w <= 0.35)] = IROND
            col[(t < 0.08) | (t > 0.92)] = IROND
            if (
                abs(f.normal.dot(Vector((0, 0, 1)))) > 0.5
                or f.normal.dot(Vector((c.x, c.y, 0)).normalized()) < 0.5
            ):
                col = col * 0.7
            return col

        return fn

    def seal_fn(f):
        c3 = f.calc_center_median()
        nrm = f.normal
        # find the seal's centre: the fan centre is the vertex shared by every top face; use the disc centre on z
        ctr = np.array([0.0, math.copysign(0.655 + 0.028 + 0.032, c3.y), 1.40])
        u = np.array([1.0, 0, 0])
        v = np.array([0, 0, 1.0])
        Rr = 0.16 * 0.92
        top = abs(nrm.y) > 0.9

        def fn(pos, n):
            d = pos - ctr
            x = (d @ u) * (-1 if c3.y > 0 else 1) / Rr
            z = (d @ v) / Rr
            r = np.hypot(x, z)
            col = (
                np.broadcast_to(G, pos.shape).copy()
                * (1.0 + 0.15 * np.clip(z, -1, 1))[..., None]
            )
            if not top:
                return np.broadcast_to(GD, pos.shape).copy()
            col[r > 0.8] = GD

            def disc(cx, cz, rr):
                return np.hypot(x - cx, z - cz) < rr

            club = (
                disc(0, 0.27, 0.21)
                | disc(-0.23, -0.03, 0.21)
                | disc(0.23, -0.03, 0.21)
                | ((np.abs(x) < 0.07) & (z > -0.5) & (z < 0.05))
                | ((np.abs(x) < 0.2) & (z > -0.56) & (z < -0.44))
            )
            col[club & (r <= 0.8)] = GL
            return np.clip(col, 0, 1)

        return fn

    for tri in bm.calc_loop_triangles():
        f = tri[0].face
        t = f[tag]
        part = gi[max(f.verts[0][dl].items(), key=lambda kv: kv[1])[0]]
        if t == TAG_CHAIN:
            raster(tri, strap_fn(f))
        elif t == TAG_SEAL:
            raster(tri, seal_fn(f))
        elif t == TAG_INNER:
            raster(tri, inner)
        elif t == TAG_CLAPPER:
            raster(tri, lit(IRON * 1.1, 0.6, 0.6))
        elif part == "face":
            dn = f.normal.dot(nface)
            raster(
                tri,
                dial
                if dn > 0.9
                else flat(hx("5A544A"))
                if dn < -0.9
                else flat(BR * 0.78),
            )
        elif part.startswith("hand"):
            dn = f.normal.dot(nface)
            raster(
                tri,
                hand_front if dn > 0.5 else flat(BR * 0.8) if dn < -0.5 else flat(BRD),
            )
        elif part == "bell":
            raster(tri, bell, grow=0.15)
    bm.free()
    return painted


def bleed(out, painted, n=4):
    empty = (out.sum(-1) < 0.02) & ~painted
    for _ in range(n):
        acc = np.zeros_like(out)
        cnt = np.zeros(painted.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sp = np.roll(painted, (dy, dx), (0, 1))
            acc += np.roll(out, (dy, dx), (0, 1)) * sp[..., None]
            cnt += sp
        g = empty & (cnt > 0)
        out[g] = acc[g] / cnt[g][..., None]
        painted |= g
        empty &= ~g


def run():
    unwrap()
    col, ao = bake()
    out = col * (0.55 + 0.45 * ao[:, :, None])
    painted = paint(out)
    painted |= out.sum(-1) > 0.02
    bleed(out, painted)
    small = out.reshape(256, 4, 256, 4, 3).mean((1, 3))
    img = bpy.data.images.get("belfry") or bpy.data.images.new(
        "belfry", 256, 256, alpha=False
    )
    img.pixels[:] = np.concatenate(
        [small, np.ones((256, 256, 1), np.float32)], -1
    ).ravel()
    img.filepath_raw = OUT_PNG
    img.file_format = "PNG"
    img.save()
    t = me.materials[0].node_tree.nodes["BAKE_TARGET"]
    t.image = img
    t.interpolation = "Closest"
    bpy.ops.wm.save_mainfile()
    return os.path.getsize(OUT_PNG)


print("atlas bytes", run())
