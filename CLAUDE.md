# The World That Once Stood (Unity deck-builder ARPG)

A Unity game that mixes action RPG gameplay with deck-building elements.
Class final project, scoped as a **vertical slice**. Full design: `docs/design/game-design-doc.md`
(read the relevant section before implementing a system).

## Design summary (source of truth: the design doc)
Real-time roguelike ARPG with a card-clash combat core (mechanics inspired by KH: Chain of
Memories; run structure like Slay the Spire). Original assets/names only - no IP from references.
On-screen names follow the story canon; code keeps the old identifiers (glossary in `docs/design/story.md`).

- **Hand:** 3-card active hand + reserved `0`-Parry slot. Single play fires a card and draws next.
- **Sleights:** stock 3 cards -> auto-fire, value = sum. Slot 1 = delivery (element-derived; Physical
  keeps shape), Slot 2 = element/status (Fire/Ice/Lightning/Physical/Wind), Slot 3 = multiplier `1 + v*0.1`.
  Slot-1 card is burned for the room.
- **Clashes:** higher value breaks lower (stun + posture dmg); equal = Deadlock minigame (push tie goes to the player);
  `0` breaks anything only if played *second* (`activationTick` strictly greater; tie = bounce),
  and deletes the enemy card from its current cycle.
- **Active Reload:** each reload rolls a 0.8-1.6 s timing bar with a sweet-spot centre at 40-85%;
  sweet spot = instant reload + speed boost.
