using System.Collections;
using System.Linq;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DeckArpg.Tests.PlayMode
{
    public class HandHudViewTests
    {
        private GameObject player;
        private GameObject hud;
        private CardData[] cards;

        private bool savedMotion;

        [SetUp]
        public void SetUp()
        {
            savedMotion = UiMotion.Enabled;
            cards = new[] { CardData.Create("a", 5), CardData.Create("b", 6), CardData.Create("c", 7), CardData.Create("d", 2) };
            player = new GameObject("Player");
            player.AddComponent<CombatantStatus>();
            var deck = player.AddComponent<DeckRuntimeManager>();
            deck.SetStartingDeck(cards, newSeed: 3);
            hud = new GameObject("Hud");
            hud.AddComponent<HandHudView>().Bind(deck, player.GetComponent<CombatantStatus>(), null);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(hud);
            Object.Destroy(player);
            foreach (var c in cards) Object.Destroy(c);
            UiMotion.Enabled = savedMotion;
        }

        private HandHudView View => hud.GetComponent<HandHudView>();

        private string SlotValue(int i) =>
            hud.GetComponentsInChildren<CardFaceView>().First(f => f.name == $"Slot{i + 1}").Value.text;

        [UnityTest]
        public IEnumerator Slots_ShowHandValues()
        {
            yield return null;
            var cycle = player.GetComponent<DeckRuntimeManager>().Cycle;
            for (int i = 0; i < DeckCycle.HandSize; i++)
                Assert.AreEqual(cycle.Hand[i].GetEffectiveValue().ToString(), SlotValue(i));
        }

        [UnityTest]
        public IEnumerator Slot_UpdatesAfterPlay()
        {
            yield return null;
            var cycle = player.GetComponent<DeckRuntimeManager>().Cycle;
            cycle.TryPlay(0, out _); // draws the 4th card into slot 0
            Assert.AreEqual(cycle.Hand[0].GetEffectiveValue().ToString(), SlotValue(0));
            cycle.TryPlay(0, out _); // queue empty now: slot shows blank
            Assert.AreEqual("", SlotValue(0));
        }

        [UnityTest]
        public IEnumerator Slots_AreHandFaces_WithTheirHotkeys_AndTheParryFaceShowsItsZero()
        {
            yield return null;
            for (int i = 0; i < DeckCycle.HandSize; i++)
            {
                Assert.AreEqual(CardFaceView.FaceSize.Hand, View.Slot(i).Size);
                Assert.AreEqual((i + 1).ToString(), View.Slot(i).Hotkey.text);
            }
            Assert.AreEqual(CardFaceView.FaceSize.Parry, View.ParryFace.Size);
            Assert.AreEqual("Q", View.ParryFace.Hotkey.text);

            var zero = CardData.Create("zero", 0, zeroBreaker: true);
            var player2 = new GameObject("Player2");
            player2.AddComponent<CombatantStatus>();
            var deck2 = player2.AddComponent<DeckRuntimeManager>();
            deck2.SetStartingDeck(new[] { cards[0], zero }, newSeed: 1);
            View.Bind(deck2, player2.GetComponent<CombatantStatus>(), null);
            Assert.IsNotNull(deck2.Cycle.ParrySlot);
            Assert.AreEqual("0", View.ParryFace.Value.text);
            Object.Destroy(player2);
            Object.Destroy(zero);
        }

        [UnityTest]
        public IEnumerator EmptySlot_IsADimmedFeltFace()
        {
            yield return null;
            var cycle = player.GetComponent<DeckRuntimeManager>().Cycle;
            cycle.TryPlay(0, out _);
            cycle.TryPlay(0, out _); // queue empty: slot 0 is empty
            Assert.IsNull(cycle.Hand[0]);
            Assert.IsTrue(View.Slot(0).Dim.activeSelf);
            Assert.AreEqual(UiPalette.FeltRaised, View.Slot(0).FrameColor);
            Assert.IsFalse(View.Slot(1).Dim.activeSelf);
        }

        [UnityTest]
        public IEnumerator Piles_ReadOnAPlate()
        {
            yield return null;
            var cycle = player.GetComponent<DeckRuntimeManager>().Cycle;
            Assert.AreEqual($"Deck {cycle.DrawCount}   Discard {cycle.DiscardCount}   Burned {cycle.BurnedCount}   Parry",
                View.PilesText);
            var piles = hud.GetComponentsInChildren<Text>().First(t => t.name == "PilesText");
            Assert.AreEqual("Piles", piles.transform.parent.name);
            Assert.IsNotNull(piles.transform.parent.GetComponent<Image>(), "the piles sit on a plate");
        }

        [UnityTest]
        public IEnumerator HpBar_ShowsHp_AndTheLossTrailHoldsThenDrainsToIt()
        {
            UiMotion.Enabled = true; // the trail is motion (the assembly runs with it off)
            yield return null;
            var status = player.GetComponent<CombatantStatus>();
            Assert.AreEqual(HandHudView.BarWidthPx, View.HpFillPx, "full HP fills the bar");
            Assert.AreEqual($"{status.MaxHp}/{status.MaxHp}", View.HpText);

            status.SpendHp(status.MaxHp / 2);
            yield return null;
            int half = Mathf.RoundToInt(HandHudView.BarWidthPx * (float)status.Hp / status.MaxHp);
            Assert.AreEqual(half, View.HpFillPx);
            Assert.AreEqual(HandHudView.BarWidthPx, View.HpTrailPx, "the trail holds where HP was");
            Assert.AreEqual($"{status.Hp}/{status.MaxHp}", View.HpText);

            float wait = HandHudView.TrailHoldSeconds + 1f / HandHudView.TrailDrainPerSecond + 0.2f;
            yield return new WaitForSecondsRealtime(wait);
            Assert.AreEqual(half, View.HpTrailPx, "the trail drained down to the HP bar");
        }

        [UnityTest]
        public IEnumerator DashLine_ShowsTheDashKey_AndHelpIsOnAPlate()
        {
            yield return null;
            Assert.AreEqual("[Space] dash", View.DashLine);
            Assert.AreEqual("", View.StatusLine);
            var help = hud.GetComponentsInChildren<Text>().First(t => t.name == "HelpText");
            Assert.AreEqual(HandHudView.HelpText, help.text);
            Assert.IsNotNull(help.transform.parent.GetComponent<Image>(), "the help sits on a plate");
        }
    }
}
