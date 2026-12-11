# ArtSource

Blender sources for the game's art. This folder is outside `Assets/` on purpose, so Unity never imports `.blend`
files. The rules are in `docs/design/art-direction.md`, and the milestone plan is in `docs/specs/m5-overview.md`.

- `characters/`: `.blend` files per character (the shared humanoid rig lives in `characters/rig_humanoid.blend`).
- `environment/`: the floor-1 kit.
- `tools/`: headless scripts (`blender -b <file> -P tools/<script>.py`). They export FBX into
  `Assets/_Project/Art/Models/`, so a fresh clone can rebuild every export without the Blender MCP.

Conventions:
- 1 unit = 1 m.
- Feet at the origin, facing -Y.
- Transforms applied before export.
- Clips use stepped (constant) keys, about every 2 frames at 24 fps.

## Characters (M5.3 and M5.4a, `docs/specs/m5.3-pipeline-pilot.md`, `docs/specs/m5.4a-misprints.md`)
From the repo root, Blender 5.3. The enemies are the Blot (`build_blot.py`), the Ghosting (`build_ghosting.py`) and the
Bleed (`build_bleed.py`); `<name>` below is one of `blot`, `ghosting`, `bleed`.
1. **Build the source.** `blender -b --factory-startup -P ArtSource/characters/build_<name>.py -- ArtSource/characters/<name>.blend`
   rebuilds the character (rig, mesh, texture, 6 clips) from code with a fixed seed. Hand edits in the .blend are lost
   on a rebuild, so change the script instead. New characters start from `tools/rig_humanoid.py` (the shared rig,
   presets, `new_action` / `key_pose` / `make_constant`) and `characters/misprints.py` (the shared mesh, skinning,
   glyph, texture and pose helpers).
2. **Export.** `blender -b ArtSource/characters/<name>.blend -P ArtSource/tools/export_character.py -- Assets/_Project/Art/Models/Characters/<name>.fbx --tris 500-800`
   checks the rig, the tri budget, the texture, Constant keys and "no travel" before writing, and copies the texture
   to `Art/Textures/Characters/`. It exits 1 with every problem listed.
3. **Unity.** Menu `DeckArpg/Art/Build Character Models` (batch: `-executeMethod
   DeckArpg.Editor.CharacterAnimatorBuilder.BuildCharacterModels`) binds the materials, maps the clips into
   `Art/Animation/<Name>.overrideController`, saves `Prefabs/Models/<Name>.prefab` (the Ghosting's carries
   `GhostEcho` and `Art/Materials/Characters/ghosting_echo.mat`) and fills `CharacterModels.asset`, accessories
   included. `CharacterArtTests` and `AccessoryArtTests` check the result. Expect no `git status` churn on the
   characters you didn't re-export.

## Nico, the player (M5.4b, `docs/specs/m5.4b-nico.md`)
`characters/nico.blend` is hand-authored in Blender (through the Blender MCP) and is the source of the mesh, the rig
and the texture. It holds one scene: the rig, the `Nico` mesh (1338 tris, rigid, one material) and the `CAM_Nico_*`
review cameras. The study scenes (the old sculpt, the base model's source parts) were deleted at commit time; the base
model can be downloaded again (see Credits).
- **Clips.** The 15 player clips are keyed from `characters/build_nico.py` (the poses, `KEYS` and `CONTACT`). In the
  live Blender with `nico.blend` open: `import build_nico; build_nico.build_actions(Armature, Nico)`, then save. Each
  key is grounded against the real mesh (the root bob puts the lowest vertex on the floor). Headless, from the repo
  root: `blender -b ArtSource/characters/nico.blend -P ArtSource/characters/build_nico.py -- --save` (re-keying the
  committed file changes no key).
- **Export.** `blender -b ArtSource/characters/nico.blend -P ArtSource/tools/export_character.py -- Assets/_Project/Art/Models/Characters/nico.fbx --clips player --tris 600-1350 --max-texture 256`
- **Texture.** One 256 px atlas: the head top-left, the hair top-right, the body's parts packed into the bottom half.
  The atlas is built outside Blender from the base model's textures (recoloured, with Nico's outfit painted over).

### How Nico was made, and what failed first
Nico took nine review rounds. Read this before starting the next hand-made character.
- **Don't build a character from code.** Rounds 1-6 built the head and hair from code (tubes, shards, zigzag tiers,
  a sculpt retopologised by numbers) with procedural paint. Every round read as "generic" or "unprofessional", and
  the user nearly dropped the idea. Round 7 started from a licensed, hand-made low-poly base model and was approved
  first time. Start from a base model (check the licence, credit it below) and reshape and repaint it.
- **Get the style target before the first blockout.** Rounds 1-2 guessed at "anime"; the user named the real target
  (DS-era teen heroes) only after round 2. Ask for references, or a named game or artist, up front.
