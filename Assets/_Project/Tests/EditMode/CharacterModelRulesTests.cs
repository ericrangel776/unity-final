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

        // docs/specs/m5.4b-nico.md: the pose follows what travels, not the printed shape.
        private static readonly System.Collections.Generic.Dictionary<Delivery, CardShape> Poses =
            new System.Collections.Generic.Dictionary<Delivery, CardShape>
            {
                { Delivery.Strike, CardShape.Strike },
                { Delivery.Projectile, CardShape.Throw },
                { Delivery.ChainArc, CardShape.Throw },
                { Delivery.Burst, CardShape.Arcana },
                { Delivery.FrostBlast, CardShape.Arcana },
                { Delivery.Gust, CardShape.Arcana },
            };

        [TestCase(Delivery.Strike, CardShape.Strike)]
        [TestCase(Delivery.Projectile, CardShape.Throw)]
        [TestCase(Delivery.ChainArc, CardShape.Throw)]
        [TestCase(Delivery.Burst, CardShape.Arcana)]
        [TestCase(Delivery.FrostBlast, CardShape.Arcana)]
        [TestCase(Delivery.Gust, CardShape.Arcana)]
        public void EveryDelivery_PlaysItsPose(Delivery delivery, CardShape pose)
        {
            Assert.AreEqual(pose, CharacterModelRules.PoseFor(delivery));
        }

        [Test]
        public void EveryDelivery_IsMapped()
        {
            foreach (Delivery delivery in System.Enum.GetValues(typeof(Delivery)))
            {
                Assert.IsTrue(Poses.ContainsKey(delivery), $"{delivery} has no expected pose in this test");
                Assert.AreEqual(Poses[delivery], CharacterModelRules.PoseFor(delivery), delivery.ToString());
            }
        }

        [Test]
        public void FireStrikeCard_Throws()
        {
            Assert.AreEqual(CardShape.Throw,
                CharacterModelRules.PoseFor(ElementRules.DeliveryFor(Element.Fire, CardShape.Strike)));
        }
    }
}
