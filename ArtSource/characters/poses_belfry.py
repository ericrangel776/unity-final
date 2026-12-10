"""Belfry checkpoint-3 pose sheet: every key of every clip on the final mesh, one row per clip (rig_belfry.CLIPS order).

Run inside Blender on ArtSource/characters/belfry.blend after rig_belfry.py. Writes TestResults/belfry_cp3/.
Contact keys get a red bar under the tile: Swing and Sleight frame 1 (the hitbox spawns as the clip starts) and the
Walk steps (frames 1 and 9, the clapper knock).
"""

import math
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

OUT = Path(bpy.data.filepath).resolve().parents[2] / "TestResults" / "belfry_cp3"
CLIPS = (
    "Idle",
    "Walk",
    "WindUp",
    "Chime",
    "Swing",
    "SleightWindup",
    "Sleight",
    "Hit",
    "Slump",
    "Rewind",
    "Death",
)
CONTACT = {"Swing": {1}, "Sleight": {1}, "Walk": {1, 9}}
TW, TH, MAX_KEYS = 200, 250, 9


def key_frames(action: bpy.types.Action) -> list[int]:
    frames = set()
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                for fc in bag.fcurves:
                    frames.update(int(k.co[0]) for k in fc.keyframe_points)
    out = sorted(frames)
    while len(out) > MAX_KEYS:  # long loops (Rewind, SleightWindup): every other key
        out = out[::2]
    return out


def load(path: Path) -> np.ndarray:
    img = bpy.data.images.load(str(path), check_existing=False)
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1, :, :3]
    bpy.data.images.remove(img)
    return a


def run() -> Path:
    OUT.mkdir(parents=True, exist_ok=True)
    sc = bpy.context.scene
    r = sc.render
    objs = bpy.data.objects
    arm = objs["Armature"]
    saved = (
        r.engine,
        r.resolution_x,
        r.resolution_y,
        r.resolution_percentage,
        sc.camera,
        r.filepath,
        sc.view_settings.view_transform,
        {o.name: o.hide_render for o in sc.objects},
    )
    added = []
    try:
        r.engine = "BLENDER_EEVEE"
        sc.view_settings.view_transform = "Standard"
        r.resolution_x, r.resolution_y, r.resolution_percentage = TW, TH, 100
        for o in sc.objects:
            if o.type == "MESH":
                o.hide_render = o.name != "Belfry"
        sun_d = bpy.data.lights.new("LGT_Pose_Sun", "SUN")
        sun_d.energy = 3.0
        sun = objs.new("LGT_Pose_Sun", sun_d)
        sc.collection.objects.link(sun)
        added.append(sun)
        sun.rotation_euler = (
            Vector((-0.45, 0.8, -0.7)).to_track_quat("-Z", "Y").to_euler()
        )
        cam_d = bpy.data.cameras.new("CAM_Pose")
        cam_d.type, cam_d.ortho_scale = "ORTHO", 5.4
        cam = objs.new("CAM_Pose", cam_d)
        sc.collection.objects.link(cam)
        added.append(cam)
        target = Vector((0.35, -0.2, 1.75))
        cam.location = target + Vector((0.55, -1, 0.6)).normalized() * 14
        cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.camera = cam
        rows = []
        for clip in CLIPS:
            arm.animation_data.action = bpy.data.actions[clip]
            tiles = []
            for f in key_frames(bpy.data.actions[clip]):
                sc.frame_set(f)
                path = OUT / f"{clip}_{f:02d}.png"
                r.filepath = str(path)
                bpy.ops.render.render(write_still=True)
                t = load(path)
                bar = np.ones((8, TW, 3), np.float32) * (
                    np.array([0.85, 0.15, 0.15])
                    if f in CONTACT.get(clip, ())
                    else np.array([0.13, 0.13, 0.15])
                )
                tiles.append(np.concatenate([t, bar], 0))
            row = np.ones((TH + 8, TW * MAX_KEYS, 3), np.float32) * np.array(
                [0.13, 0.13, 0.15], np.float32
            )
            strip = np.concatenate(tiles, 1)
            row[:, : strip.shape[1]] = strip
            rows.append(row)
            rows.append(np.ones((6, TW * MAX_KEYS, 3), np.float32) * 0.05)
        sheet = np.concatenate(rows, 0)
        img = bpy.data.images.new(
            "belfry_cp3_sheet", sheet.shape[1], sheet.shape[0], alpha=False
        )
        img.pixels[:] = np.concatenate(
            [sheet[::-1], np.ones(sheet.shape[:2] + (1,), np.float32)], -1
        ).ravel()
        out = OUT / "belfry_checkpoint3_poses.png"
        img.filepath_raw = str(out)
        img.file_format = "PNG"
        img.save()
        bpy.data.images.remove(img)
        return out
    finally:
        arm.animation_data.action = None
        sc.frame_set(1)
        for ob in added:
            data = ob.data
            objs.remove(ob)
            if isinstance(data, bpy.types.Camera):
                bpy.data.cameras.remove(data)
            elif isinstance(data, bpy.types.Light):
                bpy.data.lights.remove(data)
        (
            r.engine,
            r.resolution_x,
            r.resolution_y,
            r.resolution_percentage,
            sc.camera,
            r.filepath,
            sc.view_settings.view_transform,
        ) = saved[:7]
        for n, v in saved[7].items():
            if n in objs:
                objs[n].hide_render = v
        for pb in arm.pose.bones:
            pb.rotation_euler = (0, 0, 0)
            pb.location = (0, 0, 0)
        _ = math  # keep the import for callers that extend the camera maths


if __name__ == "__main__":
    print("[poses_belfry]", run())
