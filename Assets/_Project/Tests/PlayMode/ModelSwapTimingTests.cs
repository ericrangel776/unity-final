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
    }
}
#endif
