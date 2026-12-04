# Trading-card-game DNA: card faces, booster packs, Nico's binder, mulligan and trade-ins

Status: **proposed** (2026-12-03). The user picked all four ideas. Phases 1-2 are presentation only and fit inside
M5. Phase 3 is a small new system. Phase 4 changes gameplay, so it waits until after the slice ships, unless the user
approves it as a balance change.

Canon and names come from `docs/design/story.md`: Nico, VEND-O, Pips, the Blank, Misprints, The House and its
Binders, the Lobby. The in-game rename is its own task, so this spec uses the new names, and the code still has the
old ones until then.

## Why
The game already has a lot of card-game *rules*: rarity (C/U/R), Premium cards, 1-of-3 drafts with a skip, purging
and a visible boss deck. What it lacks is the *feel* of a collectible card. Today every card is a tinted rectangle
with a number and some `Text` on it. The story now says the world was dealt into a deck and The House binds things into
cards. The cards should look like objects worth collecting, and the run should feel like opening packs.

## What exists (from a code survey, 2026-12-03)
- **Card UI is built in code**, from legacy uGUI `Image` + `Text` (`UI/UiFactory.cs`). There are no prefabs, sprites,
  TMP or UI shaders.
- **There is no shared card face.**
  - `HandHudView` (130x180 slots plus the 100x140 Parry slot), `DrawQueueStripView` chips, `CardShatterView`,
    `BossHudView` and `StockView` each draw their own.
  - `RunWidgets.OptionTile` / `ShowCard()` is shared by Reward, Shop, Utility, Door and Forge.
  - Premium only shows as a gold `Outline` on the draw-queue chips, plus a text tag.
- **`CardData`** has `cardId`, `displayName`, `isZeroBreaker`, `baseValue`, `shape`, `element`, `isHeal`, `isPremium`
  and `rarity`. It has no art, flavour or collector number.
- **Card count:** 33 distinct player cards (an 11-card starter + a 23-card draft pool, sharing `mend_3`), plus enemy
  and boss cards.
- **Reward draft:** `RewardRoller.RollCards` rolls the options. `RewardView` shows them instantly, with no reveal.
- **Card break:** `CardShatterView` holds the losing card for 0.08 s, then breaks it into a 2x3 shard grid over
  0.45 s, on unscaled time.
- **Opening hand:** `DeckCycle.Initialize` runs once per room, through `RunDirector.PreparePlayerDeck`. There is no
  redraw.
- **Persistence:** none. Nothing survives a restart.

## Phase 1: real card faces + foil (presentation, no balance change)
**One shared `CardFaceView`** (in `UI`, built in code like the rest) that every card surface uses. It has three sizes:
- *Full* (the reward, shop and deck screens)
- *Hand* (the HUD slots)
- *Chip* (the draw queue and stock: just the value and the frame colour)

A *Full* face shows, top to bottom:
1. **The value**, in the top-left corner pip, like a playing card. The 0 / Blank shows an empty corner, not "0".
2. **The art window:** a small pixel illustration of the card's object (Baseball Bat, Snow Globe...), drawn at an
   integer scale. Cards with no art yet show their shape glyph.
3. **A name bar** with the element-coloured frame. The shape gets an icon (Strike, Throw, Arcana). It's drawn on no
   face today.
4. **A rules line:** the existing `RunUiText.CardDetails`.
5. **One line of flavour text**, in italics, from the canon. For example, Baseball Bat: *"Somebody's name is still
   written on the grip."*
6. **The footer:** a **rarity set symbol** (a small House-suit glyph: Common grey, Uncommon blue, Rare gold, matching
   `RewardView.RarityColor`) and a **collector number**, e.g. `014/033`.

**Premium = a foil print** (canon: the Copy Shop makes "a glossy print").
- A diagonal sheen band sweeps across the face every ~2 s, in **stepped** frames to match the DS look. Optionally
  there's a faint rainbow tint.
- It's built from a clipped `Image` inside a `RectMask2D`. **No custom shader** is needed, so nothing new can render
  magenta in a build.
- Premium shows on every surface, including the hand. Today the hand slots don't show it.

**Data** (`CardData` stays read-only; these are new authored fields):
- `Sprite art` (optional)
- `string flavour` (optional)
- `int collectorNumber`

`StarterContentBuilder` assigns the collector numbers in a fixed order (starter list, then draft pool). A test
guards that the numbers are unique and stable.

**Card art pipeline:**
- 33 icons at about 48x48 px.
- Default method (approved): model each object low-poly in Blender through the MCP, render it orthographically with
  flat palette colours, and quantise the result. The look then matches the 3D art, and the icons can be re-rendered.
- Hand pixel art by the user can replace any icon.
- Icons go in `Art/Textures/Cards/`, which falls under the existing point-sampled import rules.

