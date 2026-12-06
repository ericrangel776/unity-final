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
