# Spec: in-game canon rename (*The World That Once Stood*)

Status: **ready to implement** (decisions from the 2026-12-03 interview). Branch: `feat/canon-rename` off `main`.
Source of the names: `docs/design/story.md` > "Naming pass" and "Card names". This spec adds the names the naming
pass left open, and the user approved them in the same interview.

## Goal
Every name the player sees in the build changes to the story canon: the game title, cards, rooms, relics, the boss,
the shop item, the currency (**Pips**) and Overburn (**Overdraw**). This is a **display-text-only** rename. Enums,
classes, card ids, `.asset` file names and GUIDs keep their old names, and a glossary in `story.md` maps one to the
other, so the change is cheap, reviewable and has no asset churn.

## Out of scope
- Renaming C# identifiers: `MapCardKind`, `EliteTrial`, `RelicId`, `EnemyVariant` members, `OverburnRules`,
  `CounterpuncherTrial`, `VitalDraught*`, `Currency` fields and so on. The `DeckArpg` namespaces and companyName also
  stay.
- Renaming card ids, `.asset` files or `RunContent` lists (for example, `cleave_9` stays `cleave_9`).
- Dev-facing text: the debug menu (F1) labels, `RunTimingLog` output, GameObject names built from enum `ToString()`
  (`RunDirector.cs:314`), Inspector tooltips and code comments. These may keep old names.
- Mechanic names that stay by decision: Sleight, Deadlock, Momentum, Card Break, Active Reload, Parry (the action and
  the `Q` prompt), Premium, element names, and delivery labels such as "Frost Blast" and "Gust"
  (`RunUiText.DeliveryName`).
- New UI: enemy nameplates, flavour lines, the title intro and outro text ("Text the game needs" in `story.md`), card
  faces (`m5-tcg-dna.md`) and Lobby/guest-book content.
- Room-noun polish beyond the names. "Leave without using the Forge?" becomes "the Copy Shop", but no new copy is
  written.
- `docs/specs/*` and the body of `docs/design/game-design-doc.md` (history). Only a pointer line is added to the GDD.
- Rebuilding the zip, the version bump, tagging and the release. `Builds/README.txt` is gitignored: update it at the
  next rebuild (listed under Follow-ups).

## The name table (all on-screen text)

### Game, boss, rooms, trials, shop, currency, mechanic
| Where it shows | Old | New |
|---|---|---|
| Title screen `TitleView.GameTitle` | DECK-BUILDER ARPG | THE WORLD THAT ONCE STOOD |
| `ProjectSettings.asset` productName | Deck-Builder ARPG | The World That Once Stood |
| `ReleaseBuilder.ExeName` | DeckBuilderARPG.exe | TheWorldThatOnceStood.exe |
| Boss HUD `BossHudView.BossName` | THE WARDEN | BELFRY |
| `RunUiText.MapCardName(Boss)` | The Warden | Belfry |
| `MapCardName(Vanguard)` | Vanguard | Rush Hour Platform |
| `MapCardName(Hexfire)` | Hexfire | Static Arcade |
| `MapCardName(KindledGround)` | Kindled Ground | Summer Rooftop |
| `MapCardName(BountyWind)` | Bounty Wind | Lost & Found |
| `MapCardName(Shop)` | Wayfarer's Stall | VEND-O |
| `MapCardName(Forge)` | Ember Forge | The Copy Shop |
| `MapCardName(Rest)` | Still Waters | The Laundromat |
| `MapCardName(EliteTrial)` | Elite Trial | Elite Trial (unchanged; see the trial names below) |
| New `RunUiText.EliteTrialName(Veiled)` | (enum name "Veiled") | Face Down |
| `EliteTrialName(Counterpuncher)` | (enum name) | Blank Hand |
| `EliteTrialName(Hexer)` | (enum name) | House Edge |
| Room nouns (`RoomNoun`) | the Shop / the Forge / the rest | VEND-O / the Copy Shop / the Laundromat |
| Shop item (button, label, prompt) | Vital Draught / Draught | Second Wind |
| Currency (HUD, reward, shop, run end, blurbs) | Currency / currency | Pips / pips |
| Reload mechanic (HUD, reload bar, title controls, relic text) | Overburn / OVERBURN / overburn | Overdraw / OVERDRAW / overdraw |
| Room blurbs `RunUiText.cs:88,90` | Rushers / Casters | Bleeds / Ghostings |

