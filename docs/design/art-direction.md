# Art direction: a dream rendered on a DS

References (for the *feel*, never to copy assets, characters or layouts): Super Mario 64 DS, Kingdom Hearts 358/2 Days
and Re:coded, Dragon Quest IX, Final Fantasy IV (DS). The look is cleaner than PS1: crisp low-res pixels, no wobbling
geometry, no warping textures.

## The look in one line
Chunky, readable low-poly figures with hand-painted 128 px textures, lit per vertex, drawn at about 240 lines and
upscaled with hard pixels, in a soft dream palette that fades into fog.

## Rendering rules
| Rule | Value | Why |
|---|---|---|
| Internal resolution | about 240 lines (427x240 at 16:9); tunable 192-270 | DS screens are 256x192; 240 keeps combat readable |
| Upscaling | Point (nearest) through the URP render scale | Hard pixels, no blur |
| HUD | native resolution | Card values and timers must stay legible |
| Lighting | per-vertex Lambert + ambient + vertex colour; no real-time shadows on characters, a blob shadow instead | DS hardware lit per vertex |
| Textures | point-sampled, no mipmaps, at most 128 px (64 px for props) | Crisp texels, no shimmer filtering |
| Fog | linear, to the palette's horizon colour | Hides the arena edge and adds the dream haze |
| Outline | optional thin inverted-hull outline on characters | DS "edge marking" (DQ IX, Days) |
| Vertex snap | optional, very light (to the low-res grid) | A hint of the period; never PS1-level wobble |
| Colour | slight 6-bit-per-channel quantise with optional ordered dither | DS 18-bit colour; off if it hurts readability |
| Shaders | `DeckArpg/DS Lit`, `DeckArpg/DS Unlit`; both expose `_BaseColor` and `_BaseMap` | `BodyTint`/`HitFlash` drive `_BaseColor` |

## Models
| Item | Tris | Texture | Notes |
|---|---|---|---|
| Wayfarer (player) | 600-900 | 1x128 px | the most detail goes on the face and hands |
| Brute / Caster / Rusher | 500-800 | 1x128 px | distinct silhouettes: bulk, robe or staff, lean and low |
| Elite | Brute + 50-150 | shared + accessory | one readable accessory per trial (Veiled, Counterpuncher, Hexer) |
| The Warden | 1500-2000 | up to 2x128 px | about 1.8x player height, own rig |
| Arena kit piece | 20-200 each | 64 px tiles | visible scene about 6-8k tris total |

- **Proportions:** between chibi and realistic, **about 3.5 heads tall**, with large hands, feet and weapons so poses
  read at 240 lines.
- **Silhouette first:** every enemy type must be recognisable as a solid black shape at 64 px tall.
- **Faces:** painted into the texture. No facial rigs.
- **Scale:** 1 Blender unit = 1 m. The player is about 1.6 m (the CharacterController is 2 m tall, radius 0.45).
  Feet sit at the origin, facing -Y in Blender (+Z forward in Unity after export).

## Rigs and animation
- **Shared humanoid rig** for the Wayfarer, Brute, Caster, Rusher and Elite: 15-20 bones with fixed names (`root`,
  `hips`, `spine`, `chest`, `neck`, `head`, then `upper_arm`/`forearm`/`hand`, `thigh`/`shin`/`foot` with `.L`/`.R`,
  plus an optional `weapon`). Clips are shared through `AnimatorOverrideController`.
- **The Warden** gets its own rig.
- **Stepped keys:** constant interpolation, a new pose about every 2 frames at 24 fps (12 poses per second). Strong
  key poses, few in-betweens: the DS look and forgiving to author.
- **Game timing wins:** wind-ups are holdable poses, stretched by the game to the real telegraph length (0.5-0.85 s,
  plus 0.15 s for an Elite heavy). The contact frame of a swing is near its start, because the hitbox spawns at
  `Swung`.
- **No root motion.** Movement comes from code. Clips animate in place.

## Palette and mood
Provisional until the story is signed off (`docs/design/story.md`): a dream at dusk. Warm ember oranges against cool
lavender and teal shadows, near-white highlights, and a horizon fog that tints toward the floor's mood. Element colours
stay as they are in `ElementColors` (gameplay readability beats mood).

## VFX
- Point-sampled sprite and flipbook particles, chunky and few, over many soft ones.
- Each element keeps its gameplay colour.
- Card shapes get distinct swing marks: Strike = a slash arc, Throw = a trail, Arcana = a sigil.
- Every timing, hit-stop and juice toggle stays as it is. Only the look changes.
