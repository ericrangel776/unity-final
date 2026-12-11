using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The shared card face (docs/specs/m5.9-ui-brand.md, "Card faces"): the three sizes' layout, the Blank's empty
    /// corner, the Premium foil on every size, chip values, burned cards showing the back, and the collector line.
    /// </summary>
    public class CardFaceViewTests
    {
        private readonly List<Object> created = new List<Object>();
        private Transform canvas;
        private bool savedMotion;

        [SetUp]
        public void SetUp()
        {
            savedMotion = UiMotion.Enabled;
            var go = new GameObject("FaceTestCanvas", typeof(RectTransform), typeof(Canvas));
            created.Add(go);
            canvas = go.transform;
        }

        [TearDown]
        public void TearDown()
        {
            UiMotion.Enabled = savedMotion;
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        private CardData Card(int value, Element element = Element.Fire, CardShape shape = CardShape.Throw,
            bool zero = false, bool heal = false, bool premium = false, int number = 0)
        {
            var card = CardData.Create($"face_{created.Count}", value, shape, element, zero, heal, premium,
                $"Test Card {value}", Rarity.Uncommon, number);
            created.Add(card);
            return card;
        }

        private CardFaceView Face(CardFaceView.FaceSize size) =>
            CardFaceView.Create(canvas, $"Face{size}", size, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);

        private static readonly CardFaceView.FaceSize[] AllSizes =
            { CardFaceView.FaceSize.Full, CardFaceView.FaceSize.Hand, CardFaceView.FaceSize.Parry, CardFaceView.FaceSize.Chip };

        [UnityTest]
        public IEnumerator HandFace_EveryKindName_FitsInsideTheFace()
        {
            var face = Face(CardFaceView.FaceSize.Hand);
            var kinds = new[] { "Strike", "Throw", "Fireball", "Burst", "Frost Blast", "Chain Arc", "Gust", "Heal" };
            foreach (var kind in kinds)
            {
                face.Title.text = kind;
                yield return null; // LateUpdate lays the title out
                Assert.IsTrue(face.TitleFits, $"\"{kind}\" runs past the Hand face");
            }
        }

        [TestCase(CardFaceView.FaceSize.Full, 112, 148)]
        [TestCase(CardFaceView.FaceSize.Hand, 44, 60)]
        [TestCase(CardFaceView.FaceSize.Parry, 34, 46)]
        [TestCase(CardFaceView.FaceSize.Chip, 16, 22)]
        public void EachSize_IsItsSpecSize_InWholeUiPixels(CardFaceView.FaceSize size, int w, int h)
        {
            var face = Face(size);
            int k = PixelGrid.RefUnitsPerUiPixel;
            Assert.AreEqual(new Vector2(w * k, h * k), face.Rect.sizeDelta);
        }

        [Test]
        public void FullFace_HasEveryPart_InsideTheCard()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            face.ShowCard(Card(7, number: 14));
            Assert.IsNotNull(face.Field);
            Assert.IsNotNull(face.NameBar);
            Assert.IsNotNull(face.Rules);
            Assert.IsNotNull(face.Footer);
            Assert.IsNotNull(face.Suit);
            var card = new Rect(0f, -face.Rect.sizeDelta.y, face.Rect.sizeDelta.x, face.Rect.sizeDelta.y);
            foreach (var part in new Graphic[] { face.Field, face.NameBar, face.Rules, face.Footer, face.Suit, face.Number, face.Label })
            {
                var rt = part is Text ? (RectTransform)part.rectTransform.parent : part.rectTransform;
                if (rt.parent != face.Rect) continue; // nested parts sit inside their parent
                var r = new Rect(rt.anchoredPosition.x, rt.anchoredPosition.y - rt.sizeDelta.y, rt.sizeDelta.x, rt.sizeDelta.y);
                bool inside = r.xMin >= card.xMin && r.yMin >= card.yMin && r.xMax <= card.xMax && r.yMax <= card.yMax;
                Assert.IsTrue(inside, $"{part.name} at {r} leaves the card");
            }
        }

        [Test]
        public void FullFace_ShowsValueNameRulesRarityAndCollectorLine()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            var card = Card(7, number: 14);
            face.ShowCard(card, 1);
            Assert.AreEqual("8", face.Value.text);
            Assert.AreEqual(card.DisplayName, face.Title.text);
            Assert.AreEqual(RunUiText.CardDetails(card, 1), face.Rules.text);
            Assert.AreEqual("U", face.Label.text);
            Assert.AreEqual("014/033", face.Number.text);
            Assert.IsTrue(face.Suit.gameObject.activeSelf);
            Assert.AreEqual(UiPalette.RarityUncommon, face.Suit.color);
        }

        [Test]
        public void TheValue_IsMirroredBottomRight()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            face.ShowCard(Card(6));
            face.SendMessage("LateUpdate");
            Assert.AreEqual("6", face.MirrorValue.text);
        }

        [Test]
        public void TokenFaces_HaveNoMirroredValue_SoTheirLabelHasTheRow()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            face.Clear();
            face.Value.text = "30%";
            face.Label.text = "HEAL";
            face.SendMessage("LateUpdate");
            Assert.IsFalse(face.MirrorValue.gameObject.activeInHierarchy);
            face.ShowCard(Card(6));
            Assert.IsTrue(face.MirrorValue.gameObject.activeInHierarchy);
        }

        [Test]
        public void EnemyCards_ShowNoCollectorLine() =>
            Assert.AreEqual("", CardFaceView.CollectorLine(Card(5, number: 0)));

        [Test]
        public void ArtWindow_ShowsTheShapeGlyph_AtAnIntegerScale()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            face.ShowCard(Card(4, Element.Ice, CardShape.Arcana));
            var glyph = UiSkin.Active.ShapeGlyphs[(int)CardShape.Arcana];
            Assert.AreSame(glyph, face.Art.sprite);
            float scale = face.Art.rectTransform.sizeDelta.x / (glyph.rect.width * PixelGrid.RefUnitsPerUiPixel);
            Assert.AreEqual(Mathf.Round(scale), scale, 1e-4f);
            Assert.GreaterOrEqual(scale, 1f);
        }

        [Test]
        public void TheFrame_TakesTheElementColour_AndHealTakesHealGreen()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            var fire = Card(5, Element.Fire);
            face.ShowCard(fire);
            Assert.AreEqual(CardFaceView.FaceColor(fire), face.NameBar.color);
            Assert.AreEqual(CardFaceView.FaceColor(fire), face.Field.color);
            var heal = Card(3, Element.Physical, CardShape.Strike, heal: true);
            face.ShowCard(heal);
            var green = Gameplay.ElementColors.Heal;
            Assert.AreEqual(new Color(green.r, green.g, green.b, 1f), face.NameBar.color);
        }

        [Test]
        public void NameBarText_ReadsOnEveryElement()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            foreach (Element e in System.Enum.GetValues(typeof(Element)))
            {
                face.ShowCard(Card(5, e));
                Assert.GreaterOrEqual(UiPalette.ContrastRatio(face.Title.color, face.NameBar.color), UiPalette.LargeContrast,
                    e.ToString());
            }
        }

        [Test]
        public void TheBlank_HasAnEmptyCorner_OnEverySize()
        {
            var blank = Card(1, Element.Physical, CardShape.Strike, zero: true, number: 33);
            foreach (var size in AllSizes)
            {
                var face = Face(size);
                face.ShowCard(blank);
                Assert.AreEqual("", face.Value.text, size.ToString());
            }
        }

        [Test]
        public void Foil_ShowsOnlyOnPremium_OnEverySize()
        {
            var plain = Card(5);
            var premium = Card(5, premium: true);
            foreach (var size in AllSizes)
            {
                var face = Face(size);
                face.ShowCard(plain);
                Assert.IsFalse(face.Premium, $"{size} plain");
                face.ShowCard(premium);
                Assert.IsTrue(face.Premium, $"{size} premium");
                Assert.IsNotNull(face.Foil.GetComponent<RectMask2D>(), $"{size} foil is masked");
                face.ShowCard(plain);
                Assert.IsFalse(face.Premium, $"{size} back to plain");
            }
        }

        [Test]
        public void Foil_StepsAcross_OnTheCycle_AndRestsInTheMiddleWithMotionOff()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            face.ShowCard(Card(5, premium: true));
            int k = PixelGrid.RefUnitsPerUiPixel;
            UiMotion.Enabled = true;
            face.Step(0f);
            float start = face.FoilStrip.rectTransform.anchoredPosition.x;
            face.Step(CardFaceView.FoilSweepSeconds * 0.5f);
            float mid = face.FoilStrip.rectTransform.anchoredPosition.x;
            Assert.Greater(mid, start, "the strip moves right during the sweep");
            Assert.AreEqual(0f, Mathf.Repeat(mid - start, CardFaceView.FoilStepPx * k), 1e-3f, "it moves in whole steps");
            face.Step(CardFaceView.FoilSweepSeconds + 0.1f);
            Assert.GreaterOrEqual(face.FoilStrip.rectTransform.anchoredPosition.x, face.Rect.sizeDelta.x, "parked off the face");

            UiMotion.Enabled = false;
            face.Step(0.3f);
            float a = face.FoilStrip.rectTransform.anchoredPosition.x;
            face.Step(1.7f);
            Assert.AreEqual(a, face.FoilStrip.rectTransform.anchoredPosition.x, "still with motion off");
            Assert.Less(a, face.Rect.sizeDelta.x);
        }

        [TestCase(CardFaceView.FaceSize.Chip)]
        [TestCase(CardFaceView.FaceSize.Hand)]
        public void SmallSizes_ShowTheValue(CardFaceView.FaceSize size)
        {
            var face = Face(size);
            face.ShowCard(Card(9));
            Assert.AreEqual("9", face.Value.text);
        }

        [Test]
        public void Chip_IsTintedTheFrameColour()
        {
            var face = Face(CardFaceView.FaceSize.Chip);
            var card = Card(4, Element.Ice);
            face.ShowCard(card);
            Assert.AreEqual(CardFaceView.FaceColor(card), face.Back.color);
        }

        [Test]
        public void HandFace_FillsTheFieldWithTheElement()
        {
            var face = Face(CardFaceView.FaceSize.Hand);
            var card = Card(6, Element.Lightning);
            face.ShowCard(card);
            Assert.AreEqual(CardFaceView.FaceColor(card), face.Field.color);
            Assert.AreEqual(UiPalette.Ivory, face.Value.color);
            Assert.AreEqual(UiPalette.Ink, face.Value.GetComponent<Outline>().effectColor);
        }

        [Test]
        public void BurnedCards_ShowTheCardBack_OnEverySize()
        {
            foreach (var size in AllSizes)
            {
                var face = Face(size);
                face.ShowCard(Card(5));
                Assert.IsFalse(face.Burned, size.ToString());
                face.SetBurned(true);
                Assert.IsTrue(face.Burned, size.ToString());
                Assert.AreSame(UiSkin.Active.CardBack, face.CardBack.GetComponent<Image>().sprite);
                Assert.AreEqual(face.Rect.childCount - 1, face.CardBack.transform.GetSiblingIndex(), "the back covers the face");
            }
        }

        [Test]
        public void Clear_ResetsACardFaceToAPlainToken()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            face.ShowCard(Card(5, premium: true, number: 3));
            face.SetBurned(true);
            face.SetDimmed(true);
            face.Clear();
            Assert.AreEqual("", face.Value.text);
            Assert.AreEqual("", face.Number.text);
            Assert.IsFalse(face.Suit.gameObject.activeSelf);
            Assert.IsFalse(face.Art.gameObject.activeSelf);
            Assert.IsFalse(face.Premium);
            Assert.IsFalse(face.Burned);
            Assert.IsFalse(face.Dim.activeSelf);
        }

        [Test]
        public void TheCornerNotch_WidensToFitItsValue()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            face.Value.text = "5";
            face.SendMessage("LateUpdate");
            float one = face.Corner.rectTransform.sizeDelta.x;
            face.Value.text = "20%";
            face.SendMessage("LateUpdate");
            Assert.Greater(face.Corner.rectTransform.sizeDelta.x, one);
            Assert.GreaterOrEqual(face.Corner.rectTransform.sizeDelta.x, face.Value.preferredWidth);
            Assert.AreEqual(0f, Mathf.Repeat(face.Corner.rectTransform.sizeDelta.x, PixelGrid.RefUnitsPerUiPixel), 1e-3f,
                "whole UI pixels");
        }

        [Test]
        public void AnEmptyCorner_HidesOnATokenFace_ButStaysOnTheBlank()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            face.Clear();
            face.SendMessage("LateUpdate");
            Assert.IsFalse(face.Corner.gameObject.activeSelf, "a relic token has no corner");
            face.ShowCard(Card(1, Element.Physical, CardShape.Strike, zero: true));
            face.SendMessage("LateUpdate");
            Assert.IsTrue(face.Corner.gameObject.activeSelf, "the Blank shows its empty corner");
        }

        [Test]
        public void ALongName_TakesTwoLines_AndPushesTheRulesDown()
        {
            var face = Face(CardFaceView.FaceSize.Full);
            face.Title.text = "Short";
            face.SendMessage("LateUpdate");
            float oneLine = face.NameBar.rectTransform.sizeDelta.y;
            float rulesTop = ((RectTransform)face.Rules.rectTransform.parent).anchoredPosition.y;
            face.Title.text = "Elite Trial: Counterpuncher";
            face.SendMessage("LateUpdate");
            Assert.Greater(face.NameBar.rectTransform.sizeDelta.y, oneLine);
            Assert.Less(((RectTransform)face.Rules.rectTransform.parent).anchoredPosition.y, rulesTop);
        }
    }
}
