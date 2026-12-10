"""Belfry's generic rig, rigid skin and the 11 stepped clips (docs/specs/m5.4c-belfry.md, "Clips").

Run inside Blender on ArtSource/characters/belfry.blend (the Blender MCP), after paint_belfry.py:
    exec(open("ArtSource/characters/rig_belfry.py").read())

Conventions as rig_humanoid.py: front -Y, feet at z = 0, `root` points up so its local Y is the vertical bob, every
other bone rotates only, 24 fps, every key Constant. Poses are written as rig-space rotations per bone (a quaternion
about a world axis, relative to the parent's motion) and converted to bone-local Eulers. Each pose is grounded: the
root's bob puts the lowest posed vertex on the floor, so a tilted bell rocks on its lip.
"""

import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector

# belfry.blend is in ArtSource/characters, so the repo is two folders up.
REPO = Path(bpy.data.filepath).resolve().parents[2]
for sub in ("ArtSource/tools", "ArtSource/characters"):
    p = str(REPO / sub)
    if p not in sys.path:
        sys.path.insert(0, p)
import rig_humanoid as rig

from misprints import _lowest, rest_pose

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

N_FACE = (
    Matrix.Rotation(math.radians(-25), 3, "X") @ Vector((0, -1, 0))
).normalized()  # the dial's normal
HUB = Vector((0.0, -0.876, 2.2))  # dial centre, where both hands pivot
HINGE = Vector(
    (0.0, -0.62, 2.2)
)  # where the face drum meets the wall: the head's nod pivot
HOUR_TIP = Vector((0.856, -1.315, 1.493))
MINUTE_TIP = Vector((-1.193, -1.38, 1.25))
ELBOW = 0.45  # the blade bone starts this far along each hand

Q = Quaternion


def _bones() -> list[tuple[str, str | None, Vector, Vector]]:
    rows = [
        ("root", None, Vector((0, 0, 0)), Vector((0, 0, 0.2))),
        ("bell", "root", Vector((0, 0, 0)), Vector((0, 0, 0.85))),
        ("clapper", "bell", Vector((0, 0, 0.66)), Vector((0, 0, 0.24))),
        ("tower", "bell", Vector((0, 0, 0.85)), Vector((0, 0, 1.8))),
        ("face", "tower", HINGE, HINGE + N_FACE * 0.3),
    ]
    for hand, tip in (("hand.hour", HOUR_TIP), ("hand.minute", MINUTE_TIP)):
        elbow = HUB + (tip - HUB) * ELBOW
        rows.append((hand, "face", HUB.copy(), elbow))
        rows.append((hand + ".blade", hand, elbow, tip.copy()))
    return rows


def build_rig(mesh: bpy.types.Object) -> bpy.types.Object:
    old = bpy.data.objects.get("Armature")
    if old is not None:
        bpy.data.objects.remove(old)
    data = bpy.data.armatures.new("Armature")
    arm = bpy.data.objects.new("Armature", data)
    mesh.users_collection[0].objects.link(arm)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    made = {}
    for name, parent, head, tail in _bones():
        eb = data.edit_bones.new(name)
        eb.head, eb.tail, eb.roll = head, tail, 0.0
        if parent:
            eb.parent = made[parent]
        made[name] = eb
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in arm.pose.bones:
        pb.rotation_mode = "XYZ"
    data.display_type = "STICK"
    arm.show_in_front = True
    return arm


def skin(mesh: bpy.types.Object, arm: bpy.types.Object) -> None:
    """Rigid: every vertex on exactly one bone. The outer part of each hand moves to its blade bone."""
    for hand, tip in (("hand.hour", HOUR_TIP), ("hand.minute", MINUTE_TIP)):
        blade = mesh.vertex_groups.get(hand + ".blade") or mesh.vertex_groups.new(
            name=hand + ".blade"
        )
        upper = mesh.vertex_groups[hand]
        axis = tip - HUB
        groups = {g.index: g.name for g in mesh.vertex_groups}
        for v in mesh.data.vertices:
            g = max(v.groups, key=lambda e: e.weight)
            if (
                groups[g.group] == hand
                and (v.co - HUB).dot(axis) / axis.length_squared > ELBOW
            ):
                upper.remove([v.index])
                blade.add([v.index], 1.0, "REPLACE")
    for m in [m for m in mesh.modifiers if m.type == "ARMATURE"]:
        mesh.modifiers.remove(m)
    mod = mesh.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    mesh.parent = arm


# --- poses ------------------------------------------------------------------------------------------------------


