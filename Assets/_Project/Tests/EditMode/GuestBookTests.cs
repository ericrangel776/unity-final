using DeckArpg.Core;
using NUnit.Framework;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>The guest-book tally shown after a defeat (docs/specs/m5.7-front-end.md).</summary>
    public class GuestBookTests
    {
        private ISettingsStore previous;
        private MemorySettingsStore store;

        [SetUp]
        public void SetUp()
        {
            previous = RetroSettings.Store;
            store = new MemorySettingsStore();
            RetroSettings.Store = store;
        }

        [TearDown]
        public void TearDown() => RetroSettings.Store = previous;

        [Test]
        public void NewSave_HasNoMarks() => Assert.AreEqual(0, GuestBook.Attempts);

        [Test]
        public void AddAttempt_AddsOneMark_AndSavesIt()
        {
            GuestBook.AddAttempt();
            GuestBook.AddAttempt();
            Assert.AreEqual(2, GuestBook.Attempts);
            Assert.AreEqual(2, store.GetInt(GuestBook.AttemptsKey, -1));
        }

        [Test]
        public void NegativeSavedByHand_ReadsAsZero_AndCountsUpFromThere()
        {
            store.SetInt(GuestBook.AttemptsKey, -3);
            Assert.AreEqual(0, GuestBook.Attempts);
            GuestBook.AddAttempt();
            Assert.AreEqual(1, GuestBook.Attempts);
        }

        [Test]
        public void AddAttempt_AtTheIntLimit_DoesNotWrapNegative()
        {
            store.SetInt(GuestBook.AttemptsKey, int.MaxValue);
            GuestBook.AddAttempt();
            Assert.AreEqual(int.MaxValue, GuestBook.Attempts);
        }

        [TestCase(-1, "")]
        [TestCase(0, "")]
        [TestCase(1, "|")]
        [TestCase(4, "||||")]
        [TestCase(5, "||||/")]
        [TestCase(7, "||||/ ||")]
        [TestCase(10, "||||/ ||||/")]
        [TestCase(11, "||||/ ||||/ |")]
        public void Tally_DrawsGroupsOfFive(int marks, string expected) =>
            Assert.AreEqual(expected, GuestBook.Tally(marks));

        [TestCase(-3, "0 attempts")]
        [TestCase(0, "0 attempts")]
        [TestCase(1, "|   1 attempt")]
        [TestCase(7, "||||/ ||   7 attempts")]
        public void DefeatScreenLine_IsTheTallyThenTheCount(int marks, string expected) =>
            Assert.AreEqual(expected, DeckArpg.UI.FrontEndText.GuestBookLine(marks));
    }
}
