using System.Collections;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The boss's punish-window tints show on Belfry's painted body (docs/specs/m5.4c-belfry.md, edge cases): a colour
    /// multiplied over a texture barely reads, so BodyTint also sets DS Lit's <c>_TintMix</c>. Uses the run's real model
    /// set; skipped until Belfry is imported.
    /// </summary>
    public class BelfryTintTests : RunSceneTest
    {
        private BossEnemy boss;
        private Renderer[] renderers;

        [TearDown]
        public void Unfreeze() => TrainingDummyEnemy.DebugFreezeAI = false;

        private IEnumerator EnterBossRoom()
        {
            if (director.Models == null || director.Models.Boss == null) Assert.Ignore("Belfry is not imported yet.");
            TrainingDummyEnemy.DebugFreezeAI = true;
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Boss, RunState.BossIntensity));
            yield return null;
            boss = director.Boss;
            Assert.IsNotNull(boss, "Setup: in the boss room");
            var slot = boss.GetComponent<CharacterModelSlot>();
            Assert.IsTrue(slot.HasModel, "Setup: the boss wears Belfry");
            renderers = slot.Model.GetComponentsInChildren<Renderer>();
            Assert.IsNotEmpty(renderers, "Setup: Belfry has renderers");
            foreach (var r in renderers)
                Assert.IsTrue(r.sharedMaterial.HasProperty(DsShaders.TintMixId), $"{r.name}'s material has no _TintMix");
        }

        /// <summary>Every Belfry renderer's tint: the colour BodyTint wrote and how far it covers the texture.</summary>
        private void AssertTinted(string window, System.Func<Color, bool> hue)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in renderers)
            {
                r.GetPropertyBlock(block);
                float mix = block.GetFloat(DsShaders.TintMixId);
                var color = block.GetColor(DsShaders.BaseColorId);
                Assert.Greater(mix, 0.2f, $"{window}: {r.name}'s tint should cover its painted texture (_TintMix {mix})");
                Assert.IsTrue(hue(color), $"{window}: {r.name} has the wrong tint colour {color}");
            }
        }

        [UnityTest]
        public IEnumerator ReloadWindow_TintsBelfryCyan()
        {
            yield return EnterBossRoom();

            boss.ForceCycleEnd();
            yield return null;
            yield return null;

            Assert.AreEqual(BossState.ReloadWindow, boss.State);
            AssertTinted("reload window", c => c.b > c.r + 0.2f);
        }

        [UnityTest]
        public IEnumerator Exhausted_TintsBelfryOrange()
        {
            yield return EnterBossRoom();

            boss.ForceExhausted();
            yield return null;
            yield return null;

            Assert.AreEqual(BossState.Exhausted, boss.State);
            AssertTinted("Exhausted", c => c.r > c.b + 0.2f);
        }

        [UnityTest]
        public IEnumerator WindowEnds_BelfryShowsItsTextureAgain()
        {
            yield return EnterBossRoom();
            boss.ForceExhausted();
            yield return null;
            yield return null;

            boss.ForceStateEnd();
            yield return null;
            yield return null;

            Assert.AreEqual(BossState.Idle, boss.State);
            var block = new MaterialPropertyBlock();
            foreach (var r in renderers)
            {
                r.GetPropertyBlock(block);
                Assert.AreEqual(0f, block.GetFloat(DsShaders.TintMixId), $"{r.name} still covers its texture");
            }
        }
    }
}
