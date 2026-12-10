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
    /// M5.6 step 5a (docs/specs/m5.6-vfx-restyle.md): hit sparks, clash bursts, the death pop and status pips become
    /// atlas flipbooks when there is an FX library, and stay as they were without one. Counts and timings are guarded
    /// by the existing juice tests.
    /// </summary>
    public class ParticleRestyleTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            FxLibrary.Override = null;
            FxLibrary.ForceNone = false;
        }

        private static void UseLibrary(bool on)
        {
            if (on)
            {
                var lib = Resources.Load<FxLibrary>(FxLibrary.ResourcePath);
                Assert.IsNotNull(lib, "FX library missing: run DeckArpg/Art/Build FX Library");
                FxLibrary.Override = lib;
            }
            else FxLibrary.ForceNone = true;
        }

        private T Make<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go.AddComponent<T>();
        }

        private static ParticleSystem Child(Component c, string name)
        {
            var t = c.transform.Find(name);
            Assert.IsNotNull(t, $"{name} missing");
            return t.GetComponent<ParticleSystem>();
        }

        private static void AssertSpritesOf(ParticleSystem ps, string clip)
        {
            Assert.IsTrue(ParticleFx.IsFlipbook(ps), $"{ps.name} should play a flipbook");
            var lib = FxLibrary.Active;
            Assert.AreEqual(lib.Find(clip).FrameCount, ps.textureSheetAnimation.spriteCount, $"{ps.name}: every frame of {clip}");
            Assert.AreSame(lib.SpritesFor(clip)[0], ps.textureSheetAnimation.GetSprite(0));
            Assert.AreSame(lib.Material, ps.GetComponent<ParticleSystemRenderer>().sharedMaterial);
        }

        [Test]
        public void HitSparks_AreHitSparkFlipbooks_WithALibrary()
        {
            UseLibrary(true);
            var fx = Make<HitImpactFx>("HitFx");
            AssertSpritesOf(Child(fx, "HitSparks"), FxClipIds.HitSpark);
        }

        [Test]
        public void HitSparks_StaySoftDots_WithoutALibrary()
        {
            UseLibrary(false);
            var fx = Make<HitImpactFx>("HitFx");
            Assert.IsFalse(ParticleFx.IsFlipbook(Child(fx, "HitSparks")));
        }

        [Test]
        public void Clash_HasAFlashAndAGroundRing_WithALibrary()
        {
            UseLibrary(true);
            var fx = Make<ClashImpactFx>("ClashFx");
            Assert.IsTrue(fx.IsRestyled);
            AssertSpritesOf(Child(fx, "Sparks"), FxClipIds.HitSpark);
            AssertSpritesOf(Child(fx, "ClashFlash"), FxClipIds.ClashFlash);
            var ring = Child(fx, "ShockwaveRing");
            AssertSpritesOf(ring, FxClipIds.ClashRing);
            Assert.AreEqual(ParticleSystemRenderMode.HorizontalBillboard, ring.GetComponent<ParticleSystemRenderer>().renderMode,
                "the shockwave lies on the ground");
        }

        [Test]
        public void Clash_KeepsItsStreakRing_WithoutALibrary()
        {
            UseLibrary(false);
            var fx = Make<ClashImpactFx>("ClashFx");
            Assert.IsFalse(fx.IsRestyled);
            Assert.IsNull(fx.transform.Find("ClashFlash"));
            Assert.IsFalse(ParticleFx.IsFlipbook(Child(fx, "ShockwaveRing")));
        }

        [Test]
        public void DeathPop_IsDeathPoofFlipbooks_WithALibrary()
        {
            UseLibrary(true);
            var status = Make<CombatantStatus>("Body");
            var pop = status.gameObject.AddComponent<DeathPop>();
            AssertSpritesOf(Child(pop, "DeathPopFx"), FxClipIds.DeathPoof);
        }

        [Test]
        public void WindSparks_UseTheLightenedFxTint()
        {
            UseLibrary(true);
            var fx = Make<HitImpactFx>("HitFx");
            var victim = Make<CombatantStatus>("Victim");
            victim.Team = Team.Enemy;
            victim.TakeHit(new AttackPayload(1, Team.Player, 3, false, false, 0, CardShape.Strike, Element.Wind));
            Assert.AreEqual(ElementColors.Fx(Element.Wind), fx.LastSparkColor);
        }

        [UnityTest]
        public IEnumerator StatusPips_AreLoopingIcons_WithALibrary()
        {
            UseLibrary(true);
            var status = Make<CombatantStatus>("Body");
            var effects = status.gameObject.AddComponent<ElementStatusEffects>();
            var fx = status.gameObject.AddComponent<ElementStatusFx>();
            Assert.IsTrue(fx.UsesIcons);

            effects.ApplyBurn(4, false, new AttackPayload(1, Team.Player, 4, false, false, 0, CardShape.Throw, Element.Fire));
            effects.ApplyChill(false);
            yield return null;
            yield return null; // LateUpdate places them
            var burn = status.transform.Find("BurnPip").GetComponentInChildren<FxSprite>();
            var chill = status.transform.Find("ChillPip").GetComponentInChildren<FxSprite>();
            Assert.AreEqual(FxClipIds.StatusBurn, burn.ClipId);
            Assert.AreEqual(FxClipIds.StatusChill, chill.ClipId);
            Assert.AreEqual(ElementColors.Fx(Element.Fire), burn.Color);
            Assert.AreEqual(FxSprite.Facing.Billboard, burn.Face);
            Assert.AreEqual(ElementStatusFx.IconWidth, burn.WorldWidth, 1e-3f);
            Assert.AreEqual(ElementStatusFx.IconSpacing,
                Vector3.Distance(burn.transform.position, chill.transform.position), 1e-3f, "icons sit side by side");
        }

        [Test]
        public void StatusPips_StaySpheres_WithoutALibrary()
        {
            UseLibrary(false);
            var status = Make<CombatantStatus>("Body");
            status.gameObject.AddComponent<ElementStatusEffects>();
            var fx = status.gameObject.AddComponent<ElementStatusFx>();
            Assert.IsFalse(fx.UsesIcons);
            Assert.IsNotNull(status.transform.Find("BurnPip").GetComponent<MeshRenderer>());
        }

        [Test]
        public void BodyTint_NeverTouchesAnFxSprite()
        {
            UseLibrary(true);
            var body = new GameObject("TintedBody");
            spawned.Add(body);
            var sprite = FxSprite.Create(body.transform, FxClipIds.Slash, Color.white, FxSprite.Facing.Flat, 1f);
            var r = sprite.GetComponent<Renderer>();
            var before = new MaterialPropertyBlock();
            r.GetPropertyBlock(before);
            var uv = before.GetVector("_BaseMap_ST");

            var tint = BodyTint.For(body);
            tint.Set(BodyTint.Layer.Status, Color.red, 1f);
            tint.Clear(BodyTint.Layer.Status);

            var after = new MaterialPropertyBlock();
            r.GetPropertyBlock(after);
            Assert.AreEqual(uv, after.GetVector("_BaseMap_ST"), "the sprite keeps its atlas frame");
            Assert.AreEqual(Color.white, after.GetColor(DsShaders.BaseColorId), "and its own tint");
        }
    }
}
