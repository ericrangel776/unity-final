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

## Milestones
1. Core clash prototype (movement/dash, card data, hand HUD, clash resolver)
2. Sleights + Active Reload (burning, Floor of 3)
3. Map Card loop + relics (6-room floor, 4 room types, reward UI, 6 relics)
4. Boss AI + juice (15-card boss deck, telegraphs, hit-stop, VFX/SFX)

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

## Definition of done
1. The change does what was asked, including edge cases (empty input, errors).
2. Tests added or updated for changed behavior.
3. The test and lint commands listed under Commands pass - show the output.
4. No unrelated changes in the diff.

## Compaction
When compacting, always keep: the current goal, the list of files modified, the
test command and its latest result, and any failed approaches to avoid.

## Blender 3D Modeling Rules
These are non-negotiable for any Blender work.
- **Zero-exception skill usage:** ALWAYS route Blender modeling tasks through the skills in `.claude/skills/`. Start
  with `blender-director`, then the relevant specialists (e.g. `character-artist`, `sculpting`, `anime-style`,
  `uv-workflow`, `unity-export`). NEVER fall back to a default 3D modeling approach or one-shot ad-hoc code generation.
  The shared docs the skills cite live in `.claude/skills/references/`.
- **Sculpting-first workflow:** sculpt and shape models through the skills' workflow. Do not generate crude
  primitive-based models through raw code.
- **Reference-driven modeling:** before building, use the reference images or mood boards I provide, or search online
  for visual references when I ask for something specific. For complex subjects such as human characters, consider
  starting from a free base mesh / library model (check its license) and sculpting it into the target design instead
  of building from scratch.
- **Iterative screenshot comparison loop:** never one-shot a model. Capture viewport screenshots periodically (the
  connected server's `look` tool; the skills' docs name ahujasid's tools, but the live MCP tool list is authoritative)
  and compare them directly against the references, especially for non-standard aesthetics or complex forms. Check
  proportions, alignment and mesh clipping, and fix them before moving on to UV mapping or final polish.
- **Hair guardrail:** do not over-shape or over-sculpt hair into unnatural forms. Keep hair natural and restrained
  unless I explicitly ask for heavy stylization.
- **Game-ready constraints:** when a game project or target engine is involved (this repo is Unity), ask for or
  strictly follow the target triangle budget (e.g. the budget in the feature spec), include proper UV mapping, and
  follow the matching engine export skill (`unity-export`).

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