### Relics (`RunUiText.RelicName` / `RelicShortName`)
| RelicId | Full name | HUD short name |
|---|---|---|
| ShatteredHourglass | Cracked Stopwatch | Stopwatch |
| AshenSigil | Lucky Lighter | Lighter |
| IronWillIdol | Gold Star Sticker | Gold Star |
| TemperedCoil | Wind-Up Key | Key |
| CinderLantern | Night Light | Night Light |
| GildedQuill | Gel Pen | Gel Pen |
| HeartwoodSeed | Grandma's Quilt | Quilt |

Relic descriptions only swap "Overburn" for "Overdraw". The effects are unchanged.

### Cards (`StarterContentBuilder.cs` displayName only; the value suffix stays, e.g. "Baseball Bat 4")
| Builder / id prefix | Old display | New display |
|---|---|---|
| Starter `strike_*` | Strike N | Umbrella N |
| `ember_*` (starter + draft) | Ember N | **Matchbook** N (not "Lighter": that word belongs to the relic) |
| `frost_*` | Frost N | Ice Pop N |
| `mend_*` | Mend N | First Aid Kit N |
| `parry_0` | Parry | Trash Can Lid |
| `cleave_*` | Cleave N | Baseball Bat N |
| `spark_*` | Spark N | Jumper Cables N |
| `volt_burst_4` | Volt Arc 4 | Plasma Ball 4 |
| `gust_*` | Gust N | Box Fan N |
| `cinder_nova_6` | Cinder Bolt 6 | Bottle Rocket 6 |
| `rime_lance_6` | Rime Burst 6 | Snow Globe 6 |
| `thunderhead_9` | Thunderhead 9 | Bug Zapper 9 |
| `inferno_8` | Inferno 8 | Roman Candle 8 |
| `tempest_8` | Tempest 8 | Leaf Blower 8 |
| `null_ward_0` | Null Ward | Blank |
| `dummy_slam_*` | Slam N | Skateboard N |
| `enemy_counter_0` | Counter | Mousetrap |
| `caster_bolt_*` | Bolt N | Hot Coal N |
| `caster_shard_*` | Shard N | Yo-Yo N |
| `hex_bolt_3` / `hex_flare_6` / `hex_spark_5` / `hex_arc_7` / `hex_frost_4` | Hex Bolt / Hex Flare / Hex Spark / Hex Arc / Hex Frost | Static Coal / Static Flare / Static Shock / Static Arc / Static Frost |
| `rusher_jab_*` | Jab N | Smudge N |
| `brute_*` (Elite deck) | Brute N | Ink Blot N |
| `warden_*` values 4-5 | Warden N | Gear N |
| `warden_*` values 6-7 | Warden N | Clock Hand N |
| `warden_*` values 8-9 | Warden N | Bell N (the heavies: canon "chimes before heavy attacks") |

## Design

### Files to change
- `Assets/_Project/Scripts/Editor/StarterContentBuilder.cs`: the displayName arguments only (the card table above).
  `BuildBossDeck` picks the name from the value with a small private helper
  `static string BossCardName(int value) => value <= 5 ? "Gear" : value <= 7 ? "Clock Hand" : "Bell";`. Ids, values,
  shapes and elements are untouched. Update the summary comments that name cards (for example "Strike 2-7, Ember").
- `Assets/_Project/ScriptableObjects/Cards/*.asset`: regenerated by running the builder. Only the `displayName:`
  lines change (`SyncAuthoredFields`). No new files, no GUID changes.
- `Assets/_Project/Scripts/UI/RunUiText.cs`:
  - `MapCardName`, `RelicName`, `RelicShortName`, `RelicDescription` (Overburn -> Overdraw), the room blurbs
    (Rushers/Casters, "Currency +N%"), `WaveLine`, `RemoveCardText`, `ShopHealLabel`, `ShopDraughtLabel`, `NeedMore`
    and any other "currency" text.
  - Add `public static string EliteTrialName(EliteTrial trial)` (`None` -> `""`), and use it in the Elite blurb
    (line 106 now prints the enum: `One elite: {card.Trial}.` -> `One elite: {EliteTrialName(card.Trial)}.`).
