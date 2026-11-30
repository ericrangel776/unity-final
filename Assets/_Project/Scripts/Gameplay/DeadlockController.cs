using System;
using DeckArpg.Core;
using UnityEngine;

namespace DeckArpg.Gameplay
{
    /// <summary>Everything about a finished Deadlock, for the result reveal.</summary>
    public readonly struct DeadlockResult
    {
        public readonly DeadlockGrade PlayerGrade;
        public readonly int PlayerCommittedValue;
        public readonly int PlayerPower;
        public readonly DeadlockGrade EnemyGrade;
        public readonly int EnemyCommittedValue;
        public readonly int EnemyPower;
        /// <summary>AWins = player wins, BWins = enemy wins, Neutral = tie.</summary>
        public readonly ClashOutcome Outcome;
        public readonly Vector3 Position;
        /// <summary>A Big Deadlock (boss Sleight tie): "winner takes all" instead of a Card Break.</summary>
        public readonly bool IsBig;

        public DeadlockResult(DeadlockGrade playerGrade, int playerCommittedValue, int playerPower, DeadlockGrade enemyGrade,
            int enemyCommittedValue, int enemyPower, ClashOutcome outcome, Vector3 position, bool isBig = false)
        {
            IsBig = isBig;
            PlayerGrade = playerGrade;
            PlayerCommittedValue = playerCommittedValue;
            PlayerPower = playerPower;
            EnemyGrade = enemyGrade;
            EnemyCommittedValue = enemyCommittedValue;
            EnemyPower = enemyPower;
            Outcome = outcome;
            Position = position;
        }
    }

    /// <summary>
    /// Runs the Deadlock tie-break. An equal-value clash between a player and an enemy card (neither
    /// a 0; a live swing or one the enemy is still winding up) freezes time for <see cref="DeadlockRules.WindowSeconds"/> of real time. The player presses
    /// once: Poke pushes on timing alone, a hand slot also commits that card (spent like a play) and
    /// adds its value. The enemy rolls its own timing and sometimes commits a card. The higher push
    /// breaks the other as a Card Break; an equal push goes to the player.
    /// </summary>
    [RequireComponent(typeof(HitStop))]
    public sealed class DeadlockController : MonoBehaviour
    {
        [Tooltip("Seed for the enemy's rolls. 0 = random each run.")]
        [SerializeField] private int seed;

        private HitStop hitStop;
        private System.Random random;
        private AttackHitbox playerHitbox;
        /// <summary>The enemy's live swing; null for a telegraph Deadlock (the enemy is still winding up).</summary>
        private AttackHitbox enemyHitbox;
        private CombatActionController enemyOwner;
        private DeckRuntimeManager playerDeck;
        private DeckRuntimeManager enemyDeck;
        private float startTime;
        private (DeadlockGrade grade, bool commit) enemyRoll;
        private Action<ClashOutcome> bigApply;
        private Action<ClashOutcome, int> telegraphApply;
        /// <summary>The enemy's hand slot it is winding up (telegraph Deadlock): never committed. -1 = none.</summary>
        private int enemyReservedSlot = -1;

        /// <summary>The scene's controller (the most recently enabled one).</summary>
        public static DeadlockController Current { get; private set; }
        public static event Action<DeadlockController> Started;
        public static event Action<DeadlockResult> Resolved;

        /// <summary>Clock in seconds; defaults to unscaled time. Tests replace it to control timing exactly.</summary>
        public Func<float> Clock { get; set; }
        /// <summary>Forces the enemy's next roll (testing/debug). Cleared after use.</summary>
        public (DeadlockGrade grade, bool commit)? EnemyRollOverride { get; set; }