**Tests:**
- Face layout per size.
- The Premium sheen runs only on Premium cards.
- Collector numbers are unique and contiguous.
- The Blank shows no number.
- A `HudScreenshotCapture` pass shows the faces for the user's review.

## Phase 2: booster-pack rewards, Map Card frames, torn cards (presentation)
**Booster reveal** (`RewardView`, phase 2):
- A sealed pack tile tears open (stepped frames).
- The draft cards then flip face-up **in rarity order, rare last**, about 0.15 s apart.
- **Any key skips straight to the end**, so a fast player loses no time. Keys 1-4, Esc and Enter keep their meaning
  once the cards are up.
- It uses unscaled time.
- The pack art is The House's card back.

**Map Card frames** (`DoorChoiceView`):
- The same frame language: the family colour becomes the frame, with a location illustration in the art window
  (Rush Hour Platform...).
- The Intensity/Quality number becomes the corner pip.

**Torn cards** (`CardShatterView`):
- The losing card **rips in two** along a jagged line, and a few paper scraps flutter off, instead of the 2x3 shards.
- The timings stay the same (0.08 s hold, 0.45 s out).
- Lore: Misprints are made of torn cards, so the scraps can carry the misregistration fringe colours.

**Tests:**
- Reveal order is by rarity.
- A skip finishes the reveal in one frame.
- Picking works after a skip and after the natural end.
- The tear keeps the old timing.

**Debug row:** Run -> "Replay booster reveal".

## Phase 3: Nico's binder (collection), a small new system
**Save file:**
- `Core/CollectionRecord` (plain C#, serialisable) records:
  - card ids seen
  - card ids drafted
  - ids owned as Premium
  - **the run attempt count**, which drives the canon guest-book tally
- `Gameplay/CollectionStore` reads and writes JSON at `Application.persistentDataPath`.
  - It writes atomically: a temp file, then a rename.
  - A corrupt or unreadable file becomes an empty collection, and the bad file is kept as `.bak`.
  - Unknown ids are ignored.

**The binder screen:**
- Pages of 3x3 card slots in collector-number order.
- A **never-seen** card shows as an empty slot with its collector number, so the set size teases what's still out
  there.
- A card you've **seen but never drafted** shows as a dim silhouette. A **drafted** card shows its full face. A
  **Premium-owned** card shows the foil.
- It's reachable from the title screen and the run-end screen for now. It moves to the Lobby when the Lobby exists
  (M5.7).
- This is the slice's version of "the Lobby shows your changes".

**The guest book:** the attempt count also feeds the canon defeat moment: a tally in someone else's handwriting.

**Tests:**
- Save, load and round-trip.
- A corrupt file recovers.
- The attempt count goes up once per run.
- Page layout and states.

**Debug rows:** Info -> "Collection: unlock all" and "Collection: wipe save".

## Phase 4: mulligan + VEND-O trade-ins (gameplay; after the slice or with explicit balance approval)
**Mulligan:**
- **Once per room, before your first play**, return the 3 hand cards to the draw queue, shuffle, and redraw 3.
- The Parry 0-slot is untouched. Nothing burns, so the Floor of 3 holds.
- A HUD hint shows while it's available.
- Key: **T** (unbound today). The pacing bot never uses it, so `RunTimingMeasurement` is unaffected. It only
  raises the skill ceiling.

**Trade-ins at VEND-O:**
- **1-for-1:** swap a deck card for a random draft-pool card of the **same rarity**, for **3 Pips**.
- **2-for-1:** two cards of one rarity become one random card of the **next rarity** (a Rare pair gives a random
  Rare). It's **free**: giving up two cards is the cost.
- Respects the existing deck minimum of 6 (the purge rule). The Parry 0 can't be traded.
- A traded card loses its run upgrades and Premium.
- Each visit has one trade-in of each kind (the same as the other shop actions).

**Balance check:** `RunTimingMeasurement` before and after, then the user's playtest. Both are new rules, so the
pacing numbers in `docs/specs/run-timing.md` must stay within noise.

**Tests:**
- The mulligan is refused after the first play, and when the deck is too small to redraw.
- Trade-in rarity rules, the deck minimum, Pips cost, and the per-visit limit.

**Debug rows:** Player -> "Mulligan: refresh" and "Trade-in: free".

## Order and cut line
Phases 1, 2, 3, 4. If time runs short, cut in this order:
1. Phase 4
2. Phase 3's binder screen (keep the save file and the attempt count for the guest book)
3. The card illustrations (faces fall back to shape glyphs)
4. The booster tear animation (keep the rarity-ordered flip)

## Decisions (2026-12-04)
1. Mulligan key: **T** for now (no existing binding).
2. The binder shows **never-seen** cards as empty slots.
3. Card art: Blender-rendered icons are the default; the user's pixel art can replace any of them.
4. Trade-in fees: 1-for-1 costs 3 Pips; 2-for-1 is free.