- **After a hard rejection, change the method, not the numbers.** Round 6 tuned round 5's parameters and missed again.
- **Refit a base body to the rig bone by bone.** For each part, map each vertex from its source bone to the matching
  rig bone: move the bone's head, turn by the smallest rotation between the bone directions, scale by the length
  ratio along the bone, and by a thickness factor across it. The torso column is a height remap instead (base hip and
  neck heights to the rig's).
  - Split parts by height, not by the base's bone weights (those blend smoothly: most of a shoe was weighted to the
    shin).
  - Give the shoe its own ground-anchored map and blend it into the leg's map over a few centimetres; one map
    stretches the shoe and floats the sole.
  - Thin flaps (a collar) spike when deformed. Model a separate small piece instead (the hood, 26 tris).
  - To hit the budget, decimate what hides first (the shins, the waist under the hem).
- **A mesh rebuilt from bmesh has no vertex groups.** Group names live on the mesh, so recreate the rig's groups in
  order or nothing deforms.
- **Paint in body space.** Rasterise each part's source-UV triangles into position and normal maps, write the paint
  rules against those (heights, sides, front/back), multiply a flat fill by the blurred base texture's luminance (to
  keep the hand-painted folds), and grow the edges before shrinking into the atlas cell.
- **Match DS Lit in Blender.** DS Lit culls back faces, so turn on backface culling on the Blender material; an open
  shell (the hood) must hide its open side from the camera.
- **Aim the arms; don't bend them on one axis.** The rig's arms rest in an A-pose (upper arm 34 degrees off vertical),
  so an elbow bend about X swings the forearm outward instead of folding it. `build_nico._arm` takes a direction for
  each segment and solves the rotations.
- **Look at every key pose on the final mesh.** The first clip draft was grounded against an older mesh and its arm
  poses had never been looked at; checking only a few frames hid that. Render every key, contact frames marked.
- **Blender 5.3 through the MCP:**
  - `sculpt.brush_stroke` reports success and moves nothing; sculpt with masks and mesh filters instead;
  - a voxel remesh of an open shell breaks into holes: give it a closed volume;
  - the `look` preview camera's near plane can cut into a close-up (it looked like a missing face);
  - the add-on's asset-library toggles are per scene;
  - an action left on the rig poses every render and save: clear it first.

## Belfry, the boss (M5.4c, `docs/specs/m5.4c-belfry.md`)
`characters/belfry.blend` was reshaped by hand (through the Blender MCP) from the Quaternius "Bell Tower" (CC0, see
Credits). It has two scenes:
- **`Belfry`** (the one the exporter reads) holds only the `Armature` and the `Belfry` mesh (2448 tris, rigid, one
  material `belfry`).
- **`Work`** holds the base as imported (`COL_Base_Original`, excluded), the blockout parts, the bake sources
  (`COL_Bake_Source`: the base's bricks, tiles and timbers refitted to Belfry's proportions) and the review cast
  (Nico and the Blot linked from their .blend files, the game cameras).

Run each script in the live Blender with `belfry.blend` open, as `exec(open(path).read())`:
- **Texture.** `characters/paint_belfry.py`, in the `Work` scene. It unwraps, bakes colour and AO from the bake
  sources, and hand-paints the parts the base never had: the dial, the hands, the bell, the chains, the seals and the
  insides. It writes the 256 px `textures/belfry.png`. Faces carry a `paint` attribute (1 chain, 2 seal, 3 bell inside,
  4 clapper).
- **Rig and clips.** `characters/rig_belfry.py`, in either scene. It builds the 9-bone generic rig, skins it rigidly
  and keys the 11 clips (`KEYS`). Every key is grounded, so a tilted bell rocks on its lip. Re-running it rebuilds the
  rig and every clip.
- **Review sheets.** `characters/sheet_belfry.py` (the model: turntable, 64 px silhouettes, game-camera shots, texture)
  and `characters/poses_belfry.py` (every key of every clip). Both write to `TestResults/`.
- **Export.** `blender -b ArtSource/characters/belfry.blend -P ArtSource/tools/export_character.py -- Assets/_Project/Art/Models/Characters/belfry.fbx --clips belfry --tris 2000-3000 --max-texture 256`
  `--clips belfry` checks Belfry's own bones (`BELFRY_BONES`) instead of the humanoid ones.

## Credits
- Nico's model (head, hair and body) is based on "Anime male character - PSX style" by Wandergeist
  (https://sketchfab.com/3d-models/anime-male-character-psx-style-2481e2e3fb094b4183bdd87fd00a9cba), licensed under
  CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). Changes: refitted to our rig, reshaped into a new outfit
  (hoodie with a hood, baggy cargo pants, chunky sneakers), partly decimated, rescaled, recoloured and repainted, new
  eyes and face paint, merged into one texture. The game shows this credit on the Credits page, one keypress from the
  title (`FrontEndText.CreditsText`); keep the two in step.
