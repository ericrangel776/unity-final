"""The shared humanoid rig (docs/design/art-direction.md, "Rigs and animation") and helpers for stepped actions.

Build the template rig into a fresh .blend (Blender 5.3, from the repo root):
    blender -b --factory-startup -P ArtSource/tools/rig_humanoid.py -- ArtSource/characters/rig_humanoid.blend [base|blot|ghosting|bleed]

In a live session (the Blender MCP) or another script, import it instead:
    sys.path.insert(0, "<repo>/ArtSource/tools"); import rig_humanoid as rig
    arm = rig.build_rig("blot")
    act = rig.new_action(arm, "Swing")
    rig.key_pose(arm, act, 1, {"upper_arm.R": (0, 0, -60)})
    rig.make_constant(act)

Conventions: feet at the origin, front -Y, 1 unit = 1 m. Every bone has roll 0. `root` points straight up, so its
bone-local Y is world up: the only translation a clip may key is the root's local Y (the vertical bob). Every other
bone is animated by rotation only (XYZ Euler, in degrees in this module's API).
"""

import sys
from math import radians
from pathlib import Path

import bpy

FPS = 24
CLIPS = ("Idle", "Walk", "WindUp", "Swing", "Hit", "Death")
# Nico, the player (docs/specs/m5.4b-nico.md): one clip per Player.controller state.
PLAYER_CLIPS = (
    "Idle",
    "Run",
    "Dash",
    "Attack_Strike",
    "Attack_Throw",
    "Attack_Arcana",
    "Sleight_Strike",
    "Sleight_Throw",
    "Sleight_Arcana",
    "Heal",
    "Reload",
    "Hit",
    "Stun",
    "Death",
    "Victory",
)
CLIP_SETS = {"enemy": CLIPS, "player": PLAYER_CLIPS}
OPTIONAL_BONES = ("weapon",)

Vec = tuple[float, float, float]
# name -> (parent, head, tail). Side bones are given for .L (+X, the character's left when it faces -Y) and mirrored.
Table = dict[str, tuple[str | None, Vec, Vec]]

# About 1.6 m and 3.5 heads tall (the Wayfarer, Caster, Rusher).
BASE: Table = {
    "root": (None, (0, 0, 0), (0, 0, 0.2)),
    "hips": ("root", (0, 0, 0.72), (0, 0, 0.86)),
    "spine": ("hips", (0, 0, 0.86), (0, 0, 1.0)),
    "chest": ("spine", (0, 0, 1.0), (0, 0, 1.14)),
    "neck": ("chest", (0, 0, 1.14), (0, 0, 1.2)),
    "head": ("neck", (0, 0, 1.2), (0, 0, 1.6)),
    "upper_arm.L": ("chest", (0.17, 0, 1.12), (0.3, 0, 0.93)),
    "forearm.L": ("upper_arm.L", (0.3, 0, 0.93), (0.4, 0, 0.75)),
    "hand.L": ("forearm.L", (0.4, 0, 0.75), (0.46, 0, 0.64)),
    "thigh.L": ("hips", (0.1, 0, 0.72), (0.11, 0, 0.4)),
    "shin.L": ("thigh.L", (0.11, 0, 0.4), (0.11, 0, 0.08)),
    "foot.L": ("shin.L", (0.11, 0, 0.08), (0.11, -0.16, 0.0)),
}

# The Blot: a round, heavy mass about 1.6 m tall, short legs and stubby arms under it (docs/design/story.md).
BLOT: Table = {
    "root": (None, (0, 0, 0), (0, 0, 0.2)),
    "hips": ("root", (0, 0, 0.42), (0, 0, 0.6)),
    "spine": ("hips", (0, 0, 0.6), (0, 0, 0.82)),
    "chest": ("spine", (0, 0, 0.82), (0, 0, 1.05)),
    "neck": ("chest", (0, 0, 1.05), (0, 0, 1.15)),
    "head": ("neck", (0, 0, 1.15), (0, 0, 1.6)),
    "upper_arm.L": ("chest", (0.5, 0, 0.92), (0.66, 0, 0.77)),
    "forearm.L": ("upper_arm.L", (0.66, 0, 0.77), (0.73, 0, 0.62)),
    "hand.L": ("forearm.L", (0.73, 0, 0.62), (0.77, 0, 0.46)),
    "thigh.L": ("hips", (0.18, 0, 0.42), (0.2, 0, 0.24)),
    "shin.L": ("thigh.L", (0.2, 0, 0.24), (0.2, 0, 0.07)),
    "foot.L": ("shin.L", (0.2, 0, 0.07), (0.2, -0.17, 0.0)),
}

