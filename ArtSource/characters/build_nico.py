"""Nico's 15 player clips (docs/specs/m5.4b-nico.md): the poses, and the keying onto `nico.blend`'s rig.

The mesh, rig and texture are hand-authored in `ArtSource/characters/nico.blend` (see ArtSource/README.md, "Nico, the
player"); this script only (re)keys the clips. Headless, from the repo root (Blender 5.3):
    blender -b ArtSource/characters/nico.blend -P ArtSource/characters/build_nico.py -- --save
In a live session (the Blender MCP), with nico.blend open: `build_nico.build_actions(Armature, Nico)`, then save.
Every key is stepped (Constant), rotations plus the root's vertical bob only, and grounded against the real mesh.
"""

import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent if "__file__" in globals() else Path.cwd()
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))
from misprints import (
    Pose,
    _flat_feet,
    _local,
    _lowest,
    _mirror,
    _sym,
    rest_pose,
    rig,
    script_args,
)

# --- animation ---------------------------------------------------------------------------------------------------
# Rig-space degrees (see misprints.py): X+ tips an upright bone forward and swings a hanging limb back; Y- lifts a .L
# arm out to the side (Y+ a .R arm); Z+ turns toward his left (+X). The feet are kept flat by `_flat_feet`.
# The arms rest in an A-pose, so an elbow bend about X alone swings the forearm outward instead of folding it. Arms are
# therefore aimed with `_arm`: each segment gets a direction (out, forward, up) in the chest's frame, as if the chest
# were at rest, and the rotations are solved from those (the spine and chest turns carry the arms along).

_ARM_REST = {
    "upper_arm": Vector((0.565, 0.0, -0.825)),
    "forearm": Vector((0.486, 0.0, -0.874)),
    "hand": Vector((0.479, 0.0, -0.878)),
}
Dir = tuple[float, float, float]


def _merge(*poses: Pose) -> Pose:
    out: Pose = {}
    for pose in poses:
        out.update(pose)
    return out


def _arm(side: str, upper: Dir, fore: Dir, hand: Dir | None = None) -> Pose:
    """Aims one arm. Directions are (out, forward, up) for that side; `hand` defaults to straight along the forearm.
    Each segment turns by the smallest rotation from where its parent carried it, so the result has no extra twist."""
    sx = 1.0 if side == "L" else -1.0

    def rig_dir(d: Dir) -> Vector:
        return Vector((sx * d[0], -d[1], d[2])).normalized()

    def rest(part: str) -> Vector:
        v = _ARM_REST[part]
        return Vector((sx * v.x, v.y, v.z))

    q_upper = rest("upper_arm").rotation_difference(rig_dir(upper))
    carried = q_upper @ rest("forearm")
    q_fore = carried.rotation_difference(rig_dir(fore)) @ q_upper
    q_hand = q_fore
    if hand is not None:
        carried = q_fore @ rest("hand")
        q_hand = carried.rotation_difference(rig_dir(hand)) @ q_fore
    relative = {
        "upper_arm": q_upper,
        "forearm": q_upper.inverted() @ q_fore,
        "hand": q_fore.inverted() @ q_hand,
    }
    return {
        f"{part}.{side}": tuple(math.degrees(a) for a in q.to_euler("XYZ"))
        for part, q in relative.items()
    }


def _arms(upper: Dir, fore: Dir, hand: Dir | None = None) -> Pose:
    """Both arms, mirrored."""
    return _merge(_arm("L", upper, fore, hand), _arm("R", upper, fore, hand))


ARMS_DOWN = _arms((0.2, 0.02, -1), (0.14, 0.16, -1))
NEUTRAL: Pose = _merge(ARMS_DOWN, {"head": (3, 0, 0)})
STANCE: Pose = {
    "thigh.L": (-14, 0, 4),
    "shin.L": (10, 0, 0),
    "thigh.R": (10, 0, -4),
    "shin.R": (6, 0, 0),
}
GUARD_L = _arm("L", (0.25, 0.15, -1), (-0.15, 0.9, 0.35))
BALANCE_L = _arm("L", (0.45, 0.1, -0.9), (0.35, 0.45, -0.75))