        public bool IsActive { get; private set; }
        /// <summary>The running Deadlock is a Big one (boss Sleight tie).</summary>
        public bool IsBig { get; private set; }
        /// <summary>Length of the running window (1 s, or 1.5 s for a Big Deadlock).</summary>
        public float WindowSeconds { get; private set; } = DeadlockRules.WindowSeconds;
        /// <summary>When the ring meets the target in the running window.</summary>
        public float TargetTime => DeadlockRules.TargetFor(WindowSeconds);
        public bool HasPlayerSubmitted { get; private set; }
        public DeadlockGrade PlayerGrade { get; private set; }
        public int PlayerCommittedValue { get; private set; }
        public Vector3 Position { get; private set; }
        public float Elapsed => IsActive ? Now - startTime : 0f;
        /// <summary>0..1 through the window.</summary>
        public float Progress => Mathf.Clamp01(Elapsed / WindowSeconds);
        /// <summary>The player's current hand, for the UI hint (empty if the player has no deck).</summary>
        public DeckCycle PlayerCycle => playerDeck != null ? playerDeck.Cycle : null;

        private float Now => Clock != null ? Clock() : Time.unscaledTime;

        private void Awake()
        {
            hitStop = GetComponent<HitStop>();
            random = new System.Random(seed != 0 ? seed : Environment.TickCount);
        }

        private void OnEnable()
        {
            Current = this;
            ClashSystem.Deadlock = this;
        }

        private void OnDisable()
        {
            // Never leave a half-finished Deadlock behind: cancel it like a tie.
            if (IsActive) Finish(abort: true);
            if (ClashSystem.Deadlock == this) ClashSystem.Deadlock = null;
            if (Current == this) Current = null;
        }

        /// <summary>True while this Deadlock runs with <paramref name="hitbox"/> as one of its two attacks.</summary>
        internal bool Holds(AttackHitbox hitbox) =>
            IsActive && hitbox != null && (hitbox == playerHitbox || hitbox == enemyHitbox);

        /// <summary>Starts a Deadlock if <paramref name="a"/> and <paramref name="b"/> are an eligible tie.</summary>
        internal bool TryBegin(AttackHitbox a, AttackHitbox b, Vector3 position)
        {
            if (a == null || b == null || b.Payload.IsZeroBreaker) return false;
            if (a.Payload.Team == Team.Player && b.Payload.Team == Team.Enemy)
                return Begin(a, b, b.Owner, position, DeadlockRules.WindowSeconds, null, null);
            if (b.Payload.Team == Team.Player && a.Payload.Team == Team.Enemy)
                return !a.Payload.IsZeroBreaker && Begin(b, a, a.Owner, position, DeadlockRules.WindowSeconds, null, null);
            return false;
        }

        /// <summary>
        /// A player card tied the card <paramref name="enemy"/> is winding up (it has no hitbox yet). Same minigame; when
        /// it ends, <paramref name="apply"/> gets the outcome and the push margin and applies the telegraph clash.
        /// </summary>
        internal bool TryBeginTelegraph(AttackHitbox player, CombatActionController enemy, in AttackPayload telegraph,
            Vector3 position, Action<ClashOutcome, int> apply, int reservedSlot = -1)
        {
            if (apply == null || enemy == null || telegraph.IsZeroBreaker || player == null ||
                player.Payload.Team != Team.Player)
                return false;
            if (!Begin(player, null, enemy, position, DeadlockRules.WindowSeconds, null, apply)) return false;
            enemyReservedSlot = reservedSlot;
            return true;
        }

        /// <summary>
        /// Big Deadlock: a player Sleight tied a boss Sleight. Longer window; instead of a Card Break the outcome is
        /// handed to <paramref name="apply"/> ("winner takes all", see <c>BossSleightClash</c>).
        /// </summary>
        internal bool TryBeginBig(AttackHitbox player, AttackHitbox boss, Vector3 position, Action<ClashOutcome> apply) =>
            apply != null && player != null && boss != null &&
            Begin(player, boss, boss.Owner, position, DeadlockRules.BigWindowSeconds, apply, null);

