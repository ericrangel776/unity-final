using System.Collections;
using System.IO;
using DeckArpg.Core;
using DeckArpg.Gameplay;
using DeckArpg.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UiImage = UnityEngine.UI.Image;
using UiText = UnityEngine.UI.Text;

namespace DeckArpg.Tests.PlayMode
{
    /// <summary>
    /// Visual check, not a regular test: loads the arena, puts the M2 HUD into each state and writes
    /// 1920x1080 PNGs to TestResults/screens. Batchmode has no window, so the main camera renders into a
    /// texture with every HUD canvas temporarily switched to Screen Space - Camera.
    /// Run without -nographics:
    ///   -runTests -testPlatform PlayMode -testFilter DeckArpg.Tests.PlayMode.HudScreenshotCapture
    /// </summary>
    [Explicit("Writes screenshots for manual review; run on its own without -nographics.")]
    public class HudScreenshotCapture
    {
        private const string SceneName = "M1_Arena";
        private const string RunSceneName = "M3_Run";
        private RenderTexture rt;
        private Camera cam;
        private ISettingsStore savedStore;

        // The HUD is moved into the camera here, so the retro look would pixelate and dither it too. The HUD stays native
        // in the game; LookDevCapture covers the world in retro.
        [SetUp]
        public void RetroOff()
        {
            savedStore = RetroSettings.Store;
            RetroSettings.Store = new MemorySettingsStore();
            RetroSettings.Enabled = false;
        }

        [UnityTearDown]
        public IEnumerator UnloadArena()
        {
            Time.timeScale = 1f;
            RetroSettings.Store = savedStore;
            if (cam != null) cam.targetTexture = null;
            if (rt != null) rt.Release();
            foreach (var name in new[] { SceneName, RunSceneName })
            {
                var scene = SceneManager.GetSceneByName(name);
                if (!scene.IsValid() || !scene.isLoaded) continue;
                var empty = SceneManager.CreateScene("Empty_" + System.Guid.NewGuid().ToString("N"));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        /// <summary>Points the main camera at a texture (1920x1080 by default) and moves every overlay canvas onto it.</summary>
        private void RenderOverlaysToTexture(int width = 1920, int height = 1080)
        {
            if (cam != null) cam.targetTexture = null;
            if (rt != null) rt.Release();
            cam = Camera.main;
            Assert.IsNotNull(cam, "Main camera missing.");
            rt = new RenderTexture(width, height, 24);
            cam.targetTexture = rt;
            MoveOverlaysToCamera();
        }

        /// <summary>
        /// Moves overlay canvases onto the capture camera. Also run before each shot: some overlays are made later
        /// (the enemy label canvas comes with the first enemy).
        /// </summary>
        private void MoveOverlaysToCamera()
        {
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = cam.nearClipPlane + 0.5f + canvas.sortingOrder * -0.01f;
            }
        }

        /// <summary>A sub-folder of TestResults/screens the captures write to (null: the folder itself).</summary>
        private static string screensSubdir;

        private static string ScreensDir()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestResults", "screens"));
            if (screensSubdir != null) dir = Path.Combine(dir, screensSubdir);
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>The M3 run screens (docs/specs/m3-ui.md): one PNG per screen, written as m3_*.png.</summary>
        [UnityTest]
        public IEnumerator CaptureM3RunScreens()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            var screens = Object.FindAnyObjectByType<RunScreens>();
            Assert.IsNotNull(screens, "RunScreens missing from M3_Run.");
            RenderOverlaysToTexture();
            string dir = ScreensDir();
            director.RestartRun(11);

            // 1) The arena at a door: the exit door and the HUD strip, no screen open.
            RunTestHelpers.Place(director.Player, director.Door.transform.position + new Vector3(0f, 0f, -5f));
            float settle = Time.realtimeSinceStartup + 1.5f; // let the follow camera's damping catch up
            while (Time.realtimeSinceStartup < settle) yield return null;
            yield return Capture(dir, "m3_1_arena_door");

            // 2) Door choice.
            screens.Show(Object.FindAnyObjectByType<DoorChoiceView>());
            yield return Capture(dir, "m3_2_door_choice");

            // 3) Reward draft after a plain fight (room 1 never offers a relic).
            director.ChooseDoor(0);
            director.DebugDefeatAllEnemies();
            yield return Capture(dir, "m3_3_reward_draft");
            screens.HandleKey(0);
            yield return Capture(dir, "m3_4_reward_picked");
            screens.HandleConfirm();

            // 5) Relic pick after an Elite.
            director.Run.AddCurrency(300); // so the shop below can afford things
            RunTestHelpers.EnterRoom(director, c => c.Kind == MapCardKind.EliteTrial);
            director.DebugDefeatAllEnemies();
            yield return Capture(dir, "m3_5_reward_relic");

            // 6-8) Blue rooms.
            RunTestHelpers.EnterRoom(director, c => c.Kind == MapCardKind.Shop);
            director.Run.AddCurrency(300);
            var shop = Object.FindAnyObjectByType<ShopView>();
            shop.Refresh();
            yield return Capture(dir, "m3_6_shop");
            screens.HandleKey(0); // buy: feedback line
            yield return Capture(dir, "m3_6b_shop_bought");
            shop.TogglePurge();
            yield return Capture(dir, "m3_7_shop_purge");
            shop.Deck.Pick(1);
            yield return Capture(dir, "m3_7b_shop_purge_selected");

            RunTestHelpers.EnterRoom(director, c => c.Kind == MapCardKind.Forge);
            yield return Capture(dir, "m3_8_forge");
            screens.HandleKey(0);
            yield return Capture(dir, "m3_9_forge_upgrade_list");
            var forge = Object.FindAnyObjectByType<ForgeView>();
            for (int i = 0; i < forge.Deck.Count; i++) if (forge.Deck.IsEnabled(i)) { forge.Deck.Pick(i); break; }
            yield return Capture(dir, "m3_9b_forge_selected");
            screens.HandleConfirm();
            yield return Capture(dir, "m3_9c_forge_done");

            RunTestHelpers.EnterRoom(director, c => c.Kind == MapCardKind.Rest);
            yield return Capture(dir, "m3_10_rest");

            // 11) Defeat summary.
            director.LeaveUtility();
            director.ChooseDoor(0);
            if (director.State == RunDirectorState.Fighting)
            {
                var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike, Element.Physical);
                director.Player.GetComponent<CombatantStatus>().TakeHit(lethal);
                yield return Capture(dir, "m3_11_run_end_defeat");
            }
            Debug.Log($"M3 screenshots written to {dir}");
        }

        /// <summary>The M4 boss fight (docs/specs/m4-overview.md): boss HUD, FX states and the draw-order strip, as m4_*.png.</summary>
        [UnityTest]
        public IEnumerator CaptureM4Boss()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();
            director.RestartRun(3);

            // Walk the run to the boss room (debug-clearing every fight).
            for (int guard = 0; guard < 20 && director.Boss == null; guard++)
            {
                switch (director.State)
                {
                    case RunDirectorState.ChoosingDoor: director.ChooseDoor(0); break;
                    case RunDirectorState.Fighting: director.DebugDefeatAllEnemies(); break;
                    case RunDirectorState.Reward: director.FinishReward(); break;
                    case RunDirectorState.Utility: director.LeaveUtility(); break;
                }
                yield return null;
            }
            var boss = director.Boss;
            Assert.IsNotNull(boss, "Never reached the boss room.");
            // Frame the boss: stand just in front of it (the camera follows the player).
            RunTestHelpers.Place(director.Player, boss.transform.position + new Vector3(0f, 0f, -3.5f));
            yield return null;
            yield return null;
            yield return Capture(dir, "m4_1_boss_hud_and_queue_strip");