IDLE_BREATHE = _merge(
    NEUTRAL,
    _arms((0.24, 0.02, -1), (0.18, 0.14, -1)),
    {"chest": (-3, 0, 0), "head": (0, 0, 0)},
)
IDLE_SHIFT = _merge(
    NEUTRAL,
    {
        "hips": (0, 3, 0),
        "spine": (0, -2, 0),
        "thigh.L": (0, -3, 0),
        "thigh.R": (0, -3, 0),
    },
)
IDLE_GLANCE = _merge(IDLE_SHIFT, {"neck": (0, 0, 8), "head": (4, 0, 24)})

# A light jog: the arms pump opposite the legs, elbows near 90 degrees.
RUN_REACH: Pose = _merge(
    {
        "spine": (10, 0, 4),
        "chest": (2, 0, 6),
        "head": (-10, 0, -6),
        "thigh.L": (-42, 0, 0),
        "shin.L": (22, 0, 0),
        "thigh.R": (28, 0, 0),
        "shin.R": (55, 0, 0),
    },
    _arm("L", (0.18, -0.65, -0.75), (0.05, 0.75, -0.65)),
    _arm("R", (0.12, 0.55, -0.85), (-0.3, 0.8, 0.5)),
)
RUN_PASS: Pose = _merge(
    {
        "spine": (12, 0, 0),
        "chest": (4, 0, 0),
        "head": (-12, 0, 0),
        "thigh.L": (-4, 0, 0),
        "shin.L": (8, 0, 0),
        "thigh.R": (-12, 0, 0),
        "shin.R": (95, 0, 0),
    },
    _arm("L", (0.16, -0.15, -1), (0.0, 0.9, -0.35)),
    _arm("R", (0.16, 0.1, -1), (-0.1, 0.9, -0.15)),
)

DASH: Pose = _merge(
    {
        "hips": (24, 0, 0),
        "spine": (14, 0, 0),
        "chest": (8, 0, 0),
        "head": (-34, 0, 0),
        "thigh.L": (-58, 0, 0),
        "shin.L": (62, 0, 0),
        "thigh.R": (20, 0, 0),
        "shin.R": (40, 0, 0),
    },
    _arms((0.25, -0.75, -0.65), (0.15, -0.85, -0.5)),
)

LUNGE: Pose = {
    "thigh.L": (-30, 0, 6),
    "shin.L": (28, 0, 0),
    "thigh.R": (18, 0, -6),
    "shin.R": (8, 0, 0),
}

# Attack_Strike: an open-hand backhand slash with the right hand, his left to his right. The windup already carries
# the hand forward (the lunge check), contact on frame 2.
STRIKE_ACROSS = _merge(
    LUNGE,
    GUARD_L,
    {"spine": (6, 0, 14), "chest": (2, 0, 18)},
    _arm("R", (-0.4, 0.85, 0.05), (-0.95, 0.15, 0.25), (-0.9, -0.2, 0.3)),
)
STRIKE_OUT = _merge(
    LUNGE,
    GUARD_L,
    {"spine": (8, 0, -12), "chest": (2, 0, -18), "head": (0, 0, 10)},
    _arm("R", (0.55, 0.8, 0.12), (0.65, 0.75, 0.1), (0.8, 0.55, 0.0)),
)
STRIKE_FOLLOW = _merge(
    LUNGE,
    BALANCE_L,
    {"spine": (4, 0, -16), "chest": (0, 0, -20), "head": (0, 0, 14)},
    _arm("R", (0.9, 0.25, -0.2), (0.9, -0.05, -0.35)),
)

# Attack_Throw: a sidearm card flick from the hip. Release on frame 2.
THROW_COCK = _merge(
    LUNGE,
    BALANCE_L,
    {"spine": (4, 0, -14), "chest": (0, 0, -18)},
    _arm("R", (0.35, -0.35, -0.9), (0.35, -0.75, -0.25), (0.2, -0.9, 0.1)),
)
THROW_RELEASE = _merge(
    LUNGE,
    GUARD_L,
    {"spine": (8, 0, 10), "chest": (4, 0, 14), "head": (0, 0, -8)},
    _arm("R", (0.25, 0.9, -0.3), (0.1, 1, -0.05), (0.0, 1, 0.05)),
)
THROW_FOLLOW = _merge(
    LUNGE,
    GUARD_L,
    {"spine": (10, 0, 16), "chest": (4, 0, 20), "head": (0, 0, -12)},
    _arm("R", (-0.45, 0.8, -0.35), (-0.85, 0.45, -0.2)),
)

