# CURRENT: M5.5 Floor-1 environment

## Goal
Implement `docs/specs/m5.5-environment.md` on branch `feat/m5.5-environment` (off main `d3a624f`): per-place room
dressing, look only (no collider/spawn/door/camera change). Ships as a 0.1.x patch. M5.6 notes:
`archive/2026-12-10-m5.6-vfx-restyle.md`.

## Step 1 (2026-12-10): spec drafted
- Today: `GreyboxArenaBuilder` bakes one 24 x 24 m floor + four 2 m walls into M1_Arena/M3_Run; `RoomAtmosphere`
  only changes fog + clear colour per `RoomPalette`. Only `ArtSource/environment/prop_chest.blend` exists.
- Open decisions asked of the user: kit scope, art source, style target, layout (decor only?), places in scope, door.
- Spec not committed yet (waiting on approval).
- Decisions (2026-12-10): shared kit + props; CC0 kits reworked; decor only; Claude finds references. Assumed all ten places
  and per-place door. Spec committed.

## Step 2 (2026-12-10): style target (checkpoint 1)
- Researcher web search was thin (PS1/marketplace, unseen). itch.io and MobyGames block the browser with a Cloudflare
  human check; Sketchfab "DS style" = ripped game models (unusable); khwiki galleries have almost no DS room shots.
- User named: KH Re:coded, Metroid Prime Hunters, KH 358/2 Days, Dragon Quest IX, Pokemon HG/SS or B/W, Phantom Hourglass.
- Bing Images works. Board = search grids + the PixelArt EA01 Metro demo (Sketchfab, paid, reference only):
  `TestResults/m5.5_cp1/reference_board.png`. Noise in the grids: KH2 (PS2), Pokemon fan remakes, DQ VI.
- Waiting on the user's verdict on the board and the style summary.
- Checkpoint 1 approved ("Approve, find kits"); style summary in the spec.

## Step 3 (2026-12-10): kit candidates (checkpoint 2)
- All Kenney, CC0 1.0 per each page (kenney.nl/assets/<slug>): A retro-urban-kit (120, pixel textures), B
  retro-textures-liminal (100 textures, interiors), C furniture-kit (140, flat colour), D mini-arcade (flat colour),
  E retro-fantasy-kit (pixel stone/wood), F city-kit-commercial (clean exteriors; not a fit).
- Contact sheet `TestResults/m5.5_cp2/kit_candidates.png`. Nothing downloaded yet (needs the user's OK per file).
- Recommended: B (walls/floors) + A (shared kit pieces, rooftop/platform props) as the base; C + D as prop shapes,
  repainted with pixel textures; E only for Belfry stone.
- Checkpoint 2 picks (user): A B C D E. Downloaded 2026-12-10 with the user's OK (sizes matched: urban 2161463, liminal
  983233, furniture 5130729, arcade 1317439, fantasy 2024232) to scratchpad `kenney/zips`, unpacked per kit in
  `kenney/unpacked/<kit>`. Each License.txt = CC0 1.0 (Kenney; credit optional).
- Gotcha: kenney.nl signed download links (from `/download-link/<hex("assets/<slug>")>`, ~10 min expiry) return 403 to
  plain curl; they work with a browser User-Agent + Referer.
- Textures: A, B, E are 64 px tiles (B also 64x128 doors); D = one 512 px flat colormap; C = flat material colours (no
  PNG): C and D need a pixel repaint and muted palette.
- Piece proposal per place: `TestResults/m5.5_cp2/kit_pieces.png`. Nothing copied into ArtSource yet (waits on it).
- Checkpoint 2 approved ("Approve pieces"); pieces + licences copied to ArtSource/environment/kenney/ and committed.

## Step 4 (2026-12-10): shared kit - production brief (blender-director)
- Type: modular environment kit (static). Target: Unity URP, DS Lit, point-sampled. Style: DS low-poly, pixel tiles.
- Budget: 20-200 tris/piece (Kenney pieces are 2-44), 64 px tiles at 32 px/m. Export: FBX via unity-export
  (`ArtSource/tools/export_fbx.py`), pivot at floor, inner face. Animation: none.
- Skills: environment-artist (kit layout), uv-workflow/texture-workflow (tile swap), unity-export, qa-review.
- Source file `ArtSource/environment/kit_shared.blend` (COL_Kenney_Source = the 8 FBX pieces as imported).
- Findings: Kenney retro-urban wall-a is a solid 1x1x1 m block (sides `wall_lines`, cap `concrete`), wall-a-low
  1x0.5x1, column 0.25 wide, wall-c-flat = 2-tri bar plane, fence 1x0.5x0.07, beam 0.25x0.25x1.
- Plan: uniform x2 (2x2x2 m segments, 12 per 24 m side); inner face on the collider's inner face (+-11.5 m), extra depth
  outward; per-place look = swap the side/cap textures (Liminal B / Urban A tiles), not a tint. Test corner first:
  Rush Hour Platform (concrete wall + platform tile floor) from the game camera (pitch 50, FOV 30, 22 m).
