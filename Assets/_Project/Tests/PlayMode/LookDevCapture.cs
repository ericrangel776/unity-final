using System.Collections;
using System.Collections.Generic;
using System.IO;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Look-dev screenshots for the DS look (docs/specs/m5.2-ds-lookdev.md): every room's fog, the blob shadows and
    /// outlines, retro on and off. World only: the overlay HUD doesn't draw into the camera's texture (it stays native
    /// in the game). Writes ds_*.png to TestResults/screens. Run alone, without -nographics:
    ///   -runTests -testPlatform PlayMode -testFilter DeckArpg.Tests.PlayMode.LookDevCapture
    /// </summary>
    [Explicit("Writes screenshots for manual review; run on its own without -nographics.")]
    public class LookDevCapture
    {
        private const string RunSceneName = "M3_Run";
        private ISettingsStore savedStore;
        private RenderTexture rt;
        private Camera cam;
        private RunDirector director;

        [SetUp]
        public void InstallSettings()
        {
            savedStore = RetroSettings.Store;
            RetroSettings.Store = new MemorySettingsStore(); // defaults: retro on, 240 lines, dither on
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f;
            TrainingDummyEnemy.DebugFreezeAI = false;
            if (cam != null) cam.targetTexture = null;
            if (rt != null) rt.Release();
            RetroSettings.Store = savedStore;
            var scene = SceneManager.GetSceneByName(RunSceneName);
            if (!scene.IsValid() || !scene.isLoaded) yield break;
            var empty = SceneManager.CreateScene("Empty_" + System.Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private static readonly MapCardKind[] Rooms =
        {
            MapCardKind.Vanguard, MapCardKind.Hexfire, MapCardKind.KindledGround, MapCardKind.BountyWind,
            MapCardKind.EliteTrial, MapCardKind.Boss, MapCardKind.Shop, MapCardKind.Forge, MapCardKind.Rest
        };

        /// <summary>One shot per room in retro, plus clean shots of three rooms and the line extremes in one.</summary>
        [UnityTest]
        public IEnumerator CaptureRooms()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            TrainingDummyEnemy.DebugFreezeAI = true;

            director.RestartRun(5);
            yield return Settle();
            yield return Capture(dir, "ds_00_run_start_lobby_retro");

            for (int i = 0; i < Rooms.Length; i++)
            {
                var kind = Rooms[i];
                yield return Enter(kind);
                string name = $"ds_{i + 1:00}_{kind.ToString().ToLowerInvariant()}";
                yield return Capture(dir, name + "_retro");

                if (kind == MapCardKind.Vanguard || kind == MapCardKind.KindledGround || kind == MapCardKind.Boss)
                {
                    RetroSettings.Enabled = false;
                    yield return Capture(dir, name + "_clean");
                    RetroSettings.Enabled = true;
                }
                if (kind == MapCardKind.Hexfire)
                {
                    foreach (int lines in new[] { 192, 270 })
                    {
                        RetroSettings.Lines = lines;
                        yield return Capture(dir, $"{name}_lines{lines}");
                    }
                    RetroSettings.Lines = RetroSettings.DefaultLines;
                    RetroSettings.Dither = false;
                    yield return Capture(dir, name + "_nodither");
                    RetroSettings.Dither = true;
                }
            }
            Debug.Log($"Look-dev screenshots written to {dir}");
        }

        /// <summary>
        /// The Blot in the game (docs/specs/m5.3-pipeline-pilot.md): a Vanguard group, the Elite's tint, the held
        /// wind-up, the swing and the hit flash on the textured body. Writes blot_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureBlot()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            Assert.IsNotNull(director.Models != null ? director.Models.Brute : null, "the run has no Blot model");
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            TrainingDummyEnemy.DebugFreezeAI = true;
            director.RestartRun(5);

            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 9));
            yield return Settle();
            var blot = Wearing(director.Enemies);
            Assert.IsNotNull(blot, "no Blot in the Vanguard room");
            yield return Face(blot, 3.2f);
            yield return Capture(dir, "blot_01_vanguard_idle_retro");
            RetroSettings.Enabled = false;
            yield return Capture(dir, "blot_01_vanguard_idle_clean");
            RetroSettings.Enabled = true;

            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.EliteTrial, 5, EliteTrial.Hexer));
            yield return Settle();
            var elite = Wearing(director.Enemies);
            Assert.IsNotNull(elite, "the Elite should wear the Blot");
            yield return Face(elite, 2.8f);
            yield return Capture(dir, "blot_02_elite_idle_retro");

            int swung = -1;
            elite.Swung += _ => swung = Time.frameCount;
            TrainingDummyEnemy.DebugFreezeAI = false;
            Assert.IsTrue(elite.DebugForceTelegraph(), "the Elite should start a wind-up");
            float until = Time.realtimeSinceStartup + 4f;
            while (elite.TelegraphProgress < 0.8f && swung < 0 && Time.realtimeSinceStartup < until) yield return null;
            yield return Capture(dir, "blot_03_elite_windup_hold_retro");
            RetroSettings.Enabled = false;
            yield return Capture(dir, "blot_03_elite_windup_hold_clean");
            RetroSettings.Enabled = true;

            until = Time.realtimeSinceStartup + 4f;
            while (swung < 0 && Time.realtimeSinceStartup < until) yield return null;
            yield return null; // the Animator takes the Swing trigger on its next update
            yield return Capture(dir, "blot_04_elite_swing_retro");

            TrainingDummyEnemy.DebugFreezeAI = true;
            yield return Settle();
            elite.Status.TakeHit(new AttackPayload(director.Player.GetComponent<CombatantStatus>().OwnerId, Team.Player,
                2, false, false, Time.frameCount, CardShape.Strike, Element.Physical));
            yield return Capture(dir, "blot_05_elite_hit_flash_retro");
            Debug.Log($"Blot screenshots written to {dir}");
        }

        private static TrainingDummyEnemy Wearing(IReadOnlyList<TrainingDummyEnemy> enemies)
        {
            foreach (var e in enemies)
                if (e.GetComponent<CharacterModelSlot>() is CharacterModelSlot slot && slot.HasModel) return e;
            return null;
        }

        /// <summary>Puts the player <paramref name="distance"/> in front of <paramref name="enemy"/>; the camera follows.</summary>
        private IEnumerator Face(TrainingDummyEnemy enemy, float distance)
        {
            var forward = enemy.transform.forward;
            forward.y = 0f;
            RunTestHelpers.Place(director.Player, enemy.transform.position + forward.normalized * distance);
            yield return Settle();
        }

        private IEnumerator Enter(MapCardKind kind)
        {
            if (kind == MapCardKind.Boss) director.RestartRun(5); // the boss can be forced from any room
            director.DebugEnterRoom(Card(kind));
            yield return Settle(); // spawn rings finish
            var targets = new List<Transform>();
            foreach (var e in director.Enemies) targets.Add(e.transform);
            if (director.Boss != null) targets.Add(director.Boss.transform);
            var spot = targets.Count > 0 ? FrontOf(targets) : director.Door.transform.position + new Vector3(0f, 0f, -6f);
            RunTestHelpers.Place(director.Player, spot);
            yield return Settle(); // the follow camera's damping catches up
        }

        private static MapCard Card(MapCardKind kind)
        {
            switch (kind)
            {
                case MapCardKind.EliteTrial: return new MapCard(kind, 5, EliteTrial.Hexer);
                case MapCardKind.Boss: return new MapCard(kind, RunState.BossIntensity);
                case MapCardKind.KindledGround: return new MapCard(kind, 3, buffElement: Element.Fire);
                default: return new MapCard(kind, 4);
            }
        }

        private static Vector3 FrontOf(List<Transform> targets)
        {
            var c = Vector3.zero;
            foreach (var t in targets) c += t.position;
            c /= targets.Count;
            return new Vector3(c.x, 0f, c.z - 3f);
        }

        private static IEnumerator Settle()
        {
            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static string ScreensDir()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestResults", "screens"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private IEnumerator Capture(string dir, string name)
        {
            Time.timeScale = 0f;
            yield return null;
            yield return null; // RetroLook re-applies in LateUpdate
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            Time.timeScale = 1f;
        }
    }
}
