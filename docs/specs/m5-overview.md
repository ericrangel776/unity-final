# M5: Story, DS-era art pass, animation/VFX, and a shippable floor 1

Status: planned (2026-11-23). Each milestone below gets its own spec, branch, tests and PR.

## Goal
Turn the greybox vertical slice into a game a stranger can download from itch.io (Windows) and play through floor 1:
- a dream-like story the user writes;
- a Nintendo DS-era low-poly look (see `docs/design/art-direction.md`);
- Blender-made models with stepped keyframe animation;
- restyled VFX;
- a title screen, menus and endings.

## Rules for the whole milestone
- **Gameplay stays authoritative.** Animation and VFX follow existing gameplay events. They never spawn hitboxes,
  change timing, or use root motion. Balance (Elite rework, boss tuning) must not move when art lands.
- **Original names and assets only** (CLAUDE.md).
- **Models live under a child of the character root.** The root keeps the CharacterController. `DeathPop` squashes the
  visual children, and `BodyTint` sets `_BaseColor` on every child Renderer, so every shader must expose `_BaseColor`.
- **Builders keep working without art.** Each model slot falls back to the greybox capsule, so tests and old scenes
  don't depend on assets.
- **Blender sources live in `ArtSource/`** at the repo root, outside `Assets/` so Unity never imports `.blend` files.
  Exports are reproducible with headless scripts in `ArtSource/tools/`; the Blender MCP is for authoring, not required
  to rebuild.

## Milestones
| # | Milestone | Depends on | Output |
|---|---|---|---|
| M5.0 | Setup | - | Blender MCP (local scope, telemetry off), `ArtSource/`, this spec, art direction, story kit |
| M5.1 | Story and world (user writes) | - | `docs/design/story.md`: premise, characters, floor-1 setting, intro and outro text, naming pass, art briefs |
| M5.2 | DS look-dev | - | Low-res render (URP render scale + Point upscaling), `DS Lit`/`DS Unlit` shaders, texture import rules, palette and fog, retro toggle |
| M5.3 | Pipeline pilot | M5.2 | Shared humanoid rig, Brute model and 6 stepped clips, FBX export script, import rules, `CharacterAnimatorBridge`, model slot |
| M5.4a | Misprints (`m5.4a-misprints.md`) | M5.3 | Ghosting (Caster) and Bleed (Rusher) on the shared rig, 6 clips each; the Ghosting's lagging echo; one Elite accessory per trial on the Blot |
| M5.4b | Nico (`m5.4b-nico.md`) | M5.4a | The player: 15 clips (Idle, Run, Dash, Attack_ and Sleight_ Strike/Throw/Arcana, Heal, Reload, Hit, Stun, Death, Victory) on a separate `Player.controller`; the model turns to its movement and back to the aim for actions; empty-handed, the card shows through M5.6 VFX |
| M5.4c | Belfry (spec when it starts) | M5.4a | The boss: own rig, 10 clips, fills its 1.8x capsule (about 3.6 m) so what you see is what you can hit |
| M5.5 | Floor-1 environment | M5.1, M5.2 | Modular arena kit and props for the Stall, Forge and Still Waters |
| M5.6 | VFX restyle | M5.2 | Point-sampled sprite and flipbook FX, swing arcs per card shape; same timings |
| M5.7 | Front-end and flow | M5.1 | Title (Start, How to Play, Options, Quit), intro text, pause menu, endings with Return to title |
| M5.8 | Build and release | all | Windows build script, release player settings, a smoke-tested .exe, itch.io via butler, GitHub Release |

## Animation contract (M5.3+)
`CharacterAnimatorBridge` maps events to Animator parameters:

| Event | Source | Animator |
|---|---|---|
| Wind-up | `TrainingDummyEnemy.TelegraphStarted` / `TelegraphEnded` | `WindUp` trigger + `WindingUp` bool; motion time = `TelegraphProgress` (see `m5.3-pipeline-pilot.md`) |
| Swing | `TrainingDummyEnemy.Swung` | `Swing` trigger |
| Player attack | `CombatActionController.HitboxSpawned` (payload shape) | `Attack` trigger + `Shape` int |
| Card break / flinch | `CombatantStatus.Broken` / `Flinched` | `Hit` trigger (`Stun` bool while stunned) |
| Death | `CombatantStatus.Died` | `Death` trigger |
| Locomotion | CharacterController velocity | `Speed` float |
| Boss states | `BossEnemy` state changes | `BossState` int |

Clips use stepped keys (constant interpolation, a key about every 2 frames at 24 fps). Import them with animation
compression Off so the steps survive.

## Done when
- A Windows build from `DeckArpg/Build Windows` is on itch.io, and a fresh player can go title -> intro -> 6 rooms ->
  Warden -> ending -> title without the debug menu.
- EditMode and PlayMode suites are green. A test proves a model swap doesn't change hitbox timing.
- The user has signed off the story, the look (screenshots plus an Editor playtest) and the final build.

## Cut line (if time runs short, in order)
1. `Victory`/`Stun` clips
2. Elite accessories
3. The environment kit, down to tinted greybox under the DS shader
4. The Warden's extra clips