- Elite trial name in the door tile and room header: `DoorChoiceView.cs:72` and the combat-room header (wherever
  `MapCardName` is shown for the current room). When `card.Kind == EliteTrial`, show `Elite Trial: Face Down`. Do it
  through one helper `RunUiText.MapCardTitle(MapCard card)` that returns `MapCardName(kind)` plus
  `": " + EliteTrialName(trial)` for Elites, and switch the title call sites (`DoorChoiceView`,
  `UtilityView.cs:135`, `PathSummary` at `RunUiText.cs:149` if it has the `MapCard`) to it.
- `Assets/_Project/Scripts/UI/BossHudView.cs:18`: `BossName = "BELFRY"`.
- `Assets/_Project/Scripts/UI/TitleView.cs`: `GameTitle` and the controls line ("Shift + R   Overdraw reload: pay HP
  to get burned cards back").
- `Assets/_Project/Scripts/UI/HandHudView.cs:132,191-192`: overburn -> overdraw (keep the existing case).
- `Assets/_Project/Scripts/UI/ReloadBarView.cs:139`: "OVERBURN" -> "OVERDRAW".
- `Assets/_Project/Scripts/UI/ShopView.cs`: lines 35 (RoomNoun "VEND-O"), 39 (prompt "Heal / Second Wind: click"), 40,
  49 (button label "Second Wind"; keep the GameObject name "VitalDraught"), 92 (`"{price} pips"`), and the messages at
  141-143.
- `Assets/_Project/Scripts/UI/ForgeView.cs:21` RoomNoun "the Copy Shop", and line 30 "Forge spent." -> "Copy Shop
  spent.". `RestView.cs:14` RoomNoun "the Laundromat", and `RestView.cs:60` currency -> pips.
- `Assets/_Project/Scripts/UI/RewardView.cs:91,113`, `RunEndView.cs:63`, `RunHudStripView.cs:96` (`$"Pips {n}"`),
  `UtilityView.cs:136`: currency -> pips.
- `Assets/_Project/Scripts/Editor/ReleaseBuilder.cs:17`: `ExeName = "TheWorldThatOnceStood.exe"`.
- `ProjectSettings/ProjectSettings.asset`: `productName: The World That Once Stood`. Change it through the Editor
  (Player Settings) or by editing the one line. Nothing else in the file should change.
- Gameplay world-space popups: grep `Scripts/Gameplay` for user-visible strings with any old name (the audit in
  step 1). None were found in research, but confirm.

### Tests to update (text assertions only; never weaken them, swap the expected string)
`RunUiTextTests.cs` (65, 127, 140, 145, 159, 289-290, 296, 299, 391, 395), `RunScreensTests.cs` (134, 146, 149),
`BlueRoomViewTests.cs` (53, 90, 109, 310, 324, 331), `RewardViewTests.cs:52`, `M2HudTests.cs` (299, 317, 330).
Line numbers are from research and may be slightly off: run the suites and fix what fails. Tests that build
`CardData.Create(..., displayName: "Spark 4")` in memory are independent of the canon and stay. Tests that assert enum
or GameObject names (`RunLoopTests.cs:422,554`, `RunTimingLogTests.cs`, `DebugMenuTests.cs:159,161`) must **not**
change, because those strings are dev-facing.

### New guard test: `Assets/_Project/Tests/EditMode/CanonNamesTests.cs`
(`DeckArpg.Tests.EditMode`; it uses `UnityEditor` like `RunContentTests`.)
- `AllCardDisplayNames_UseCanonNames`: load `RunContent.asset` and collect every card from every list (starter,
  draft, dummy, hexfire, elite, boss, caster, rusher, counter). Strip a trailing ` <digit>` and assert that each base
  name is in an allowed set (the "New display" column). This catches any card the builder pass missed.
- `BossDeck_NamesFollowValue`: Gear for 4-5, Clock Hand for 6-7, Bell for 8-9.
- `VisibleNames_ContainNoOldNames`: for every `MapCardKind`, `EliteTrial` (not None) and `RelicId`, call
  `MapCardName`, `EliteTrialName`, `RelicName`, `RelicShortName` and `RelicDescription`. Also check
  `TitleView.GameTitle` and `BossHudView.BossName`. Assert that none contains (ignoring case) any of: Warden,
  Vanguard, Hexfire, Kindled, Bounty, Wayfarer, Ember Forge, Still Waters, Hourglass, Sigil, Idol, Coil, Lantern,
  Quill, Heartwood, Overburn, Draught, Deck-Builder, Veiled, Counterpuncher, Hexer.
- `EliteTrialName_MapsCanon`: Veiled -> Face Down, Counterpuncher -> Blank Hand, Hexer -> House Edge, None -> "".
- `ProductName_IsCanonTitle`: `PlayerSettings.productName == "The World That Once Stood"`.

### Docs
- `docs/design/story.md`:
  - Mark the naming pass **applied** (with the date).
  - Add the extra card names from this spec (Umbrella, Matchbook, Smudge, Ink Blot, Gear/Clock Hand/Bell) to the
    card table, with a note that "Lighter" became "Matchbook" to avoid the relic clash.
  - Add a **Glossary: code identifier -> on-screen name** section, because the code keeps the old identifiers. It
    covers the enums, the card id prefixes and the Overburn/Currency/VitalDraught identifiers.
- `README.md`: the title heading, the controls row ("Overdraw reload"), the line-138 mention, and any other on-screen
  names it quotes, so it matches the game. Code identifiers in backticks stay.
- `CLAUDE.md`: the heading ("# The World That Once Stood (Unity deck-builder ARPG)") and one line under "Design
  summary": "On-screen names follow the story canon; code keeps the old identifiers (glossary in
  `docs/design/story.md`)." Keep "Overburn Reload" in the summary only if it is marked as the identifier: write
  "Overdraw (code: Overburn) Reload".
- `docs/design/game-design-doc.md`: add one pointer line under the title: "On-screen names were renamed to the story
  canon (2026-12); see the glossary in `docs/design/story.md`."

## Edge cases
| Case | Intended behavior |
|---|---|
| An existing card asset whose displayName already matches | `SyncAuthoredFields` returns early, so the asset is unchanged. |
| A card id missing on disk (a fresh clone) | `GetOrCreate` creates it with the new display name. The id and file name stay old-style. |
| A non-Elite `MapCard` (`Trial == None`) | `MapCardTitle` returns plain `MapCardName`, and `EliteTrialName(None)` returns `""`, so no dangling ": ". |
| Text width: "Rush Hour Platform", "Elite Trial: Blank Hand", "First Aid Kit 7", "Jumper Cables 7" are longer than the old names | They must fit the door tile, hand-card and shop/forge tile widths without clipping or overlap. Check the HUD screenshots (Verification step 4). If one overflows, enable TMP auto-size (`enableAutoSizing`, min 70% of the current size) on that text only. Don't shorten canon names. |
| "&" in "Lost & Found" | TMP renders it fine. Make sure no rich-text parsing breaks it (it is not a tag). |
| The HUD strip relic row (short names joined with " · ") | It uses the short names above. "Night Light" and "Gel Pen" are two words, so confirm the strip still fits 7 relics (debug: Player tab > give all relics). |
| Debug menu and timing log still show "Vanguard", "Hexer" and so on | Expected (dev-facing). Their tests stay unchanged. |
| The "Parry" action and the HUD "Parry" pile label | They stay. Parry is a mechanic name. Only the 0-card's display name becomes "Trash Can Lid". |
| The productName change moves `Application.persistentDataPath` | Nothing is saved yet (the binder save file is M5 TCG phase 3), so there is nothing to migrate. Note it in the PR. |
| The exe rename | The build emits `TheWorldThatOnceStood.exe` + `TheWorldThatOnceStood_Data/`. Delete the old `Builds/Windows/DeckBuilderARPG*` before the build so the stale exe doesn't ship in a zip. |
| A batchmode builder run re-serializes `Assets/Settings/*.asset` | Run `git checkout -- Assets/Settings` afterwards (Lessons learned). |

## Steps (each one verifiable on its own)
1. **Branch and audit.** `git switch -c feat/canon-rename`. Grep `Assets/_Project/Scripts/{UI,Gameplay}` for every old
   name in the tables (case-insensitive, inside string literals) and list any hit this spec doesn't name. Add those
   to the change list, or ask if one is ambiguous. *Verify:* the list exists in `docs/notes/CURRENT.md`.
2. **Cards.** Edit the `StarterContentBuilder.cs` display names and add `BossCardName`. Run the builder:
   `"/c/Program Files/Unity/Hub/Editor/6000.3.24f1/Editor/Unity.exe" -batchmode -nographics -projectPath "$(pwd -W)" -executeMethod DeckArpg.Editor.StarterContentBuilder.BuildRunContentMenu -quit -logFile "$(pwd -W)/TestResults/build-content.log"`,
   then `git checkout -- Assets/Settings`. *Verify:* `git diff --stat Assets/_Project/ScriptableObjects` shows only
   modified card `.asset` files (no added or deleted ones), and `git diff` on one of them shows only the
   `displayName:` line.
3. **Guard test first.** Add `CanonNamesTests.cs`. The card tests now pass. The `RunUiText`, title and productName
   tests fail. *Verify:* run EditMode and confirm that exactly the expected new tests fail.
4. **`RunUiText` + `EliteTrialName` + `MapCardTitle`**, and switch the title call sites. *Verify:* the guard test
   for names passes, and the `RunUiTextTests` failures are only the expected-string ones. Update those strings.
5. **Views:** title, boss HUD, hand HUD, reload bar, shop/forge/rest, reward, run end, HUD strip, utility.
   *Verify:* EditMode is green. Then run PlayMode and update its text assertions (`M2HudTests`, `RunScreensTests`,
   `BlueRoomViewTests`, `RewardViewTests`) until it is green.
6. **Build identity:** productName and `ReleaseBuilder.ExeName`. *Verify:* `ProductName_IsCanonTitle` passes, and
   `git diff ProjectSettings/` is the single productName line.
7. **Docs:** story.md (applied + extra names + glossary), README.md, CLAUDE.md and the GDD pointer. *Verify:* read the
   diff. No code identifiers in backticks were renamed.
8. **Full verification** (below), then commit in focused commits (for example `content: canon card names`,
   `ui: canon room/relic/boss names, Pips, Overdraw`, `build: canon product and exe name`, `docs: canon glossary`)
   and open a PR. Don't merge.

## Verification
1. EditMode (Editor closed):
   `timeout 900 "/c/Program Files/Unity/Hub/Editor/6000.3.24f1/Editor/Unity.exe" -batchmode -nographics -projectPath "$(pwd -W)" -runTests -testPlatform EditMode -testResults "$(pwd -W)/TestResults/editmode.xml" -logFile "$(pwd -W)/TestResults/editmode.log"`.
   It must exit 0. The `<test-run>` line shows all passed (expected: 1042 + the new `CanonNamesTests` count).
2. PlayMode: the same command with `-testPlatform PlayMode` and `playmode.*` files. It must exit 0.
3. No compile errors: `grep -c "error CS" TestResults/editmode.log` returns 0.
4. Look at it: run `HudScreenshotCapture` alone, without `-nographics`
   (`-testFilter DeckArpg.Tests.PlayMode.HudScreenshotCapture`), and inspect `TestResults/screens/`. Check:
   - the hand shows "Umbrella N", "Matchbook N" and "Trash Can Lid"
   - the door tiles show canon room names and "Elite Trial: …"
   - the boss bar reads "BELFRY"
   - the HUD strip reads "Pips N"
   - the reload bar can show "OVERDRAW"
   - no text clips
   If the capture doesn't cover a screen (title, shop, run end), say so and check it in Play mode in the Editor with
   the F1 menu (Run tab > force Shop/Boss).
5. Old-name sweep over shipped text:
   `grep -rniE "\"[^\"]*(warden|vanguard|hexfire|kindled|bounty wind|wayfarer|ember forge|still waters|hourglass|sigil|iron will|tempered coil|lantern|quill|heartwood|overburn|draught|deck-builder|currency)[^\"]*\"" Assets/_Project/Scripts/UI Assets/_Project/Scripts/Gameplay | grep -v "/Debug/"`.
   It should return nothing except Inspector `[Tooltip]` text, `nameof`/GameObject names, or log-only strings. Explain
   each remaining hit in the PR.
6. Build smoke test: `DeckArpg/Build Windows` (or its `-executeMethod`), then `git checkout -- Assets/Settings`.
   Confirm `Builds/Windows/TheWorldThatOnceStood.exe` exists, launch it, and check that the title screen and window
   title read "The World That Once Stood" and that the game reaches room 1 without magenta materials.

## Follow-ups (not this task)
- At the next release rebuild, rewrite `Builds/README.txt` (gitignored) with the canon names, and name the zip
  `TheWorldThatOnceStood-v<ver>-win64.zip`.
- Flavour text, the title intro and outro, and Ante's boss intro (`story.md` > "Text the game needs").
- Optionally rename the code identifiers to match, as its own refactor PR.
