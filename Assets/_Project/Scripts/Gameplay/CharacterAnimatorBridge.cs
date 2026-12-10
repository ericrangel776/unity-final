using System.Collections.Generic;
using DeckArpg.Core;
using UnityEngine;
using P = DeckArpg.Gameplay.CharacterAnimatorParams;

namespace DeckArpg.Gameplay
{
    /// <summary>
    /// Turns gameplay events into the shared humanoid Animator's parameters (docs/specs/m5.3-pipeline-pilot.md). It only
    /// listens: animation never spawns hitboxes or changes timing, and the Animator has no root motion.
    /// The wind-up pose follows the telegraph's progress (motion time), so tempo, the Elite heavy extension and Chill all
    /// land on the real swing frame. Runs after the enemy's own Update and before the Animator evaluates; the Animator
    /// uses scaled time, so hit-stop freezes the pose with the world. Parameters the controller lacks are skipped.
    /// The player (no <see cref="TrainingDummyEnemy"/>) takes its own path (docs/specs/m5.4b-nico.md): attacks pose by
    /// delivery, Sleights have their own trigger, dash, heal and reload are polled, and Heal and Reload play on an
    /// upper-body layer whose weight is driven here. The boss (docs/specs/m5.4c-belfry.md) also gets its state and the
    /// progress through it, a Sleight trigger when its Sleight fires, and whether a wind-up is a heavy (chiming) card.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class CharacterAnimatorBridge : MonoBehaviour
    {
        private readonly HashSet<int> parameters = new HashSet<int>();
        private Animator animator;
        private CombatantStatus status;
        private TrainingDummyEnemy enemy;
        private CombatActionController combat;
        private BossEnemy boss;
        private PlayerMotor motor;
        private HealChannel heal;
        private DeckRuntimeManager deck;
        private bool subscribed;
        private bool bossSubscribed;
        private bool won;
        private float actionFacingRemaining;
        private Vector3 lastPosition;

        /// <summary>How long (scaled seconds) the model keeps facing the aim after an attack or a Sleight.</summary>
        public const float ActionFacingSeconds = 0.35f;

        public Animator Animator => animator;
        /// <summary>The ground speed written last frame, in m/s.</summary>
        public float LastSpeed { get; private set; }
        public bool Won => won;

        /// <summary>
        /// The player's model should face the aim, not its movement (read by <see cref="PlayerModelFacing"/>): for
        /// <see cref="ActionFacingSeconds"/> after an attack or a Sleight, and while healing, reloading, stunned, dead or
        /// won. A dash turns the model to the dash direction even mid-reload; it snaps back once the dash ends.
        /// </summary>
        public bool ActionFacingAim
        {
            get
            {
                if (won || (status != null && (status.IsDead || status.IsStunned))) return true;
                if (motor != null && motor.IsDashing) return false;
                return actionFacingRemaining > 0f || IsHealing || IsReloading;
            }
        }

        private bool IsHealing => heal != null && heal.IsChannelling;
        private bool IsReloading => deck != null && deck.Reload != null && deck.Reload.State != ReloadState.Idle;

        private void Awake()
        {
            status = GetComponent<CombatantStatus>();
            enemy = GetComponent<TrainingDummyEnemy>();
            combat = GetComponent<CombatActionController>();
            FindPlayerParts();
            lastPosition = transform.position;
        }

        /// <summary>The player's optional parts; enemies have none of the motor or heal (their deck is not polled).</summary>
        private void FindPlayerParts()
        {
            if (enemy != null) return;
            if (motor == null) motor = GetComponent<PlayerMotor>();
            if (heal == null) heal = GetComponent<HealChannel>();
            if (deck == null) deck = GetComponent<DeckRuntimeManager>();
        }

        /// <summary>Drives <paramref name="target"/> (the equipped model's Animator) from this character.</summary>
        public void Bind(Animator target)
        {
            Unsubscribe();
            animator = target;
            parameters.Clear();
            if (animator != null) animator.applyRootMotion = false;
            Subscribe();
        }

        private void OnEnable() => Subscribe();
        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (subscribed || animator == null || !isActiveAndEnabled) return;
            subscribed = true;
            lastPosition = transform.position;
            if (enemy != null)
            {
                enemy.TelegraphStarted += HandleTelegraphStarted;
                enemy.TelegraphEnded += HandleTelegraphEnded;
                enemy.Swung += HandleSwung;
            }
            else if (combat != null)
            {
                combat.HitboxSpawned += HandleHitboxSpawned; // the player's card attacks
                CombatActionController.SleightSpawned += HandleSleightSpawned;
            }
            if (status != null)
            {
                status.Flinched += HandleHit;
                status.Broken += HandleHit;
                status.Died += HandleDied;
                status.Revived += HandleRevived;
            }
            SubscribeBoss();
        }

        /// <summary>The boss components arrive after the model (and this bridge), so this also runs from Start.</summary>
        private void SubscribeBoss()
        {
            if (!subscribed || bossSubscribed || boss == null) return;
            bossSubscribed = true;
            boss.SleightFired += HandleBossSleightFired;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            if (enemy != null)
            {
                enemy.TelegraphStarted -= HandleTelegraphStarted;
                enemy.TelegraphEnded -= HandleTelegraphEnded;
                enemy.Swung -= HandleSwung;
            }
            else if (combat != null)
            {
                combat.HitboxSpawned -= HandleHitboxSpawned;
                CombatActionController.SleightSpawned -= HandleSleightSpawned;
            }
            if (status != null)
            {
                status.Flinched -= HandleHit;
                status.Broken -= HandleHit;
                status.Died -= HandleDied;
                status.Revived -= HandleRevived;
            }
            if (bossSubscribed && boss != null) boss.SleightFired -= HandleBossSleightFired;
            bossSubscribed = false;
        }

