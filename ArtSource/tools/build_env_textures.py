"""Build the M5.5 per-place environment textures (docs/specs/m5.5-environment.md) from the Kenney CC0 sources.

Usage (from the repo root): python ArtSource/tools/build_env_textures.py

Writes ArtSource/environment/tiles/:
- <place>_<slot>.png: a Kenney tile recoloured onto a two-colour ramp from the place's palette. Its brightness keeps
  the pixel detail; the ramp puts the colours on the palette (a multiply tint can only darken, so pale places need it).
- <place>_props.png: a 128 px palette for that place's props, a 4 x 4 grid of 32 px swatches with a little pixel
  noise so flat faces still read as pixel art. Swatch order = PALETTES[place] order (the Blender UV script uses it).
RoomSetBuilder copies the tiles into Unity; the props palettes go through the props .blend files.
"""

import random
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
KENNEY = ROOT / "ArtSource/environment/kenney"
OUT = ROOT / "ArtSource/environment/tiles"
LIMINAL = KENNEY / "retro-textures-liminal/textures"
URBAN = KENNEY / "retro-urban-kit/models/Textures"

# (output name, source tile, dark colour, light colour)
RAMPS = [
    ("lobby_side", LIMINAL / "wall_yellow_pattern.png", 0x7D7466, 0xEFE9DC),
    ("lobby_floor", LIMINAL / "carpet_red_detail.png", 0x9A938A, 0xD9D4CB),
    ("lobby_cap", URBAN / "concrete.png", 0x6E665B, 0xB5AC9C),
    # Rush Hour Platform props: concrete #6B6B66 family, steel, worn bench slats
    ("platform_concrete", URBAN / "concrete.png", 0x3C3D3A, 0x77776F),
    ("platform_metal", URBAN / "metal.png", 0x34383C, 0x6E747A),
    ("platform_planks", URBAN / "planks.png", 0x3F2E22, 0x80603F),
]

# place -> swatches (name, colour), at most 16
PALETTES = {
    "lobby": [
        ("wood", 0x5E4232),
        ("wood_dark", 0x45302A),
        ("upholstery", 0x6E2A2A),
        ("upholstery_dark", 0x4F1F21),
        ("brass", 0xC9A04A),
        ("shade", 0xE8DFC8),
        ("leaf", 0x4F6B4A),
        ("pot", 0x8A5A3C),
        ("pot_dark", 0x6B4430),
        ("page", 0xE8DFC8),
    ],
}

SWATCH = 32
GRID = 4
NOISE = 0.06  # +-6% brightness per pixel


def rgb(hex_colour: int) -> tuple[int, int, int]:
    return ((hex_colour >> 16) & 255, (hex_colour >> 8) & 255, hex_colour & 255)


def ramp(src: Path, dark: int, light: int) -> Image.Image:
    im = Image.open(src).convert("RGBA").convert("RGB")  # palette PNGs with transparency go via RGBA
    raw = im.tobytes()
    lum = [0.299 * raw[i] + 0.587 * raw[i + 1] + 0.114 * raw[i + 2] for i in range(0, len(raw), 3)]
    ordered = sorted(lum)
    lo = ordered[int(len(ordered) * 0.02)]
    hi = ordered[int(len(ordered) * 0.98)]
    span = max(hi - lo, 1.0)
    d, l = rgb(dark), rgb(light)
    pixels = []
    for v in lum:
        t = min(max((v - lo) / span, 0.0), 1.0)
        pixels.append(tuple(round(d[i] + (l[i] - d[i]) * t) for i in range(3)))
    out = Image.new("RGB", im.size)
    out.putdata(pixels)
    return out


def palette(swatches: list[tuple[str, int]], seed: str) -> Image.Image:
    if len(swatches) > GRID * GRID:
        raise SystemExit(f"palette has {len(swatches)} swatches, max {GRID * GRID}")
    rng = random.Random(seed)
    im = Image.new("RGB", (SWATCH * GRID, SWATCH * GRID), (255, 0, 255))
    px = im.load()
    for i, (_, colour) in enumerate(swatches):
        base = rgb(colour)
        x0, y0 = (i % GRID) * SWATCH, (i // GRID) * SWATCH
        for y in range(SWATCH):
            for x in range(SWATCH):
                k = 1.0 + rng.uniform(-NOISE, NOISE)
                px[x0 + x, y0 + y] = tuple(min(255, round(c * k)) for c in base)
    return im


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    for name, src, dark, light in RAMPS:
        ramp(src, dark, light).save(OUT / f"{name}.png")
        print(f"[env_textures] {name}.png <- {src.name}")
    for place, swatches in PALETTES.items():
        palette(swatches, seed=place).save(OUT / f"{place}_props.png")
        print(f"[env_textures] {place}_props.png ({len(swatches)} swatches)")


if __name__ == "__main__":
    main()
