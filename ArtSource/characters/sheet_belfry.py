# Belfry checkpoint-2 sheet: turntable, 64 px silhouette lineup, game-camera scale shots, texture sheet.
import math
import os
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

OUT = str(Path(bpy.data.filepath).resolve().parents[2] / "TestResults" / "belfry_cp2")
os.makedirs(OUT, exist_ok=True)
O = bpy.data.objects
sc = bpy.context.scene
r = sc.render

saved = {
    "engine": r.engine,
    "x": r.resolution_x,
    "y": r.resolution_y,
    "pct": r.resolution_percentage,
    "cam": sc.camera,
    "vt": sc.view_settings.view_transform,
    "look": sc.view_settings.look,
    "film": r.film_transparent,
    "path": r.filepath,
    "hide": {o.name: o.hide_render for o in sc.objects},
}
added = []


def render(path, x, y):
    r.resolution_x, r.resolution_y, r.resolution_percentage = x, y, 100
    r.filepath = path
    bpy.ops.render.render(write_still=True)


def load(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1, :, :3]
    bpy.data.images.remove(img)
    return a


def cam(name, loc, target, ortho=None, lens=None):
    c = bpy.data.cameras.new(name)
    ob = bpy.data.objects.new(name, c)
    sc.collection.objects.link(ob)
    added.append(ob)
    ob.location = loc
    ob.rotation_euler = (
        (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    )
    if ortho:
        c.type = "ORTHO"
        c.ortho_scale = ortho
    if lens:
        c.lens = lens
    return ob


try:
    r.engine = "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    r.film_transparent = False
    sun_d = bpy.data.lights.new("LGT_Sheet_Sun", "SUN")
    sun_d.energy = 3.0
    sun = bpy.data.objects.new("LGT_Sheet_Sun", sun_d)
    sc.collection.objects.link(sun)
    added.append(sun)
    sun.rotation_euler = (
        Vector((0.55, 0.6, -0.58)).to_track_quat("-Z", "Y").to_euler()
    )  # light travels from upper-left-front
    world_bg = (
        sc.world.node_tree.nodes.get("Background") if sc.world.use_nodes else None
    )
    old_bg = None
    if world_bg:
        old_bg = (
            tuple(world_bg.inputs[0].default_value),
            world_bg.inputs[1].default_value,
        )
        world_bg.inputs[0].default_value = (0.20, 0.21, 0.26, 1)
        world_bg.inputs[1].default_value = 1.0

    # 1. turntable: Belfry alone, 8 views
    for o in sc.objects:
        if o.type == "MESH":
            o.hide_render = o.name != "Belfry"
    tiles = []
    for k in range(8):
        a = math.radians(-90 + 45 * k)
        tc = cam(
            f"CAM_TT_{k}",
            (12 * math.cos(a), 12 * math.sin(a), 1.8 + 12 * math.tan(math.radians(15))),
            (0, 0, 1.75),
            ortho=4.1,
        )
        sc.camera = tc
        p = os.path.join(OUT, f"turntable_{k}.png")
        render(p, 300, 420)
        tiles.append(load(p))
    turn = np.concatenate(tiles, 1)

    # 2. scale shots through the game camera (spawned 45 degrees off, and facing it), Nico and the Blot beside
    for o in sc.objects:
        if o.type == "MESH":
            o.hide_render = not (o.name == "Belfry" or o.name.startswith("REF_"))
    shots = []
    for cn in ("CAM_Belfry_Game", "CAM_Belfry_Game_Facing"):
        sc.camera = O[cn]
        p = os.path.join(OUT, f"scale_{cn}.png")
        render(p, 640, 400)
        shots.append(load(p))

    # 3. silhouettes at 64 px: flat black on white, front three-quarter
    r.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    keep_sh = (
        sh.light,
        sh.color_type,
        tuple(sh.single_color),
        sh.background_type,
        tuple(sh.background_color),
    )
    sh.light = "FLAT"
    sh.color_type = "SINGLE"
    sh.single_color = (0, 0, 0)
    sh.background_type = "VIEWPORT"
    sh.background_color = (1, 1, 1)
    sil = cam(
        "CAM_Sil",
        (1.35, -14, 1.85 + 14 * math.tan(math.radians(10))),
        (1.35, 0, 1.85),
        ortho=5.9,
    )
    sc.camera = sil
    p = os.path.join(OUT, "silhouette_64.png")
    render(p, 96, 64)
    s64 = load(p)
    s256 = s64.repeat(4, 0).repeat(4, 1)
    (
        sh.light,
        sh.color_type,
        sh.single_color,
        sh.background_type,
        sh.background_color,
    ) = (keep_sh[0], keep_sh[1], keep_sh[2], keep_sh[3], keep_sh[4])

    # 4. texture sheet: the 256 px atlas at 3x, nearest
    atlas = bpy.data.images["belfry"]
    A = np.array(atlas.pixels[:], dtype=np.float32).reshape(256, 256, 4)[::-1, :, :3]
    tex = A.repeat(3, 0).repeat(3, 1)

    # compose
    W = turn.shape[1]
    bg = np.array([0.13, 0.13, 0.15], np.float32)
    row2h = max(400, tex.shape[0])
    canvas = np.ones((turn.shape[0] + 16 + row2h, W, 3), np.float32) * bg
    canvas[: turn.shape[0]] = turn
    y = turn.shape[0] + 16
    x = 0
    for s in shots:
        canvas[y : y + s.shape[0], x : x + s.shape[1]] = s
        x += s.shape[1] + 8
    canvas[y : y + 256, x : x + 384] = s256
    x += 384 + 16
    tex = tex[:, : min(tex.shape[1], W - x)]
    canvas[y : y + tex.shape[0], x : x + tex.shape[1]] = tex
    sheet = bpy.data.images.new("belfry_cp2_sheet", W, canvas.shape[0], alpha=False)
    sheet.pixels[:] = np.concatenate(
        [canvas[::-1], np.ones(canvas.shape[:2] + (1,), np.float32)], -1
    ).ravel()
    sheet.filepath_raw = os.path.join(OUT, "belfry_checkpoint2.png")
    sheet.file_format = "PNG"
    sheet.save()
    bpy.data.images.remove(sheet)
    if world_bg and old_bg:
        world_bg.inputs[0].default_value = old_bg[0]
        world_bg.inputs[1].default_value = old_bg[1]
finally:
    for ob in added:
        data = ob.data
        bpy.data.objects.remove(ob)
        if isinstance(data, bpy.types.Camera):
            bpy.data.cameras.remove(data)
        elif isinstance(data, bpy.types.Light):
            bpy.data.lights.remove(data)
    r.engine = saved["engine"]
    r.resolution_x = saved["x"]
    r.resolution_y = saved["y"]
    r.resolution_percentage = saved["pct"]
    sc.camera = saved["cam"]
    r.filepath = saved["path"]
    sc.view_settings.view_transform = saved["vt"]
    sc.view_settings.look = saved["look"]
    r.film_transparent = saved["film"]
    for n, v in saved["hide"].items():
        if n in O:
            O[n].hide_render = v
print("sheet", os.path.join(OUT, "belfry_checkpoint2.png"))