        /// <summary>The controller's parameter set, read once the Animator is ready (an override's base is used).</summary>
        private bool Ready()
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return false;
            if (parameters.Count == 0)
                foreach (var p in animator.parameters) parameters.Add(p.nameHash);
            return parameters.Count > 0;
        }

        private void Trigger(int id) { if (Ready() && parameters.Contains(id)) animator.SetTrigger(id); }
        private void ResetTrigger(int id) { if (Ready() && parameters.Contains(id)) animator.ResetTrigger(id); }
        private void SetBool(int id, bool value) { if (Ready() && parameters.Contains(id)) animator.SetBool(id, value); }
        private void SetFloat(int id, float value) { if (Ready() && parameters.Contains(id)) animator.SetFloat(id, value); }
        private void SetInt(int id, int value) { if (Ready() && parameters.Contains(id)) animator.SetInteger(id, value); }

        private void HandleTelegraphStarted(RuntimeCardInstance card)
        {
            // Only Belfry.controller has Heavy (the Chime wind-up); the humanoid controller skips it.
            SetBool(P.HeavyId, BelfryRules.IsHeavy(card));
            SetFloat(P.WindUpTimeId, 0f);
            SetBool(P.WindingUpId, true);
            Trigger(P.WindUpId);
        }

        private void HandleTelegraphEnded()
        {
            SetBool(P.WindingUpId, false);
            ResetTrigger(P.WindUpId); // a wind-up cancelled in the frame it started must not play later
        }

        private void HandleSwung(RuntimeCardInstance card) => Trigger(P.SwingId);

        /// <summary>The boss's Sleight went off (its wind-up was <see cref="BossState.SleightWindup"/>, not a telegraph).</summary>
        private void HandleBossSleightFired(AttackPayload payload) => Trigger(P.SleightId);

        private void HandleHitboxSpawned(AttackHitbox hitbox)
        {
            // A Sleight poses once through SleightSpawned; its hits (a Strike Sleight spawns three) must not restart it.
            if (hitbox == null || hitbox.Payload.IsSleight) return;
            SetInt(P.ShapeId, (int)CharacterModelRules.PoseFor(hitbox.Payload.Delivery));
            Trigger(P.AttackId);
            actionFacingRemaining = ActionFacingSeconds;
        }

        private void HandleSleightSpawned(CombatActionController caster, AttackPayload payload)
        {
            if (caster != combat) return;
            SetInt(P.ShapeId, (int)CharacterModelRules.PoseFor(payload.Delivery));
            ResetTrigger(P.AttackId);
            Trigger(P.SleightId);
            actionFacingRemaining = ActionFacingSeconds;
        }

        /// <summary>The run was won (Victory holds) or a new run started (cleared).</summary>
        public void SetVictory(bool value)
        {
            won = value;
            SetBool(P.VictoryId, value);
        }

        private void SetUpperBodyWeight(float weight)
        {
            if (Ready() && animator.layerCount > P.UpperBodyLayer) animator.SetLayerWeight(P.UpperBodyLayer, weight);
        }

        private void HandleHit() => Trigger(P.HitId);

        private void HandleDied()
        {
            SetBool(P.DeadId, true);
            SetBool(P.WindingUpId, false);
            ResetTrigger(P.WindUpId);
            ResetTrigger(P.SwingId);
            ResetTrigger(P.HitId);
            ResetTrigger(P.AttackId);
            ResetTrigger(P.SleightId);
            SetBool(P.DashingId, false);
            SetBool(P.HealingId, false);
            SetBool(P.ReloadingId, false);
            SetUpperBodyWeight(0f);
            actionFacingRemaining = 0f;
            Trigger(P.DeathId);
        }

        private void HandleRevived()
        {
            if (animator == null) return;
            animator.Rebind(); // back to Idle with every parameter (and layer weight) at its default
            actionFacingRemaining = 0f;
            lastPosition = transform.position;
        }

        private void Start()
        {
            boss = GetComponent<BossEnemy>(); // the boss components arrive after spawn
            SubscribeBoss();
            FindPlayerParts(); // runtime-built players (tests) may add them after Awake
        }

        private void Update()
        {
            if (!Ready()) return;

            // Speed from the root's own movement: CharacterController.velocity goes stale when a mover stops calling Move.
            float dt = Time.deltaTime;
            var position = transform.position;
            if (dt > 0f)
            {
                var delta = position - lastPosition;
                delta.y = 0f;
                LastSpeed = status != null && status.IsDead ? 0f : delta.magnitude / dt;
                SetFloat(P.SpeedId, LastSpeed);
            }
            lastPosition = position;

            if (status != null) SetBool(P.StunId, status.IsStunned);
            if (enemy != null) SetFloat(P.WindUpTimeId, enemy.TelegraphProgress);
            if (boss != null)
            {
                SetInt(P.BossStateId, (int)boss.State);
                float progress = boss.StateDuration > 0f ? 1f - boss.StateRemaining / boss.StateDuration : 0f;
                SetFloat(P.BossStateTimeId, Mathf.Clamp01(progress));
            }
            if (enemy == null) UpdatePlayer(dt);
        }

        private void UpdatePlayer(float dt)
        {
            if (actionFacingRemaining > 0f) actionFacingRemaining -= dt; // scaled: hit-stop holds the aim
            if (status != null && status.IsDead) return; // HandleDied cleared everything
            bool healing = IsHealing, reloading = IsReloading;
            SetBool(P.DashingId, motor != null && motor.IsDashing);
            SetBool(P.HealingId, healing);
            SetBool(P.ReloadingId, reloading);
            SetUpperBodyWeight(healing || reloading ? 1f : 0f);
        }
    }
}