def rot(axis: Vector, deg: float) -> Quaternion:
    return Q(axis, math.radians(deg))


X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))


def pose(
    roll=0.0,  # bell tilt sideways, + leans to +X (its left)
    pitch=0.0,  # bell tilt, + leans forward (-Y)
    twist=0.0,  # tower turn about up, + turns its face toward +X
    lag=0.0,  # tower roll on top of the bell's (the body follows a beat late)
    nod=0.0,  # face nods forward (+) or tips up (-)
    hour=0.0,  # hand spins about the dial: + is anticlockwise as seen from the front
    minute=0.0,
    hour_bend=0.0,  # blade bend at the elbow, same sense
    minute_bend=0.0,
    clapper=0.0,  # clapper swing sideways inside the bell, + toward +X
) -> dict[str, Quaternion]:
    return {
        "bell": rot(Y, roll) @ rot(X, pitch),
        "tower": rot(Y, lag) @ rot(Z, twist),
        "face": rot(X, nod),
        "hand.hour": rot(N_FACE, hour),
        "hand.minute": rot(N_FACE, minute),
        "hand.hour.blade": rot(N_FACE, hour_bend),
        "hand.minute.blade": rot(N_FACE, minute_bend),
        "clapper": rot(Y, clapper),
    }


def _local(
    arm: bpy.types.Object, p: dict[str, Quaternion]
) -> dict[str, tuple[float, float, float]]:
    out = {}
    for bone, q in p.items():
        rest = arm.data.bones[bone].matrix_local.to_quaternion()
        local = (rest.inverted() @ q @ rest).to_euler("XYZ")
        out[bone] = tuple(math.degrees(a) for a in local)
    return out


# Hands at rest point to about 4:40 (hour, lower right) and 7:40 (minute, lower left): arms hanging at its sides.
# "Up" for a hand is anticlockwise for the hour hand (right side) and clockwise for the minute hand (left side).
NEUTRAL = pose()
RAISED = pose(
    pitch=-6, nod=-8, hour=100, minute=-100, hour_bend=25, minute_bend=-25
)  # both blades drawn up and back
DROOP = pose(
    roll=9, lag=3, nod=14, hour=-50, minute=40, hour_bend=-8, minute_bend=6
)  # hands at 6:30, leaning

