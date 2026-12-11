using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The M5.9 title backdrop (docs/specs/m5.9-ui-brand.md, Screens: Title): a 70% felt dim over the live run, the
    /// pixel wordmark at 3x, and the three-card fan that sways one card at a time.
    /// </summary>
    public class TitleBackdropTests : RunSceneTest
    {
        private RunScreens screens;
        private TitleView title;
        private bool savedMotion;

        protected override void OnRunLoaded()
        {
            screens = Object.FindAnyObjectByType<RunScreens>();
            savedMotion = UiMotion.Enabled;
            title = TitleView.Open(screens);
        }

        [TearDown]
        public void Restore() => UiMotion.Enabled = savedMotion;

        private static Rect CanvasRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private Transform Find(string name)
        {
            foreach (var t in title.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            foreach (var t in screens.Canvas.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        [Test]
        public void TheDim_IsFelt_At70Percent()
        {
            var dim = Find("Dim").GetComponent<Image>();
            Assert.IsTrue(dim.gameObject.activeInHierarchy);
            Assert.AreEqual(UiPalette.Felt.r, dim.color.r, 1e-3f);
            Assert.AreEqual(UiPalette.Felt.g, dim.color.g, 1e-3f);
            Assert.AreEqual(UiPalette.Felt.b, dim.color.b, 1e-3f);
            Assert.AreEqual(UiPalette.TitleDimAlpha, dim.color.a, 1e-3f);
        }

        [Test]
        public void TheWordmark_IsTheSkinSprite_At3RefUnitsPerPixel()
        {
            var skin = UiSkin.Active;
            var mark = Find("Wordmark").GetComponent<Image>();
            Assert.AreSame(skin.Wordmark, mark.sprite);
            Assert.AreEqual(skin.Wordmark.rect.width * PixelGrid.RefUnitsPerUiPixel, mark.rectTransform.sizeDelta.x);
            Assert.AreEqual(skin.Wordmark.rect.height * PixelGrid.RefUnitsPerUiPixel, mark.rectTransform.sizeDelta.y);
        }

        [Test]
        public void TheFan_HoldsTheThreeCards_LeftToRight_WithTheMiddleOnTop()
        {
            var skin = UiSkin.Active;
            Assert.IsNotNull(title.Fan);
            Assert.AreEqual(3, title.Fan.Cards.Count);
            for (int i = 0; i < 3; i++) Assert.AreSame(skin.TitleCards[i], title.Fan.Cards[i].sprite);
            var x = new float[3];
            for (int i = 0; i < 3; i++) x[i] = title.Fan.Cards[i].rectTransform.anchoredPosition.x;
            Assert.Less(x[0], x[1]);
            Assert.Less(x[1], x[2]);
            int middle = title.Fan.Cards[1].transform.GetSiblingIndex();
            Assert.Greater(middle, title.Fan.Cards[0].transform.GetSiblingIndex());
            Assert.Greater(middle, title.Fan.Cards[2].transform.GetSiblingIndex());
        }

        [Test]
        public void TheWordmark_IsDrawnOverTheCardsFeet()
        {
            Assert.Greater(Find("Wordmark").GetSiblingIndex(), Find("CardFan").GetSiblingIndex());
        }

        [Test]
        public void TheArt_StaysClearOfTheCommandDeck()
        {
            var deck = CanvasRect((RectTransform)Find("TitleDeckWindow"));
            Assert.IsFalse(deck.Overlaps(CanvasRect((RectTransform)Find("Wordmark"))), "wordmark");
            foreach (var card in title.Fan.Cards) Assert.IsFalse(deck.Overlaps(CanvasRect(card.rectTransform)), card.name);
            Assert.IsFalse(deck.Overlaps(CanvasRect((RectTransform)Find("Hook"))), "hook");
        }

        [Test]
        public void TheCards_SwayOneAtATime_OnePixelUp_WithMotionOn()
        {
            UiMotion.Enabled = true;
            var fan = title.Fan;
            float step = TitleCardFan.CycleSeconds / 3f;
            fan.Step(0f);
            var rest = new Vector2[3];
            for (int i = 0; i < 3; i++) rest[i] = fan.Cards[i].rectTransform.anchoredPosition;
            rest[0] -= new Vector2(0f, PixelGrid.RefUnitsPerUiPixel); // card 0 is up at time 0
            for (int turn = 0; turn < 3; turn++)
            {
                fan.Step(turn * step + step * 0.5f);
                Assert.AreEqual(turn, fan.Raised);
                for (int i = 0; i < 3; i++)
                {
                    float lift = i == turn ? PixelGrid.RefUnitsPerUiPixel : 0f;
                    Assert.AreEqual(rest[i].y + lift, fan.Cards[i].rectTransform.anchoredPosition.y, 1e-3f, $"turn {turn}, card {i}");
                }
            }
            fan.Step(TitleCardFan.CycleSeconds + step * 0.5f);
            Assert.AreEqual(0, fan.Raised, "the cycle repeats");
        }

        [Test]
        public void TheCards_StayStill_WithMotionOff()
        {
            UiMotion.Enabled = false;
            var fan = title.Fan;
            fan.Step(0f);
            var rest = new Vector2[3];
            for (int i = 0; i < 3; i++) rest[i] = fan.Cards[i].rectTransform.anchoredPosition;
            fan.Step(1.1f);
            Assert.AreEqual(-1, fan.Raised);
            for (int i = 0; i < 3; i++) Assert.AreEqual(rest[i], fan.Cards[i].rectTransform.anchoredPosition);
        }
    }
}
