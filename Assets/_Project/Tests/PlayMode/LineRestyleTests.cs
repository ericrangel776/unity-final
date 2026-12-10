using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// M5.6 step 5b (docs/specs/m5.6-vfx-restyle.md): every FX line (heal, spawn and finisher rings, chain bolt, boss
    /// rings, speed lines) tiles the point-sampled dash cut from the telegraph ring when there is an FX library, and keeps
    /// its old material without one. A heavy boss wind-up (Heavy swing or Sleight) flashes one brass chime. Geometry and timing are
    /// guarded by the existing FX tests.
    /// </summary>
    public class LineRestyleTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in spawned) if (o != null) Object.Destroy(o);
            spawned.Clear();
            FxLibrary.Override = null;
            FxLibrary.ForceNone = false;
            Time.timeScale = 1f;
        }

        private static FxLibrary UseLibrary(bool on)
        {
            if (!on)
            {
                FxLibrary.ForceNone = true;
                return null;
            }
            var lib = Resources.Load<FxLibrary>(FxLibrary.ResourcePath);
            Assert.IsNotNull(lib, "FX library missing: run DeckArpg/Art/Build FX Library");
            FxLibrary.Override = lib;
            return lib;
        }

        private GameObject Make(string name)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go;
        }

        private static void AssertDashed(LineRenderer line, FxLibrary lib)
        {
            Assert.AreSame(lib.LineMaterial, line.sharedMaterial, $"{line.name} should use the dash material");
            Assert.AreEqual(LineTextureMode.Tile, line.textureMode, $"{line.name}: the dash repeats along the line");
        }

        [Test]
        public void LineMaterial_TilesTheCommittedDash_OncePerPeriod()
        {
            var lib = UseLibrary(true);
            Assert.IsNotNull(lib.LineDash, "the library should carry fx_line_dash.png");
            var m = lib.LineMaterial;
            Assert.IsNotNull(m);
            Assert.AreEqual(DsShaders.Unlit, m.shader, "DS Unlit: always in builds, quantises with the retro look");
            Assert.AreSame(lib.LineDash, m.GetTexture("_BaseMap"));
            Assert.AreEqual(1f / FxLibrary.DashPeriodMeters, m.GetTextureScale("_BaseMap").x, 1e-5f);
            Assert.AreSame(m, lib.LineMaterial, "one shared material, not one per line");
        }

        [Test]
        public void LineMaterial_IsNull_WithoutADash()
        {
            var lib = ScriptableObject.CreateInstance<FxLibrary>();
            spawned.Add(lib);
            Assert.IsNull(lib.LineMaterial);
        }

        [Test]
        public void CreateLine_IsDashed_WithALibrary()
        {
            var lib = UseLibrary(true);
            AssertDashed(FxShapes.CreateLine(Make("Parent").transform, "L", 8, 0.1f), lib);
        }

        [Test]
        public void CreateLine_KeepsTheOldLook_WithoutALibrary()
        {
            UseLibrary(false);
            var line = FxShapes.CreateLine(Make("Parent").transform, "L", 8, 0.1f);
            Assert.AreSame(FxShapes.Material, line.sharedMaterial);
            Assert.AreEqual(LineTextureMode.Stretch, line.textureMode);
        }

        [Test]
        public void SpawnRing_IsDashed()
        {
            var lib = UseLibrary(true);
            var fx = SpawnRingFx.Create(Vector3.zero, 1f, Make("Parent").transform);
            var lines = fx.GetComponentsInChildren<LineRenderer>(true);
            Assert.AreEqual(1, lines.Length);
            AssertDashed(lines[0], lib);
        }

        [Test]
        public void ElementSystem_ChainAndFinisherLines_AreDashed()
        {
            var lib = UseLibrary(true);
            var es = Make("Elements").AddComponent<ElementSystem>();
            var lines = es.GetComponentsInChildren<LineRenderer>(true);
            Assert.AreEqual(2, lines.Length, "the chain line and the finisher ring");
            foreach (var line in lines) AssertDashed(line, lib);
        }

        private static IEnumerable<LineRenderer> StreakLines()
        {
            foreach (var lr in Object.FindObjectsByType<LineRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (lr.transform.parent != null && lr.transform.parent.name == "SpeedLines") yield return lr;
        }

        private LineRenderer[] SpeedLines()
        {
            // The root starts inactive (nothing shows without a boost), so GameObject.Find can't see it; and an earlier
            // test's root may still be waiting on its deferred Destroy, so only the lines new to this view count.
            var before = new HashSet<LineRenderer>(StreakLines());
            var view = Make("Speed").AddComponent<SpeedLinesView>();
            var lines = new List<LineRenderer>();
            foreach (var lr in StreakLines()) if (!before.Contains(lr)) lines.Add(lr);
            Assert.AreEqual(view.LineCount, lines.Count, "SpeedLinesView builds its streaks under a SpeedLines root");
            return lines.ToArray();
        }

        [Test]
        public void SpeedLines_AreDashed_WithALibrary()
        {
            var lib = UseLibrary(true);
            foreach (var line in SpeedLines()) AssertDashed(line, lib);
        }

        [Test]
        public void SpeedLines_KeepTheParticleMaterial_WithoutALibrary()
        {
            UseLibrary(false);
            foreach (var line in SpeedLines())
            {
                Assert.AreSame(ParticleFx.SharedParticleMaterial, line.sharedMaterial, "pre-M5.6 look");
                Assert.AreEqual(LineTextureMode.Stretch, line.textureMode);
            }
        }

        // ---- Boss rings and the chime ----

        private (BossEnemy boss, BossTelegraphFx telegraph, BossStateFx state) MakeBoss(int value = 5)
        {
            Time.timeScale = 1f;
            var go = Make("LineBoss");
            go.AddComponent<CharacterController>();
            var body = go.AddComponent<TrainingDummyEnemy>();
            body.RespawnOnDeath = false;
            var boss = go.AddComponent<BossEnemy>();
            var telegraph = go.AddComponent<BossTelegraphFx>();
            var state = go.AddComponent<BossStateFx>();
            var cards = new List<CardData>();
            for (int i = 0; i < 15; i++)
            {
                var data = CardData.Create($"line_{i}", value, CardShape.Arcana, Element.Physical);
                cards.Add(data);
                spawned.Add(data);
            }
            body.Deck.SetStartingDeck(cards, newSeed: 4);
            return (boss, telegraph, state);
        }

        [Test]
        public void BossRings_AreDashed()
        {
            var lib = UseLibrary(true);
            var (_, telegraph, state) = MakeBoss();
            var lines = new List<LineRenderer>();
            lines.AddRange(telegraph.Root.GetComponentsInChildren<LineRenderer>(true));
            lines.AddRange(state.Root.GetComponentsInChildren<LineRenderer>(true));
            Assert.Greater(lines.Count, 2);
            foreach (var line in lines) AssertDashed(line, lib);
        }

        [UnityTest]
        public IEnumerator SleightWindup_FlashesOneBrassChime_ThenItIsGone()
        {
            UseLibrary(true);
            var (boss, telegraph, _) = MakeBoss();
            yield return null;
            Assert.IsNull(telegraph.Chime, "no chime before a wind-up");

            Assert.IsTrue(boss.ForceSleight());
            yield return null;
            var chime = telegraph.Chime;
            Assert.IsNotNull(chime, "a Sleight wind-up flashes the chime");
            Assert.AreEqual(FxClipIds.ChimeGlint, chime.ClipId);
            Assert.AreEqual(BossTelegraphFx.ChimeColor, chime.Color);
            Assert.IsTrue(chime.UnscaledTime, "plays through hit-stop, like the ring pulse");
            float top = float.MinValue;
            foreach (var r in boss.GetComponentsInChildren<MeshRenderer>()) top = Mathf.Max(top, r.bounds.max.y);
            Assert.Greater(chime.transform.position.y, top, "over the top of the boss, not inside its body");

            yield return null;
            Assert.AreSame(chime, telegraph.Chime, "one flash per wind-up, not one per frame");

            float until = Time.unscaledTime + BossTelegraphFx.ChimeSeconds + 0.3f;
            while (telegraph.Chime != null && Time.unscaledTime < until) yield return null;
            Assert.IsNull(telegraph.Chime, "the chime is removed once it has played");
            yield return null;
            Assert.IsTrue(chime == null, "its object is destroyed");
        }

        [UnityTest]
        public IEnumerator HeavySwingTelegraph_FlashesTheChime()
        {
            UseLibrary(true);
            var (boss, telegraph, _) = MakeBoss(BelfryRules.HeavyValue + 1);
            yield return null;
            boss.Body.ForceTelegraph();
            yield return null;
            Assert.IsTrue(telegraph.IsShowing);
            Assert.IsFalse(telegraph.IsSleightStyle);
            Assert.IsTrue(BelfryRules.IsHeavy(boss.Body.CurrentTelegraph), "Setup: a Heavy card is telegraphed");
            var chime = telegraph.Chime;
            Assert.IsNotNull(chime, "the Belfry chimes for a Heavy swing");
            yield return null;
            Assert.AreSame(chime, telegraph.Chime, "one flash per wind-up");
        }

        [UnityTest]
        public IEnumerator LightSwingTelegraph_HasNoChime()
        {
            UseLibrary(true);
            var (boss, telegraph, _) = MakeBoss();
            yield return null;
            boss.Body.ForceTelegraph();
            yield return null;
            Assert.IsTrue(telegraph.IsShowing);
            Assert.IsFalse(BelfryRules.IsHeavy(boss.Body.CurrentTelegraph), "Setup: a light card (5)");
            Assert.IsNull(telegraph.Chime, "the chime belongs to heavy wind-ups only");
        }

        [UnityTest]
        public IEnumerator SleightWindup_HasNoChime_WithoutALibrary()
        {
            UseLibrary(false);
            var (boss, telegraph, _) = MakeBoss();
            yield return null;
            Assert.IsTrue(boss.ForceSleight());
            yield return null;
            Assert.IsTrue(telegraph.IsShowing);
            Assert.IsNull(telegraph.Chime);
        }

        [UnityTest]
        public IEnumerator DestroyingTheBoss_DestroysItsChime()
        {
            UseLibrary(true);
            var (boss, telegraph, _) = MakeBoss();
            yield return null;
            Assert.IsTrue(boss.ForceSleight());
            yield return null;
            var chime = telegraph.Chime;
            Assert.IsNotNull(chime);
            Object.Destroy(boss.gameObject);
            yield return null;
            Assert.IsTrue(chime == null, "the chime never outlives the boss");
        }
    }
}
