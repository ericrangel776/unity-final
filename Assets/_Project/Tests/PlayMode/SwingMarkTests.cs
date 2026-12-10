using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// M5.6 swing marks (docs/specs/m5.6-vfx-restyle.md): one flipbook per delivery, a child of its hitbox, replacing
    /// the solid shape; and the gate: the restyle changes no attack timing.
    /// </summary>
    public class SwingMarkTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            FxLibrary.Override = null;
            FxLibrary.ForceNone = false;
            CombatActionController.DebugShowHitboxes = null;
            Time.timeScale = 1f;
        }

        public static readonly object[] Cases =
        {
            new object[] { Delivery.Strike, CardShape.Strike, Element.Physical, FxClipIds.Slash },
            new object[] { Delivery.Projectile, CardShape.Throw, Element.Physical, FxClipIds.CardThrow },
            new object[] { Delivery.Projectile, CardShape.Throw, Element.Fire, FxClipIds.Fireball },
            new object[] { Delivery.Burst, CardShape.Arcana, Element.Physical, FxClipIds.Sigil },
            new object[] { Delivery.FrostBlast, CardShape.Strike, Element.Ice, FxClipIds.FrostNova },
            new object[] { Delivery.ChainArc, CardShape.Strike, Element.Lightning, FxClipIds.Orb },
            new object[] { Delivery.Gust, CardShape.Strike, Element.Wind, FxClipIds.Gust },
        };

        private CombatActionController MakeAttacker(Vector3 at)
        {
            var go = new GameObject("Attacker");
            spawned.Add(go);
            go.transform.position = at;
            go.AddComponent<CombatantStatus>().Team = Team.Player;
            return go.AddComponent<CombatActionController>();
        }

        private CombatantStatus MakeTarget(Vector3 at)
        {
            var go = new GameObject("Target");
            spawned.Add(go);
            go.transform.position = at;
            go.AddComponent<CharacterController>();
            var s = go.AddComponent<CombatantStatus>();
            s.Team = Team.Enemy;
            return s;
        }

        private static AttackPayload Payload(CombatActionController owner, Delivery delivery, CardShape shape,
            Element element, bool sleight = false) =>
            new AttackPayload(owner.Status.OwnerId, Team.Player, 4, false, sleight, Time.frameCount, shape, element,
                delivery: delivery);

        private static FxLibrary Library()
        {
            var lib = Resources.Load<FxLibrary>(FxLibrary.ResourcePath);
            Assert.IsNotNull(lib, "FX library missing: run DeckArpg/Art/Build FX Library");
            return lib;
        }

        [TestCaseSource(nameof(Cases))]
        public void EachDelivery_GetsItsMark_AsAChildOfItsHitbox(Delivery delivery, CardShape shape, Element element,
            string clip)
        {
            FxLibrary.Override = Library();
            var owner = MakeAttacker(Vector3.zero);
            var hb = owner.Spawn(Payload(owner, delivery, shape, element), Vector3.forward);

            var mark = hb.GetComponentInChildren<SwingMarkFx>();
            Assert.IsNotNull(mark, $"{delivery} has no swing mark");
            Assert.AreEqual(clip, mark.Sprite.ClipId);
            Assert.AreEqual(ElementColors.Fx(hb.Payload), mark.Sprite.Color, "tinted by element");
            Assert.IsNull(hb.SolidVisual, "the solid shape is hidden while marks show");
            Assert.IsNull(mark.GetComponentInChildren<Collider>(), "a mark never collides");
        }

        [Test]
        public void WithoutALibrary_TheSolidShapeShows_AndNoMark()
        {
            FxLibrary.ForceNone = true;
            var owner = MakeAttacker(Vector3.zero);
            var hb = owner.Spawn(Payload(owner, Delivery.Strike, CardShape.Strike, Element.Physical), Vector3.forward);
            Assert.IsNotNull(hb.SolidVisual, "pre-M5.6 look is kept without art");
            Assert.IsNull(hb.GetComponentInChildren<SwingMarkFx>());
        }

        [Test]
        public void DebugHitboxesOn_ShowsTheSolidShape_UnderTheMark()
        {
            FxLibrary.Override = Library();
            CombatActionController.DebugShowHitboxes = true;
            var owner = MakeAttacker(Vector3.zero);
            var hb = owner.Spawn(Payload(owner, Delivery.Strike, CardShape.Strike, Element.Physical), Vector3.forward);
            Assert.IsNotNull(hb.SolidVisual);
            Assert.IsNotNull(hb.GetComponentInChildren<SwingMarkFx>());
        }

        [UnityTest]
        public IEnumerator Mark_DiesWithItsHitbox_WhenCancelled()
        {
            FxLibrary.Override = Library();
            var owner = MakeAttacker(Vector3.zero);
            var hb = owner.Spawn(Payload(owner, Delivery.Strike, CardShape.Strike, Element.Physical), Vector3.forward);
            var mark = hb.GetComponentInChildren<SwingMarkFx>();
            Assert.IsNotNull(mark);
            hb.Cancel();
            yield return null;
            Assert.IsTrue(mark == null, "the mark is destroyed with the cancelled hitbox");
        }

        [Test]
        public void ConsecutiveStrikes_SwingBackAndForth()
        {
            FxLibrary.Override = Library();
            var owner = MakeAttacker(Vector3.zero);
            var p = Payload(owner, Delivery.Strike, CardShape.Strike, Element.Physical);
            var a = owner.Spawn(p, Vector3.forward).GetComponentInChildren<FxSprite>();
            var b = owner.Spawn(p, Vector3.forward).GetComponentInChildren<FxSprite>();
            Assert.AreNotEqual(Mathf.Sign(a.transform.localScale.x), Mathf.Sign(b.transform.localScale.x));
        }

        [UnityTest]
        public IEnumerator ArcanaSleightSigil_GrowsWithTheBlast()
        {
            FxLibrary.Override = Library();
            var owner = MakeAttacker(Vector3.zero);
            owner.SpawnSleight(Payload(owner, Delivery.Burst, CardShape.Arcana, Element.Physical, sleight: true),
                Vector3.forward);
            var mark = owner.GetComponentInChildren<SwingMarkFx>();
            Assert.IsNotNull(mark);
            yield return null;
            float first = mark.Sprite.WorldWidth;
            for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
            // Freeze, then yield twice: the mark resizes in LateUpdate, so read it after one has run with no growth since.
            Time.timeScale = 0f;
            yield return null;
            yield return null;
            Assert.Greater(mark.Sprite.WorldWidth, first, "the sigil follows the growing sphere");
            var hb = mark.GetComponentInParent<AttackHitbox>();
            Assert.AreEqual(hb.Radius * 2f, mark.Sprite.WorldWidth, 1e-3f);
        }

        [Test]
        public void OneShotMark_PlaysOverTheHitboxsLife_AndHoldsItsLastFrame()
        {
            FxLibrary.Override = Library();
            var owner = MakeAttacker(Vector3.zero);
            var hb = owner.Spawn(Payload(owner, Delivery.Strike, CardShape.Strike, Element.Physical), Vector3.forward);
            Assert.Greater(hb.PlannedSeconds, 0f);
            Assert.AreEqual(0, hb.GetComponentInChildren<FxSprite>().Frame, "starts on frame 0");
        }

        // ---- the gate: same timing with and without the restyle ----

        private sealed class Timing
        {
            public int HitStep = -1, GoneStep = -1;
            public float Planned;
        }

        private IEnumerator Measure(Delivery delivery, CardShape shape, Element element, bool sleight, Timing t)
        {
            var origin = new Vector3(0f, 0f, 100f); // away from anything else a fixture left
            var owner = MakeAttacker(origin);
            var target = MakeTarget(origin + Vector3.forward * 1.1f);
            // Steps are counted from the spawn on the physics clock (Time.fixedTime), not by counting yields: how many
            // fixed steps fall inside one rendered frame varies run to run.
            float spawnFixed = Time.fixedTime;
            float dt = Time.fixedDeltaTime;
            int StepNow() => Mathf.RoundToInt((Time.fixedTime - spawnFixed) / dt);
            void OnHit(HitInfo h)
            {
                if (h.Victim == target && t.HitStep < 0) t.HitStep = StepNow();
            }
            CombatantStatus.AnyHitLanded += OnHit;
            try
            {
                AttackHitbox first = null;
                owner.HitboxSpawned += hb => first ??= hb;
                var p = Payload(owner, delivery, shape, element, sleight);
                if (sleight) owner.SpawnSleight(p, Vector3.forward);
                else owner.Spawn(p, Vector3.forward);
                // Read after Start: a mark must not change the plan (boomerang and growth are set by then).
                yield return null;
                t.Planned = first != null ? first.PlannedSeconds : -1f;
                float until = Time.realtimeSinceStartup + 10f;
                while (Time.realtimeSinceStartup < until)
                {
                    if (owner.ActiveHitboxCount == 0 && !owner.IsSleightActive)
                    {
                        t.GoneStep = StepNow();
                        break;
                    }
                    yield return new WaitForFixedUpdate();
                }
            }
            finally
            {
                CombatantStatus.AnyHitLanded -= OnHit;
            }
            Object.Destroy(owner.gameObject);
            Object.Destroy(target.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Restyle_ChangesNoAttackTiming([ValueSource(nameof(Cases))] object[] c,
            [Values(false, true)] bool sleight)
        {
            var delivery = (Delivery)c[0];
            var shape = (CardShape)c[1];
            var element = (Element)c[2];

            FxLibrary.ForceNone = true;
            var greybox = new Timing();
            yield return Measure(delivery, shape, element, sleight, greybox);

            FxLibrary.ForceNone = false;
            FxLibrary.Override = Library();
            var styled = new Timing();
            yield return Measure(delivery, shape, element, sleight, styled);

            Assert.GreaterOrEqual(greybox.HitStep, 0, "control: the attack lands");
            Assert.GreaterOrEqual(greybox.GoneStep, 0, "control: the attack ends");
            Assert.AreEqual(greybox.Planned, styled.Planned, $"{delivery}: planned lifetime");
            Assert.AreEqual(greybox.HitStep, styled.HitStep, $"{delivery}: body hit step");
            Assert.AreEqual(greybox.GoneStep, styled.GoneStep, $"{delivery}: despawn step");
        }
    }
}
