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
| Textures | point-sampled, no mipmaps, at most 128 px (256 px for the player, 64 px for props) | Crisp texels, no shimmer filtering |
| Fog | linear, to the palette's horizon colour | Hides the arena edge and adds the dream haze |
| Outline | optional thin inverted-hull outline on characters | DS "edge marking" (DQ IX, Days) |
| Vertex snap | optional, very light (to the low-res grid) | A hint of the period; never PS1-level wobble |
| Colour | slight 6-bit-per-channel quantise with optional ordered dither | DS 18-bit colour; off if it hurts readability |
| Shaders | `DeckArpg/DS Lit`, `DeckArpg/DS Unlit`; both expose `_BaseColor` and `_BaseMap` | `BodyTint`/`HitFlash` drive `_BaseColor` |

## Models
| Item | Tris | Texture | Notes |
|---|---|---|---|
| Wayfarer (player) | 600-1350 | 1x256 px | the most detail goes on the face and hands; the body's parts share the bottom half (m5.4b-nico.md) |
| Brute / Caster / Rusher | 500-800 | 1x128 px | distinct silhouettes: bulk, robe or staff, lean and low |
| Elite | Brute + 50-150 | shared + accessory | one readable accessory per trial (Veiled, Counterpuncher, Hexer) |
| The Warden (Belfry) | about 3000 | 1x256 px | about 1.8x player height (3.6 m), own rig; budget raised 2026-12-10 (m5.4c-belfry.md) |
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
From the story canon (`docs/design/story.md`, 2026-12-03): *The World That Once Stood*. It should feel strange, with
an early-2000s edge, but fun and earnest. The hex values below are starting points; tune them in M5.2 look-dev under
the DS shader and fog.

### Rules (readability beats mood)
1. **Element colours own saturation.** In combat rooms, only gameplay colours (`ElementColors`) are fully saturated
   and bright:
   - Fire `#FF7326`
   - Ice `#66CCFF`
   - Lightning `#FFE633`
   - Wind `#5C5C73`
   - Heal `#59F273`
   
   Environments stay muted (about 60% saturation or less) and mid-to-dark in value, so a card's colour always pops.
2. **Near-white means the Blank.** The 0 card's colour is `#F2F2FF`. Combat rooms keep large surfaces off near-white;
   only the Lobby, which has no combat, is white.
3. **No hue twins.** When a room's main hue sits next to an element (sodium orange next to Fire, CRT blue next to Ice,
   summer gold next to Lightning), shift it darker and duller. Element VFX get a dark core or outline where the room
   is light.
4. **Fog is the room's mood.** Each place has one fog colour, and the far arena edge fades into it.

### Characters
| Who | Main colours | Notes |
|---|---|---|
| Nico | hoodie cobalt `#2E4FD8`, cargo olive `#6B6A45`, sneakers white `#EDEBE4` with crimson `#B8243A` trim, hair dark brown `#3A2A22`, skin painted per texture | Cobalt reads against the white Lobby and the warm rooms, and stays clear of Ice (darker and more violet) |
| Misprints (shared) | card stock `#E6E0CE`, ink `#2A2238`, misregistration fringe magenta `#D2307A` + deep teal `#1F7F86` | Paper-pale bodies with ink smears: the opposite of shadow creatures. The fringe teal stays darker than Ice |
| Elite accessories | House card-back `#5B1F2E` with gold `#C9A04A`; Blank Hand pure `#F2F2FF` (it *is* the Blank) | The one place near-white is allowed in combat, because it means "0s" |
| The House / Ante | felt black `#1B1B1F`, ivory `#EFE6D2`, gold `#C9A04A`; Clubs seals felt green `#1E5A3C` | Clubs green is far darker than Heal |
| Belfry | weathered stone `#8C8578`, verdigris roof `#4E8C7A`, clock face ivory `#EFE6D2`, brass hands `#B8913A`, Clubs seals `#1E5A3C` | Its chime flash uses brass, not an element colour |
| VEND-O | enamel red `#A23A34`, chrome `#9AA0A6`, screen glow pale green `#B8E0B0` | The screen glow is dimmer than Heal |

### Places
| Place | Surfaces | Light / accent | Fog |
|---|---|---|---|
| The Lobby (hub) | warm white `#F4F1EA`, pale grey `#D9D4CB` | brass bell `#C9A04A`, guest book oxblood `#6E2A2A` | `#F4F1EA` (fades to white) |
| Rush Hour Platform | tile green `#4F7A63`, concrete `#6B6B66` | dim sodium `#A67A45` | tunnel dark `#2F2F38` |
| Static Arcade | carpet dark `#1C1830` | CRT magenta `#9A4079`, deep CRT blue `#3D4A94` | `#241D3A` |
| Summer Rooftop | tar `#55524E`, rusty water tank `#8A5A3C` | hazy gold `#C8B07A` (dulled away from Lightning) | `#D9CDB0` |
| Lost & Found | cardboard `#9C7A52`, muted lost-sock accents | lamp warm `#C9925A` | `#4E4236` |
| The Copy Shop | toner grey `#3C3E40`, paper stacks `#D8D4C8` | fluorescent `#CFE0CC` | `#5C6660` |
| The Laundromat | teal tile `#3F7471`, chrome `#9AA0A6` | dryer glow `#D9985A` | `#44514F` |
| VEND-O (shop) | (proposed in M5.2) | | dim corner `#2E2A2C` |
| Elite trial | (proposed in M5.2) | | House card-back, darkened `#3B2431` |
| Belfry (boss) | (proposed in M5.2) | | slate night `#333A4A` |

Fog is linear from 22 m to 40 m of view depth (`RoomPalette`): the iso camera sees the floor between about 18 m and
28 m, so the player stays clear and the top of the frame fades about 35% into the room's colour.

**Mood check:** the Lobby is calm and a little too empty. Rooms are ordinary places on a bad night: lived-in, slightly
wrong, never grimdark.

## VFX
- Point-sampled sprite and flipbook particles, chunky and few, over many soft ones.
- Each element keeps its gameplay colour.
- Card shapes get distinct swing marks: Strike = a slash arc, Throw = a trail, Arcana = a sigil.
- Every timing, hit-stop and juice toggle stays as it is. Only the look changes.