# Attack_Arcana: both palms thrust forward from the chest, reading the card.
ARCANA_GATHER = _merge(
    STANCE,
    _arms((0.4, -0.25, -0.9), (-0.25, 0.9, 0.4), (0.0, 0.35, 1)),
    {"chest": (-4, 0, 0), "head": (6, 0, 0)},
)
ARCANA_THRUST = _merge(
    LUNGE,
    _arms((0.12, 1, 0.05), (0.05, 1, 0.05), (0.0, 0.3, 1)),
    {"spine": (8, 0, 0), "chest": (4, 0, 0), "head": (-6, 0, 0)},
)
ARCANA_FLOURISH = _merge(
    LUNGE,
    _arm("L", (0.3, 0.9, -0.3), (0.2, 0.95, -0.2), (0.1, 0.5, 1)),
    _arm("R", (0.2, 0.85, 0.35), (0.0, 0.8, 0.6), (0.0, 0.2, 1)),
    {"spine": (6, 0, 0), "head": (-4, 0, 4)},
)

# Sleight_Strike: a three-beat combo on top of the lunge (hits on frames 1, 4 and 7): right backhand, left backhand,
# then both hands driven forward low.
SLEIGHT_STRIKE_1 = _merge(STRIKE_OUT, {"spine": (12, 0, -16), "hips": (6, 0, 0)})
SLEIGHT_STRIKE_2 = _merge(
    LUNGE,
    {
        "hips": (6, 0, 0),
        "spine": (12, 0, 14),
        "chest": (4, 0, 20),
        "head": (0, 0, -10),
    },
    _arm("L", (0.55, 0.8, 0.12), (0.65, 0.75, 0.1), (0.8, 0.55, 0.0)),
    _arm("R", (0.25, 0.15, -1), (-0.15, 0.9, 0.35)),
)
SLEIGHT_STRIKE_3 = _merge(
    {
        "thigh.L": (-40, 0, 6),
        "shin.L": (45, 0, 0),
        "thigh.R": (22, 0, -6),
        "shin.R": (14, 0, 0),
    },
    _arms((0.1, 0.95, -0.3), (0.0, 1, -0.15), (-0.05, 1, 0.1)),
    {"hips": (14, 0, 0), "spine": (18, 0, 0), "chest": (10, 0, 0), "head": (-26, 0, 0)},
)

# Sleight_Throw: a big overhand throw with a follow-through; release on frame 2.
BIG_COCK = _merge(
    LUNGE,
    {"spine": (-8, 0, -18), "chest": (-6, 0, -12), "head": (0, 0, 14)},
    _arm("R", (0.85, -0.25, 0.4), (0.15, -0.5, 0.85), (0.0, -0.7, 0.7)),
    _arm("L", (0.1, 1, 0.2), (0.0, 1, 0.2)),
)
BIG_RELEASE = _merge(
    LUNGE,
    {"spine": (14, 0, 8), "chest": (8, 0, 12), "head": (-10, 0, -6)},
    _arm("R", (0.15, 0.9, 0.45), (0.05, 1, 0.1), (0.0, 1, -0.3)),
    _arm("L", (0.3, -0.25, -0.9), (0.0, 0.85, 0.15)),
)
BIG_FOLLOW = _merge(
    {
        "thigh.L": (-38, 0, 6),
        "shin.L": (40, 0, 0),
        "thigh.R": (24, 0, -6),
        "shin.R": (20, 0, 0),
    },
    {
        "hips": (10, 0, 0),
        "spine": (20, 0, 14),
        "chest": (10, 0, 16),
        "head": (-26, 0, -10),
    },
    _arm("R", (-0.3, 0.7, -0.65), (-0.5, 0.4, -0.75)),
    _arm("L", (0.4, -0.3, -0.85), (0.2, 0.6, -0.5)),
)

