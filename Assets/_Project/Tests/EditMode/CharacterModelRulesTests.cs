using DeckArpg.Core;
using NUnit.Framework;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>Who wears which model, and where the Elite accessories go (docs/specs/m5.4a-misprints.md).</summary>
    public class CharacterModelRulesTests
    {
        private static readonly MapCardKind[] NonBossKinds =
        {
            MapCardKind.Vanguard, MapCardKind.Hexfire, MapCardKind.KindledGround, MapCardKind.BountyWind,
            MapCardKind.Shop, MapCardKind.Forge, MapCardKind.Rest, MapCardKind.EliteTrial,
        };

        [TestCase(EnemyVariant.Brute, CharacterModel.Blot)]
        [TestCase(EnemyVariant.Caster, CharacterModel.Ghosting)]
        [TestCase(EnemyVariant.Rusher, CharacterModel.Bleed)]
        public void EveryVariant_OutsideTheBossRoom_WearsItsModel(EnemyVariant variant, CharacterModel expected)
        {
            foreach (var kind in NonBossKinds)
                Assert.AreEqual(expected, CharacterModelRules.ModelFor(variant, kind), $"{variant} in {kind}");
        }

        [TestCase(EnemyVariant.Brute)]
        [TestCase(EnemyVariant.Caster)]
        [TestCase(EnemyVariant.Rusher)]
        public void BossRoom_AlwaysKeepsTheGreybox(EnemyVariant variant)
        {
            Assert.AreEqual(CharacterModel.None, CharacterModelRules.ModelFor(variant, MapCardKind.Boss));
        }

        [TestCase(EliteTrial.Veiled, "chest")]
        [TestCase(EliteTrial.Counterpuncher, "hand.R")]
        [TestCase(EliteTrial.Hexer, "chest")]
        public void EveryTrial_HasItsAccessoryBone(EliteTrial trial, string bone)
        {
            Assert.AreEqual(bone, CharacterModelRules.AccessoryBone(trial));
        }

        [Test]
        public void NoTrial_HasNoAccessoryBone()
        {
            Assert.IsNull(CharacterModelRules.AccessoryBone(EliteTrial.None));
        }
    }
}
