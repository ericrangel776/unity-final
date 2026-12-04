using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DeckArpg.Core;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEditor;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// Guards the story-canon rename (docs/specs/canon-rename.md): every name the player sees uses the canon, while code
    /// keeps the old identifiers (glossary in docs/design/story.md).
    /// </summary>
    public class CanonNamesTests
    {
        private const string RunContentPath = "Assets/_Project/ScriptableObjects/RunContent.asset";

        /// <summary>Canon card base names (the display name minus its trailing value).</summary>
        private static readonly HashSet<string> CanonCardNames = new HashSet<string>
        {
            "Umbrella", "Matchbook", "Ice Pop", "First Aid Kit", "Trash Can Lid", "Baseball Bat", "Jumper Cables",
            "Plasma Ball", "Box Fan", "Bottle Rocket", "Snow Globe", "Bug Zapper", "Roman Candle", "Leaf Blower", "Blank",
            "Skateboard", "Mousetrap", "Hot Coal", "Yo-Yo", "Static Coal", "Static Flare", "Static Shock", "Static Arc",
            "Static Frost", "Smudge", "Ink Blot", "Gear", "Clock Hand", "Bell",
        };

        private static readonly string[] OldNames =
        {
            "Warden", "Vanguard", "Hexfire", "Kindled", "Bounty", "Wayfarer", "Ember Forge", "Still Waters", "Hourglass",
            "Sigil", "Idol", "Coil", "Lantern", "Quill", "Heartwood", "Overburn", "Draught", "Deck-Builder", "Veiled",
            "Counterpuncher", "Hexer",
        };

        private static readonly Regex TrailingValue = new Regex(@" \d$");

        private static RunContent LoadContent()
        {
            var content = AssetDatabase.LoadAssetAtPath<RunContent>(RunContentPath);
            Assert.That(content, Is.Not.Null, $"missing {RunContentPath}");
            return content;
        }

        private static IEnumerable<CardData> AllCards(RunContent c) =>
            c.StarterDeck.Concat(c.DraftPool).Concat(c.MobDeck).Concat(c.HexfireDeck).Concat(c.EliteDeck)
                .Concat(c.BossDeck).Concat(c.CasterDeck).Concat(c.RusherDeck).Append(c.EnemyZero);

        private static IEnumerable<T> Values<T>() => (T[])Enum.GetValues(typeof(T));

        [Test]
        public void AllCardDisplayNames_UseCanonNames()
        {
            var offenders = AllCards(LoadContent())
                .Select(card => card.DisplayName)
                .Where(name => !CanonCardNames.Contains(TrailingValue.Replace(name, "")))
                .Distinct()
                .ToList();
            Assert.That(offenders, Is.Empty, "cards without a canon display name");
        }

        [Test]
        public void BossDeck_NamesFollowValue()
        {
            var boss = LoadContent().BossDeck;
            Assert.That(boss, Is.Not.Empty);
            foreach (var card in boss)
            {
                string expected = card.BaseValue <= 5 ? "Gear" : card.BaseValue <= 7 ? "Clock Hand" : "Bell";
                Assert.That(card.DisplayName, Is.EqualTo($"{expected} {card.BaseValue}"), card.CardId);
            }
        }

        [Test]
        public void VisibleNames_ContainNoOldNames()
        {
            var texts = new List<string> { TitleView.GameTitle, BossHudView.BossName };
            texts.AddRange(Values<MapCardKind>().Select(RunUiText.MapCardName));
            texts.AddRange(Values<EliteTrial>().Where(t => t != EliteTrial.None).Select(RunUiText.EliteTrialName));
            foreach (var relic in Values<RelicId>())
            {
                texts.Add(RunUiText.RelicName(relic));
                texts.Add(RunUiText.RelicShortName(relic));
                texts.Add(RunUiText.RelicDescription(relic));
            }

            var hits = texts
                .SelectMany(text => OldNames
                    .Where(old => text.IndexOf(old, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Select(old => $"\"{text}\" contains \"{old}\""))
                .ToList();
            Assert.That(hits, Is.Empty);
        }

        [TestCase(EliteTrial.Veiled, "Face Down")]
        [TestCase(EliteTrial.Counterpuncher, "Blank Hand")]
        [TestCase(EliteTrial.Hexer, "House Edge")]
        [TestCase(EliteTrial.None, "")]
        public void EliteTrialName_MapsCanon(EliteTrial trial, string expected) =>
            Assert.That(RunUiText.EliteTrialName(trial), Is.EqualTo(expected));

        [Test]
        public void ProductName_IsCanonTitle() =>
            Assert.That(PlayerSettings.productName, Is.EqualTo("The World That Once Stood"));
    }
}
