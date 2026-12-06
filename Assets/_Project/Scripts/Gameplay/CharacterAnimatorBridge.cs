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
        private bool subscribed;
        private Vector3 lastPosition;

        public Animator Animator => animator;
        /// <summary>The ground speed written last frame, in m/s.</summary>
        public float LastSpeed { get; private set; }

        private void Awake()
        {
            status = GetComponent<CombatantStatus>();
            enemy = GetComponent<TrainingDummyEnemy>();
            combat = GetComponent<CombatActionController>();
            lastPosition = transform.position;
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
            else if (combat != null) combat.HitboxSpawned += HandleHitboxSpawned; // the player's card attacks
            if (status != null)
            {
                status.Flinched += HandleHit;
                status.Broken += HandleHit;
                status.Died += HandleDied;
                status.Revived += HandleRevived;
            }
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
            else if (combat != null) combat.HitboxSpawned -= HandleHitboxSpawned;
            if (status != null)
            {
                status.Flinched -= HandleHit;
                status.Broken -= HandleHit;
                status.Died -= HandleDied;
                status.Revived -= HandleRevived;
            }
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

        private void HandleHitboxSpawned(AttackHitbox hitbox)
        {
            if (hitbox == null) return;
            SetInt(P.ShapeId, (int)hitbox.Payload.Shape);
            Trigger(P.AttackId);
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
            Trigger(P.DeathId);
        }

        private void HandleRevived()
        {
            if (animator == null) return;
            animator.Rebind(); // back to Idle with every parameter at its default
            lastPosition = transform.position;
        }

        private void Start() => boss = GetComponent<BossEnemy>(); // the boss components arrive after spawn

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
            if (boss != null) SetInt(P.BossStateId, (int)boss.State);
        }
    }
}
