using DeckArpg.Core;
using NUnit.Framework;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>Who wears the Blot in the M5.3 pilot (docs/specs/m5.3-pipeline-pilot.md).</summary>
    public class CharacterModelRulesTests
    {
        [TestCase(MapCardKind.Vanguard)]
        [TestCase(MapCardKind.Hexfire)]
        [TestCase(MapCardKind.KindledGround)]
        [TestCase(MapCardKind.BountyWind)]
        [TestCase(MapCardKind.EliteTrial)]
        public void Brute_OutsideTheBossRoom_WearsTheBlot(MapCardKind kind)
        {
            Assert.IsTrue(CharacterModelRules.UsesBruteModel(EnemyVariant.Brute, kind));
        }

        [Test]
        public void Boss_KeepsTheGreybox_ThoughItIsABrute()
        {
            Assert.IsFalse(CharacterModelRules.UsesBruteModel(EnemyVariant.Brute, MapCardKind.Boss));
        }

        [TestCase(EnemyVariant.Caster)]
        [TestCase(EnemyVariant.Rusher)]
        public void OtherVariants_KeepTheGreybox(EnemyVariant variant)
        {
            Assert.IsFalse(CharacterModelRules.UsesBruteModel(variant, MapCardKind.Vanguard));
        }
    }
}
