using System.Linq;
using DeckArpg.Core;
using DeckArpg.UI;
using NUnit.Framework;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>How to Play states the floor the run actually builds.</summary>
    public class FrontEndTextTests
    {
        private static readonly string[] Words = { "No", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight" };

        [Test]
        public void Rules_RoomsBeforeTheBoss_MatchTheBossRoom()
        {
            int before = RunState.BossRoom - 1; // the boss is the last room of the floor
            string line = FrontEndText.Rules.Single(r => r.Contains("then the boss"));
            StringAssert.Contains($"{Words[before]} rooms, then the boss.", line);
        }
    }
}
