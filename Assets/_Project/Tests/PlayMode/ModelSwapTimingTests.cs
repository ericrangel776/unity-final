#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The M5 gate (docs/specs/m5-overview.md, "Done when"): wearing a model changes no gameplay timing. A greybox enemy
    /// and an identical twin wearing an animated model wind up, swing and hit on the same frames, with the same hitbox.
    /// Two players, greybox and modelled, run the same script (move, cards, a Sleight, dash, heal, reload) and spawn the
    /// same hitboxes, take the same i-frames and finish the heal and reload on the same frames.
    /// </summary>
    public class ModelSwapTimingTests
    {
        private const string ControllerPath = "Assets/_Project/Art/Animation/Humanoid.controller";
        private const string ModelSetPath = "Assets/_Project/ScriptableObjects/CharacterModels.asset";
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            Time.timeScale = 1f;
        }

        private sealed class Trace
        {
            public int Telegraph = -1, Swung = -1, Hitbox = -1, BodyHit = -1;
            public Vector3 HitboxOffset;
            public float Radius;
            public int Value;
            public CardShape Shape;
        }

        private sealed class Twin
        {
            public TrainingDummyEnemy Enemy;
            public CharacterModelSlot Slot;
            public Trace Trace = new Trace();
        }

        /// <summary>
        /// An enemy at <paramref name="origin"/> with a player body 1.2 m in front, every event recorded once. A
        /// <paramref name="variant"/> other than the Brute is applied as the run does: the model counter-scaled, then
        /// the variant's stats and look.
        /// </summary>
        private Twin MakeTwin(string name, Vector3 origin, GameObject model, EnemyVariant variant = EnemyVariant.Brute)
        {
            var root = new GameObject(name);
            spawned.Add(root);
            root.transform.position = origin;
            root.AddComponent<CharacterController>();
            var body = FxShapes.CreateVisual(PrimitiveType.Capsule, "Body", root.transform, Color.red);
            body.transform.localPosition = Vector3.up;
            var enemy = root.AddComponent<TrainingDummyEnemy>();
            enemy.RespawnOnDeath = false;
            var cards = new List<CardData>();
            for (int i = 0; i < 6; i++)
            {
                var data = CardData.Create($"{name}_{i}", 6, CardShape.Strike, Element.Physical);
                cards.Add(data);
                spawned.Add(data);
            }
            enemy.Deck.SetStartingDeck(cards, newSeed: 7);
            var slot = root.AddComponent<CharacterModelSlot>();
            slot.SetGreybox(body);
            slot.Equip(model, EnemyVariantLook.ModelScaleOf(variant));

            var target = new GameObject(name + "_Target");
            spawned.Add(target);
            target.transform.position = origin + Vector3.forward * 1.2f;
            target.AddComponent<CharacterController>();
            var targetStatus = target.AddComponent<CombatantStatus>();
            targetStatus.Team = Team.Player;
            targetStatus.SetMaxHp(1000);
            enemy.Target = target.transform;
            enemy.ApplyTempo(1.25f);
            if (variant != EnemyVariant.Brute)
            {
                enemy.ApplyVariant(variant);
                EnemyVariantLook.Apply(enemy, variant);
            }

            var twin = new Twin { Enemy = enemy, Slot = slot };
            var t = twin.Trace;
            enemy.TelegraphStarted += _ => { if (t.Telegraph < 0) t.Telegraph = Time.frameCount; };
            enemy.Swung += _ => { if (t.Swung < 0) t.Swung = Time.frameCount; };
            root.GetComponent<CombatActionController>().HitboxSpawned += h =>
            {
                if (t.Hitbox >= 0) return;
                t.Hitbox = Time.frameCount;
                t.HitboxOffset = h.transform.position - root.transform.position;
                t.Radius = h.Radius;
                t.Value = h.Payload.Value;
                t.Shape = h.Payload.Shape;
            };
            targetStatus.HitTaken += (_, __) => { if (t.BodyHit < 0) t.BodyHit = Time.frameCount; };
            return twin;
        }

        private GameObject AnimatedStandIn()
        {
            var template = new GameObject("TimingStandIn");
            spawned.Add(template);
            FxShapes.CreateVisual(PrimitiveType.Sphere, "Mesh", template.transform, Color.white).transform.localPosition =
                Vector3.up;
            template.AddComponent<Animator>().runtimeAnimatorController =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            template.SetActive(false);
            return template;
        }

        /// <summary>Both twins wind up the same heavy card in the same frame; returns once both bodies were hit.</summary>
        private static IEnumerator Fight(Twin a, Twin b)
        {
            yield return null; // Start resets each dummy to Recover; the wind-ups begin after it
            foreach (var twin in new[] { a, b })
            {
                twin.Enemy.ForceTelegraph();
                twin.Enemy.ExtendTelegraph(0.15f); // the Elite heavy-card extension
            }
            yield return TestWait.UntilRealtime(() => a.Trace.BodyHit >= 0 && b.Trace.BodyHit >= 0, 5f);
        }

        private static void AssertSameTiming(Trace greybox, Trace modelled)
        {
            Assert.GreaterOrEqual(greybox.BodyHit, 0, "Setup: the greybox enemy's swing should land.");
            Assert.AreEqual(greybox.Telegraph, modelled.Telegraph, "wind-up start frame");
            Assert.AreEqual(greybox.Swung, modelled.Swung, "swing frame");
            Assert.AreEqual(greybox.Hitbox, modelled.Hitbox, "hitbox spawn frame");
            Assert.AreEqual(greybox.BodyHit, modelled.BodyHit, "body hit frame");
            Assert.AreEqual(greybox.Radius, modelled.Radius, 1e-5f, "hitbox radius");
            Assert.AreEqual(greybox.Value, modelled.Value, "hitbox value");
            Assert.AreEqual(greybox.Shape, modelled.Shape, "hitbox shape");
            Assert.Less(Vector3.Distance(greybox.HitboxOffset, modelled.HitboxOffset), 1e-4f, "hitbox position");
        }

        [UnityTest]
        public IEnumerator AnimatedStandIn_ChangesNoTiming()
        {
            var greybox = MakeTwin("Greybox", new Vector3(-20f, 0f, 0f), null);
            var modelled = MakeTwin("Modelled", new Vector3(20f, 0f, 0f), AnimatedStandIn());
            Assert.IsTrue(modelled.Slot.HasModel);
            Assert.IsNotNull(modelled.Enemy.GetComponent<CharacterAnimatorBridge>());

            yield return Fight(greybox, modelled);

            AssertSameTiming(greybox.Trace, modelled.Trace);
        }

        [UnityTest]
        public IEnumerator RealBlot_ChangesNoTiming()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterModelSet>(ModelSetPath);
            // Skipped (not inconclusive, which fails the batch run) until the Blot is imported.
            if (set == null || set.Brute == null) Assert.Ignore("The Blot is not imported yet.");
            var greybox = MakeTwin("Greybox", new Vector3(-20f, 0f, 0f), null);
            var modelled = MakeTwin("Blot", new Vector3(20f, 0f, 0f), set.Brute);
            Assert.IsTrue(modelled.Slot.HasModel);

            yield return Fight(greybox, modelled);

            AssertSameTiming(greybox.Trace, modelled.Trace);
        }

        [UnityTest]
        public IEnumerator RealGhosting_ChangesNoTiming()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterModelSet>(ModelSetPath);
            if (set == null || set.Caster == null) Assert.Ignore("The Ghosting is not imported yet.");
            var greybox = MakeTwin("Greybox", new Vector3(-20f, 0f, 0f), null, EnemyVariant.Caster);
            var modelled = MakeTwin("Ghosting", new Vector3(20f, 0f, 0f), set.Caster, EnemyVariant.Caster);
            Assert.IsTrue(modelled.Slot.HasModel);
            Assert.IsNotNull(modelled.Slot.Model.GetComponent<GhostEcho>(), "the Ghosting prefab carries its echo");

            yield return Fight(greybox, modelled);

            AssertSameTiming(greybox.Trace, modelled.Trace);
        }

        [UnityTest]
        public IEnumerator RealBleed_ChangesNoTiming()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterModelSet>(ModelSetPath);
            if (set == null || set.Rusher == null) Assert.Ignore("The Bleed is not imported yet.");
            var greybox = MakeTwin("Greybox", new Vector3(-20f, 0f, 0f), null, EnemyVariant.Rusher);
            var modelled = MakeTwin("Bleed", new Vector3(20f, 0f, 0f), set.Rusher, EnemyVariant.Rusher);
            Assert.IsTrue(modelled.Slot.HasModel);

            yield return Fight(greybox, modelled);

            AssertSameTiming(greybox.Trace, modelled.Trace);
        }

        // ---- the boss (docs/specs/m5.4c-belfry.md) ----

        private const string BelfryControllerPath = "Assets/_Project/Art/Animation/Belfry.controller";

        private sealed class BossTrace
        {
            public int SleightFired = -1, SleightHitbox = -1;
            public Vector3 SleightOffset;
            public int SleightValue;
        }

        /// <summary>
        /// A boss twin: the body as <see cref="MakeTwin"/> builds it (Bell cards, so a modelled one chimes), the model
        /// equipped before the boss component as the run does, and its Sleight recorded too.
        /// </summary>
        private (Twin Twin, BossEnemy Boss, BossTrace Trace) MakeBossTwin(string name, Vector3 origin, GameObject model)
        {
            var root = new GameObject(name);
            spawned.Add(root);
            root.transform.position = origin;
            root.AddComponent<CharacterController>();
            var body = FxShapes.CreateVisual(PrimitiveType.Capsule, "Body", root.transform, Color.red);
            body.transform.localPosition = Vector3.up;
            var enemy = root.AddComponent<TrainingDummyEnemy>();
            enemy.RespawnOnDeath = false;
            var slot = root.AddComponent<CharacterModelSlot>();
            slot.SetGreybox(body);
            slot.Equip(model);
            var boss = root.AddComponent<BossEnemy>();
            var cards = new List<CardData>();
            for (int i = 0; i < 15; i++)
            {
                var data = CardData.Create($"{name}_{i}", 8, CardShape.Strike, Element.Physical);
                cards.Add(data);
                spawned.Add(data);
            }
            enemy.Deck.SetStartingDeck(cards, newSeed: 7);
            enemy.Status.SetMaxHp(500);

            var target = new GameObject(name + "_Target");
            spawned.Add(target);
            target.transform.position = origin + Vector3.forward * 1.2f;
            target.AddComponent<CharacterController>();
            var targetStatus = target.AddComponent<CombatantStatus>();
            targetStatus.Team = Team.Player;
            targetStatus.SetMaxHp(1000);
            enemy.Target = target.transform;

            var twin = new Twin { Enemy = enemy, Slot = slot };
            var t = twin.Trace;
            var bt = new BossTrace();
            enemy.TelegraphStarted += _ => { if (t.Telegraph < 0) t.Telegraph = Time.frameCount; };
            enemy.Swung += _ => { if (t.Swung < 0) t.Swung = Time.frameCount; };
            boss.SleightFired += _ => { if (bt.SleightFired < 0) bt.SleightFired = Time.frameCount; };
            root.GetComponent<CombatActionController>().HitboxSpawned += h =>
            {
                if (h.Payload.IsSleight)
                {
                    if (bt.SleightHitbox >= 0) return;
                    bt.SleightHitbox = Time.frameCount;
                    bt.SleightOffset = h.transform.position - root.transform.position;
                    bt.SleightValue = h.Payload.Value;
                    return;
                }
                if (t.Hitbox >= 0) return;
                t.Hitbox = Time.frameCount;
                t.HitboxOffset = h.transform.position - root.transform.position;
                t.Radius = h.Radius;
                t.Value = h.Payload.Value;
                t.Shape = h.Payload.Shape;
            };
            targetStatus.HitTaken += (_, __) => { if (t.BodyHit < 0) t.BodyHit = Time.frameCount; };
            return (twin, boss, bt);
        }

        private GameObject BelfryStandIn()
        {
            var template = new GameObject("BelfryTimingStandIn");
            spawned.Add(template);
            FxShapes.CreateVisual(PrimitiveType.Cylinder, "Mesh", template.transform, Color.white).transform.localPosition =
                Vector3.up;
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BelfryControllerPath);
            Assert.IsNotNull(controller, "Belfry.controller missing");
            template.AddComponent<Animator>().runtimeAnimatorController = controller;
            template.SetActive(false);
            return template;
        }

        /// <summary>
        /// Both bosses swing a Bell card (the chime) in the same frame, then wind up a Sleight in the same frame; returns
        /// once both Sleights spawned.
        /// </summary>
        private static IEnumerator BossFight((Twin Twin, BossEnemy Boss, BossTrace Trace) a,
            (Twin Twin, BossEnemy Boss, BossTrace Trace) b)
        {
            yield return Fight(a.Twin, b.Twin);
            Assert.AreEqual(a.Boss.State, b.Boss.State, "Setup: both bosses are in the same state after the swing");
            bool forcedA = a.Boss.ForceSleight(), forcedB = b.Boss.ForceSleight();
            Assert.IsTrue(forcedA && forcedB, "Setup: both bosses should start a Sleight wind-up");
            yield return TestWait.UntilRealtime(() => a.Trace.SleightHitbox >= 0 && b.Trace.SleightHitbox >= 0, 5f);
        }

        [UnityTest]
        public IEnumerator BelfryStandIn_ChangesNoBossTiming()
        {
            var greybox = MakeBossTwin("GreyboxBoss", new Vector3(-20f, 0f, 20f), null);
            var modelled = MakeBossTwin("BelfryBoss", new Vector3(20f, 0f, 20f), BelfryStandIn());
            Assert.IsTrue(modelled.Twin.Slot.HasModel);
            Assert.IsNotNull(modelled.Twin.Enemy.GetComponent<CharacterAnimatorBridge>());

            yield return BossFight(greybox, modelled);

            AssertSameTiming(greybox.Twin.Trace, modelled.Twin.Trace);
            Assert.GreaterOrEqual(greybox.Trace.SleightHitbox, 0, "Setup: the greybox boss's Sleight should spawn.");
            Assert.AreEqual(greybox.Trace.SleightFired, modelled.Trace.SleightFired, "Sleight fire frame");
            Assert.AreEqual(greybox.Trace.SleightHitbox, modelled.Trace.SleightHitbox, "Sleight hitbox frame");
            Assert.AreEqual(greybox.Trace.SleightValue, modelled.Trace.SleightValue, "Sleight value");
            Assert.Less(Vector3.Distance(greybox.Trace.SleightOffset, modelled.Trace.SleightOffset), 1e-4f, "Sleight position");
        }

        [UnityTest]
        public IEnumerator RealBelfry_ChangesNoBossTiming()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterModelSet>(ModelSetPath);
            if (set == null || set.Boss == null) Assert.Ignore("Belfry is not imported yet.");
            var greybox = MakeBossTwin("GreyboxBoss", new Vector3(-20f, 0f, 20f), null);
            var modelled = MakeBossTwin("Belfry", new Vector3(20f, 0f, 20f), set.Boss);
            Assert.IsTrue(modelled.Twin.Slot.HasModel);

            yield return BossFight(greybox, modelled);

            AssertSameTiming(greybox.Twin.Trace, modelled.Twin.Trace);
            Assert.AreEqual(greybox.Trace.SleightFired, modelled.Trace.SleightFired, "Sleight fire frame");
            Assert.AreEqual(greybox.Trace.SleightHitbox, modelled.Trace.SleightHitbox, "Sleight hitbox frame");
            Assert.Less(Vector3.Distance(greybox.Trace.SleightOffset, modelled.Trace.SleightOffset), 1e-4f, "Sleight position");
        }

        // ---- the player (docs/specs/m5.4b-nico.md, step 7) ----

        /// <summary>One player hitbox as it spawned: its frame, its place relative to the player, and its payload.</summary>
        private struct PlayerHitbox
        {
            public int Frame;
            public Vector3 Offset;
            public float Radius;
            public int Value;
            public Delivery Delivery;
            public CardShape Shape;
            public Element Element;
            public bool IsSleight;

            public override string ToString() =>
                $"f{Frame} {Delivery} {Shape}/{Element} v{Value} r{Radius:F3} sleight {IsSleight} at {Offset}";
        }

        private sealed class PlayerTrace
        {
            public readonly List<PlayerHitbox> Hitboxes = new List<PlayerHitbox>();
            public readonly List<int> InvulnerableFrames = new List<int>();
            public int HealCompleted = -1, ReloadCompleted = -1;
            public Vector3 EndOffset;
            public Quaternion EndRotation;
            /// <summary>How far the model had turned from the root after the walk away from the aim (0 for a greybox).</summary>
            public float ModelTurnDegrees;
        }

        /// <summary>A stand-in player at <paramref name="origin"/> (the deck seed is fixed), every event recorded.</summary>
        private (PlayerStandIn Rig, PlayerTrace Trace) MakePlayerTwin(string name, Vector3 origin, GameObject model)
        {
            var rig = PlayerStandIn.Make(spawned, model, origin, name);
            var trace = new PlayerTrace();
            rig.Combat.HitboxSpawned += h => trace.Hitboxes.Add(new PlayerHitbox
            {
                Frame = Time.frameCount, Offset = h.transform.position - rig.Root.transform.position, Radius = h.Radius,
                Value = h.Payload.Value, Delivery = h.Payload.Delivery, Shape = h.Payload.Shape,
                Element = h.Payload.Element, IsSleight = h.Payload.IsSleight,
            });
            rig.Heal.Completed += _ => { if (trace.HealCompleted < 0) trace.HealCompleted = Time.frameCount; };
            rig.Deck.Reload.Completed += _ => { if (trace.ReloadCompleted < 0) trace.ReloadCompleted = Time.frameCount; };
            return (rig, trace);
        }

        /// <summary>Back and to the left of the +Z aim, so a modelled player's model turns away from its root.</summary>
        private static readonly Vector2 AwayFromAim = new Vector2(-1f, -1f).normalized;

        /// <summary>
        /// The scripted input, given to both players in the same frame: walk away from the aim, play a Strike card,
        /// then a Fire card, fire a Strike Sleight, dash, heal and reload, then stop. Records the i-frames every frame.
        /// </summary>
        private static IEnumerator PlayScript((PlayerStandIn Rig, PlayerTrace Trace) a, (PlayerStandIn Rig, PlayerTrace Trace) b)
        {
            var twins = new[] { a, b };
            void RecordIFrames()
            {
                foreach (var t in twins)
                    if (t.Rig.Status.IsInvulnerable) t.Trace.InvulnerableFrames.Add(Time.frameCount);
            }
            // Game seconds, not frame counts: the headless runner's frames can be far shorter than a real frame.
            // Both players share every frame, so the comparison stays exact either way.
            IEnumerator Seconds(float seconds)
            {
                float end = Time.time + seconds;
                float realEnd = Time.realtimeSinceStartup + seconds + 5f;
                while (Time.time < end && Time.realtimeSinceStartup < realEnd)
                {
                    yield return null;
                    RecordIFrames();
                }
            }
            IEnumerator Until(System.Func<bool> done, float timeout)
            {
                float realEnd = Time.realtimeSinceStartup + timeout;
                while (!done() && Time.realtimeSinceStartup < realEnd)
                {
                    yield return null;
                    RecordIFrames();
                }
            }

            yield return null; // Start runs on both
            foreach (var t in twins) t.Rig.Motor.SetMoveInput(AwayFromAim);
            yield return Seconds(0.3f);
            foreach (var t in twins)
                if (t.Rig.Model != null)
                    t.Trace.ModelTurnDegrees = Quaternion.Angle(t.Rig.Model.transform.localRotation, Quaternion.identity);
            foreach (var t in twins) t.Rig.Combat.Spawn(t.Rig.Card(), t.Rig.Motor.AimDirection);
            yield return Seconds(0.25f);
            foreach (var t in twins) t.Rig.Combat.Spawn(t.Rig.Card(Element.Fire), t.Rig.Motor.AimDirection);
            yield return Seconds(0.25f);
            foreach (var t in twins) t.Rig.Combat.SpawnSleight(t.Rig.StrikeSleight(), t.Rig.Motor.AimDirection);
            yield return Seconds(0.5f); // three hits 0.12 s apart
            foreach (var t in twins) Assert.IsTrue(t.Rig.Motor.TryDash(), "Setup: the dash should start");
            yield return Seconds(0.4f);
            foreach (var t in twins) Assert.IsTrue(t.Rig.BeginHeal(), "Setup: the heal should start");
            yield return Until(() => a.Trace.HealCompleted >= 0 && b.Trace.HealCompleted >= 0, 3f);
            foreach (var t in twins) Assert.IsTrue(t.Rig.BeginReload(), "Setup: the reload should start");
            // Unpressed, the bar jams: at most 1.6 s + 0.8 s.
            yield return Until(() => a.Trace.ReloadCompleted >= 0 && b.Trace.ReloadCompleted >= 0, 5f);
            foreach (var t in twins) t.Rig.Motor.SetMoveInput(Vector2.zero);
            yield return Seconds(0.1f);
        }

        private IEnumerator PlayerTwins(GameObject model)
        {
            Time.timeScale = 1f;
            var ground = FxShapes.CreateVisual(PrimitiveType.Cube, "TwinGround", null, Color.grey);
            ground.transform.localScale = new Vector3(80f, 0.2f, 80f);
            ground.transform.position = new Vector3(0f, -0.1f, 0f);
            ground.AddComponent<BoxCollider>();
            spawned.Add(ground);
            var greyboxOrigin = new Vector3(-15f, 0f, 0f);
            var modelledOrigin = new Vector3(15f, 0f, 0f);
            var greybox = MakePlayerTwin("GreyboxPlayer", greyboxOrigin, null);
            var modelled = MakePlayerTwin("ModelledPlayer", modelledOrigin, model);
            Assert.IsFalse(greybox.Rig.Slot.HasModel);
            Assert.IsTrue(modelled.Rig.Slot.HasModel);
            Assert.IsNotNull(modelled.Rig.Facing, "Setup: the modelled player turns its model");
            Assert.IsNotNull(modelled.Rig.Bridge, "Setup: the modelled player drives its Animator");

            yield return PlayScript(greybox, modelled);

            foreach (var (t, origin) in new[] { (greybox, greyboxOrigin), (modelled, modelledOrigin) })
            {
                t.Trace.EndOffset = t.Rig.Root.transform.position - origin;
                t.Trace.EndRotation = t.Rig.Root.transform.rotation;
            }
            AssertSamePlayerTiming(greybox.Trace, modelled.Trace);
            Assert.Greater(modelled.Trace.ModelTurnDegrees, 30f,
                "Setup: walking away from the aim should turn the model away from the root");
        }

        private static void AssertSamePlayerTiming(PlayerTrace greybox, PlayerTrace modelled)
        {
            // Setup: the script really did each thing (Strike, Fire, three Sleight hits; i-frames; heal; reload).
            Assert.GreaterOrEqual(greybox.Hitboxes.Count, 5, "Setup: a Strike, a Fire card and a three-hit Sleight");
            Assert.IsNotEmpty(greybox.InvulnerableFrames, "Setup: the dash gives i-frames");
            Assert.GreaterOrEqual(greybox.HealCompleted, 0, "Setup: the heal should complete");
            Assert.GreaterOrEqual(greybox.ReloadCompleted, 0, "Setup: the reload should complete");

            Assert.AreEqual(greybox.Hitboxes.Count, modelled.Hitboxes.Count, "hitbox count");
            for (int i = 0; i < greybox.Hitboxes.Count; i++)
            {
                var g = greybox.Hitboxes[i];
                var m = modelled.Hitboxes[i];
                string which = $"hitbox {i} ({g})";
                Assert.AreEqual(g.Frame, m.Frame, which + ": spawn frame");
                Assert.Less(Vector3.Distance(g.Offset, m.Offset), 1e-4f, $"{which}: position, modelled {m.Offset}");
                Assert.AreEqual(g.Radius, m.Radius, 1e-5f, which + ": radius");
                Assert.AreEqual(g.Value, m.Value, which + ": value");
                Assert.AreEqual(g.Delivery, m.Delivery, which + ": delivery");
                Assert.AreEqual(g.Shape, m.Shape, which + ": shape");
                Assert.AreEqual(g.Element, m.Element, which + ": element");
                Assert.AreEqual(g.IsSleight, m.IsSleight, which + ": Sleight");
            }
            CollectionAssert.AreEqual(greybox.InvulnerableFrames, modelled.InvulnerableFrames, "i-frames");
            Assert.AreEqual(greybox.HealCompleted, modelled.HealCompleted, "heal completed frame");
            Assert.AreEqual(greybox.ReloadCompleted, modelled.ReloadCompleted, "reload completed frame");
            Assert.Less(Vector3.Distance(greybox.EndOffset, modelled.EndOffset), 1e-4f,
                $"root position at the end: greybox {greybox.EndOffset}, modelled {modelled.EndOffset}");
            Assert.Less(Quaternion.Angle(greybox.EndRotation, modelled.EndRotation), 0.01f, "root rotation at the end");
        }

        [UnityTest]
        public IEnumerator StandInPlayer_ChangesNoTiming()
        {
            yield return PlayerTwins(PlayerStandIn.Template(spawned));
        }

        [UnityTest]
        public IEnumerator RealNico_ChangesNoTiming()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterModelSet>(ModelSetPath);
            if (set == null || set.Player == null) Assert.Ignore("Nico is not imported yet.");
            yield return PlayerTwins(set.Player);
        }
    }
}
#endif
