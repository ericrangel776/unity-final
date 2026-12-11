using System.Collections;
using System.Collections.Generic;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// The M5.9 motion pass (docs/specs/m5.9-step7-ship.md, Motion): the stepped deal-in, the select lift and the press
    /// dip, all on unscaled time and on the 3-unit grid, never locking input, and off with one switch. These tests turn
    /// motion on for themselves (the assembly runs with it off) and restore it.
    /// </summary>
    public class UiMotionTests : RunSceneTest
    {
        private RunScreens screens;
        private bool savedMotion;

        protected override void OnRunLoaded()
        {
            screens = Object.FindAnyObjectByType<RunScreens>();
            Assert.IsNotNull(screens, "RunScreens missing from M3_Run.");
            savedMotion = UiMotion.Enabled;
            UiMotion.Enabled = true;
        }

        [TearDown]
        public void Restore()
        {
            UiMotion.Enabled = savedMotion;
            Time.timeScale = 1f;
        }

        private TitleView OpenTitle()
        {
            var title = TitleView.Open(screens);
            Assert.AreSame(title, screens.Current);
            return title;
        }

        private static void AssertAtRest(UiDealIn dealIn)
        {
            foreach (var item in dealIn.Items) Assert.AreEqual(Vector2.zero, item.Offset, item.name + " is not in place");
        }

        [Test]
        public void Stagger_IsSqueezed_SoAnyOpenFitsTheBudget()
        {
            Assert.AreEqual(UiMotion.DealInStaggerSeconds, UiDealIn.StaggerFor(3), 1e-5f);
            foreach (int n in new[] { 1, 2, 4, 8, 30 })
                Assert.LessOrEqual(UiMotion.DealInSeconds + UiDealIn.StaggerFor(n) * (n - 1), UiMotion.MaxOpenSeconds + 1e-5f,
                    $"{n} items");
        }

        [UnityTest]
        public IEnumerator DealIn_EndsWithinTheOpenBudget_OnUnscaledTime()
        {
            Time.timeScale = 0f; // the pause runs at 0: the deal-in must still play
            float opened = Time.realtimeSinceStartup;
            var title = OpenTitle();
            var dealIn = screens.DealInFor(title);
            Assert.IsTrue(dealIn.IsPlaying, "the title's slips deal in");
            Assert.AreEqual(title.Deck.Slips.Count, dealIn.Items.Count);
            Assert.LessOrEqual(dealIn.TotalSeconds, UiMotion.MaxOpenSeconds + 1e-5f);
            yield return TestWait.UntilRealtime(() => !dealIn.IsPlaying, 2f);
            Assert.IsFalse(dealIn.IsPlaying);
            // One frame of slack past the budget (the check runs once per frame).
            Assert.LessOrEqual(Time.realtimeSinceStartup - opened, UiMotion.MaxOpenSeconds + 0.1f);
            AssertAtRest(dealIn);
        }

        [UnityTest]
        public IEnumerator DealIn_StaysOnTheGrid_AndNeverMovesTheRects()
        {
            var title = OpenTitle();
            var dealIn = screens.DealInFor(title);
            var positions = new List<Vector2>();
            foreach (var slip in title.Deck.Slips) positions.Add(slip.Rect.anchoredPosition);
            bool sawOffset = false;
            float until = Time.realtimeSinceStartup + 2f;
            while (dealIn.IsPlaying && Time.realtimeSinceStartup < until)
            {
                foreach (var item in dealIn.Items)
                {
                    Assert.AreEqual(0f, Mathf.Repeat(item.Offset.y, PixelGrid.RefUnitsPerUiPixel), 0.01f, "off the grid");
                    Assert.LessOrEqual(item.Offset.y, 0f, "the deal-in only rises from below");
                    Assert.GreaterOrEqual(item.Offset.y, -UiDealIn.RiseRef);
                    if (item.Offset.y < 0f) sawOffset = true;
                }
                for (int i = 0; i < positions.Count; i++)
                    Assert.AreEqual(positions[i], title.Deck.Slips[i].Rect.anchoredPosition, "the rect itself moved");
                yield return null;
            }
            Assert.IsTrue(sawOffset, "nothing was drawn below its place");
            AssertAtRest(dealIn);
        }

        [Test]
        public void AKey_DuringTheDealIn_FinishesIt_AndStillActs()
        {
            var title = OpenTitle();
            var dealIn = screens.DealInFor(title);
            Assert.IsTrue(dealIn.IsPlaying);
            Assert.AreEqual(0, title.Deck.Selected);

            screens.HandleNavigate(+1);

            Assert.IsFalse(dealIn.IsPlaying, "the key finished the deal-in");
            AssertAtRest(dealIn);
            Assert.AreEqual(1, title.Deck.Selected, "and the key still moved the selection");
        }

        [Test]
        public void MotionOff_TheLayoutIsFinal_OnTheFirstFrame()
        {
            UiMotion.Enabled = false;
            var title = OpenTitle();
            var dealIn = screens.DealInFor(title);
            Assert.IsFalse(dealIn.IsPlaying);
            AssertAtRest(dealIn);
        }

        [Test]
        public void TheEnding_DealsInItsPage()
        {
            director.ChooseDoor(0);
            var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike, Element.Physical);
            director.Player.GetComponent<CombatantStatus>().TakeHit(lethal);
            var end = Object.FindAnyObjectByType<RunEndView>();
            Assert.AreSame(end, screens.Current);
            var dealIn = screens.DealInFor(end);
            Assert.IsTrue(dealIn.IsPlaying);
            Assert.AreEqual(1, dealIn.Items.Count, "the ivory page deals in as one item");
            Assert.AreSame(end.Page.gameObject, dealIn.Items[0].gameObject);
        }

        [UnityTest]
        public IEnumerator Press_DipsOnePixel_ThenReturnsToRest()
        {
            var title = OpenTitle();
            screens.FinishMotion();
            var offset = UiMotionOffset.For(title.Deck.Slips[0].Rect);
            offset.Press();
            Assert.AreEqual(-UiMotionOffset.PressRef, offset.Offset.y, 0.01f);
            yield return TestWait.UntilRealtime(() => !offset.IsMoving, 1f);
            Assert.AreEqual(Vector2.zero, offset.Offset);
        }

        [UnityTest]
        public IEnumerator Lift_RisesTwoPixels_AndLowersBack()
        {
            var title = OpenTitle();
            screens.FinishMotion();
            var offset = UiMotionOffset.For(title.Deck.Slips[1].Rect);
            offset.SetLifted(true);
            yield return TestWait.UntilRealtime(() => !offset.IsMoving, 1f);
            Assert.AreEqual(UiMotionOffset.LiftRef, offset.Offset.y, 0.01f);
            offset.SetLifted(false);
            yield return TestWait.UntilRealtime(() => !offset.IsMoving, 1f);
            Assert.AreEqual(Vector2.zero, offset.Offset);
        }

        [Test]
        public void MotionOff_LiftJumps_AndPressShowsNothing()
        {
            UiMotion.Enabled = false;
            var title = OpenTitle();
            var offset = UiMotionOffset.For(title.Deck.Slips[0].Rect);
            offset.SetLifted(true);
            Assert.AreEqual(UiMotionOffset.LiftRef, offset.Offset.y, 0.01f);
            offset.SetLifted(false);
            offset.Press();
            Assert.AreEqual(Vector2.zero, offset.Offset);
        }

        [Test]
        public void ShopPurge_SelectedCell_GetsAGoldFrame_AndLifts()
        {
            UiMotion.Enabled = false; // the lift's end state, at once
            director.DebugEnterRoom(new MapCard(MapCardKind.Shop, 5));
            var shop = Object.FindAnyObjectByType<ShopView>();
            Assert.IsTrue(shop.IsOpen);
            director.Run.AddCurrency(500);
            shop.Refresh();
            shop.TogglePurge();
            int pick = -1;
            for (int i = 0; i < shop.Deck.Count && pick < 0; i++) if (shop.Deck.IsEnabled(i)) pick = i;
            Assert.GreaterOrEqual(pick, 0, "no card can be purged");

            shop.Deck.Pick(pick);

            for (int i = 0; i < shop.Deck.Count; i++)
            {
                bool selected = i == pick;
                Assert.AreEqual(selected, shop.Deck.HasGoldFrame(i), $"cell {i} frame");
                Assert.AreEqual(selected ? UiMotionOffset.LiftRef : 0f,
                    UiMotionOffset.For(shop.Deck.Cell(i)).Offset.y, 0.01f, $"cell {i} lift");
            }
        }
    }
}