- Belfry's model is based on "Bell Tower" by Quaternius (https://poly.pizza/m/ux44tbeQvj), released under CC0
  (public domain, https://creativecommons.org/publicdomain/zero/1.0/). No credit is required; we give it anyway.
  Changes: reshaped into a beast (clock-face head, hour and minute hands as blade arms, a bell base with a clapper),
  rigged and animated, its detail baked into one new 256 px texture and hand-painted over. Shown on the Credits page.
- The combat effects (swing marks, sparks, flashes, status icons, the dashed line) are cut from "PVFX Foundry" 1.3.0 by
  Pixel VFX Studio (https://nerijs.itch.io/pvfx-foundry); its effect sprite sheets and manifests are released under
  CC0 (`fx/pvfx/LICENSE.txt` gives the scope). No credit is required; we give it anyway. Changes: 21 sheets picked,
  frames halved and trimmed, greyscaled to white for per-element tint, a 1 px dark outline added, packed into one
  512 px atlas (`tools/build_fx_atlas.py`). Shown on the Credits page.
- The rooms (walls, floors, props, obstacles) are built from Kenney's "Retro Urban Kit" 2.0, "Retro Textures Liminal"
  1.1, "Furniture Kit" 2.0, "Mini Arcade" 1.2 and "Retro Fantasy Kit" 2.0 (https://kenney.nl/assets), released under
  CC0 (each kit's `License.txt` in `environment/kenney/`). No credit is required; we give it anyway. Changes: pieces
  picked, rescaled x2, textures recoloured onto each place's palette, flat colours repainted as pixel swatches,
  arranged into per-place layouts (`environment/places.json`). Shown on the Credits page.
- The UI fonts (`Assets/_Project/Art/Fonts/`, docs/specs/m5.9-ui-brand.md), unmodified, each with its licence and a
  `SOURCE.md` next to it:
  - Display: "Silkscreen" by Jason Kottke (https://fonts.google.com/specimen/Silkscreen), licensed under the SIL Open
    Font License 1.1 (`Silkscreen/OFL.txt`, https://scripts.sil.org/OFL). Shown on the Credits page.
  - Body: "Pixel Operator" by Jayvee Enaguas (https://www.dafont.com/pixel-operator.font), released under CC0 (public
    domain, `PixelOperator/LICENSE.txt`). No credit is required; we give it anyway. Shown on the Credits page.
  - Release builds copy both licence files into `Licenses/` beside the exe and write `CREDITS.txt`
    (`ReleaseBuilder.WriteNotices`): the OFL asks every copy of the embedded font to carry its notice and licence.
- The logo, the in-game wordmark and the title cards (`marketing/make_logo.py`, `tools/wordmark.py`) are our own
  drawing. Their lettering was rendered from Castellar and Bodoni MT Italic (Monotype, installed with Windows/Office)
  and is shipped only as pixel images; no font file from those families is in the repo or the build.

## Rooms (M5.5, `docs/specs/m5.5-environment.md`)
1. **Data.** `environment/places.json` holds every place: terrain ramps, prop texture ramps, swatches and props
   (Unity `at`/`y`/`face`; `obstacle: true` = solid `OB_*` piece, otherwise `DC_*` decor).
2. **Textures.** `python ArtSource/tools/build_env_textures.py` writes `environment/tiles/`.
3. **Props.** `blender -b -P ArtSource/tools/build_place_props.py -- <key>|all` writes `environment/props_<key>.blend`
   and `Assets/_Project/Art/Models/Environment/Props/<key>_props.fbx`; it refuses a layout that breaks the obstacle
   rules (central lane, 2.2 m height, gaps closed or >= 2.5 m).
4. **Unity.** Menu DeckArpg/Art/Build Room Set (or `-executeMethod DeckArpg.Editor.RoomSetBuilder.BuildMenu`).
The shared wall kit is `environment/kit_shared.blend` (exported with `tools/export_fbx.py`).

## Elite accessories (M5.4a)
1. **Build.** `blender -b --factory-startup -P ArtSource/characters/build_accessories.py` writes
   `characters/elite_face_down.blend`, `elite_blank_hand.blend` and `elite_house_edge.blend`. Each is one static mesh in
   Blot model space, fitted to the Blot's rest surface (it reads `blot.blend` and doesn't change it).
2. **Export.** `blender -b ArtSource/characters/<accessory>.blend -P ArtSource/tools/export_fbx.py -- Assets/_Project/Art/Models/Accessories/<accessory>.fbx`
   also copies the 64 px texture to `Art/Textures/Accessories/`.
3. **Unity.** The same `Build Character Models` puts each one in the model set. At spawn,
   `CharacterModelSlot.Attach` parents it to its Blot bone (`CharacterModelRules.AccessoryBone`) at its authored
   place, measured from the bone's bind pose.

Rules the pipeline relies on:
- Front is -Y in Blender. Unity's `bakeAxisConversion` stays off, because on an armature it turns the model to face -Z.
- Keys must be Constant. Headless `keyframe_insert` ignores the preference, so call `make_constant`.
- Clips never move the root sideways. `build_blot.py` grounds every key itself, so the bob comes from the legs.
- The FBX embeds a timestamp, so re-export only when the source changed.
- An imported FBX's bones start in the pose it was exported in, not at rest. Anything that needs the rest pose (the
  accessory fit, the art tests) reads the skin's bind poses.
- The Ghosting floats: its clips keep the lowest point in 0.1-0.35 m, but the rest mesh still stands on 0 (the
  exporter checks it).
