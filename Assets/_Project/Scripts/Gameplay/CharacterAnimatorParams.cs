using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// The shared humanoid Animator's parameter and state names (docs/specs/m5.3-pipeline-pilot.md, animation contract
    /// in docs/specs/m5-overview.md). The editor builds the controller from these, and <see cref="CharacterAnimatorBridge"/>
    /// writes them, so the two can't drift apart.
    /// </summary>
    public static class CharacterAnimatorParams
    {
        // Parameters
        public const string Speed = "Speed";           // float: ground speed in m/s
        public const string WindUp = "WindUp";         // trigger: a telegraph started
        public const string WindingUp = "WindingUp";   // bool: the telegraph is still running
        public const string WindUpTime = "WindUpTime"; // float 0..1: telegraph progress, the WindUp state's motion time
        public const string Swing = "Swing";           // trigger: the enemy swung (its hitbox spawns now)
        public const string Attack = "Attack";         // trigger: a card's hitbox spawned (player)
        public const string Shape = "Shape";           // int: CardShape of that card
        public const string Hit = "Hit";               // trigger: flinched or card-broken
        public const string Stun = "Stun";             // bool: stunned
        public const string Death = "Death";           // trigger: died
        public const string Dead = "Dead";             // bool: dead (blocks every other state)
        public const string BossState = "BossState";   // int: BossEnemy.State (Belfry.controller's states read it)
        // The player's own (docs/specs/m5.4b-nico.md); the enemy controller lacks them, so the bridge skips them there.
        public const string Sleight = "Sleight";       // trigger: a Sleight fired (Shape holds its pose)
        public const string Dashing = "Dashing";       // bool: the i-frame dash is running
        public const string Healing = "Healing";       // bool: a hand heal is channelling
        public const string Reloading = "Reloading";   // bool: the Active Reload is running (bar, jam or Overburn)
        public const string Victory = "Victory";       // bool: the run was won
        // Belfry's own (docs/specs/m5.4c-belfry.md)
        public const string Heavy = "Heavy";                 // bool: the current wind-up is a heavy card (it chimes)
        public const string BossStateTime = "BossStateTime"; // float 0..1: progress through the boss's current state

        public static readonly int SpeedId = Animator.StringToHash(Speed);
        public static readonly int WindUpId = Animator.StringToHash(WindUp);
        public static readonly int WindingUpId = Animator.StringToHash(WindingUp);
        public static readonly int WindUpTimeId = Animator.StringToHash(WindUpTime);
        public static readonly int SwingId = Animator.StringToHash(Swing);
        public static readonly int AttackId = Animator.StringToHash(Attack);
        public static readonly int ShapeId = Animator.StringToHash(Shape);
        public static readonly int HitId = Animator.StringToHash(Hit);
        public static readonly int StunId = Animator.StringToHash(Stun);
        public static readonly int DeathId = Animator.StringToHash(Death);
        public static readonly int DeadId = Animator.StringToHash(Dead);
        public static readonly int BossStateId = Animator.StringToHash(BossState);
        public static readonly int SleightId = Animator.StringToHash(Sleight);
        public static readonly int DashingId = Animator.StringToHash(Dashing);
        public static readonly int HealingId = Animator.StringToHash(Healing);
        public static readonly int ReloadingId = Animator.StringToHash(Reloading);
        public static readonly int VictoryId = Animator.StringToHash(Victory);
        public static readonly int HeavyId = Animator.StringToHash(Heavy);
        public static readonly int BossStateTimeId = Animator.StringToHash(BossStateTime);

        /// <summary>Above this ground speed (m/s) the character walks.</summary>
        public const float WalkThreshold = 0.1f;

        // States (one clip each, so an override controller can give every state its own clip)
        public const string IdleState = "Idle";
        public const string WalkState = "Walk";
        public const string WindUpState = "WindUp";
        public const string SwingState = "Swing";
        public const string HitState = "Hit";
        public const string StunState = "Stun";
        public const string DeathState = "Death";
        // The player's (Player.controller)
        public const string RunState = "Run";
        public const string DashState = "Dash";
        public const string HealState = "Heal";
        public const string ReloadState = "Reload";
        public const string VictoryState = "Victory";
        // Belfry's (Belfry.controller); it also has Idle, Walk, WindUp, Swing, Hit and Death
        public const string ChimeState = "Chime";                 // the heavy wind-up
        public const string SleightWindupState = "SleightWindup"; // BossState SleightWindup, posed by BossStateTime
        public const string BossSleightState = "Sleight";         // the boss's Sleight firing
        public const string SlumpState = "Slump";                 // stunned, or BossState Exhausted
        public const string RewindState = "Rewind";               // BossState ReloadWindow

        public static string AttackState(CardShape shape) => "Attack_" + shape;
        public static string SleightState(CardShape shape) => "Sleight_" + shape;

        /// <summary>The index of Player.controller's upper-body layer (Heal and Reload), whose weight the bridge drives.</summary>
        public const int UpperBodyLayer = 1;
    }
}
