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
