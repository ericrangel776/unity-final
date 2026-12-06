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

        /// <summary>
        /// The Misprints in the game (docs/specs/m5.4a-misprints.md): a Vanguard group with all three types, each Elite
        /// trial in its accessory, a Ghosting moving with its echo, a Bleed mid-lope, and the hit flash on a Ghosting
        /// and on an accessory Elite. Writes misprints_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureMisprints()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            var set = director.Models;
            Assert.IsTrue(set != null && set.Brute != null && set.Caster != null && set.Rusher != null,
                "the run's model set lacks a Misprint");
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            TrainingDummyEnemy.DebugFreezeAI = true;

            // 1. A Vanguard group with every type. No room mixes all three (Vanguard is Brutes and Rushers, Hexfire
            // Brutes and Casters), so a Ghosting joins through the debug spawn, which builds it as the run does.
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 9));
            yield return Settle();
            var group = new List<Transform>();
            foreach (var e in director.Enemies) group.Add(e.transform);
            var centre = FrontOf(group) + new Vector3(0f, 0f, 3f);
            Assert.IsNotNull(director.DebugSpawnEnemy(EnemyVariant.Caster, centre + new Vector3(1.5f, 0f, -1f)),
                "the debug spawn should add a Ghosting");
            Assert.IsNotNull(Of(EnemyVariant.Brute), "no Blot in the Vanguard room");
            Assert.IsNotNull(Of(EnemyVariant.Rusher), "no Bleed in the Vanguard room");
            Assert.IsNotNull(Of(EnemyVariant.Caster), "the Ghosting wears no model");
            yield return Settle();
            group.Clear();
            foreach (var e in director.Enemies) group.Add(e.transform);
            RunTestHelpers.Place(director.Player, FrontOf(group));
            yield return Settle();
            yield return Capture(dir, "misprints_01_vanguard_group_retro");
            RetroSettings.Enabled = false;
            yield return Capture(dir, "misprints_01_vanguard_group_clean");
            RetroSettings.Enabled = true;

            // 2. A Ghosting gliding away with its echo, then a Bleed loping in.
            var ghosting = Of(EnemyVariant.Caster);
            yield return Face(ghosting, 2.2f); // inside its retreat range: it backs off
            TrainingDummyEnemy.DebugFreezeAI = false;
            yield return UntilMoved(ghosting, 0.6f);
            yield return Capture(dir, "misprints_02_ghosting_moving_echo_retro");
            RetroSettings.Enabled = false;
            yield return Capture(dir, "misprints_02_ghosting_moving_echo_clean");
            RetroSettings.Enabled = true;

            TrainingDummyEnemy.DebugFreezeAI = true;
            director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 9));
            yield return Settle();
            var bleed = Of(EnemyVariant.Rusher);
            Assert.IsNotNull(bleed, "no Bleed in the second Vanguard room");
            yield return Face(bleed, 5f);
            TrainingDummyEnemy.DebugFreezeAI = false;
            yield return UntilMoved(bleed, 0.8f);
            yield return Capture(dir, "misprints_03_bleed_lope_retro");
            RetroSettings.Enabled = false;
            yield return Capture(dir, "misprints_03_bleed_lope_clean");
            RetroSettings.Enabled = true;

            // 3. The hit flash on a Ghosting.
            TrainingDummyEnemy.DebugFreezeAI = true;
            director.DebugEnterRoom(new MapCard(MapCardKind.Hexfire, 9));
            yield return Settle();
            ghosting = Of(EnemyVariant.Caster);
            Assert.IsNotNull(ghosting, "no Ghosting in the Hexfire room");
            yield return Face(ghosting, 3f);
            Hit(ghosting);
            yield return Capture(dir, "misprints_04_ghosting_hit_flash_retro");

            // 4. Each Elite trial in its accessory, and one hit flash.
            foreach (var trial in new[] { EliteTrial.Veiled, EliteTrial.Counterpuncher, EliteTrial.Hexer })
            {
                director.RestartRun(5);
                director.DebugEnterRoom(new MapCard(MapCardKind.EliteTrial, 5, trial));
                yield return Settle();
                var elite = Of(EnemyVariant.Brute);
                Assert.IsNotNull(elite, $"no Elite in the {trial} room");
                yield return Face(elite, 2.6f);
                yield return Capture(dir, $"misprints_05_elite_{trial.ToString().ToLowerInvariant()}_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, $"misprints_05_elite_{trial.ToString().ToLowerInvariant()}_clean");
                RetroSettings.Enabled = true;
                if (trial != EliteTrial.Veiled) continue; // the Counterpuncher answers a hit instead of flashing
                Hit(elite);
                yield return Capture(dir, "misprints_06_elite_veiled_hit_flash_retro");
            }
            Debug.Log($"Misprint screenshots written to {dir}");
        }

        /// <summary>The first enemy of <paramref name="variant"/> in the room that wears a model, or null.</summary>
        private TrainingDummyEnemy Of(EnemyVariant variant)
        {
            foreach (var e in director.Enemies)
                if (e.Variant == variant && e.GetComponent<CharacterModelSlot>() is CharacterModelSlot slot && slot.HasModel)
                    return e;
            return null;
        }

        private void Hit(TrainingDummyEnemy enemy) =>
            enemy.Status.TakeHit(new AttackPayload(director.Player.GetComponent<CombatantStatus>().OwnerId, Team.Player,
                2, false, false, Time.frameCount, CardShape.Strike, Element.Physical));

        /// <summary>
        /// Waits until <paramref name="enemy"/> has moved <paramref name="metres"/> on the floor and its model plays
        /// Walk (3 s at most), so the shot is mid-stride.
        /// </summary>
        private static IEnumerator UntilMoved(TrainingDummyEnemy enemy, float metres)
        {
            var start = enemy.transform.position;
            var animator = enemy.GetComponent<CharacterModelSlot>().Model.GetComponent<Animator>();
            float Moved() => Vector3.ProjectOnPlane(enemy.transform.position - start, Vector3.up).magnitude;
            bool Walking() => animator.GetCurrentAnimatorStateInfo(0).IsName(CharacterAnimatorParams.WalkState);
            float until = Time.realtimeSinceStartup + 3f;
            while ((Moved() < metres || !Walking()) && Time.realtimeSinceStartup < until) yield return null;
            Debug.Log($"[LookDevCapture] {enemy.name}: moved {Moved():F2} m, walking {Walking()}, at {enemy.transform.position}");
            Assert.That(Moved(), Is.GreaterThanOrEqualTo(metres), $"{enemy.name} should be moving for the shot");
            Assert.IsTrue(Walking(), $"{enemy.name} should be in its Walk clip for the shot");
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
