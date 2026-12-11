using DeckArpg.UI;
using NUnit.Framework;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Runs every PlayMode test with UI motion off (docs/specs/m5.9-step7-ship.md, Motion), so screens show their final
    /// layout on the frame they open. Tests of a motion turn it on for themselves and restore it.
    /// </summary>
    [SetUpFixture]
    public class UiMotionOffFixture
    {
        private bool saved;

        [OneTimeSetUp]
        public void MotionOff()
        {
            saved = UiMotion.Enabled;
            UiMotion.Enabled = false;
        }

        [OneTimeTearDown]
        public void Restore() => UiMotion.Enabled = saved;
    }
}