            Assert.IsTrue(boss.ForceSleight(), "Setup: the boss needs a full hand.");
            yield return Capture(dir, "m4_2_boss_sleight_windup");

            boss.ForceStateEnd();
            yield return null; // fires
            var cycle = boss.Deck.Cycle;
            while (cycle.OldestSlot >= 0) cycle.TryPlay(cycle.OldestSlot, out _);
            for (int i = 0; i < 2 && cycle.DiscardCount > 0; i++) cycle.DeleteFromCurrentCycle(cycle.DiscardPile[0]);
            boss.ForceCycleEnd();
            yield return Capture(dir, "m4_3_boss_reload_window");

            boss.ForceExhausted();
            yield return Capture(dir, "m4_4_boss_exhausted");
            Debug.Log($"M4 screenshots written to {dir}");
        }

        /// <summary>Hit juice (docs/specs/hit-juice.md): damage numbers in each element colour, the red hurt number, a death pop.</summary>
        [UnityTest]
        public IEnumerator CaptureHitJuice()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();
            director.RestartRun(5);

            // Find a fight with at least two enemies.
            for (int guard = 0; guard < 20; guard++)
            {
                if (director.State == RunDirectorState.Fighting && director.Enemies.Count >= 2) break;
                switch (director.State)
                {
                    case RunDirectorState.ChoosingDoor: director.ChooseDoor(0); break;
                    case RunDirectorState.Fighting: director.DebugDefeatAllEnemies(); break;
                    case RunDirectorState.Reward: director.FinishReward(); break;
                    case RunDirectorState.Utility: director.LeaveUtility(); break;
                }
                yield return null;
            }
            Assert.AreEqual(RunDirectorState.Fighting, director.State, "Never reached a fight.");
            var enemies = director.Enemies;
            Assert.GreaterOrEqual(enemies.Count, 2, "Need two enemies for the shot.");
            foreach (var e in enemies) e.Target = null; // hold their AI still
            // Stand between the two targets, a little in front, so both sit mid-screen above the HUD.
            var middle = (enemies[0].transform.position + enemies[1].transform.position) * 0.5f;
            RunTestHelpers.Place(director.Player, middle + new Vector3(0f, 0f, -1.5f));
            float settle = Time.realtimeSinceStartup + 1.5f; // let the follow camera's damping catch up
            while (Time.realtimeSinceStartup < settle) yield return null;

            var player = director.Player.GetComponent<CombatantStatus>();
            int tick = Time.frameCount;
            AttackPayload Card(int value, Element element) =>
                new AttackPayload(player.OwnerId, Team.Player, value, false, false, tick, CardShape.Strike, element);

            // 1) Numbers: small Fire, big Ice Sleight, Lightning, a poke, and a red hurt number over the player.
            enemies[0].Status.TakeHit(Card(2, Element.Fire));
            enemies[0].Status.TakeHit(new AttackPayload(player.OwnerId, Team.Player, 18, false, true, tick,
                CardShape.Strike, Element.Ice, 9));
            enemies[1].Status.TakeHit(Card(7, Element.Lightning));
            enemies[1].Status.TakeHit(AttackPayload.Poke(player.OwnerId, Team.Player, tick));
            player.TakeHit(new AttackPayload(enemies[1].Status.OwnerId, Team.Enemy, 4, false, false, tick,
                CardShape.Strike, Element.Physical));
            yield return Capture(dir, "juice_1_damage_numbers");

            // 2) Death pop mid-squash: a lethal Fire hit, captured a few frames in.
            Time.timeScale = 1f;
            var victim = enemies[1].Status;
            victim.TakeHit(new AttackPayload(player.OwnerId, Team.Player, 99, false, true, tick, CardShape.Strike,
                Element.Fire, 9));
            float popEnd = Time.realtimeSinceStartup + 0.1f;
            while (Time.realtimeSinceStartup < popEnd) yield return null;
            yield return Capture(dir, "juice_2_death_pop");
            Debug.Log($"Hit-juice screenshots written to {dir}");
        }

        /// <summary>
        /// Element mechanics (docs/specs/element-mechanics.md): a burning, chilled cluster mid-chain with pips and the
        /// chain line, and the BURN/CHILL chips on the player, as elements_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureElements()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();

            // Find a fight with at least three enemies (a chain needs a cluster).
            for (int seed = 1; seed < 40; seed++)
            {
                director.RestartRun(seed);
                for (int guard = 0; guard < 12; guard++)
                {
                    if (director.State == RunDirectorState.Fighting && director.Enemies.Count >= 3) break;
                    switch (director.State)
                    {
                        case RunDirectorState.ChoosingDoor: director.ChooseDoor(0); break;
                        case RunDirectorState.Fighting: director.DebugDefeatAllEnemies(); break;
                        case RunDirectorState.Reward: director.FinishReward(); break;
                        case RunDirectorState.Utility: director.LeaveUtility(); break;
                    }
                    yield return null;
                }
                if (director.State == RunDirectorState.Fighting && director.Enemies.Count >= 3) break;
            }
            var enemies = director.Enemies;
            Assert.GreaterOrEqual(enemies.Count, 3, "Need three enemies for the chain shot.");
            foreach (var e in enemies) e.Target = null; // hold their AI still
            // Pull them into a tight row (hops under 4 u) and stand the player in front of it.
            var centre = enemies[0].transform.position;
            for (int i = 0; i < enemies.Count; i++)
                RunTestHelpers.Place(enemies[i], centre + new Vector3((i - 1) * 2f, 0f, 0f));
            RunTestHelpers.Place(director.Player, centre + new Vector3(0f, 0f, -3f));
            float settle = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < settle) yield return null;

            var player = director.Player.GetComponent<CombatantStatus>();
            int tick = Time.frameCount;
            AttackPayload Card(int value, Element element, Team team = Team.Player, int owner = 0) =>
                new AttackPayload(owner != 0 ? owner : player.OwnerId, team, value, false, false, tick, CardShape.Strike, element);

            // Burn and chill the cluster, burn and chill the player, then fire a Lightning hit and shoot mid-chain.
            enemies[1].Status.TakeHit(Card(5, Element.Fire));
            enemies[1].Status.TakeHit(Card(3, Element.Ice));
            enemies[2].Status.TakeHit(Card(4, Element.Ice));
            player.TakeHit(Card(3, Element.Fire, Team.Enemy, enemies[1].Status.OwnerId));
            player.TakeHit(Card(2, Element.Ice, Team.Enemy, enemies[2].Status.OwnerId));
            float wait = Time.realtimeSinceStartup + 0.25f; // let the hit flashes and hit-stop pass
            while (Time.realtimeSinceStartup < wait) yield return null;
            Time.timeScale = 1f;
            enemies[0].Status.TakeHit(Card(6, Element.Lightning));
            yield return Capture(dir, "elements_1_chain_burn_chill");
            Debug.Log($"Element screenshots written to {dir}");
        }

        [UnityTest]
        public IEnumerator CaptureM2HudStates()
        {
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;

            var player = Object.FindAnyObjectByType<PlayerCombatInput>();
            var deck = player.GetComponent<DeckRuntimeManager>();
            var status = player.GetComponent<CombatantStatus>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();
            var cycle = deck.Cycle;
            var reload = deck.Reload;

            // 1) A Sleight already burned a card; queue empty; a card and the 0 stocked -> stock row + prompts.
            for (int s = 0; s < DeckCycle.HandSize; s++) cycle.TryStock(s, out _);
            while (cycle.DrawCount > 0)
            {
                int slot = cycle.Hand[0] != null ? 0 : cycle.Hand[1] != null ? 1 : 2;
                cycle.TryPlay(slot, out _);
            }
            int first = cycle.Hand[0] != null ? 0 : cycle.Hand[1] != null ? 1 : 2;
            cycle.TryStock(first, out _);
            cycle.TryStockParry(out _);
            cycle.AdvanceStockTimer(1.5f);
            yield return Capture(dir, "1_stock_and_prompts");

            // 2) Running bar at its rolled anchor, marker partway.
            Assert.IsTrue(reload.Begin(), "Reload should be possible.");
            reload.Tick(0.3f * reload.BarDuration);
            yield return Capture(dir, $"2_bar_running_{reload.Anchor}");

            // 3) Jammed.
            reload.Cancel();
            Assert.IsTrue(reload.Begin());
            reload.Press();
            reload.Tick(0.6f);
            yield return Capture(dir, $"3_bar_jammed_{reload.Anchor}");

            // 4) Perfect: popup + speed lines.
            reload.Cancel();
            Assert.IsTrue(reload.Begin());
            reload.Tick(reload.Target01 * reload.BarDuration);
            Assert.AreEqual(ReloadGrade.Perfect, reload.Press());
            yield return Capture(dir, "4_perfect_speed_lines");

            // 5) Overburn bar (ember tint).
            while (cycle.DrawCount > 0)
            {
                int slot = cycle.Hand[0] != null ? 0 : cycle.Hand[1] != null ? 1 : 2;
                cycle.TryPlay(slot, out _);
            }
            if (cycle.BurnedCount == 0)
            {
                for (int s = 0; s < DeckCycle.HandSize; s++) cycle.TryStock(s, out _);
                while (cycle.DrawCount > 0) cycle.TryPlay(cycle.Hand[0] != null ? 0 : 1, out _);
            }
            Assert.IsTrue(reload.BeginOverburn(status), "Overburn should be possible.");
            reload.Tick(0.45f * reload.BarDuration);
            yield return Capture(dir, $"5_overburn_{reload.Anchor}");

            Debug.Log($"HUD screenshots written to {dir}");
        }

        /// <summary>
        /// M5.9 checkpoint 5 (docs/specs/m5.9-ui-brand.md, step 6): the combat HUD in the Lobby (with the Stock row,
        /// a running reload bar, an HP loss, momentum and all seven relics), in the Arcade mid-fight, and the boss fight,
        /// as m59_c5_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureM59Checkpoint5()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();
            director.RestartRun(3);
            yield return null;
            var player = director.Player;
            var deck = player.GetComponent<DeckRuntimeManager>();
            var status = player.GetComponent<CombatantStatus>();

            director.Run.Momentum.AddStack();
            director.Run.Momentum.AddStack();
            foreach (RelicId relic in System.Enum.GetValues(typeof(RelicId))) director.Run.AddRelic(relic);
            director.Run.AddCurrency(37);
            status.SpendHp(status.MaxHp / 3);
            yield return Capture(dir, "m59_c5_1_lobby_hud");

            var cycle = deck.Cycle;
            cycle.TryStock(0, out _);
            cycle.TryStockParry(out _);
            cycle.AdvanceStockTimer(1.5f);
            yield return Capture(dir, "m59_c5_2_lobby_stock");

            cycle.InterruptStock();
            while (cycle.DrawCount > 0) cycle.TryPlay(cycle.Hand[0] != null ? 0 : cycle.Hand[1] != null ? 1 : 2, out _);
            Assert.IsTrue(deck.Reload.Begin(), "Reload should be possible.");
            deck.Reload.Tick(0.35f * deck.Reload.BarDuration);
            yield return Capture(dir, "m59_c5_3_lobby_reload_bar");
            deck.Reload.Cancel();

            director.DebugEnterRoom(new MapCard(MapCardKind.Hexfire, 3));
            yield return null;
            yield return null;
            yield return Capture(dir, "m59_c5_4_arcade_fight");

            director.DebugEnterRoom(new MapCard(MapCardKind.Boss, RunState.BossIntensity));
            yield return null;
            var boss = director.Boss;
            Assert.IsNotNull(boss, "The boss room has no boss.");
            RunTestHelpers.Place(player, boss.transform.position + new Vector3(0f, 0f, -3.5f));
            yield return null;
            yield return null;
            yield return Capture(dir, "m59_c5_5_boss_hud");
            Assert.IsTrue(boss.ForceSleight(), "Setup: the boss needs a full hand.");
            yield return Capture(dir, "m59_c5_6_boss_sleight");
            Debug.Log($"M5.9 checkpoint 5 screenshots written to {dir}");
        }

        /// <summary>
        /// The full M5.9 set (docs/specs/m5.9-step7-ship.md, part 4), written to TestResults/screens/m59_final/: the front
        /// end, the run screens and the endings under the same names as TestResults/screens/m59_before/ (so
        /// compare_shots.py pairs them), the HUD states (m59_c5_*), a staged Premium reward, and the title and Lobby HUD at
        /// 1280x720 and 2560x1440 (the integer scale check).
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureM59Final()
        {
            screensSubdir = "m59_final";
            try
            {
                yield return CaptureFrontEnd();
                yield return CaptureM3RunScreens();
                yield return CaptureM59Checkpoint6a();
                yield return CaptureM59Checkpoint5();
                yield return CaptureM59FinalExtras();
            }
            finally
            {
                screensSubdir = null;
            }
        }

        private IEnumerator CaptureM59FinalExtras()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            var screens = Object.FindAnyObjectByType<RunScreens>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();

            // A reward draft with its first card shown as Premium (staged: a draft rarely deals one), foil at rest.
            director.RestartRun(11);
            director.ChooseDoor(0);
            director.DebugDefeatAllEnemies();
            var reward = Object.FindAnyObjectByType<RewardView>();
            Assert.AreSame(reward, screens.Current, "the reward draft should be open");
            reward.Tile(0).Face.SetPremium(true);
            yield return Capture(dir, "m59_reward_premium");

            // The integer scale check: the title and the Lobby HUD at 720p and 1440p.
            foreach (var (w, h, tag) in new[] { (1280, 720, "720"), (2560, 1440, "1440") })
            {
                director.RestartRun(3);
                RenderOverlaysToTexture(w, h);
                TitleView.Open(screens);
                yield return null;
                yield return Capture(dir, $"m59_scale_title_{tag}");
                screens.Hide();
                yield return null;
                yield return Capture(dir, $"m59_scale_lobby_{tag}");
            }
            Debug.Log($"M5.9 final extras written to {dir}");
        }

        /// <summary>
        /// M5.9 checkpoint 6a (docs/specs/m5.9-step7-ship.md, part 1): the victory page and the guest-book defeat page,
        /// each with every relic and the longest path, as m59_c6a_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureM59Checkpoint6a()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();

            void ClearRooms(int count)
            {
                for (int room = 0; room < count; room++)
                {
                    director.ChooseDoor(0);
                    if (director.State == RunDirectorState.Fighting)
                    {
                        director.DebugDefeatAllEnemies();
                        if (director.State == RunDirectorState.Reward) director.FinishReward();
                    }
                    else director.LeaveUtility();
                }
            }

            director.RestartRun(3);
            foreach (RelicId relic in System.Enum.GetValues(typeof(RelicId))) director.Run.AddRelic(relic);
            director.Run.AddCurrency(37);
            ClearRooms(RunState.BossRoom);
            Assert.AreEqual(RunDirectorState.Victory, director.State);
            yield return Capture(dir, "m59_c6a_1_victory");

            director.RestartRun(3);
            RetroSettings.Store.SetInt(GuestBook.AttemptsKey, 6);
            foreach (RelicId relic in System.Enum.GetValues(typeof(RelicId))) director.Run.AddRelic(relic);
            ClearRooms(RunState.BossRoom - 1);
            director.ChooseDoor(0);
            var lethal = new AttackPayload(12345, Team.Enemy, 999, false, true, Time.frameCount, CardShape.Strike, Element.Physical);
            director.Player.GetComponent<CombatantStatus>().TakeHit(lethal);
            Assert.AreEqual(RunDirectorState.Defeat, director.State);
            yield return Capture(dir, "m59_c6a_2_defeat_guest_book");

            director.RestartRun(3);
            director.ChooseDoor(0);
            director.Player.GetComponent<CombatantStatus>().TakeHit(lethal);
            yield return Capture(dir, "m59_c6a_3_defeat_first_room");
            Debug.Log($"M5.9 checkpoint 6a screenshots written to {dir}");
        }

        /// <summary>Freezes the world, lets the views lay out for two frames, then saves the camera's texture.</summary>
        /// <summary>
        /// The Deadlock ring with its controls hint, then the title's How to Play page (which lists the Deadlock), as
        /// deadlock_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureDeadlock()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();
            var deadlock = DeadlockController.Current;
            deadlock.EnemyRollOverride = (DeadlockGrade.Miss, false);

            var playerCombat = director.Player.GetComponent<CombatActionController>();
            var foe = new GameObject("CaptureFoe");
            foe.transform.position = director.Player.transform.position + Vector3.forward * 2.2f;
            var status = foe.AddComponent<CombatantStatus>();
            status.Team = Team.Enemy;
            var enemy = foe.AddComponent<CombatActionController>();
            enemy.Spawn(new AttackPayload(status.OwnerId, Team.Enemy, 5, false, false, 1, CardShape.Strike,
                Element.Physical), Vector3.back);
            playerCombat.Spawn(new AttackPayload(playerCombat.Status.OwnerId, Team.Player, 5, false, false, 2,
                CardShape.Strike, Element.Physical), Vector3.forward);
            float until = Time.realtimeSinceStartup + 2f;
            while (!deadlock.IsActive && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(deadlock.IsActive, "the tie started a Deadlock");
            yield return null; // let the view draw
            yield return Capture(dir, "deadlock_1_ring");
            Object.Destroy(foe);
            float done = Time.realtimeSinceStartup + 3f;
            while (deadlock.IsActive && Time.realtimeSinceStartup < done) yield return null;

            // The title's How to Play page, whose controls list the Deadlock.
            var screens = Object.FindAnyObjectByType<RunScreens>();
            TitleView.Open(screens);
            screens.HandleKey(TitleView.HowToPlayIndex);
            RenderOverlaysToTexture(); // the title canvas is new
            yield return null;
            yield return Capture(dir, "deadlock_2_title_controls");
            Debug.Log($"Deadlock screenshots written to {dir}");
        }

        /// <summary>
        /// M5.9 checkpoint 3 (docs/specs/m5.9-ui-brand.md): the command deck with its selection moved, How to Play's
        /// controls page, the last Credits page, Options with a locked row, and the whole intro (motion off), as
        /// m59_c3_*.png. <see cref="CaptureFrontEnd"/> shoots the screens as they open.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureM59Checkpoint3()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            DisplayMode.Override = true;
            bool motion = UiMotion.Enabled;
            try
            {
                var screens = Object.FindAnyObjectByType<RunScreens>();
                RenderOverlaysToTexture();
                string dir = ScreensDir();
                TitleView.Open(screens);
                screens.HandleNavigate(+1);
                screens.HandleNavigate(+1);
                yield return null;
                yield return Capture(dir, "m59_c3_1_title_moved");
                screens.HandleKey(TitleView.HowToPlayIndex);
                screens.HandleAdjust(+1);
                yield return null;
                yield return Capture(dir, "m59_c3_2_controls");
                screens.HandleBack();
                screens.HandleKey(TitleView.CreditsIndex);
                var credits = (CreditsView)screens.Current;
                credits.ShowPage(credits.PageCount - 1);
                yield return null;
                yield return Capture(dir, "m59_c3_3_credits_last");
                screens.HandleBack();
                screens.HandleKey(TitleView.OptionsIndex);
                screens.HandleNavigate(+1);
                screens.HandleNavigate(+1);
                screens.HandleNavigate(+1);
                yield return null;
                yield return Capture(dir, "m59_c3_4_options_volume");
                screens.HandleBack();
                UiMotion.Enabled = false;
                screens.HandleKey(TitleView.StartIndex);
                yield return null;
                yield return Capture(dir, "m59_c3_5_intro_full");
                Debug.Log($"M5.9 checkpoint 3 screenshots written to {dir}");
            }
            finally
            {
                UiMotion.Enabled = motion;
                DisplayMode.Override = null;
            }
        }

        /// <summary>
        /// M5.9 checkpoint 4 (docs/specs/m5.9-ui-brand.md, "Card faces"): Full faces for every element, Heal, the Blank,
        /// Premium (foil at rest, motion off) and a burned card; the Map Card families (each on its room's fog swatch); and the same cards at Hand, Parry
        /// and Chip size, as m59_c4_*.png. <see cref="CaptureM3RunScreens"/> shoots the faces on the real screens.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureM59Checkpoint4()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            bool motion = UiMotion.Enabled;
            var made = new System.Collections.Generic.List<Object>();
            try
            {
                UiMotion.Enabled = false;
                var screens = Object.FindAnyObjectByType<RunScreens>();
                screens.Hide();
                RenderOverlaysToTexture();
                string dir = ScreensDir();

                CardData Card(string name, int value, Element element, CardShape shape, int number, bool zero = false,
                    bool heal = false, bool premium = false, Rarity rarity = Rarity.Common)
                {
                    var c = CardData.Create("c4_" + name, value, shape, element, zero, heal, premium, name, rarity, number);
                    made.Add(c);
                    return c;
                }
                var cards = new[]
                {
                    Card("Umbrella 5", 5, Element.Physical, CardShape.Strike, 4),
                    Card("Matchbook 7", 7, Element.Fire, CardShape.Throw, 23, rarity: Rarity.Uncommon),
                    Card("Ice Pop 4", 4, Element.Ice, CardShape.Arcana, 9),
                    Card("Jumper Cables 3", 3, Element.Lightning, CardShape.Throw, 16),
                    Card("Leaf Blower 8", 8, Element.Wind, CardShape.Strike, 31, rarity: Rarity.Rare),
                    Card("First Aid Kit 5", 5, Element.Physical, CardShape.Strike, 27, heal: true, rarity: Rarity.Uncommon),
                    Card("Blank", 1, Element.Physical, CardShape.Strike, 33, zero: true, rarity: Rarity.Rare),
                    Card("Roman Candle 8", 8, Element.Fire, CardShape.Throw, 30, premium: true, rarity: Rarity.Rare),
                    Card("Box Fan 4", 4, Element.Wind, CardShape.Strike, 19),
                };

                // 1) Full faces: two rows; the last is burned.
                var sheet = C4Sheet(screens, "C4Full", made);
                for (int i = 0; i < cards.Length; i++)
                {
                    int row = i < 5 ? 0 : 1, col = i < 5 ? i : i - 5, count = row == 0 ? 5 : 4;
                    var face = C4Face(sheet, i, CardFaceView.FaceSize.Full, col, count, row == 0 ? 174f : -288f, 357f);
                    face.ShowCard(cards[i], i == 1 ? 1 : 0);
                    face.Hotkey.text = $"[{i + 1}]";
                    if (i == cards.Length - 1) face.SetBurned(true);
                }
                yield return Capture(dir, "m59_c4_1_cards_full");
                Object.Destroy(sheet.gameObject);

                // 2) Map Cards: every family, Intensity / Quality in the corner, the place on the swatch.
                sheet = C4Sheet(screens, "C4Map", made);
                var maps = new[]
                {
                    new MapCard(MapCardKind.Vanguard, 3), new MapCard(MapCardKind.Hexfire, 5),
                    new MapCard(MapCardKind.KindledGround, 2, buffElement: Element.Lightning),
                    new MapCard(MapCardKind.BountyWind, 4), new MapCard(MapCardKind.Shop, 3),
                    new MapCard(MapCardKind.Forge, 6), new MapCard(MapCardKind.Rest, 2),
                    new MapCard(MapCardKind.EliteTrial, 5, EliteTrial.Counterpuncher), new MapCard(MapCardKind.Boss, 6),
                };
                for (int i = 0; i < maps.Length; i++)
                {
                    int row = i < 5 ? 0 : 1, col = i < 5 ? i : i - 5, count = row == 0 ? 5 : 4;
                    var face = C4Face(sheet, i, CardFaceView.FaceSize.Full, col, count, row == 0 ? 174f : -288f, 357f);
                    var map = maps[i];
                    face.SetFrame(DoorChoiceView.FamilyColor(map.Family));
                    face.Value.text = map.Number.ToString();
                    face.Label.text = RunUiText.NumberLabel(map);
                    face.Title.text = RunUiText.MapCardTitle(map);
                    face.Rules.text = RunUiText.MapCardBlurb(map);
                    face.Footer.text = RunUiText.TierLine(map);
                    face.Hotkey.text = $"[{col + 1}]";
                    face.SetPlace(RoomPalette.For(map.Kind).Fog);
                }
                yield return Capture(dir, "m59_c4_2_map_cards");
                Object.Destroy(sheet.gameObject);

                // 3) Hand, Parry and Chip faces of the same cards (Blank in the Parry slot).
                sheet = C4Sheet(screens, "C4Small", made);
                for (int i = 0; i < cards.Length; i++)
                {
                    var hand = C4Face(sheet, i, CardFaceView.FaceSize.Hand, i, cards.Length, 180f, 180f);
                    hand.ShowCard(cards[i]);
                    hand.Hotkey.text = (i % 3 + 1).ToString();
                    if (i == cards.Length - 1) hand.SetBurned(true);
                    var chip = C4Face(sheet, 100 + i, CardFaceView.FaceSize.Chip, i, cards.Length, -60f, 180f);
                    chip.ShowCard(cards[i]);
                    if (i == cards.Length - 1) chip.SetBurned(true);
                }
                var parry = C4Face(sheet, 200, CardFaceView.FaceSize.Parry, 0, 1, -270f, 0f);
                parry.ShowCard(cards[6]);
                parry.Hotkey.text = "0";
                yield return Capture(dir, "m59_c4_3_hand_parry_chip");
                Debug.Log($"M5.9 checkpoint 4 screenshots written to {dir}");
            }
            finally
            {
                UiMotion.Enabled = motion;
                foreach (var o in made) if (o != null) Object.Destroy(o);
            }
        }

        /// <summary>A felt backdrop over the whole screen, on the run's canvas, for a checkpoint-4 sheet.</summary>
        private static RectTransform C4Sheet(RunScreens screens, string name, System.Collections.Generic.List<Object> made)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UiImage));
            var rt = (RectTransform)go.transform;
            rt.SetParent(screens.Canvas.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            go.GetComponent<UiImage>().color = UiPalette.Felt;
            rt.SetAsLastSibling();
            made.Add(go);
            return rt;
        }

        /// <summary>Face <paramref name="col"/> of a centred row of <paramref name="count"/>, <paramref name="pitch"/> apart.</summary>
        private static CardFaceView C4Face(RectTransform sheet, int index, CardFaceView.FaceSize size, int col, int count,
            float y, float pitch)
        {
            float x = (col - (count - 1) / 2f) * pitch;
            return CardFaceView.Create(sheet, $"Face{index}", size, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, y));
        }

        /// <summary>
        /// The M5.7 front-end (docs/specs/m5.7-front-end.md): the title, its How to Play, Options and Credits pages, and
        /// the intro, the pause menu and the two endings, as m57_*.png. Options shows retro off (this fixture turns it off)
        /// and the window override's Fullscreen.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureFrontEnd()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            DisplayMode.Override = true;
            try
            {
                var screens = Object.FindAnyObjectByType<RunScreens>();
                RenderOverlaysToTexture();
                string dir = ScreensDir();
                TitleView.Open(screens);
                yield return null;
                yield return Capture(dir, "m57_1_title");
                string[] pages = { "m57_2_how_to_play", "m57_3_options", "m57_4_credits" };
                int[] keys = { TitleView.HowToPlayIndex, TitleView.OptionsIndex, TitleView.CreditsIndex };
                for (int i = 0; i < pages.Length; i++)
                {
                    screens.HandleKey(keys[i]);
                    yield return null;
                    yield return Capture(dir, pages[i]);
                    screens.HandleBack();
                }
                screens.HandleKey(TitleView.StartIndex); // the intro
                yield return null;
                yield return Capture(dir, "m57_5_intro");
                screens.HandleConfirm(); // close the intro
                yield return null;
                Assert.IsTrue(screens.TryPause(), "Esc pauses while walking to the first door");
                yield return null;
                yield return Capture(dir, "m57_6_pause");
                screens.HandleKey(PauseView.ReturnToTitleIndex);
                yield return null;
                yield return Capture(dir, "m57_7_pause_confirm");
                screens.HandleKey(PauseView.ConfirmNoIndex);
                ((PauseView)screens.Current).Resume();

                // The endings: the victory outro, then a defeat with a guest book that already has six marks.
                var director = Object.FindAnyObjectByType<RunDirector>();
                RetroSettings.Store.SetInt(GuestBook.AttemptsKey, 6); // the fixture's memory store
                director.DebugEnterRoom(new MapCard(MapCardKind.Boss, RunState.BossIntensity));
                director.DebugDefeatAllEnemies();
                yield return null;
                yield return Capture(dir, "m57_8_victory");
                director.DebugEnterRoom(new MapCard(MapCardKind.Vanguard, 1)); // deals a fresh run first
                director.Player.GetComponent<CombatantStatus>().TakeHit(new AttackPayload(12345, Team.Enemy, 999, false,
                    true, Time.frameCount, CardShape.Strike, Element.Physical));
                yield return null;
                yield return Capture(dir, "m57_9_defeat");
                Debug.Log($"Front-end screenshots written to {dir}");
            }
            finally
            {
                DisplayMode.Override = null;
            }
        }

        /// <summary>
        /// Heal rework (docs/specs/heal-rework.md): the green "+3" Mend card in the hand, the channel ring mid-fill and
        /// the green heal number, as heal_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureHeal()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();
            director.RestartRun(5);
            director.ChooseDoor(0); // room 1 is always a fight
            Assert.AreEqual(RunDirectorState.Fighting, director.State);
            foreach (var e in director.Enemies) e.Target = null; // hold their AI still
            // Well out of swing reach: a dummy already in range keeps swinging even without a target.
            RunTestHelpers.Place(director.Player, director.Enemies[0].transform.position + new Vector3(0f, 0f, -8f));
            float settle = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < settle) yield return null;

            var player = director.Player.GetComponent<CombatantStatus>();
            int hitsTaken = 0;
            player.HitTaken += (d, dir2) => hitsTaken++;
            var cycle = director.Player.GetComponent<DeckRuntimeManager>().Cycle;
            player.SetHp(40);
            // Cycle non-heal cards out until Mend is in the hand.
            int healSlot = -1;
            for (int guard = 0; guard < 12 && healSlot < 0; guard++)
            {
                for (int i = 0; i < DeckCycle.HandSize; i++)
                    if (cycle.Hand[i] != null && cycle.Hand[i].IsHeal) healSlot = i;
                if (healSlot >= 0) break;
                for (int i = 0; i < DeckCycle.HandSize; i++)
                    if (cycle.Hand[i] != null && cycle.TryPlay(i, out _)) break;
            }
            Assert.GreaterOrEqual(healSlot, 0, "Mend never reached the hand.");
            yield return Capture(dir, "heal_1_hand_card");

            var channel = director.Player.HealChannel;
            int healed = -1;
            channel.Completed += a => healed = a;
            Assert.IsTrue(director.Player.Execute(CombatCommand.PlaySlot1 + healSlot));
            Assert.IsTrue(channel.IsChannelling);
            // Frame-driven, not wall-clock: batchmode frames are long, so a real-time wait can overshoot the 0.5 s channel.
            while (channel.IsChannelling && channel.Progress01 < 0.4f) yield return null;
            Assert.IsTrue(channel.IsChannelling, "the channel ended before the mid-fill shot");
            yield return Capture(dir, "heal_2_channel_ring");

            while (channel.IsChannelling) yield return null;
            Assert.AreEqual(0, hitsTaken, "nothing hit the player during the shot");
            Assert.AreEqual(9, healed, "Mend 3 heals 9");
            Assert.AreEqual(49, player.Hp);
            float pop = Time.realtimeSinceStartup + 0.1f;
            while (Time.realtimeSinceStartup < pop) yield return null;
            yield return Capture(dir, "heal_3_heal_number");
            Debug.Log($"Heal screenshots written to {dir}");
        }

        /// <summary>
        /// Enemy variants (docs/specs/enemy-variants.md): door blurbs with a wave line, a High Hexfire room with Casters
        /// and Brutes winding up (telegraph above the tall Caster), Rushers in a Mid Vanguard room and the wave-2 rings,
        /// as variants_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureVariants()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            var screens = Object.FindAnyObjectByType<RunScreens>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();

            // 1) A door offer that includes a wave room (3-line blurb).
            bool found = false;
            for (int seed = 1; seed < 200 && !found; seed++)
            {
                director.RestartRun(seed);
                for (int room = 1; room <= 5 && !found; room++)
                {
                    foreach (var card in director.Run.CurrentOffer)
                        if (card.IsCombat && EnemyVariantRules.WaveTwoCount(card) > 0) found = true;
                    if (found) break;
                    director.ChooseDoor(0);
                    if (director.State == RunDirectorState.Fighting) { director.DebugDefeatAllEnemies(); director.FinishReward(); }
                    else director.LeaveUtility();
                }
            }
            Assert.IsTrue(found, "No offer with a wave room.");
            screens.Show(Object.FindAnyObjectByType<DoorChoiceView>());
            yield return Capture(dir, "variants_1_door_blurbs");
            screens.Hide();

            // 2) High Hexfire: Casters and Brutes, all winding up so the overhead telegraph shows.
            RunTestHelpers.EnterRoom(director, c => c.Kind == MapCardKind.Hexfire && RoomIntensity.Band(c.Number) == IntensityBand.High);
            yield return null; // Start() runs first, then the forced wind-up sticks
            foreach (var e in director.Enemies) { e.Target = null; e.ForceTelegraph(); }
            RunTestHelpers.Place(director.Player, FrontOf(director.Enemies));
            float settle = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < settle) yield return null;
            yield return Capture(dir, "variants_2_hexfire_casters");

            // 3) Mid Vanguard: Rushers next to Brutes.
            RunTestHelpers.EnterRoom(director, c => c.Kind == MapCardKind.Vanguard && RoomIntensity.Band(c.Number) != IntensityBand.Low);
            yield return null;
            foreach (var e in director.Enemies) e.Target = null;
            RunTestHelpers.Place(director.Player, FrontOf(director.Enemies));
            settle = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < settle) yield return null;
            yield return Capture(dir, "variants_3_vanguard_rushers");

            // 4) Wave 1 down: the wave-2 rings mid-delay.
            var lethal = new AttackPayload(director.Player.GetComponent<CombatantStatus>().OwnerId, Team.Player, 999,
                false, true, Time.frameCount, CardShape.Strike, Element.Physical);
            foreach (var e in director.Enemies)
                for (int hit = 0; hit < 10 && e != null && !e.Status.IsDead; hit++) e.Status.TakeHit(lethal);
            Assert.IsTrue(director.IsWaveIncoming);
            Time.timeScale = 1f;
            float ringWait = Time.realtimeSinceStartup + 0.5f;
            while (Time.realtimeSinceStartup < ringWait && director.IsWaveIncoming) yield return null;
            yield return Capture(dir, "variants_4_wave_rings");
            Debug.Log($"Variant screenshots written to {dir}");
        }

        /// <summary>The F1 debug menu (docs/specs/debug-menu.md): one shot per tab over a live fight, as debug_*.png.</summary>
        [UnityTest]
        public IEnumerator CaptureDebugMenu()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            var menu = DeckArpg.UI.DebugMenu.Instance;
            Assert.IsNotNull(menu, "The debug menu should create itself on play.");
            director.RestartRun(5);
            director.DebugEnterRoom(new MapCard(MapCardKind.Hexfire, 7));
            foreach (var e in director.Enemies) e.Target = null; // hold their AI still
            RunTestHelpers.Place(director.Player, FrontOf(director.Enemies));
            menu.FindTargets();
            menu.Open(); // before the canvas switch below, so the menu's canvas is active and gets moved too
            RenderOverlaysToTexture();
            string dir = ScreensDir();
            var menuCanvas = menu.GetComponentInChildren<Canvas>(true);
            // RenderOverlaysToTexture spaces canvases by sorting order (0.01 per step); at order 100 that lands behind
            // the near plane. Put the menu just in front of every other canvas instead.
            menuCanvas.planeDistance = cam.nearClipPlane + 0.02f;
            try
            {
                float settle = Time.realtimeSinceStartup + 1.5f;
                while (Time.realtimeSinceStartup < settle) yield return null;
                foreach (DeckArpg.UI.DebugTab tab in System.Enum.GetValues(typeof(DeckArpg.UI.DebugTab)))
                {
                    menu.SelectTab(tab);
                    yield return Capture(dir, $"debug_{(int)tab + 1}_{tab.ToString().ToLowerInvariant()}");
                }
            }
            finally
            {
                // The menu outlives this scene: put its canvas back on the overlay before the camera goes away.
                menu.SelectTab(DeckArpg.UI.DebugTab.Run);
                menu.Close();
                menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                menuCanvas.worldCamera = null;
            }
            Debug.Log($"Debug menu screenshots written to {dir}");
        }

        /// <summary>Elite rework (docs/specs/elite-rework.md): the Elite as usual, then Overextended (gold tint).</summary>
        [UnityTest]
        public IEnumerator CaptureEliteOpening()
        {
            yield return SceneManager.LoadSceneAsync(RunSceneName);
            yield return null;
            var director = Object.FindAnyObjectByType<RunDirector>();
            RenderOverlaysToTexture();
            string dir = ScreensDir();

            director.DebugEnterRoom(new MapCard(MapCardKind.EliteTrial, 5, EliteTrial.Hexer));
            var elite = director.Enemies[0];
            elite.Target = null; // stands still for the photo
            RunTestHelpers.Place(director.Player, elite.transform.position + new Vector3(0f, 0f, -3.5f));
            yield return null;
            yield return null;
            yield return Capture(dir, "elite_1_normal");

            elite.GetComponent<EliteOpening>().Open(30f);
            yield return Capture(dir, "elite_2_overextended");
            Debug.Log($"Elite screenshots written to {dir}");
        }

        /// <summary>A spot just in front of the enemies' centre, so the follow camera frames the whole group.</summary>
        private static Vector3 FrontOf(System.Collections.Generic.IReadOnlyList<TrainingDummyEnemy> enemies)
        {
            var c = Vector3.zero;
            foreach (var e in enemies) c += e.transform.position;
            c /= Mathf.Max(1, enemies.Count);
            return new Vector3(c.x, 0f, c.z - 1.5f);
        }

        // --- M5.9 checkpoint 1 (docs/specs/m5.9-ui-brand.md): fonts, palette and a panel / slip / button mock. ---

        /// <summary>The characters the game prints (ASCII plus the symbols found in its strings), for the font sheet.</summary>
        private const string M59Charset =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz 0123456789\n" +
            "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~ ·   missing (sprites later): → ⋮ ○ ● × ◀ ▶";

        /// <summary>
        /// Checkpoint 1 of M5.9: both pixel fonts at every <see cref="UiType"/> size with the game's character set, the
        /// palette swatches with their contrast pairs, and an in-engine panel / slip / button mock at 1920x1080 and
        /// 1280x720 (the integer scale), as m59_c1_*.png. Built on an empty scene with <see cref="PixelCanvasScaler"/>;
        /// the frames are plain images until the UI atlas lands in step 2.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureM59Checkpoint1()
        {
            var skin = UiSkin.Active;
            Assert.IsNotNull(skin, "UiSkin missing from Resources.");
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.CreateScene("M59_Checkpoint1");
            SceneManager.SetActiveScene(scene);
            var camGo = new GameObject("M59Camera");
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UiPalette.Felt;
            rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            string dir = ScreensDir();

            var root = M59Canvas();
            M59FontSheet(root, skin.DisplayFont, "SILKSCREEN (display, 8 px grid)", UiType.DisplaySizes, UiType.DisplayNativePx, skin);
            yield return Capture(dir, "m59_c1_1_fonts_display");
            Object.Destroy(root.gameObject);

            root = M59Canvas();
            M59FontSheet(root, skin.BodyFont, "PIXEL OPERATOR (body, 16 px grid)", UiType.BodySizes, UiType.BodyNativePx, skin);
            yield return Capture(dir, "m59_c1_2_fonts_body");
            Object.Destroy(root.gameObject);

            root = M59Canvas();
            M59Palette(root, skin);
            yield return Capture(dir, "m59_c1_3_palette");
            Object.Destroy(root.gameObject);

            root = M59Canvas();
            M59Mock(root, skin);
            yield return Capture(dir, "m59_c1_4_mock_1080p");
            Object.Destroy(root.gameObject);

            cam.targetTexture = null;
            rt.Release();
            rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            root = M59Canvas();
            M59Mock(root, skin);
            yield return Capture(dir, "m59_c1_5_mock_720p");
            Debug.Log($"M5.9 checkpoint 1 screenshots written to {dir}");
            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        /// <summary>A camera-space canvas on the capture camera, scaled by the integer pixel grid.</summary>
        private RectTransform M59Canvas()
        {
            var go = new GameObject("M59Canvas", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.5f;
            canvas.pixelPerfect = true;
            go.AddComponent<PixelCanvasScaler>();
            // The 1920x1080 reference layout, centred: the space left at odd sizes stays empty around it.
            var rootRt = new GameObject("Layout", typeof(RectTransform)).GetComponent<RectTransform>();
            rootRt.SetParent(go.transform, false);
            rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.sizeDelta = new Vector2(1920f, 1080f);
            return rootRt;
        }

        private static RectTransform M59Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); // top-left, y grows down
            r.anchoredPosition = PixelGrid.Snap(new Vector2(x, -y));
            r.sizeDelta = PixelGrid.Snap(new Vector2(w, h));
            return r;
        }

        private static UiImage M59Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = M59Rect(parent, name, x, y, w, h).gameObject.AddComponent<UiImage>();
            image.color = color;
            return image;
        }

        /// <summary>Text with a hard 1-UI-px felt drop shadow when <paramref name="shadow"/> (felt or the world behind).</summary>
        private static UiText M59Text(Transform parent, string text, Font font, int size, Color color, float x, float y,
            float w, float h, TextAnchor anchor = TextAnchor.UpperLeft, bool shadow = false)
        {
            var t = M59Rect(parent, "Text", x, y, w, h).gameObject.AddComponent<UiText>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.text = text;
            t.lineSpacing = 1f;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (shadow)
            {
                var s = t.gameObject.AddComponent<UnityEngine.UI.Shadow>();
                s.effectColor = UiPalette.Felt;
                s.effectDistance = new Vector2(PixelGrid.RefUnitsPerUiPixel, -PixelGrid.RefUnitsPerUiPixel);
            }
            return t;
        }

        private static void M59FontSheet(Transform root, Font font, string title, int[] sizes, int native, UiSkin skin)
        {
            M59Text(root, title, skin.DisplayFont, UiType.Heading, UiPalette.Gold, 48, 30, 1824, 100);
            float y = 120f;
            foreach (int size in sizes)
            {
                int n = size / (PixelGrid.RefUnitsPerUiPixel * native);
                M59Text(root, $"{size} ref  ·  n = {n}  ·  1 font px = {n} UI px", skin.BodyFont, UiType.Body,
                    UiPalette.MutedOnFelt, 48, y, 1824, 60);
                y += 60f;
                var sample = M59Text(root, M59Charset + "\nTHE WORLD THAT ONCE STOOD  ·  Sleight 7 + 3 + 9 = 19  ·  Floor 1, Room 3/6",
                    font, size, UiPalette.Ivory, 48, y, 1824, 400, shadow: true);
                y += sample.preferredHeight + 24f;
            }
        }

        private static void M59Palette(Transform root, UiSkin skin)
        {
            M59Text(root, "PALETTE", skin.DisplayFont, UiType.Heading, UiPalette.Gold, 48, 30, 900, 60);
            (string name, Color color)[] tokens =
            {
                ("Felt", UiPalette.Felt), ("FeltRaised", UiPalette.FeltRaised), ("FeltLine", UiPalette.FeltLine),
                ("Ivory", UiPalette.Ivory), ("IvoryShade", UiPalette.IvoryShade), ("Ink", UiPalette.Ink),
                ("Gold", UiPalette.Gold), ("GoldLight", UiPalette.GoldLight), ("CardBack", UiPalette.CardBack),
                ("Clubs", UiPalette.Clubs), ("Oxblood", UiPalette.Oxblood), ("MutedOnFelt", UiPalette.MutedOnFelt),
                ("Blank", UiPalette.Blank), ("Common", UiPalette.RarityCommon), ("Uncommon", UiPalette.RarityUncommon),
                ("Rare", UiPalette.RarityRare), ("Family Red", UiPalette.FamilyRed), ("Family Green", UiPalette.FamilyGreen),
                ("Family Blue", UiPalette.FamilyBlue),
            };
            for (int i = 0; i < tokens.Length; i++)
            {
                float x = 48 + (i % 7) * 264, y = 114 + (i / 7) * 180;
                M59Box(root, tokens[i].name, x - 3, y - 3, 246, 66, UiPalette.Ink);
                M59Box(root, tokens[i].name, x, y, 240, 60, tokens[i].color);
                M59Text(root, $"{tokens[i].name}\n#{ColorUtility.ToHtmlStringRGB(tokens[i].color)}", skin.BodyFont,
                    UiType.Body, UiPalette.Ivory, x, y + 66, 252, 108);
            }
            M59Text(root, "TEXT ON PLATE (contrast)", skin.DisplayFont, UiType.Heading, UiPalette.Gold, 48, 660, 900, 60);
            for (int i = 0; i < UiPalette.Pairings.Length; i++)
            {
                var p = UiPalette.Pairings[i];
                float x = 48 + (i % 4) * 462, y = 735 + (i / 4) * 63;
                M59Box(root, p.Name, x, y, 450, 57, p.Plate);
                M59Text(root, $"{p.Name.Split(' ')[0]} {UiPalette.ContrastRatio(p.Text, p.Plate):0.0}:1", skin.BodyFont,
                    UiType.Body, p.Text, x + 12, y, 432, 57, TextAnchor.MiddleLeft);
            }
        }

        private static void M59Mock(Transform root, UiSkin skin)
        {
            Font display = skin.DisplayFont, body = skin.BodyFont;
            // A felt window: 1-px ink edge, felt, a 1-px gold hairline inset one pixel, a gold pip in each corner.
            float px = 3f, x = 540, y = 180, w = 840, h = 660;
            M59Box(root, "Edge", x, y, w, h, UiPalette.Ink);
            M59Box(root, "Felt", x + px, y + px, w - 2 * px, h - 2 * px, UiPalette.Felt);
            M59Box(root, "GoldTop", x + 2 * px, y + 2 * px, w - 4 * px, px, UiPalette.Gold);
            M59Box(root, "GoldBottom", x + 2 * px, y + h - 3 * px, w - 4 * px, px, UiPalette.Gold);
            M59Box(root, "GoldLeft", x + 2 * px, y + 2 * px, px, h - 4 * px, UiPalette.Gold);
            M59Box(root, "GoldRight", x + w - 3 * px, y + 2 * px, px, h - 4 * px, UiPalette.Gold);
            foreach (var (cx, cy) in new[] { (x + 4 * px, y + 4 * px), (x + w - 6 * px, y + 4 * px),
                         (x + 4 * px, y + h - 6 * px), (x + w - 6 * px, y + h - 6 * px) })
                M59Box(root, "Pip", cx, cy, 2 * px, 2 * px, UiPalette.Gold);

            // The header tab: The House's card back.
            M59Box(root, "TabEdge", x + 48, y - 27, 306, 60, UiPalette.Ink);
            M59Box(root, "Tab", x + 51, y - 24, 300, 54, UiPalette.CardBack);
            M59Text(root, "PAUSE", display, UiType.Heading, UiPalette.GoldLight, x + 51, y - 24, 300, 54, TextAnchor.MiddleCenter);

            // Command slips: the selected one is ivory with ink text, the others raised felt with ivory text.
            string[] items = { "RESUME", "OPTIONS", "HOW TO PLAY", "RETURN TO TITLE" };
            for (int i = 0; i < items.Length; i++)
            {
                bool selected = i == 0;
                float sy = y + 72 + i * 84, sx = x + 84 + (selected ? 2 * px : 0f);
                M59Box(root, "SlipEdge", sx - px, sy - px, 600 + 2 * px, 66 + 2 * px, UiPalette.Ink);
                M59Box(root, "Slip", sx, sy, 600, 66, selected ? UiPalette.Ivory : UiPalette.WithAlpha(UiPalette.FeltRaised, UiPalette.PlateAlpha));
                if (selected) M59Box(root, "Bevel", sx, sy + 66 - px, 600, px, UiPalette.IvoryShade);
                M59Box(root, "Chip", sx + 9, sy + 9, 48, 48, UiPalette.CardBack);
                M59Text(root, (i + 1).ToString(), display, UiType.Heading, UiPalette.Ivory, sx + 9, sy + 9, 48, 48, TextAnchor.MiddleCenter);
                M59Text(root, items[i], display, UiType.Heading, selected ? UiPalette.Ink : UiPalette.Ivory, sx + 78, sy, 510, 66,
                    TextAnchor.MiddleLeft, shadow: !selected);
                if (selected) // the cursor: a gold pip (the Clubs sprite comes with the atlas)
                    M59Box(root, "Cursor", sx - 45, sy + 21, 24, 24, UiPalette.Gold);
            }

            // An ivory page with body text, and a confirm button.
            M59Box(root, "PageEdge", x + 84 - px, y + 417 - px, 672 + 2 * px, 162 + 2 * px, UiPalette.Ink);
            M59Box(root, "Page", x + 84, y + 417, 672, 162, UiPalette.Ivory);
            M59Text(root, "Single play fires a card and draws the next. Stock three cards for a Sleight.", body,
                UiType.Body, UiPalette.Ink, x + 102, y + 417, 642, 162, TextAnchor.MiddleLeft);
            M59Box(root, "ButtonEdge", x + 84 - px, y + 597 - px, 300 + 2 * px, 51 + 2 * px, UiPalette.Ink);
            M59Box(root, "Button", x + 84, y + 597, 300, 51, UiPalette.Clubs);
            M59Text(root, "CONFIRM", display, UiType.Heading, UiPalette.Ivory, x + 84, y + 597, 300, 51, TextAnchor.MiddleCenter, shadow: true);
            M59Text(root, "Esc  back", body, UiType.Body, UiPalette.MutedOnFelt,
                x + 408, y + 597, 420, 51, TextAnchor.MiddleLeft);
        }

        private IEnumerator Capture(string dir, string name)
        {
            Time.timeScale = 0f;
            MoveOverlaysToCamera();
            Canvas.ForceUpdateCanvases();
            yield return null;
            yield return null;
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
