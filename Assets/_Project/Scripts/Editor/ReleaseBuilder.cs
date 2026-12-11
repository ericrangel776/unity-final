using System.IO;
using DeckArpg.UI;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DeckArpg.Editor
{
    /// <summary>
    /// Release (non-development) Windows build of the run scene. The debug menu is compiled out because it is guarded by
    /// <c>UNITY_EDITOR || DEVELOPMENT_BUILD</c>. Batchmode:
    /// <c>Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod DeckArpg.Editor.ReleaseBuilder.BuildWindows</c>
    /// exits non-zero if the build fails. A finished build also gets <see cref="CreditsFile"/> and the font licences in
    /// <see cref="LicensesDir"/> (<see cref="WriteNotices"/>): the SIL OFL asks every copy of an embedded font to carry
    /// its copyright notice and licence text.
    /// </summary>
    public static class ReleaseBuilder
    {
        public const string OutputDir = "Builds/Windows";
        public const string ExeName = "TheWorldThatOnceStood.exe";
        private const string RunScene = "Assets/_Project/Scenes/M3_Run.unity";
        public const string CreditsFile = "CREDITS.txt";
        public const string LicensesDir = "Licenses";

        /// <summary>Licence files shipped beside the exe: source path in the project -> file name in the build.</summary>
        public static readonly (string source, string name)[] Licenses =
        {
            ("Assets/_Project/Art/Fonts/Silkscreen/OFL.txt", "Silkscreen-OFL.txt"),
            ("Assets/_Project/Art/Fonts/PixelOperator/LICENSE.txt", "PixelOperator-CC0.txt"),
        };

        [MenuItem("DeckArpg/Build Windows")]
        public static void BuildWindows()
        {
            ReleaseSettings.Apply(); // version, icon and first-launch window
            if (Directory.Exists(OutputDir)) Directory.Delete(OutputDir, true);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { RunScene },
                locationPathName = Path.Combine(OutputDir, ExeName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"Windows build {summary.result}: {summary.outputPath}, {summary.totalSize / (1024 * 1024)} MB, " +
                      $"{summary.totalErrors} errors, {summary.totalTime}");
            if (summary.result == BuildResult.Succeeded) WriteNotices(OutputDir);
            if (summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        /// <summary>
        /// Writes <see cref="CreditsFile"/> (the in-game Credits text) and copies <see cref="Licenses"/> into
        /// <paramref name="buildDir"/>/<see cref="LicensesDir"/>. Throws if a licence file is missing, so a build never
        /// ships without one.
        /// </summary>
        public static void WriteNotices(string buildDir)
        {
            string credits = $"The World That Once Stood v{ReleaseSettings.Version}\n\nThird-party assets\n\n" +
                             FrontEndText.CreditsText + "\n\nMade with Unity. Licence texts are in the " + LicensesDir +
                             " folder.\n";
            File.WriteAllText(Path.Combine(buildDir, CreditsFile), credits.Replace("\n", "\r\n"));
            string dir = Path.Combine(buildDir, LicensesDir);
            Directory.CreateDirectory(dir);
            foreach (var (source, name) in Licenses)
            {
                if (!File.Exists(source)) throw new FileNotFoundException($"Licence missing: {source}", source);
                File.Copy(source, Path.Combine(dir, name), true);
            }
        }
    }
}