- **Safeguards (must hold):** Floor of 3 (deck <= 3 -> Sleights don't burn); always-available
  `Value 1` poke + i-frame dash; Overdraw (code: Overburn) Reload (10% HP restores burned cards);
  `0` is a flag (`isZeroBreaker`), never integer math - clamp all values to `[1, 9]`;
  hand heals channel 0.5 s and can be interrupted; Sleight heals fire on the fire frame; multi-hit Sleights resolve per hit;
  local hitbox clashes for mobs, global HUD clash only for Boss/Elite Sleights;
  boss has a visible 15-card deck - milling it to 0 causes a 4 s stagger.
- **Macro loop:** choose 1 of 3 Map Cards per door (Red = combat mods, Green = room buffs,
  Blue = shop/forge/rest). Rewards: currency + 1-of-3 card draft (skippable) + Map Card.
  Elites/Bosses drop passive Relics.

## Technical rules (from design doc section 5)
- `CardData` is a read-only `ScriptableObject` - **never mutate it at runtime**.
- Per-run state lives in `RuntimeCardInstance` (plain C#); `GetEffectiveValue()` does the clamp.
- `DeckRuntimeManager` owns DrawQueue / ActiveHand[3] / DiscardPile / BurnedPile.
- Each hitbox/projectile carries an immutable `AttackPayload` snapshot taken at spawn.
- `CombatActionController` registers hitboxes/VFX; `CancelActiveAction()` on Card Break.
- Hit-stop uses `WaitForSecondsRealtime`; inputs go through a 0.2 s buffer.

## Commands
Unity **6000.3.24f1** (6.3 LTS), URP 3D, Input System only (legacy input disabled).
Close the Editor before batchmode runs (a project can only be open once).
- Open: Unity Hub -> Add -> select the repo root. First import takes several minutes (shaders).
- EditMode tests:
  `"/c/Program Files/Unity/Hub/Editor/6000.3.24f1/Editor/Unity.exe" -batchmode -nographics -projectPath "$(pwd -W)" -runTests -testPlatform EditMode -testResults "$(pwd -W)/TestResults/editmode.xml" -logFile "$(pwd -W)/TestResults/editmode.log"`
- PlayMode tests: same command with `-testPlatform PlayMode` (and `playmode.*` file names).
- Result: exit code 0 = all passed; summary in the `<test-run ...>` line of the XML.
- Lint: none yet; compile errors show as `error CS` lines in the log.
- Debug menu: press **F1** (or backquote) in Play mode, or in a Development build. It has tabs for Run (force any room,
  clear, skip wave/boss), Player (god mode, HP, relics, cards), Enemies (spawn variants, freeze AI, statuses), Time
  (slow-mo/pause via `HitStop.SetBaseTimeScale`, juice toggles) and Info (room/run timers). Add a test hook for a new
  feature as one `DebugCommand` row in `UI/Debug/DebugCommands.cs`. Tests can force a room with
  `RunDirector.DebugEnterRoom(new MapCard(...))` instead of seed-hunting.

## Architecture
- `Assets/_Project/` - all our code/content (keeps it apart from template/third-party assets).
  - `Scripts/Core` (`DeckArpg.Core`) - data + rules, no scene deps: `CardData`, `RuntimeCardInstance`,
    `AttackPayload`, clash/Sleight math. References nothing of ours.
  - `Scripts/Gameplay` (`DeckArpg.Gameplay`) - MonoBehaviours: player, `DeckRuntimeManager`,
    `CombatActionController`, enemies, boss, rooms. Refs Core, Input System, Cinemachine.
  - `Scripts/UI` (`DeckArpg.UI`) - hand HUD, Active Reload bar, reward/map-card screens. Refs Core, Gameplay, uGUI/TMP.
  - `Scripts/Editor` (`DeckArpg.Editor`) - editor-only tools (card authoring, debug windows).
  - `Tests/EditMode`, `Tests/PlayMode` - NUnit test assemblies (`DeckArpg.Tests.*`).
  - Add content folders (`Prefabs/`, `ScriptableObjects/Cards/`, `Art/`, `Audio/`, `Scenes/`) when the
    first asset goes in - git does not track empty folders and Unity churns their `.meta` files.
- Dependency direction: Core <- Gameplay <- UI. Never reference upward. Namespace = assembly name.
- Commit `Assets/`, `Packages/`, `ProjectSettings/` and every `.meta`; `Library/`, `Logs/`, `UserSettings/` are ignored.
- `docs/specs/` - feature specs written with /spec
- `docs/notes/CURRENT.md` - running notes for the task in progress (/handoff)

## How work runs here
- Before any non-trivial change, write the contract in `docs/notes/CURRENT.md`: goal,
  constraints, `done_when` (as commands). Bugs go through `/fix`, except obvious
  one-line fixes. Features start with `/spec`, which only the user can run: ask them to
  run it.
- You are done when every `done_when` line has evidence from a command you ran this
  session. "Should work" is not evidence.
- Keep `CURRENT.md` updated with `tried:` (approach -> EXPECTED vs SAW) and `never:` lines;
  a fresh session reads it instead of the old chat.
- The Stop hook re-runs the check when you try to finish. If it reports STALL, BUDGET or
  that the check could not run, stop changing code and report to the user as it says.

## Pace and reporting
- Test only what you changed while you work. The Stop hook does the full EditMode run at the end, so
  don't also run it yourself unless a `done_when` line or a skill needs it. Don't re-run
  passing tests or benchmark unless asked.
- The hook skips PlayMode tests. Run the relevant ones once when you change scenes, rooms or
  runtime behavior.
- When you report, say what you ran, the result, and what you couldn't check. For visual
  work, look at a screenshot first.
- Long runs: give a 1-2 sentence plan, then go. Update at each major part, change of plan
  or slow step.
- Demos and visuals: one critique by a fresh subagent, one round of fixes, then stop.
- After writing code, end with a short plain-English overview: what was built, how it
  works, and the key concepts, so the user can learn from it.

## Definition of done
1. The change does what was asked, including edge cases (empty input, errors).
2. Tests added or updated for changed behavior.
3. The Stop hook's check passes. Report its result; if it couldn't run, say so.
4. No unrelated changes in the diff.

## Compaction
When compacting, always keep: the current goal, the list of files modified, the
test command and its latest result, and any failed approaches to avoid.

## Blender work
- Goal: a game-ready model that matches the reference and looks right in Unity, inside the spec's
  triangle budget.
- The Blender skills live in `../_skill-library/blender/`, not `.claude/skills/`. Read
  `blender-director/SKILL.md` there first, then only the specialists the task needs.
- Get the style target approved before the first blockout. For characters, start from a licensed
  base model and reshape it (see "How Nico was made" in `ArtSource/README.md`).
- Compare viewport screenshots with the reference as you go, and fix proportions and clipping
  before UVs. The live MCP tool list is authoritative, not the tool names in the skills' docs.
- Keep hair natural unless I ask for heavy stylization.

## Lessons learned
- In a URP **player build**, `GameObject.CreatePrimitive` gets the built-in Standard material and renders magenta
  (the Editor hides it). Runtime visuals go through `FxShapes.CreateVisual`, which uses DS Lit. Smoke-test the exe.
- Batchmode builds re-serialize `Assets/Settings/*.asset` (URP churn): `git checkout -- Assets/Settings` afterwards.
- `Time.timeScale` is global: anything that freezes it must share one owner/saved scale across
  instances, or a second freezer saves `0` as "previous" and locks the game. Restore it in `OnDisable`.
- Wrap batchmode test runs in `timeout` so a hang fails fast. PlayMode test-writing gotchas live in
  `.claude/rules/unity-playmode-tests.md` (loads when working under `Tests/PlayMode`).
- Batchmode has no window, so Screen Space - Overlay HUDs can't be screenshotted. `HudScreenshotCapture`
  (`[Explicit]`) renders the main camera into a RenderTexture with the canvases switched to Screen Space -
  Camera. Run it alone without `-nographics` (`-testFilter DeckArpg.Tests.PlayMode.HudScreenshotCapture`)
  and inspect `TestResults/screens/`. Views that convert screen points must pass the canvas camera for
  camera-space canvases (null only for overlay).
- The DS look (`docs/specs/m5.2-ds-lookdev.md`): `RetroLook` is the only writer of the pipeline asset's
  `renderScale` and restores it on disable (a leaked value would be saved into `PC_RPAsset`; `ProjectSetupTests`
  guards it). URP's Point upscale only runs with camera post-processing on, otherwise it is silently bilinear.
  Automatic fog stripping drops fog variants the built scenes don't use, so stripping is Custom (keep linear).
  `HudScreenshotCapture` forces retro off (the HUD is moved into the camera); `LookDevCapture` shoots the world.
- Saved settings go through `RetroSettings.Store`: tests that flip a setting install a `MemorySettingsStore` and
  restore the old store, so batchmode runs never touch the user's real PlayerPrefs.
- Headless (`-nographics`) PlayMode can't create RenderTextures once frames run, and
  `ShaderUtil.GetSRPBatcherCompatibilityCode` reports "Not initialized" for every shader in batchmode.
- Character art (M5.3): import armatures with `bakeAxisConversion` **off**. On, a Blender character faces -Z.
  `BodyTint` multiplies colours, which can't show over a texture (a white flash changes nothing), so DS Lit has
  `_TintMix` for painted bodies. Pipeline steps are in `ArtSource/README.md`.
- An imported rigged FBX's bones start in the pose it was exported in, not at rest. Anything that needs the rest pose
  (attaching an accessory, art tests) reads `SkinnedMeshRenderer.sharedMesh.bindposes`.
- Blender MCP: Blender Lab's own "MCP" extension also listens on port 9876, and the mcp-for-blender server then
  hangs on connect. Keep that extension disabled.
- Hand-made characters (M5.4b Nico, nine rounds): six rounds of code-built geometry and procedural paint were
  rejected; a licensed base model, reshaped and repainted, passed first time. Get the style target before the first
  blockout, and after a hard rejection change the method, not the numbers. The full list of what failed, with the refit
  and paint recipe, is "How Nico was made" in `ArtSource/README.md`.
- The `BASE` rig's arms rest in an A-pose: aim arm poses by direction (`build_nico._arm`), never by a one-axis elbow
  bend. Render every key pose on the final mesh before calling clips done.
