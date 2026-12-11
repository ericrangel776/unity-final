using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    public class DrawQueueStripTests
    {
        private GameObject player;
        private GameObject hud;
        private DeckRuntimeManager deck;
        private DrawQueueStripView strip;
        private readonly List<CardData> cards = new List<CardData>();

        private void Setup(int count)
        {
            for (int i = 0; i < count; i++) cards.Add(CardData.Create($"q{i}", 1 + i % 9));
            player = new GameObject("Player");
            player.AddComponent<CombatantStatus>();
            deck = player.AddComponent<DeckRuntimeManager>();
            deck.SetStartingDeck(cards, newSeed: 11);
            hud = new GameObject("Hud");
            strip = hud.AddComponent<DrawQueueStripView>();
            strip.Bind(deck);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(hud);
            Object.Destroy(player);
            foreach (var c in cards) Object.Destroy(c);
            cards.Clear();
        }

        private List<string> Expected() => deck.Cycle.DrawOrder.Select(c => c.GetEffectiveValue().ToString()).ToList();

        [UnityTest]
        public IEnumerator Chips_MatchTheDrawOrder()
        {
            Setup(9);
            yield return null;
            Assert.AreEqual(6, strip.ChipLabels.Count);
            CollectionAssert.AreEqual(Expected(), strip.ChipLabels);
        }

        [UnityTest]
        public IEnumerator Chips_ConsumeLeftToRightOnPlay()
        {
            Setup(9);
            yield return null;
            var before = strip.ChipLabels.ToList();
            deck.Cycle.TryPlay(0, out _);
            CollectionAssert.AreEqual(before.Skip(1), strip.ChipLabels);
        }

        [UnityTest]
        public IEnumerator Chips_RedrawAfterReloadAndShowReloadWhenEmpty()
        {
            Setup(6);
            yield return null;
            var cycle = deck.Cycle;
            while (cycle.DrawCount > 0) cycle.TryPlay(0, out _);
            Assert.AreEqual(0, strip.ChipLabels.Count);
            Assert.IsTrue(strip.ShowsReload);

            for (int i = 0; i < DeckCycle.HandSize; i++) cycle.TryPlay(i, out _);
            Assert.IsTrue(cycle.Reload());
            Assert.IsFalse(strip.ShowsReload);
            CollectionAssert.AreEqual(Expected(), strip.ChipLabels);
        }

        [UnityTest]
        public IEnumerator Chips_RedrawAfterAShuffle()
        {
            Setup(9);
            yield return null;
            deck.Reinitialize(); // reshuffles with a fresh deal
            CollectionAssert.AreEqual(Expected(), strip.ChipLabels);
        }

        [UnityTest]
        public IEnumerator HugeQueue_CollapsesIntoAPlusChip()
        {
            Setup(DrawQueueStripView.Capacity + 13);
            yield return null;
            int queued = deck.Cycle.DrawCount;
            Assert.Greater(queued, DrawQueueStripView.Capacity);
            Assert.AreEqual(DrawQueueStripView.Capacity, strip.ChipLabels.Count);
            int visibleCards = DrawQueueStripView.Capacity - 1;
            Assert.AreEqual($"+{queued - visibleCards}", strip.ChipLabels.Last());
            CollectionAssert.AreEqual(Expected().Take(visibleCards), strip.ChipLabels.Take(visibleCards));
        }

        [UnityTest]
        public IEnumerator Chips_AreChipFaces_InTheirCardsColour()
        {
            Setup(9);
            yield return null;
            var order = deck.Cycle.DrawOrder.ToList();
            for (int i = 0; i < order.Count; i++)
            {
                var chip = strip.ChipFace(i);
                Assert.AreEqual(CardFaceView.FaceSize.Chip, chip.Size);
                Assert.AreEqual(CardFaceView.FaceColor(order[i].Data), chip.FrameColor);
            }
        }

        [UnityTest]
        public IEnumerator HugeQueue_ChipsOverlapOnWholePixels_AndStayInsideTheRow()
        {
            Setup(DrawQueueStripView.Capacity + 13);
            yield return null;
            int k = PixelGrid.RefUnitsPerUiPixel;
            var first = strip.ChipFace(0).Rect;
            var second = strip.ChipFace(1).Rect;
            float pitch = second.anchoredPosition.x - first.anchoredPosition.x;
            Assert.Less(pitch, first.sizeDelta.x, "a long queue overlaps its chips");
            Assert.AreEqual(0f, pitch % k, 1e-3f, "chips sit on whole UI pixels");
            var last = strip.ChipFace(DrawQueueStripView.Capacity - 1).Rect;
            var row = (RectTransform)last.parent;
            Assert.LessOrEqual(last.anchoredPosition.x + last.sizeDelta.x, row.sizeDelta.x + 1e-3f);
        }

        [Test]
        public void ChipWidth_ShrinksThenStopsAtTheMinimum()
        {
            Assert.AreEqual(DrawQueueStripView.MaxChipWidth, DrawQueueStripView.ChipWidth(3));
            Assert.Less(DrawQueueStripView.ChipWidth(20), DrawQueueStripView.MaxChipWidth);
            Assert.AreEqual(DrawQueueStripView.MinChipWidth, DrawQueueStripView.ChipWidth(200));
            float used = DrawQueueStripView.Capacity * (DrawQueueStripView.MinChipWidth + DrawQueueStripView.Gap);
            Assert.LessOrEqual(used - DrawQueueStripView.Gap, DrawQueueStripView.StripWidth);
        }
    }
}
