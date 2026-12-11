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
        /// Room dressing (docs/specs/m5.5-environment.md): each dressed place beside its greybox, retro and clean.
        /// Writes env_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureEnvironment()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            TrainingDummyEnemy.DebugFreezeAI = true;
            try
            {
                // Every place (the Lobby at run start, then each room kind): dressed in the room's opening shot, from the
                // middle (both obstacle bands) and from the north end of the clear lane, where the north and east ledges
                // (the decor) fill the frame. The Lobby and the Platform also get the greybox for comparison.
                var corner = new Vector3(3f, 0f, 7f);
                var middle = new Vector3(0f, 0f, -1f);
                var kinds = new MapCardKind?[]
                {
                    null, MapCardKind.Vanguard, MapCardKind.Hexfire, MapCardKind.KindledGround, MapCardKind.BountyWind,
                    MapCardKind.Shop, MapCardKind.Forge, MapCardKind.Rest, MapCardKind.EliteTrial, MapCardKind.Boss
                };
                foreach (var kind in kinds)
                {
                    string name = kind == null ? "env_lobby" : $"env_{kind.Value.ToString().ToLowerInvariant()}";
                    bool compare = kind == null || kind == MapCardKind.Vanguard;
                    foreach (bool dressed in compare ? new[] { false, true } : new[] { true })
                    {
                        RoomSet.ForceNone = !dressed;
                        director.RestartRun(5);
                        if (kind != null) yield return Enter(kind.Value);
                        else yield return Settle();
                        yield return Capture(dir, name + (dressed ? "_dressed_retro" : "_greybox_retro"));
                        if (dressed)
                        {
                            RunTestHelpers.Place(director.Player, middle);
                            yield return Settle();
                            yield return Capture(dir, name + "_dressed_middle_retro");
                        }
                        RunTestHelpers.Place(director.Player, corner);
                        yield return Settle();
                        yield return Capture(dir, name + (dressed ? "_dressed_corner_retro" : "_greybox_corner_retro"));
                        if (!dressed) continue;
                        RetroSettings.Enabled = false;
                        yield return Capture(dir, name + "_dressed_corner_clean");
                        RetroSettings.Enabled = true;
                    }
                }
            }
            finally
            {
                RoomSet.ForceNone = false;
            }
            Debug.Log($"Environment screenshots written to {dir}");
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

        /// <summary>
        /// Nico, the player, in the game (docs/specs/m5.4b-nico.md, step 7): idle in the first combat room, running with
        /// the model turned off the aim, each attack and Sleight pose, a heal and a reload over running legs, beside
        /// the Misprints, and the Victory pose after the boss. The player's input component is switched off so the
        /// test drives the motor; the aim points at the camera so the face reads. Writes nico_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureNico()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            Assert.IsNotNull(director.Models != null ? director.Models.Player : null, "the run has no player model");
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            TrainingDummyEnemy.DebugFreezeAI = true;
            var player = director.Player;
            var input = player.GetComponent<PlayerCombatInput>();
            if (input != null) input.enabled = false; // it would overwrite the move input from the real devices
            var motor = player.GetComponent<PlayerMotor>();
            var combat = player.GetComponent<CombatActionController>();
            var status = player.GetComponent<CombatantStatus>();
            var slot = player.GetComponent<CharacterModelSlot>();
            var created = new List<Object>();
            try
            {
                director.RestartRun(5);
                yield return Settle();
                Assert.IsTrue(slot.HasModel, "the player should wear Nico");
                var animator = slot.Model.GetComponent<Animator>();

                // 1. Idle in the first combat room, a few metres in front of the group.
                director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 1));
                yield return Settle();
                var group = new List<Transform>();
                foreach (var e in director.Enemies) group.Add(e.transform);
                RunTestHelpers.Place(player, FrontOf(group) + new Vector3(0f, 0f, -2f));
                AimAtCamera(motor);
                yield return Settle();
                yield return Capture(dir, "nico_01_idle_room1_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "nico_01_idle_room1_clean");
                RetroSettings.Enabled = true;

                // 2. Running across the screen: the model turns to the movement, the root keeps the aim.
                director.DebugEnterRoom(new MapCard(MapCardKind.Rest, 1)); // no enemies for the hitboxes to meet
                yield return Settle();
                var spot = player.transform.position; // each run starts here, so it never reaches a wall
                AimAtCamera(motor);
                motor.SetMoveInput(Vector2.right);
                yield return UntilState(animator, 0, CharacterAnimatorParams.RunState, 0.4f);
                yield return Capture(dir, "nico_02_run_turned_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "nico_02_run_turned_clean");
                RetroSettings.Enabled = true;
                motor.SetMoveInput(Vector2.zero);
                yield return Settle();

                // 3. Each attack and each Sleight, shot on its contact frame (frame 1-2 of the clip), aimed across the
                // screen so the hitbox sits beside Nico. A second shot hides the hitbox shapes so the pose reads (an
                // Arcana sphere covers him whole).
                RunTestHelpers.Place(player, spot);
                foreach (CardShape shape in System.Enum.GetValues(typeof(CardShape)))
                {
                    string name = shape.ToString().ToLowerInvariant();
                    AimAcross(motor);
                    combat.Spawn(new AttackPayload(status.OwnerId, Team.Player, 4, false, false, Time.frameCount, shape,
                        Element.Physical), motor.AimDirection);
                    yield return UntilState(animator, 0, CharacterAnimatorParams.AttackState(shape), 0.04f);
                    yield return Capture(dir, $"nico_03_attack_{name}_retro");
                    HideHitboxes();
                    yield return Capture(dir, $"nico_03_attack_{name}_pose_retro");
                    yield return Settle();

                    AimAcross(motor);
                    var delivery = ElementRules.DeliveryFor(Element.Physical, shape);
                    combat.SpawnSleight(new AttackPayload(status.OwnerId, Team.Player, 12, false, true, Time.frameCount,
                        shape, Element.Physical, hitCount: SleightRules.HitCount(delivery), delivery: delivery),
                        motor.AimDirection);
                    yield return UntilState(animator, 0, CharacterAnimatorParams.SleightState(shape), 0.04f);
                    yield return Capture(dir, $"nico_04_sleight_{name}_retro");
                    HideHitboxes();
                    yield return Capture(dir, $"nico_04_sleight_{name}_pose_retro");
                    yield return Settle();
                }

                // 4. A heal, then a reload, over running legs (the upper-body layer). Each run starts from the spot.
                RunTestHelpers.Place(player, spot);
                AimAtCamera(motor);
                motor.SetMoveInput(Vector2.right);
                yield return UntilState(animator, 0, CharacterAnimatorParams.RunState, 0.2f);
                status.SetHp(status.MaxHp / 2);
                var mend = CardData.Create("nico_capture_mend", 3, heal: true);
                created.Add(mend);
                Assert.IsTrue(player.GetComponent<HealChannel>().Begin(new RuntimeCardInstance(mend)), "the heal should start");
                yield return UntilState(animator, CharacterAnimatorParams.UpperBodyLayer, CharacterAnimatorParams.HealState, 0.25f);
                yield return Capture(dir, "nico_05_heal_running_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "nico_05_heal_running_clean");
                RetroSettings.Enabled = true;
                motor.SetMoveInput(Vector2.zero);
                yield return Settle();

                RunTestHelpers.Place(player, spot);
                AimAtCamera(motor);
                motor.SetMoveInput(Vector2.right);
                yield return UntilState(animator, 0, CharacterAnimatorParams.RunState, 0.2f);
                var deck = player.GetComponent<DeckRuntimeManager>();
                for (int i = 0; i < 40 && deck.Cycle.DrawCount > 0; i++) deck.Cycle.TryPlay(0, out _);
                Assert.IsTrue(deck.Reload.Begin(), "the reload should start");
                yield return UntilState(animator, CharacterAnimatorParams.UpperBodyLayer, CharacterAnimatorParams.ReloadState, 0.25f);
                yield return Capture(dir, "nico_06_reload_running_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "nico_06_reload_running_clean");
                RetroSettings.Enabled = true;
                motor.SetMoveInput(Vector2.zero);
                yield return Settle();

                // 5. Beside the Misprints: a Vanguard group with a Ghosting added, Nico at its front.
                director.RestartRun(5);
                director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 9));
                yield return Settle();
                group.Clear();
                foreach (var e in director.Enemies) group.Add(e.transform);
                director.DebugSpawnEnemy(EnemyVariant.Caster, FrontOf(group) + new Vector3(1.5f, 0f, 2f));
                yield return Settle();
                group.Clear();
                foreach (var e in director.Enemies) group.Add(e.transform);
                RunTestHelpers.Place(player, FrontOf(group) + new Vector3(-1f, 0f, 1.5f));
                AimAtCamera(motor);
                yield return Settle();
                yield return Capture(dir, "nico_07_with_misprints_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "nico_07_with_misprints_clean");
                RetroSettings.Enabled = true;

                // 6. Victory: the boss room, a forced kill, the held pose.
                director.RestartRun(5);
                director.DebugEnterRoom(new MapCard(MapCardKind.Boss, RunState.BossIntensity));
                yield return Settle();
                Assert.IsNotNull(director.Boss, "Setup: in the boss room");
                AimAtCamera(motor);
                director.DebugDefeatAllEnemies();
                float until = Time.realtimeSinceStartup + 5f;
                while (director.State != RunDirectorState.Victory && Time.realtimeSinceStartup < until) yield return null;
                Assert.AreEqual(RunDirectorState.Victory, director.State, "Setup: the run is won");
                yield return UntilState(animator, 0, CharacterAnimatorParams.VictoryState, 1.2f); // past the fist pump
                yield return Capture(dir, "nico_08_victory_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "nico_08_victory_clean");
                RetroSettings.Enabled = true;
                Debug.Log($"Nico screenshots written to {dir}");
            }
            finally
            {
                if (input != null) input.enabled = true;
                motor.SetMoveInput(Vector2.zero);
                foreach (var o in created) if (o != null) Object.Destroy(o);
            }
        }

        /// <summary>The capture's boss swings every turn, so a forced wind-up is never a Sleight.</summary>
        private sealed class SwingOnlyPolicy : IBossAttackPolicy
        {
            public BossAction Next(in BossTurnContext context) => BossAction.Swing;
        }

        /// <summary>
        /// Belfry, the boss, in the run (docs/specs/m5.4c-belfry.md, step 6): one shot per clip with Nico in front of it.
        /// Idle and Walk come from the real boss; the wind-up shots swap its deck for all-6 (WindUp) or all-9 (Chime)
        /// cards and a swing-only policy so the clip is known; the punish windows show their tints. Writes belfry_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureBelfry()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            Assert.IsNotNull(director.Models != null ? director.Models.Boss : null, "the run has no Belfry");
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            TrainingDummyEnemy.DebugFreezeAI = true;
            var player = director.Player;
            var input = player.GetComponent<PlayerCombatInput>();
            if (input != null) input.enabled = false;
            var playerStatus = player.GetComponent<CombatantStatus>();
            playerStatus.GodMode = true; // the boss swings at Nico during the wind-up shots
            var created = new List<Object>();
            try
            {
                director.RestartRun(5);
                director.DebugEnterRoom(new MapCard(MapCardKind.Boss, RunState.BossIntensity));
                yield return Settle();
                var boss = director.Boss;
                Assert.IsNotNull(boss, "Setup: in the boss room");
                var body = boss.Body;
                var slot = body.GetComponent<CharacterModelSlot>();
                Assert.IsTrue(slot.HasModel, "the boss should wear Belfry");
                var animator = slot.Model.GetComponent<Animator>();

                // 1. Idle, Nico in front of it (the scale against the player).
                yield return Face(body, 4.5f);
                yield return UntilState(animator, 0, CharacterAnimatorParams.IdleState, 0.3f);
                yield return Capture(dir, "belfry_01_idle_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "belfry_01_idle_clean");
                RetroSettings.Enabled = true;

                // 2. Walking in: the bell-rock.
                yield return Face(body, 9f);
                TrainingDummyEnemy.DebugFreezeAI = false;
                yield return UntilMoved(body, 0.8f);
                yield return Capture(dir, "belfry_02_walk_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "belfry_02_walk_clean");
                RetroSettings.Enabled = true;
                TrainingDummyEnemy.DebugFreezeAI = true;

                // 3. A light wind-up and its swing, then a heavy one (the chime). The AI runs so the telegraph plays out.
                boss.Policy = new SwingOnlyPolicy();
                foreach (var (value, state, name) in new[]
                         {
                             (6, CharacterAnimatorParams.WindUpState, "03_windup"),
                             (9, CharacterAnimatorParams.ChimeState, "04_chime"),
                         })
                {
                    var cards = new List<CardData>();
                    for (int i = 0; i < 15; i++)
                    {
                        var data = CardData.Create($"belfry_capture_{value}_{i}", value, CardShape.Strike, Element.Physical);
                        cards.Add(data);
                        created.Add(data);
                    }
                    body.Deck.SetStartingDeck(cards, newSeed: 3);
                    yield return Face(body, 2.8f);
                    TrainingDummyEnemy.DebugFreezeAI = false;
                    Assert.IsTrue(body.DebugForceTelegraph(), $"Setup: the boss should wind up a {value}");
                    yield return UntilState(animator, 0, state, 0f);
                    yield return UntilFloat(animator, CharacterAnimatorParams.WindUpTimeId, 0.6f);
                    yield return Capture(dir, $"belfry_{name}_retro");
                    RetroSettings.Enabled = false;
                    yield return Capture(dir, $"belfry_{name}_clean");
                    RetroSettings.Enabled = true;
                    yield return UntilState(animator, 0, CharacterAnimatorParams.SwingState, 0.05f);
                    yield return Capture(dir, $"belfry_{name}_swing_retro");
                    HideHitboxes();
                    yield return Capture(dir, $"belfry_{name}_swing_pose_retro");
                    TrainingDummyEnemy.DebugFreezeAI = true;
                    yield return Settle();
                }

                // 4. The Sleight: its wind-up half way through, then the cross slash.
                body.Deck.SetStartingDeck(new List<CardData>(created.ConvertAll(o => (CardData)o)), newSeed: 5);
                yield return Face(body, 3.2f);
                Assert.IsTrue(boss.ForceSleight(), "Setup: the boss should wind up a Sleight");
                yield return UntilState(animator, 0, CharacterAnimatorParams.SleightWindupState, 0f);
                yield return UntilFloat(animator, CharacterAnimatorParams.BossStateTimeId, 0.5f);
                yield return Capture(dir, "belfry_05_sleight_windup_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "belfry_05_sleight_windup_clean");
                RetroSettings.Enabled = true;
                yield return UntilState(animator, 0, CharacterAnimatorParams.BossSleightState, 0.05f);
                yield return Capture(dir, "belfry_06_sleight_retro");
                HideHitboxes();
                yield return Capture(dir, "belfry_06_sleight_pose_retro");
                yield return Settle();

                // 5. A hit: the jolt.
                yield return Face(body, 3.2f);
                animator.SetTrigger(CharacterAnimatorParams.HitId); // the boss may not flinch; the clip is what's shot
                yield return UntilState(animator, 0, CharacterAnimatorParams.HitState, 0.05f);
                yield return Capture(dir, "belfry_07_hit_retro");
                yield return Settle();

                // 6. The punish windows: Exhausted (Slump, orange), a stun (Slump, no tint), the reload (Rewind, cyan).
                boss.ForceExhausted();
                yield return UntilState(animator, 0, CharacterAnimatorParams.SlumpState, 0.4f);
                yield return Capture(dir, "belfry_08_slump_exhausted_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "belfry_08_slump_exhausted_clean");
                RetroSettings.Enabled = true;
                boss.ForceStateEnd();
                yield return Settle();

                boss.Status.ApplyStun(3f);
                yield return UntilState(animator, 0, CharacterAnimatorParams.SlumpState, 0.4f);
                yield return Capture(dir, "belfry_09_slump_stun_retro");
                yield return Settle();
                yield return Settle(); // the stun runs out

                boss.ForceCycleEnd();
                yield return UntilState(animator, 0, CharacterAnimatorParams.RewindState, 0.3f);
                yield return Capture(dir, "belfry_10_rewind_reload_retro");
                RetroSettings.Enabled = false;
                yield return Capture(dir, "belfry_10_rewind_reload_clean");
                RetroSettings.Enabled = true;
                boss.ForceStateEnd();
                yield return Settle();

                // 7. Death: it tips over (the death pop finishes it).
                director.DebugDefeatAllEnemies();
                yield return UntilState(animator, 0, CharacterAnimatorParams.DeathState, 0.15f);
                yield return Capture(dir, "belfry_11_death_early_retro");
                float until = Time.time + 0.3f;
                while (Time.time < until && slot.Model != null) yield return null;
                if (slot.Model != null) yield return Capture(dir, "belfry_11_death_late_retro");
                Debug.Log($"Belfry screenshots written to {dir}");
            }
            finally
            {
                if (input != null) input.enabled = true;
                playerStatus.GodMode = false;
                foreach (var o in created) if (o != null) Object.Destroy(o);
            }
        }

        /// <summary>
        /// M5.6 swing marks (docs/specs/m5.6-vfx-restyle.md): every delivery and its element, as a card and as a
        /// Sleight, shot early and late in its life, aimed across the screen, in two rooms. Writes fx_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureFx()
        {
            Assert.IsNotNull(FxLibrary.Active, "no FX library: run DeckArpg/Art/Build FX Library");
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            var player = director.Player;
            var input = player.GetComponent<PlayerCombatInput>();
            if (input != null) input.enabled = false;
            var motor = player.GetComponent<PlayerMotor>();
            var combat = player.GetComponent<CombatActionController>();
            var status = player.GetComponent<CombatantStatus>();
            var cases = new (Delivery delivery, CardShape shape, Element element)[]
            {
                (Delivery.Strike, CardShape.Strike, Element.Physical),
                (Delivery.Projectile, CardShape.Throw, Element.Physical),
                (Delivery.Projectile, CardShape.Throw, Element.Fire),
                (Delivery.Burst, CardShape.Arcana, Element.Physical),
                (Delivery.FrostBlast, CardShape.Strike, Element.Ice),
                (Delivery.ChainArc, CardShape.Strike, Element.Lightning),
                (Delivery.Gust, CardShape.Strike, Element.Wind),
            };
            try
            {
                director.RestartRun(5);
                yield return Settle();
                foreach (var room in new[] { MapCardKind.Rest, MapCardKind.Shop })
                {
                    director.DebugEnterRoom(new MapCard(room, 1)); // no enemies for the hitboxes to meet
                    yield return Settle();
                    var spot = player.transform.position;
                    string roomName = room.ToString().ToLowerInvariant();
                    foreach (var c in cases)
                    {
                        foreach (bool sleight in new[] { false, true })
                        {
                            RunTestHelpers.Place(player, spot);
                            AimAcross(motor);
                            yield return null;
                            AttackHitbox first = null;
                            void Track(AttackHitbox hb) => first ??= hb;
                            combat.HitboxSpawned += Track;
                            var p = new AttackPayload(status.OwnerId, Team.Player, sleight ? 12 : 4, false, sleight,
                                Time.frameCount, c.shape, c.element,
                                hitCount: sleight ? SleightRules.HitCount(c.delivery) : 1, delivery: c.delivery);
                            if (sleight) combat.SpawnSleight(p, motor.AimDirection);
                            else combat.Spawn(p, motor.AimDirection);
                            combat.HitboxSpawned -= Track;
                            float life = first != null ? Mathf.Max(0.1f, first.PlannedSeconds) : 0.3f;
                            string name = $"fx_{c.delivery.ToString().ToLowerInvariant()}_" +
                                          $"{c.element.ToString().ToLowerInvariant()}_{(sleight ? "sleight" : "card")}_{roomName}";
                            float start = Time.time;
                            foreach (float at in new[] { 0.3f, 0.7f })
                            {
                                float until = Time.realtimeSinceStartup + 3f;
                                while (Time.time - start < life * at && Time.realtimeSinceStartup < until) yield return null;
                                yield return Capture(dir, $"{name}_{(at < 0.5f ? "early" : "late")}");
                            }
                            yield return Settle();
                        }
                    }
                }
                Debug.Log($"FX screenshots written to {dir}");
            }
            finally
            {
                if (input != null) input.enabled = true;
            }
        }

        /// <summary>
        /// M5.6 step 5a: hit sparks per element, a card-break clash, statuses and a death pop, on a Vanguard group with
        /// its AI frozen. Shots wait on real time, since hit-stop freezes the game clock. Writes fxp_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureParticles()
        {
            Assert.IsNotNull(FxLibrary.Active, "no FX library: run DeckArpg/Art/Build FX Library");
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            TrainingDummyEnemy.DebugFreezeAI = true;
            var player = director.Player;
            var input = player.GetComponent<PlayerCombatInput>();
            if (input != null) input.enabled = false;
            var playerStatus = player.GetComponent<CombatantStatus>();
            var combat = player.GetComponent<CombatActionController>();
            playerStatus.GodMode = true;
            try
            {
                director.RestartRun(5);
                yield return Settle();
                yield return Enter(MapCardKind.Vanguard);
                var enemies = new List<TrainingDummyEnemy>(director.Enemies);
                Assert.Greater(enemies.Count, 1, "the shots need two enemies");

                // 1. A hit spark burst per element on the first enemy.
                foreach (Element element in System.Enum.GetValues(typeof(Element)))
                {
                    var e = enemies[0];
                    e.Status.SetMaxHp(999);
                    e.Status.TakeHit(new AttackPayload(playerStatus.OwnerId, Team.Player, 2, false, false, Time.frameCount,
                        CardShape.Strike, element));
                    yield return RealtimeShot(dir, $"fxp_01_hit_{element.ToString().ToLowerInvariant()}", 0.08f);
                    yield return Settle();
                }

                // 2. Statuses: burning and chilled icons over the second enemy.
                var fx = enemies[1].GetComponent<ElementStatusEffects>();
                if (fx != null)
                {
                    fx.ApplyBurn(4, false, new AttackPayload(playerStatus.OwnerId, Team.Player, 4, false, false, 0,
                        CardShape.Throw, Element.Fire));
                    fx.ApplyChill(false);
                    yield return RealtimeShot(dir, "fxp_02_statuses", 0.3f);
                }

                // 3. A clash: the player's 7 breaks an enemy's 3 at the same spot.
                var at = enemies[0].transform.position + Vector3.back * 1.5f;
                RunTestHelpers.Place(player, at + Vector3.back * 1.1f);
                yield return Settle();
                var enemyCombat = enemies[0].GetComponent<CombatActionController>();
                combat.Spawn(new AttackPayload(playerStatus.OwnerId, Team.Player, 7, false, false, Time.frameCount,
                    CardShape.Strike, Element.Fire), Vector3.forward);
                enemyCombat.Spawn(new AttackPayload(enemies[0].Status.OwnerId, Team.Enemy, 3, false, false,
                    Time.frameCount + 1, CardShape.Strike, Element.Physical), Vector3.back);
                yield return RealtimeShot(dir, "fxp_03_clash_early", 0.08f);
                yield return RealtimeShot(dir, "fxp_03_clash_late", 0.15f);
                yield return Settle();

                // 4. A death pop (Ice kill).
                var victim = enemies[enemies.Count - 1];
                victim.Status.TakeHit(new AttackPayload(playerStatus.OwnerId, Team.Player, 999, false, false,
                    Time.frameCount, CardShape.Strike, Element.Ice));
                yield return RealtimeShot(dir, "fxp_04_death_early", 0.1f);
                yield return RealtimeShot(dir, "fxp_04_death_late", 0.25f);
                Debug.Log($"Particle screenshots written to {dir}");
            }
            finally
            {
                if (input != null) input.enabled = true;
                playerStatus.GodMode = false;
            }
        }

        /// <summary>
        /// M5.6 step 6, checkpoint 2 (docs/specs/m5.6-vfx-restyle.md): every delivery x element as a card and as a
        /// Sleight, a card-break clash and a death, in a light room (Summer Rooftop) and a dark one (Static Arcade), then
        /// the Belfry's heavy swing and Sleight wind-ups with their chime. Shots wait on real time (hit-stop freezes the
        /// game clock). Writes cp2_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureCheckpoint2()
        {
            Assert.IsNotNull(FxLibrary.Active, "no FX library: run DeckArpg/Art/Build FX Library");
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            TrainingDummyEnemy.DebugFreezeAI = true;
            var player = director.Player;
            var input = player.GetComponent<PlayerCombatInput>();
            if (input != null) input.enabled = false;
            var motor = player.GetComponent<PlayerMotor>();
            var combat = player.GetComponent<CombatActionController>();
            var status = player.GetComponent<CombatantStatus>();
            status.GodMode = true;
            var created = new List<Object>();
            var cases = new (Delivery delivery, CardShape shape, Element element)[]
            {
                (Delivery.Strike, CardShape.Strike, Element.Physical),
                (Delivery.Projectile, CardShape.Throw, Element.Physical),
                (Delivery.Projectile, CardShape.Throw, Element.Fire),
                (Delivery.Burst, CardShape.Arcana, Element.Physical),
                (Delivery.FrostBlast, CardShape.Strike, Element.Ice),
                (Delivery.ChainArc, CardShape.Strike, Element.Lightning),
                (Delivery.Gust, CardShape.Strike, Element.Wind),
            };
            try
            {
                director.RestartRun(5);
                yield return Settle();
                foreach (var (room, roomName) in new[] { (MapCardKind.KindledGround, "light"), (MapCardKind.Hexfire, "dark") })
                {
                    director.DebugEnterRoom(new MapCard(room, 1));
                    yield return Settle();
                    var enemies = new List<TrainingDummyEnemy>(director.Enemies);
                    Assert.Greater(enemies.Count, 1, $"{room}: the clash and death shots need two enemies");

                    // 1. A clash: the player's 7 (Fire) breaks an enemy's 3 at the same spot.
                    var foe = enemies[0];
                    foe.Status.SetMaxHp(999);
                    yield return Face(foe, 1.6f);
                    var toFoe = foe.transform.position - player.transform.position;
                    toFoe.y = 0f;
                    combat.Spawn(new AttackPayload(status.OwnerId, Team.Player, 7, false, false, Time.frameCount,
                        CardShape.Strike, Element.Fire), toFoe.normalized);
                    foe.GetComponent<CombatActionController>().Spawn(new AttackPayload(foe.Status.OwnerId, Team.Enemy, 3,
                        false, false, Time.frameCount + 1, CardShape.Strike, Element.Physical), -toFoe.normalized);
                    yield return RealtimeShot(dir, $"cp2_{roomName}_clash_early", 0.08f);
                    yield return RealtimeShot(dir, $"cp2_{roomName}_clash_late", 0.15f);
                    yield return Settle();

                    // 2. A death pop (Ice kill).
                    var victim = enemies[enemies.Count - 1];
                    yield return Face(victim, 2.5f);
                    victim.Status.TakeHit(new AttackPayload(status.OwnerId, Team.Player, 999, false, false,
                        Time.frameCount, CardShape.Strike, Element.Ice));
                    yield return RealtimeShot(dir, $"cp2_{roomName}_death", 0.12f);

                    // 3. Empty the room (wave 2 too), then every delivery with nothing for it to hit.
                    director.DebugDefeatAllEnemies();
                    yield return Settle();
                    var spot = player.transform.position;
                    foreach (var c in cases)
                    {
                        foreach (bool sleight in new[] { false, true })
                        {
                            RunTestHelpers.Place(player, spot);
                            AimAcross(motor);
                            yield return null;
                            AttackHitbox first = null;
                            void Track(AttackHitbox hb) => first ??= hb;
                            combat.HitboxSpawned += Track;
                            var p = new AttackPayload(status.OwnerId, Team.Player, sleight ? 12 : 4, false, sleight,
                                Time.frameCount, c.shape, c.element,
                                hitCount: sleight ? SleightRules.HitCount(c.delivery) : 1, delivery: c.delivery);
                            if (sleight) combat.SpawnSleight(p, motor.AimDirection);
                            else combat.Spawn(p, motor.AimDirection);
                            combat.HitboxSpawned -= Track;
                            float life = first != null ? Mathf.Max(0.1f, first.PlannedSeconds) : 0.3f;
                            float start = Time.time;
                            float until = Time.realtimeSinceStartup + 3f;
                            while (Time.time - start < life * 0.5f && Time.realtimeSinceStartup < until) yield return null;
                            yield return Capture(dir, $"cp2_{roomName}_{c.delivery.ToString().ToLowerInvariant()}_" +
                                                      $"{c.element.ToString().ToLowerInvariant()}_{(sleight ? "sleight" : "card")}");
                            yield return Settle();
                        }
                    }
                }

                // 4. The Belfry: a heavy swing wind-up and a Sleight wind-up, each just after its chime starts.
                director.DebugEnterRoom(new MapCard(MapCardKind.Boss, RunState.BossIntensity));
                yield return Settle();
                var boss = director.Boss;
                Assert.IsNotNull(boss, "Setup: in the boss room");
                var body = boss.Body;
                boss.Policy = new SwingOnlyPolicy();
                var cards = new List<CardData>();
                for (int i = 0; i < 15; i++)
                {
                    var data = CardData.Create($"cp2_heavy_{i}", BelfryRules.HeavyValue + 1, CardShape.Strike, Element.Physical);
                    cards.Add(data);
                    created.Add(data);
                }
                body.Deck.SetStartingDeck(cards, newSeed: 3);
                yield return Face(body, 2.8f);
                TrainingDummyEnemy.DebugFreezeAI = false;
                Assert.IsTrue(body.DebugForceTelegraph(), "Setup: the boss should wind up a Heavy swing");
                yield return RealtimeShot(dir, "cp2_boss_heavy_windup", 0.15f);
                TrainingDummyEnemy.DebugFreezeAI = true;
                yield return Settle();
                body.Deck.SetStartingDeck(cards, newSeed: 5);
                yield return Face(body, 3.2f);
                Assert.IsTrue(boss.ForceSleight(), "Setup: the boss should wind up a Sleight");
                yield return RealtimeShot(dir, "cp2_boss_sleight_windup", 0.15f);
                Debug.Log($"Checkpoint 2 screenshots written to {dir}");
            }
            finally
            {
                if (input != null) input.enabled = true;
                status.GodMode = false;
                foreach (var o in created) if (o != null) Object.Destroy(o);
            }
        }

        /// <summary>
        /// M5.6 step 5b look check: the dashed FX lines at the widths and colours the game uses (heal, finisher, boss
        /// swing and Sleight rings, a chain bolt), a spawn ring and the brass chime, around the player in the first room.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureLines()
        {
            Assert.IsNotNull(FxLibrary.Active, "no FX library: run DeckArpg/Art/Build FX Library");
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            director = Object.FindAnyObjectByType<RunDirector>();
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();
            TrainingDummyEnemy.DebugFreezeAI = true;
            var player = director.Player;
            var input = player.GetComponent<PlayerCombatInput>();
            if (input != null) input.enabled = false;
            var root = new GameObject("LineCapture").transform;
            try
            {
                director.RestartRun(5);
                yield return Settle();
                var c = player.transform.position + Vector3.up * 0.05f;
                (float radius, float width, Color color)[] rings =
                {
                    (0.9f, HealChannelFx.Width, ElementColors.For(Element.Wind)),
                    (1.6f, 0.12f, ElementColors.For(Element.Fire)),
                    (2.4f, 0.12f, BossTelegraphFx.SwingColor),
                    (3.2f, 0.2f, BossTelegraphFx.SleightColor),
                };
                for (int i = 0; i < rings.Length; i++)
                {
                    var line = FxShapes.CreateLine(root, $"Ring{i}", 64, rings[i].width);
                    FxShapes.SetColor(line, rings[i].color);
                    FxShapes.SetArc(line, c, rings[i].radius, 1f);
                }
                var bolt = FxShapes.CreateLine(root, "Bolt", 9, ElementSystem.ChainLineWidth);
                FxShapes.SetColor(bolt, ElementColors.For(Element.Lightning));
                for (int i = 0; i < 9; i++)
                    bolt.SetPosition(i, c + new Vector3(-3f + i * 0.75f, 1f + (i % 2 == 0 ? 0f : 0.25f), -1.5f));
                SpawnRingFx.Create(player.transform.position + Vector3.right * 4f, 5f, root);
                var chime = FxSprite.Create(root, FxClipIds.ChimeGlint, BossTelegraphFx.ChimeColor,
                    FxSprite.Facing.Billboard, BossTelegraphFx.ChimeWidth);
                chime.transform.position = player.transform.position + Vector3.up * 2.6f;
                chime.Duration = 5f;
                yield return RealtimeShot(dir, "fxl_01_lines", 0.3f);
                Debug.Log($"Line screenshots written to {dir}");
            }
            finally
            {
                if (input != null) input.enabled = true;
                Object.Destroy(root.gameObject);
            }
        }

        /// <summary>Waits <paramref name="seconds"/> of real time (the FX run unscaled), then shoots.</summary>
        private IEnumerator RealtimeShot(string dir, string name, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
            yield return Capture(dir, name);
        }

        /// <summary>Waits until the float parameter reaches <paramref name="at"/> (3 s at most).</summary>
        private static IEnumerator UntilFloat(Animator animator, int id, float at)
        {
            float until = Time.realtimeSinceStartup + 3f;
            while (animator.GetFloat(id) < at && Time.realtimeSinceStartup < until) yield return null;
            Assert.GreaterOrEqual(animator.GetFloat(id), at, "the parameter should reach the shot's frame");
        }

        /// <summary>Aims the player at the camera (flat), so the face is toward the shot.</summary>
        private void AimAtCamera(PlayerMotor motor)
        {
            var toCamera = cam.transform.position - motor.transform.position;
            toCamera.y = 0f;
            motor.SetAimDirection(toCamera.normalized);
        }

        /// <summary>Aims the player across the screen (the camera's flat right), so an attack reads in profile.</summary>
        private void AimAcross(PlayerMotor motor)
        {
            var right = cam.transform.right;
            right.y = 0f;
            motor.SetAimDirection(right.normalized);
        }

        /// <summary>Hides every live hitbox's shape (the hitboxes keep running), for a pose-only shot.</summary>
        private static void HideHitboxes()
        {
            foreach (var h in Object.FindObjectsByType<AttackHitbox>(FindObjectsSortMode.None))
                foreach (var r in h.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        /// <summary>
        /// Waits until <paramref name="animator"/>'s <paramref name="layer"/> is in <paramref name="state"/> (3 s at most),
        /// then <paramref name="into"/> more scaled seconds, so the shot lands on that clip's chosen frame.
        /// </summary>
        private static IEnumerator UntilState(Animator animator, int layer, string state, float into)
        {
            float until = Time.realtimeSinceStartup + 3f;
            while (!animator.GetCurrentAnimatorStateInfo(layer).IsName(state) && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(layer).IsName(state), $"Nico should be in {state}");
            float end = Time.time + into;
            while (Time.time < end && Time.realtimeSinceStartup < until + 3f) yield return null;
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