# Sleight_Arcana: the arms sweep up and out as the area grows.
SWEEP_LOW = _merge(
    STANCE,
    _arms((0.05, 0.6, -0.8), (-0.45, 0.6, -0.5), (-0.4, 0.7, -0.2)),
    {"spine": (6, 0, 0), "head": (8, 0, 0)},
)
SWEEP_OUT = _merge(
    STANCE,
    _arms((1, 0.15, 0.0), (1, 0.1, 0.1), (1, 0.0, 0.35)),
    {"chest": (-4, 0, 0), "head": (-4, 0, 0)},
)
SWEEP_UP = _merge(
    {"thigh.L": (-6, 0, 8), "thigh.R": (6, 0, -8)},
    _arms((0.6, 0.1, 0.8), (0.45, 0.1, 0.9), (0.35, 0.0, 1)),
    {"spine": (-6, 0, 0), "chest": (-8, 0, 0), "head": (-18, 0, 0)},
)

# Heal (upper body): drinks Second Wind, the bottle hand to the mouth, head back.
HEAL_REACH = _merge(
    NEUTRAL,
    _arm("R", (0.3, -0.15, -0.95), (-0.1, 0.25, -0.95)),
    {"head": (10, 0, -10)},
)
HEAL_LIFT = _merge(
    NEUTRAL,
    _arm("R", (0.3, 0.35, -0.9), (-0.45, 0.45, 0.75), (-0.3, 0.2, 1)),
)
HEAL_DRINK = _merge(
    NEUTRAL,
    _arm("R", (0.35, 0.8, 0.25), (-0.8, 0.25, 0.45), (-0.45, -0.2, 0.85)),
    {"chest": (-6, 0, 0), "neck": (-10, 0, 0), "head": (-28, 0, 0)},
)
HEAL_DONE = _merge(
    NEUTRAL,
    _arm("R", (0.25, 0.4, -0.85), (-0.25, 0.9, -0.1)),
    {"head": (2, 0, 0), "chest": (-2, 0, 0)},
)

# Reload (upper body): shuffles the deck hand to hand in front of the belly, eyes down.
_RELOAD_TORSO: Pose = {"chest": (8, 0, 0), "neck": (10, 0, 0), "head": (24, 0, 0)}
RELOAD_L = _merge(
    NEUTRAL,
    _RELOAD_TORSO,
    {"chest": (8, 0, 4)},
    _arm("L", (0.3, 0.3, -0.9), (-0.5, 0.7, 0.4), (-0.4, 0.4, 0.8)),
    _arm("R", (0.3, 0.35, -0.9), (-0.5, 0.85, -0.1), (-0.4, 0.9, 0.1)),
)
RELOAD_MID = _merge(
    NEUTRAL,
    _RELOAD_TORSO,
    _arms((0.3, 0.32, -0.9), (-0.5, 0.8, 0.15), (-0.4, 0.8, 0.4)),
)

# Hit: a snap back (the flinch is 0.15 s).
HIT_SNAP = _merge(
    STANCE,
    _arms((0.28, 0.45, -0.85), (0.2, 0.7, -0.3)),
    {
        "hips": (-6, 0, 0),
        "spine": (-14, 0, 0),
        "chest": (-10, 0, 0),
        "head": (-22, 0, 0),
    },
)
HIT_EASE = _merge(
    STANCE,
    _arms((0.3, 0.15, -0.95), (0.2, 0.45, -0.85)),
    {"spine": (-6, 0, 0), "chest": (-4, 0, 0), "head": (-8, 0, 0)},
)

# Stun: a dazed sway, arms limp, head lolling.
LIMP = _merge(
    _arms((0.16, 0.05, -1), (0.12, 0.08, -1)),
    _sym({"thigh.L": (-8, 0, 0), "shin.L": (14, 0, 0)}),
)
STUN_SWAY = _merge(
    LIMP,
    {
        "hips": (0, 4, 0),
        "spine": (6, 8, 0),
        "chest": (4, 4, 0),
        "neck": (10, 6, 0),
        "head": (14, 18, 12),
    },
)
STUN_DROOP = _merge(
    LIMP,
    {"spine": (10, 0, 0), "chest": (6, 0, 0), "neck": (14, 0, 0), "head": (24, 0, 0)},
)

