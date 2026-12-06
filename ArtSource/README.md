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

## Characters (M5.3, `docs/specs/m5.3-pipeline-pilot.md`)
From the repo root, Blender 5.3:
1. **Build the source.** `blender -b --factory-startup -P ArtSource/characters/build_blot.py -- ArtSource/characters/blot.blend`
   rebuilds the Blot (rig, mesh, texture, 6 clips) from code with a fixed seed. Hand edits in the .blend are lost on a
   rebuild, so change the script instead. New characters start from `tools/rig_humanoid.py` (the shared rig, presets,
   `new_action` / `key_pose` / `make_constant`).
2. **Export.** `blender -b ArtSource/characters/blot.blend -P ArtSource/tools/export_character.py -- Assets/_Project/Art/Models/Characters/blot.fbx`
   checks the rig, the tri budget, the texture, Constant keys and "no travel" before writing, and copies the texture
   to `Art/Textures/Characters/`. It exits 1 with every problem listed.
3. **Unity.** Menu `DeckArpg/Art/Build Character Models` (batch: `-executeMethod
   DeckArpg.Editor.CharacterAnimatorBuilder.BuildCharacterModels`) binds the material, maps the clips into
   `Art/Animation/<Name>.overrideController`, saves `Prefabs/Models/<Name>.prefab` and fills `CharacterModels.asset`.
   `CharacterArtTests` checks the result.

Rules the pipeline relies on:
- Front is -Y in Blender. Unity's `bakeAxisConversion` stays off, because on an armature it turns the model to face -Z.
- Keys must be Constant. Headless `keyframe_insert` ignores the preference, so call `make_constant`.
- Clips never move the root sideways. `build_blot.py` grounds every key itself, so the bob comes from the legs.
- The FBX embeds a timestamp, so re-export only when the source changed.