# The Ghosting (code: Caster): tall and thin, about 2.1 m at rest, to fill its 2.4 m capsule once it floats. Short legs
# hidden under the robe, long thin arms (docs/specs/m5.4a-misprints.md).
GHOSTING: Table = {
    "root": (None, (0, 0, 0), (0, 0, 0.2)),
    "hips": ("root", (0, 0, 0.85), (0, 0, 1.1)),
    "spine": ("hips", (0, 0, 1.1), (0, 0, 1.35)),
    "chest": ("spine", (0, 0, 1.35), (0, 0, 1.6)),
    "neck": ("chest", (0, 0, 1.6), (0, 0, 1.7)),
    "head": ("neck", (0, 0, 1.7), (0, 0, 2.1)),
    "upper_arm.L": ("chest", (0.2, 0, 1.56), (0.34, 0, 1.22)),
    "forearm.L": ("upper_arm.L", (0.34, 0, 1.22), (0.44, 0, 0.86)),
    "hand.L": ("forearm.L", (0.44, 0, 0.86), (0.48, 0, 0.66)),
    "thigh.L": ("hips", (0.1, 0, 0.85), (0.11, 0, 0.47)),
    "shin.L": ("thigh.L", (0.11, 0, 0.47), (0.11, 0, 0.1)),
    "foot.L": ("shin.L", (0.11, 0, 0.1), (0.11, -0.14, 0.0)),
}

# The Bleed (code: Rusher): a deep hunch, about 1.1 m to the tips of its back streaks, the spine about 30 degrees from horizontal, the long arms
# reaching the ground in front of the feet as front legs. Fits a 1.4 m capsule of radius 0.36.
BLEED: Table = {
    "root": (None, (0, 0, 0), (0, 0, 0.2)),
    "hips": ("root", (0, 0.22, 0.42), (0, 0.06, 0.51)),
    "spine": ("hips", (0, 0.06, 0.51), (0, -0.11, 0.61)),
    "chest": ("spine", (0, -0.11, 0.61), (0, -0.28, 0.71)),
    "neck": ("chest", (0, -0.28, 0.71), (0, -0.36, 0.77)),
    "head": ("neck", (0, -0.36, 0.77), (0, -0.5, 0.86)),
    "upper_arm.L": ("chest", (0.18, -0.22, 0.68), (0.24, -0.32, 0.4)),
    "forearm.L": ("upper_arm.L", (0.24, -0.32, 0.4), (0.26, -0.38, 0.1)),
    "hand.L": ("forearm.L", (0.26, -0.38, 0.1), (0.26, -0.52, 0.0)),
    "thigh.L": ("hips", (0.13, 0.22, 0.42), (0.15, 0.12, 0.24)),
    "shin.L": ("thigh.L", (0.15, 0.12, 0.24), (0.15, 0.22, 0.07)),
    "foot.L": ("shin.L", (0.15, 0.22, 0.07), (0.15, 0.08, 0.0)),
}

PRESETS: dict[str, Table] = {
    "base": BASE,
    "blot": BLOT,
    "ghosting": GHOSTING,
    "bleed": BLEED,
}
WEAPON: tuple[str, Vec] = (
    "hand.R",
    (0, -0.25, 0),
)  # parent and tail offset from the hand tip


def mirrored(name: str) -> str:
    return name[:-2] + ".R" if name.endswith(".L") else name


def _flip(v: Vec) -> Vec:
    return (-v[0], v[1], v[2])