        private bool Begin(AttackHitbox player, AttackHitbox enemy, CombatActionController enemyBody, Vector3 position,
            float window, Action<ClashOutcome> big, Action<ClashOutcome, int> telegraph)
        {
            if (IsActive || !isActiveAndEnabled || player == null || enemyBody == null) return false;
            if (player.Payload.IsZeroBreaker) return false; // 0s keep their own rules

            playerHitbox = player;
            enemyHitbox = enemy;
            enemyOwner = enemyBody;
            playerDeck = player.Owner.GetComponent<DeckRuntimeManager>();
            enemyDeck = enemyBody.GetComponent<DeckRuntimeManager>();
            enemyRoll = EnemyRollOverride ?? DeadlockRules.RollEnemy(random);
            EnemyRollOverride = null;

            IsActive = true;
            IsBig = big != null;
            bigApply = big;
            telegraphApply = telegraph;
            WindowSeconds = window;
            HasPlayerSubmitted = false;
            PlayerGrade = DeadlockGrade.Miss;
            PlayerCommittedValue = 0;
            Position = position;
            startTime = Now;
            // Freeze the world for the whole window; the result's own hit-stop extends it.
            hitStop.Freeze(WindowSeconds + 0.1f);
            Started?.Invoke(this);
            return true;
        }

        /// <summary>
        /// The player's one press. Returns false if no Deadlock is running or they already pressed.
        /// Committing a slot spends that card immediately (into discard, the next card is drawn).
        /// </summary>
        public bool SubmitPlayer(DeadlockChoice choice)
        {
            if (!IsActive || HasPlayerSubmitted) return false;
            HasPlayerSubmitted = true;
            PlayerGrade = DeadlockRules.Grade(Now - startTime, WindowSeconds);

            int slot = DeadlockRules.SlotIndex(choice);
            var cycle = PlayerCycle;
            if (slot >= 0 && cycle != null && cycle.Hand[slot] != null && !cycle.Hand[slot].IsZeroBreaker
                && cycle.TryPlay(slot, out var card))
            {
                PlayerCommittedValue = card.GetEffectiveValue();
            }
            return true;
        }

        private void Update()
        {
            if (IsActive && Now - startTime >= WindowSeconds) Finish(abort: false);
        }

        private void Finish(bool abort)
        {
            IsActive = false;
            // If either attack vanished (owner destroyed/disabled), there's nothing to resolve: cancel,
            // and report it as a tie so the result reveal matches what actually happens.
            bool enemyLive = enemyHitbox != null
                ? enemyHitbox.IsLive
                : enemyOwner != null && enemyOwner.Status != null && !enemyOwner.Status.IsDead;
            bool bothLive = playerHitbox != null && playerHitbox.IsLive && enemyLive;
            if (!bothLive) abort = true;
            int enemyCommitted = abort ? 0 : CommitEnemyCard();
            int playerPower = DeadlockRules.Power(PlayerGrade, PlayerCommittedValue);
            int enemyPower = DeadlockRules.Power(enemyRoll.grade, enemyCommitted);
            var outcome = abort ? ClashOutcome.Neutral : DeadlockRules.Resolve(playerPower, enemyPower);

            bool big = IsBig;
            var apply = bigApply;
            var telegraph = telegraphApply;
            var player = playerHitbox;
            var enemy = enemyHitbox;
            playerHitbox = enemyHitbox = null;
            enemyOwner = null;
            playerDeck = enemyDeck = null;
            bigApply = null;
            telegraphApply = null;
            enemyReservedSlot = -1;
            IsBig = false;
            WindowSeconds = DeadlockRules.WindowSeconds;

            Resolved?.Invoke(new DeadlockResult(PlayerGrade, PlayerCommittedValue, playerPower, enemyRoll.grade,
                enemyCommitted, enemyPower, outcome, Position, big));
            int margin = Math.Abs(playerPower - enemyPower);
            if (big) apply(outcome);
            else if (telegraph != null) telegraph(outcome, margin);
            else ClashSystem.ResolveDeadlock(player, enemy, outcome, margin, Position);
        }

        // The enemy commits its first usable hand card if its roll said so.
        private int CommitEnemyCard()
        {
            if (!enemyRoll.commit || enemyDeck == null) return 0;
            var cycle = enemyDeck.Cycle;
            for (int i = 0; i < DeckCycle.HandSize; i++)
            {
                if (i == enemyReservedSlot) continue; // the card it is winding up stays put
                var card = cycle.Hand[i];
                if (card != null && !card.IsZeroBreaker && cycle.TryPlay(i, out card)) return card.GetEffectiveValue();
            }
            return 0;
        }
    }
}
