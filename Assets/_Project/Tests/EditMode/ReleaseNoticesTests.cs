using System.IO;
using DeckArpg.Editor;
using DeckArpg.UI;
using NUnit.Framework;

namespace DeckArpg.Tests.EditMode
{
    /// <summary>
    /// A release build ships its credits and the font licences beside the exe (<see cref="ReleaseBuilder.WriteNotices"/>):
    /// the SIL OFL asks every copy of the embedded Silkscreen font to carry its copyright notice and licence text.
    /// </summary>
    public class ReleaseNoticesTests
    {
        private string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "DeckArpgNotices_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [Test]
        public void WriteNotices_ShipsTheSilkscreenLicence_WithItsCopyrightNotice()
        {
            ReleaseBuilder.WriteNotices(dir);
            string ofl = Path.Combine(dir, ReleaseBuilder.LicensesDir, "Silkscreen-OFL.txt");
            Assert.IsTrue(File.Exists(ofl), "the OFL must ship with the build");
            string text = File.ReadAllText(ofl);
            StringAssert.Contains("Copyright 2001 The Silkscreen Project Authors", text);
            StringAssert.Contains("SIL OPEN FONT LICENSE Version 1.1", text);
        }

        [Test]
        public void WriteNotices_CopiesEveryListedLicence()
        {
            ReleaseBuilder.WriteNotices(dir);
            foreach (var (source, name) in ReleaseBuilder.Licenses)
                Assert.AreEqual(File.ReadAllText(source), File.ReadAllText(Path.Combine(dir, ReleaseBuilder.LicensesDir, name)),
                    $"{name} differs from {source}");
        }

        [Test]
        public void WriteNotices_CreditsFile_HoldsTheInGameCreditsAndTheVersion()
        {
            ReleaseBuilder.WriteNotices(dir);
            string credits = File.ReadAllText(Path.Combine(dir, ReleaseBuilder.CreditsFile)).Replace("\r\n", "\n");
            StringAssert.Contains(FrontEndText.CreditsText, credits);
            StringAssert.Contains("v" + ReleaseSettings.Version, credits);
        }

        [Test]
        public void InGameCredits_NameEveryThirdPartySource()
        {
            foreach (string name in new[]
                     {
                         "Wandergeist", "CC BY 4.0", "Quaternius", "PVFX Foundry", "Kenney", "Retro Urban Kit",
                         "Retro Textures Liminal", "Furniture Kit", "Mini Arcade", "Retro Fantasy Kit", "Silkscreen",
                         "Jason Kottke", "SIL Open Font License", "Pixel Operator", "Jayvee Enaguas",
                     })
                StringAssert.Contains(name, FrontEndText.CreditsText, $"the Credits page must name {name}");
        }
    }
}