def bone_table(preset: str = "base") -> list[tuple[str, str | None, Vec, Vec]]:
    """(name, parent, head, tail) for every bone, parents first, with the .R side mirrored from .L."""
    if preset not in PRESETS:
        raise ValueError(f"unknown preset {preset!r}; one of {sorted(PRESETS)}")
    rows = []
    for name, (parent, head, tail) in PRESETS[preset].items():
        rows.append((name, parent, head, tail))
        if name.endswith(".L"):
            rows.append(
                (mirrored(name), parent and mirrored(parent), _flip(head), _flip(tail))
            )
    return rows


def required_bones() -> list[str]:
    return [row[0] for row in bone_table("base")]


def build_rig(
    preset: str = "base", name: str = "Armature", with_weapon: bool = False
) -> bpy.types.Object:
    """Adds the rig to the current scene, at the origin, and makes it active. Pose bones use XYZ Euler."""
    data = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    bones = {}
    for bone_name, parent, head, tail in bone_table(preset):
        eb = data.edit_bones.new(bone_name)
        eb.head, eb.tail, eb.roll = head, tail, 0.0
        if parent:
            eb.parent = bones[parent]
        bones[bone_name] = eb
    if with_weapon:
        parent, offset = WEAPON
        hand = bones[parent]
        eb = data.edit_bones.new("weapon")
        eb.head = hand.tail
        eb.tail = tuple(h + o for h, o in zip(hand.tail, offset))
        eb.roll, eb.parent = 0.0, hand
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in rig.pose.bones:
        pb.rotation_mode = "XYZ"
    return rig


def action_fcurves(action: bpy.types.Action) -> list[bpy.types.FCurve]:
    """Every F-curve of a Blender 5 layered action (`action.fcurves` no longer exists)."""
    curves = []
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                curves.extend(bag.fcurves)
    return curves


def make_constant(action: bpy.types.Action) -> int:
    """Sets every key to Constant interpolation and returns the key count. Headless `keyframe_insert` ignores the
    "new keyframe interpolation" preference, so call this after keying."""
    count = 0
    for fc in action_fcurves(action):
        for kp in fc.keyframe_points:
            kp.interpolation = "CONSTANT"
            count += 1
    return count


def new_action(rig: bpy.types.Object, name: str) -> bpy.types.Action:
    """A fresh action (kept by a fake user so it survives saving) assigned to the rig."""
    old = bpy.data.actions.get(name)
    if old is not None:
        bpy.data.actions.remove(old)
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    if rig.animation_data is None:
        rig.animation_data_create()
    rig.animation_data.action = action
    return action


def key_pose(
    rig: bpy.types.Object,
    action: bpy.types.Action,
    frame: int,
    rotations: dict[str, Vec],
    bob: float = 0.0,
) -> None:
    """Keys a full pose at `frame`: every bone's rotation (degrees, XYZ; bones not named are at rest) and the root's
    vertical bob in metres. Keying every bone on every pose keeps the steps exact when clips are mixed."""
    unknown = set(rotations) - {pb.name for pb in rig.pose.bones}
    if unknown:
        raise ValueError(f"no such bones: {sorted(unknown)}")
    rig.animation_data.action = action
    bpy.context.scene.frame_set(
        frame
    )  # first: setting the frame re-evaluates the action and would undo the pose
    for pb in rig.pose.bones:
        pb.rotation_euler = tuple(
            radians(a) for a in rotations.get(pb.name, (0.0, 0.0, 0.0))
        )
        pb.keyframe_insert("rotation_euler", frame=frame)
    root = rig.pose.bones["root"]
    root.location = (0.0, bob, 0.0)
    root.keyframe_insert("location", frame=frame)


def new_scene() -> None:
    """An empty scene at 24 fps."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.render.fps_base = 1.0


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    if not args or Path(args[0]).suffix != ".blend":
        raise SystemExit(
            "usage: blender -b -P rig_humanoid.py -- <out.blend> [base|blot|ghosting|bleed]"
        )
    out = Path(args[0]).resolve()
    preset = args[1] if len(args) > 1 else "base"
    new_scene()
    build_rig(preset)
    out.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(out))
    print(f"[rig_humanoid] {preset} rig, {len(bone_table(preset))} bones -> {out}")