- Test ring built in kit_shared.blend (COL_Test_Platform): `SM_Wall_Seg` = wall-a with the FBX rot/0.01 scale baked,
  x2, origin at the bottom centre of the inner face; 48 instances, inner face at 11.5 m; floor 24 m, UV 12x12 (urban
  tiles.png x tile green); walls Liminal wall_concrete_dirt, cap urban concrete x0.55. All textures Closest.
- Game camera in Blender: Unity Euler(50,45,0), 22 m, FOV 30 vertical -> fwd (sin45 cos50, cos45 cos50, -sin50).
  Render 480x270 EEVEE, nearest x2: `TestResults/m5.5_cp3/platform_test.png`. Needed a no-shadow fill sun (DS Lit's
  ambient); the world colour alone (fog #2F2F38) leaves shaded faces black.
- Findings: the light concrete cap is a large near-white strip (palette rule 2) -> darker cap per place; the outer
  corner has a 1.5 m gap (needs wall-a-corner); 2 m walls read low but the play area is unchanged.
- User: keep visual walls 2 m. Kit scene "Kit" in kit_shared.blend (COL_Kit): SM_Wall_Seg 12 tris 2x2x2, SM_Wall_Corner
  12 tris 1.5x1.5x2 (origin inner corner; corners at (12,12),(-13.5,12),(-13.5,-13.5),(12,-13.5)), SM_Wall_Door 36,
  SM_Wall_Column 28, SM_Floor 2 (24 m, UV 12x12). Shared mats MAT_Kit_Side/Cap/Metal/Door/Floor (swap per place).
- Gotcha: `mesh.materials.clear()` + append resets every face to slot 0 (the preview ring lost its cap); assign slots
  by index instead. Preview `TestResults/m5.5_cp3/platform_test2.png` (dark cap, closed corners).
- Exported: `export_fbx.py` -> Art/Models/Environment/kit_shared.fbx + Art/Textures/Environment/MAT_Kit_*.png;
  BindAll -> Art/Materials/Environment (DS Lit). EditMode 1423/1423, 0 error CS. Committed.
- Step 5 TODO: `ArtImportRules.IsStaticModel` doesn't cover Models/Environment yet (imports with animation on).

## Step 5 (2026-12-10): RoomSet + RoomDressing (IN PROGRESS, nothing compiled or committed yet)
- Kit meshes renamed in kit_shared.blend (mesh data = object names) and kit_shared.fbx re-exported (uncommitted).
- Written, NOT compiled/tested: `Gameplay/RoomSet.cs` (Resources asset, Active/Override/ForceNone, LookFor,
  MaterialsFor by MAT_Kit_* slot name), `Gameplay/RoomDressing.cs` (plain class owned by RoomAtmosphere: floor
  "KitFloor" + 48 segs + 4 corners placed from mesh bounds; hides greybox Floor/Walls renderers only; Discard =
  SetActive(false)+Destroy), `RoomAtmosphere` edits (Dressing property, Apply(palette.Place), OnDestroy Clear),
  `ArtImportRules` (EnvironmentRoot static, version 10), `Editor/RoomSetBuilder.cs` (menu DeckArpg/Art/Build Room Set;
  only the Rush Hour Platform recipe), `Tests/PlayMode/EnvironmentLayoutTests.cs`.
- Next: compile + EditMode, run `-executeMethod DeckArpg.Editor.RoomSetBuilder.BuildMenu` (then
  `git checkout -- Assets/Settings`), PlayMode `-testFilter DeckArpg.Tests.PlayMode.EnvironmentLayoutTests`, then full
  suites; add EditMode tests (MaterialsFor, FileSafe, import rules, kit tris/texture budget); capture the platform in
  Unity (LookDevCapture); commit.
- Risk to watch: Layout() snapshot includes enemy colliders; if spawns differ between two RestartRun(5) calls, compare
  only arena/door/camera instead.
- Step 5 DONE and committed. EditMode 1437/1437, PlayMode 780 passed / 0 failed / 32 skipped (explicit).
  Layout snapshot compares static colliders + door + camera angle/FOV only (player/enemy capsules and the follow-camera
  position drift with frame timing). Capture `LookDevCapture.CaptureEnvironment` -> env_vanguard_{greybox,dressed}_*;
  copies in TestResults/m5.5_cp3/. Next: step 6 (per-place looks + props, Lobby first; checkpoint 4 after two places).

## Step 6 (2026-12-10): per-place dressing, first two places (checkpoint 4)
- Method: props on the 2 m-deep wall-top ledge (y=2), far north (+Z) and east (+X) runs only; near runs empty (they sit
  between camera and player). Blender -> Unity = (-x, z, -y): north ledge = Blender y -13.5..-11.5 (turn 180 for
  -Y-facing furniture), east = Blender x -13.5..-11.5 (+90). Urban bench faces +Y (turn 0 / -90).
- `ArtSource/tools/build_env_textures.py`: tiles ramped onto the place palette (brightness keeps pixel detail) and a
  128 px 4x4 swatch palette per place. Outputs in `ArtSource/environment/tiles/`. Recipes read tiles from
  `ArtSource/environment/` (`RoomSetBuilder.TileRoot`), props from `Art/Models/Environment/Props/<place>_props.fbx`.
- Lobby: `props_lobby.blend` (furniture GLBs x2, one atlas material MAT_Lobby_Props, 15 objects 1348 tris).
  Platform: `props_platform.blend` (urban pieces x2, pillars 4 m; MAT_Platform_Metal/Planks/Concrete; 19 objects 1140).
- Gotchas: Kenney furniture FBX are ASCII (Blender can't import) -> GLBs copied in. `materials.clear()` reset bench
  slats to slot 0 again (fixed from the source mesh). `fbx_common.copy_texture` assumed one-level model folders (fixed).
- Tests: EditMode 1438/1438, PlayMode 781 passed / 0 failed / 33 skipped. Sheet `TestResults/m5.5_cp4/checkpoint4.png`.
- Open: props only show when the player is in the north/east half (follow camera); sodium-lamp glow (DS Unlit) not done;
  Lobby brass bell missing (no kit piece); platform edge stripe / timetable not done.

## Step 6b/7 (2026-12-10): every place + solid obstacles (user: "Make props and unique terrain for each type of world",
## "like they affect the terrain and are tangiable to the gameworld"; answers: solid obstacles, fixed per place, keep ledge)
- Spec "Decor only" reversed: section "Obstacles" in the spec. Committed `8b27c06` was before this.
- Data: `ArtSource/environment/places.json` (all ten places: terrain ramps, prop ramps, arcade colormap muting, swatches,
  props with at/y/face/scale/obstacle). Shared reader `ArtSource/tools/env_places.py` (no Pillow, Blender imports it).
  `build_env_textures.py` now reads it (53 tiles). New `build_place_props.py -- <key>|all` (headless Blender) imports
  the Kenney pieces, swaps materials per place, names OB_*/DC_*, checks layout rules (lane |x|<4.5, gaps closed or
  >= 2.5 m between touching-blocks, <= 2.2 m, decor on far ledge/flat/on an obstacle), saves blend, exports FBX.
- Gameplay: `ArenaObstacle` (box from mesh bounds + marker), `ObstacleSteering` (sphere cast toward target, slide along
  face, side remembered per enemy until the way is clear; first version flip-flopped head-on and stalled 6.4 m away),
  `TrainingDummyEnemy` steers in approach/advance/retreat, `AttackHitbox` cancels travelling hitboxes on obstacles,
  `RoomDressing` adds the boxes + `Obstacles` list. F1 > Run > "Room dressing + obstacles" toggle.
- RoomSetBuilder: `Ramped(place, key)` recipes for 9 places (Platform keeps its checkpoint 3 tiles). "Room set: 10".
- Tests: EditMode `ObstacleSteeringTests`; PlayMode `ArenaObstacleCoverTests`, `ArenaObstacleRunTests`; ledge test
  rewritten as `TheBuiltSetsProps_AreSolidObstacles_OrDecorOutOfTheWay`; props budget 1500 -> 6000 tris per place.
- Capture: `CaptureEnvironment` shoots all ten places (opening, middle, north lane). Sheets `TestResults/m5.5_cp5/`.
  Fantasy columns were sticks -> scale [4,4,2] obstacles / [3,3,2.5] decor.
- Gotcha: `DebugMenuTests.EveryAvailableCommand_RunsWithoutErrors` runs each row; the new dressing toggle left
  `RoomSet.ForceNone = true` for the next fixture (EnvironmentLayoutTests' first test NRE'd). Reset in its ResetDebugState.
- Results before the fix: EditMode 1444/1444; PlayMode 786 passed / 1 failed (that leak) / 33 skipped.

## Step 8 (2026-12-10): credits, build, smoke, PR (checkpoint 5 approved: "Approve, go to step 8")
- Kenney credits: README.md Credits, ArtSource/README Credits + a "Rooms (M5.5)" pipeline section,
  `FrontEndText.CreditsText` + `FrontEndPanelsTests.Credits_NameTheEnvironmentKits_TheirAuthor_AndTheirSource`.
  Credits page capture (`m57_4_credits.png`): four paragraphs fit.
- Release build exit 0 (103 MB, 0 errors); smoke: title over the dressed Lobby, 0/14400 magenta, Player.log clean.
  `TestResults/m5.5_smoke.png`. The release exe can't reach other rooms (no debug menu): user playtest covers them.
- Tests: EditMode 1444/1444, PlayMode 787/0/33 (before credits); FrontEndPanelsTests + CaptureFrontEnd 26/26 after.