# Death: the knees buckle, then he falls onto his left side. Front-loaded; the last pose holds under the defeat screen.
DEATH_JOLT = HIT_SNAP
DEATH_KNEEL = _merge(
    _sym({"thigh.L": (-55, 0, 0), "shin.L": (110, 0, 0)}),
    _arms((0.15, 0.15, -1), (0.1, 0.2, -1)),
    {"hips": (12, 0, 0), "spine": (14, 0, 0), "chest": (8, 0, 0), "head": (26, 0, 0)},
)
DEATH_TIP = _merge(
    _sym({"thigh.L": (-50, 0, 0), "shin.L": (90, 0, 0)}),
    _arm("L", (0.75, 0.3, -0.6), (0.6, 0.6, -0.5)),
    _arm("R", (0.3, 0.3, -0.9), (0.1, 0.6, -0.8)),
    {"hips": (10, 48, 0), "spine": (10, 8, 0), "chest": (4, 4, 0), "head": (20, 10, 0)},
)
DEATH_DOWN = _merge(
    {
        "thigh.L": (-40, 0, 0),
        "shin.L": (70, 0, 0),
        "thigh.R": (-60, 0, 0),
        "shin.R": (90, 0, 0),
    },
    _arm("L", (0.35, 0.75, 0.55), (0.15, 0.95, 0.2)),
    _arm("R", (-0.15, 0.55, -0.8), (-0.45, 0.85, -0.25)),
    {
        "hips": (4, 86, 0),
        "spine": (6, 4, 0),
        "chest": (2, 2, 0),
        "neck": (0, 6, 0),
        "head": (6, 14, 0),
    },
)

# Victory: a crouch, a fist pump, then the fist held high with the other hand on the hip and a grin.
HAND_ON_HIP = _arm("L", (0.65, -0.35, -0.7), (-0.75, 0.15, -0.6), (-0.6, 0.0, -0.8))
VICTORY_CROUCH = _merge(
    _sym({"thigh.L": (-28, 0, 0), "shin.L": (48, 0, 0)}),
    {"hips": (10, 0, 0), "spine": (10, 0, 0), "head": (-6, 0, 0)},
    _arm("R", (0.35, -0.35, -0.85), (-0.05, 0.45, 0.9)),
    _arm("L", (0.3, 0.2, -0.95), (0.1, 0.7, -0.6)),
)
VICTORY_UP = _merge(
    STANCE,
    HAND_ON_HIP,
    {"spine": (-6, 0, 0), "chest": (-6, 0, 0), "head": (-16, 0, -6)},
    _arm("R", (0.25, 0.1, 1), (0.1, 0.05, 1)),
)
VICTORY_PUMP = _merge(
    STANCE,
    HAND_ON_HIP,
    {"spine": (4, 0, 0), "head": (-4, 0, 0)},
    _arm("R", (0.45, 0.2, -0.85), (0.0, 0.25, 1)),
)
VICTORY_HOLD = _merge(VICTORY_UP, {"head": (-10, 0, -10), "neck": (-4, 0, 0)})

