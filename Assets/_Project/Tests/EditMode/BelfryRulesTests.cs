using DeckArpg.Core;
using NUnit.Framework;
using UnityEngine;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>Which of Belfry's wind-ups chime (docs/specs/m5.4c-belfry.md): the Bell cards, 8 and 9.</summary>
    public class BelfryRulesTests
    {
        [TestCase(1, false)]
        [TestCase(7, false)]
        [TestCase(8, true)]
        [TestCase(9, true)]
        public void IsHeavy_FromEight(int value, bool heavy)
        {
            Assert.AreEqual(heavy, BelfryRules.IsHeavy(value));
        }

        [TestCase(7, 0, false)]
        [TestCase(8, 0, true)]
        [TestCase(7, 1, true)]  // a room buff makes a 7 a Bell card
        [TestCase(9, -2, false)]
        public void IsHeavy_ReadsTheCardsEffectiveValue(int baseValue, int roomMod, bool heavy)
        {
            var data = CardData.Create("belfry_rule", baseValue);
            try
            {
                var card = new RuntimeCardInstance(data) { TemporaryRoomMod = roomMod };
                Assert.AreEqual(heavy, BelfryRules.IsHeavy(card));
            }
            finally
            {
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void IsHeavy_NeverForAZeroOrNoCard()
        {
            var data = CardData.Create("belfry_zero", 9, zeroBreaker: true);
            try
            {
                Assert.IsFalse(BelfryRules.IsHeavy(new RuntimeCardInstance(data)));
                Assert.IsFalse(BelfryRules.IsHeavy((RuntimeCardInstance)null));
            }
            finally
            {
                Object.DestroyImmediate(data);
            }
        }
    }
}