KEYS: dict[str, list[tuple[int, dict]]] = {
    # Slow sway; the minute hand ticks.
    "Idle": [
        (1, pose()),
        (9, pose(roll=1.5, lag=-0.5, minute=-6)),
        (17, pose(minute=-6)),
        (25, pose(roll=-1.5, lag=0.5)),
        (33, pose()),
    ],
    # The bell-rock: tilt, step, tilt the other way. The clapper knocks the low side on each contact.
    "Walk": [
        (1, pose(roll=-9, lag=3, hour=8, minute=8, clapper=-16)),
        (3, pose(roll=-6, lag=4, hour=6, minute=6, clapper=-6)),
        (5, pose(roll=0, lag=2, hour=0, minute=0, clapper=4)),
        (7, pose(roll=6, lag=-1, hour=-6, minute=-6, clapper=8)),
        (9, pose(roll=9, lag=-3, hour=-8, minute=-8, clapper=16)),
        (11, pose(roll=6, lag=-4, hour=-6, minute=-6, clapper=6)),
        (13, pose(roll=0, lag=-2, hour=0, minute=0, clapper=-4)),
        (15, pose(roll=-6, lag=1, hour=6, minute=6, clapper=-8)),
        (17, pose(roll=-9, lag=3, hour=8, minute=8, clapper=-16)),
    ],
    # Driven by telegraph progress: the last third (frames 9-13) is the held pose.
    "WindUp": [
        (1, pose(pitch=4, nod=4, hour=-10, minute=10)),
        (5, pose(pitch=-3, nod=-4, hour=60, minute=-60, hour_bend=15, minute_bend=-15)),
        (9, RAISED),
        (13, RAISED),
    ],
    # The heavy wind-up: the bell swings and rings (clapper strikes each side), then the same held, raised pose.
    "Chime": [
        (1, pose(roll=12, lag=-4, hour=20, minute=-20, clapper=20)),
        (3, pose(roll=-12, lag=4, hour=40, minute=-40, clapper=-20)),
        (5, pose(roll=10, lag=-4, hour=70, minute=-70, clapper=20)),
        (
            7,
            pose(
                roll=-6,
                lag=3,
                hour=90,
                minute=-90,
                hour_bend=20,
                minute_bend=-20,
                clapper=-14,
            ),
        ),
        (
            9,
            pose(
                pitch=-6, nod=-10, hour=105, minute=-105, hour_bend=28, minute_bend=-28
            ),
        ),
        (
            13,
            pose(
                pitch=-6, nod=-10, hour=105, minute=-105, hour_bend=28, minute_bend=-28
            ),
        ),
    ],
    # Contact on the first key: the minute hand has swept across the front, the tower turned into it.
    "Swing": [
        (1, pose(pitch=8, twist=18, nod=6, minute=-150, minute_bend=-20, hour=-15)),
        (3, pose(pitch=6, twist=24, nod=6, minute=-175, minute_bend=-10, hour=-15)),
        (7, pose(pitch=3, twist=10, nod=2, minute=-90, hour=-5)),
        (11, NEUTRAL),
    ],
    # Holdable, driven by BossStateTime: both hands spin round the face, the minute hand twice as fast.
    "SleightWindup": [
        (
            1 + 2 * k,
            pose(
                pitch=-3,
                nod=-6,
                hour=-22.5 * k,
                minute=-45 * k,
                clapper=(-5 if k % 2 else 5),
            ),
        )
        for k in range(9)
    ],
    # The two-hand cross slash: contact on the first key, both blades crossed low in front.
    "Sleight": [
        (1, pose(pitch=10, nod=10, hour=-70, minute=70, hour_bend=-25, minute_bend=25)),
        (3, pose(pitch=12, nod=12, hour=-85, minute=85, hour_bend=-30, minute_bend=30)),
        (7, pose(pitch=5, nod=4, hour=-35, minute=35)),
        (13, NEUTRAL),
    ],
    # A jolt; the hands jump a tick.
    "Hit": [
        (1, pose(pitch=-7, roll=3, nod=-6, hour=-12, minute=-12, clapper=10)),
        (3, pose(pitch=-3, roll=1, nod=-2, hour=-6, minute=-6, clapper=-6)),
        (5, pose(pitch=-1, hour=-6, minute=-6)),
        (9, NEUTRAL),
    ],
    # Stunned or exhausted: hands drooped to 6:30, leaning on its bell; a slow breath.
    "Slump": [
        (1, DROOP),
        (
            13,
            pose(
                roll=10,
                lag=3,
                nod=17,
                hour=-52,
                minute=42,
                hour_bend=-10,
                minute_bend=8,
            ),
        ),
        (25, DROOP),
    ],
    # The reload window: the hands spin backwards, the minute hand twice as fast (loops on frame 33).
    "Rewind": [
        (
            1 + 2 * k,
            pose(roll=(1.5 if (k // 4) % 2 else -1.5), hour=22.5 * k, minute=45 * k),
        )
        for k in range(17)
    ],
    # Front-loaded: DeathPop squashes the body after 0.15 s (about frame 4).
    "Death": [
        (1, pose(pitch=-8, nod=-12, hour=30, minute=-30, clapper=12)),
        (3, pose(roll=16, pitch=-4, lag=4, nod=8, hour=-40, minute=60, clapper=-20)),
        (
            5,
            pose(
                roll=34,
                lag=6,
                nod=16,
                hour=-70,
                minute=80,
                hour_bend=-20,
                minute_bend=15,
                clapper=-30,
            ),
        ),
        (
            13,
            pose(
                roll=34,
                lag=6,
                nod=16,
                hour=-70,
                minute=80,
                hour_bend=-20,
                minute_bend=15,
                clapper=-30,
            ),
        ),
    ],
}


def build_actions(arm: bpy.types.Object, mesh: bpy.types.Object) -> list[str]:
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    report = []
    for name in CLIPS:
        action = rig.new_action(arm, name)
        for frame, p in KEYS[name]:
            local = _local(arm, p)
            rig.key_pose(arm, action, frame, local)
            rig.key_pose(arm, action, frame, local, bob=-_lowest(mesh))
        n = rig.make_constant(action)
        report.append(f"{name}:{KEYS[name][-1][0]}f/{n}k")
    rest_pose(arm)
    return report


def run() -> str:
    sc = bpy.context.scene
    sc.render.fps, sc.render.fps_base = rig.FPS, 1.0
    mesh = bpy.data.objects["Belfry"]
    arm = build_rig(mesh)
    skin(mesh, arm)
    report = build_actions(arm, mesh)
    bpy.ops.wm.save_mainfile()
    return " ".join(report)


if __name__ == "__main__":
    print("[rig_belfry]", run())