# (frame, pose). The last key ends the clip (its length is last - 1 frames); a loop ends on its first pose. Every key
# is grounded and keeps the feet flat. Attacks and Sleights land on frame 1-2: the hitbox spawns on the play frame.
KEYS: dict[str, list[tuple[int, Pose]]] = {
    "Idle": [
        (1, NEUTRAL),
        (5, IDLE_BREATHE),
        (9, NEUTRAL),
        (13, IDLE_SHIFT),
        (15, IDLE_GLANCE),
        (21, IDLE_SHIFT),
        (23, NEUTRAL),
        (25, NEUTRAL),
    ],
    "Run": [
        (1, RUN_REACH),
        (4, RUN_PASS),
        (7, _mirror(RUN_REACH)),
        (10, _mirror(RUN_PASS)),
        (13, RUN_REACH),
    ],
    "Dash": [(1, DASH), (3, DASH), (5, DASH)],
    "Attack_Strike": [
        (1, STRIKE_ACROSS),
        (2, STRIKE_OUT),
        (4, STRIKE_FOLLOW),
        (6, NEUTRAL),
        (7, NEUTRAL),
    ],
    "Attack_Throw": [
        (1, THROW_COCK),
        (2, THROW_RELEASE),
        (4, THROW_FOLLOW),
        (6, NEUTRAL),
        (7, NEUTRAL),
    ],
    "Attack_Arcana": [
        (1, ARCANA_GATHER),
        (2, ARCANA_THRUST),
        (4, ARCANA_FLOURISH),
        (6, NEUTRAL),
        (7, NEUTRAL),
    ],
    "Sleight_Strike": [
        (1, SLEIGHT_STRIKE_1),
        (3, STRIKE_FOLLOW),
        (4, SLEIGHT_STRIKE_2),
        (6, SLEIGHT_STRIKE_2),
        (7, SLEIGHT_STRIKE_3),
        (9, SLEIGHT_STRIKE_3),
        (11, NEUTRAL),
    ],
    "Sleight_Throw": [
        (1, BIG_COCK),
        (2, BIG_RELEASE),
        (4, BIG_FOLLOW),
        (8, BIG_FOLLOW),
        (10, HIT_EASE),
        (11, NEUTRAL),
    ],
    "Sleight_Arcana": [
        (1, SWEEP_LOW),
        (3, SWEEP_OUT),
        (5, SWEEP_UP),
        (9, SWEEP_UP),
        (11, NEUTRAL),
    ],
    "Heal": [
        (1, HEAL_REACH),
        (3, HEAL_LIFT),
        (5, HEAL_DRINK),
        (9, HEAL_DRINK),
        (11, HEAL_DONE),
        (13, NEUTRAL),
    ],
    "Reload": [
        (1, RELOAD_L),
        (4, RELOAD_MID),
        (7, _mirror(RELOAD_L)),
        (10, RELOAD_MID),
        (13, RELOAD_L),
    ],
    "Hit": [(1, HIT_SNAP), (3, HIT_EASE), (5, NEUTRAL)],
    "Stun": [
        (1, STUN_SWAY),
        (4, STUN_DROOP),
        (7, _mirror(STUN_SWAY)),
        (10, STUN_DROOP),
        (13, STUN_SWAY),
    ],
    "Death": [
        (1, DEATH_JOLT),
        (3, DEATH_KNEEL),
        (5, DEATH_TIP),
        (7, DEATH_DOWN),
        (17, DEATH_DOWN),
    ],
    "Victory": [
        (1, VICTORY_CROUCH),
        (3, VICTORY_UP),
        (5, VICTORY_PUMP),
        (7, VICTORY_UP),
        (9, VICTORY_HOLD),
        (25, VICTORY_HOLD),
    ],
}

# The frame each attack and Sleight lands on (the checkpoint's pose sheet marks it).
CONTACT = {
    "Attack_Strike": 2,
    "Attack_Throw": 2,
    "Attack_Arcana": 2,
    "Sleight_Strike": 1,
    "Sleight_Throw": 2,
    "Sleight_Arcana": 1,
}


def build_actions(
    armature: bpy.types.Object, ob: bpy.types.Object
) -> list[bpy.types.Action]:
    """Keys every clip in KEYS, each pose grounded: the root's vertical bob puts the lowest vertex on the floor."""
    actions = []
    for name in rig.PLAYER_CLIPS:
        action = rig.new_action(armature, name)
        for frame, pose in KEYS[name]:
            local = _local(armature, _flat_feet(pose))
            rig.key_pose(armature, action, frame, local)
            rig.key_pose(armature, action, frame, local, bob=-_lowest(ob))
        rig.make_constant(action)
        actions.append(action)
    rest_pose(armature)
    return actions


def main() -> None:
    """Re-keys every clip on the open file's `Armature` and `Nico`; `--save` writes the file back."""
    armature = bpy.data.objects["Armature"]
    actions = build_actions(armature, bpy.data.objects["Nico"])
    print(f"[build_nico] keyed {len(actions)} clips")
    if "--save" in script_args():
        bpy.ops.wm.save_mainfile()


if __name__ == "__main__":
    main()
