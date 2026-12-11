"""Build the M5.5 per-place environment textures (docs/specs/m5.5-environment.md) from ArtSource/environment/places.json.

Usage (from the repo root): python ArtSource/tools/build_env_textures.py

Writes ArtSource/environment/tiles/, per place key:
- <key>_side/_cap/_floor.png (terrain): a Kenney tile recoloured onto a [dark, light] ramp from the place's palette.
  Brightness keeps the pixel detail; the ramp puts the colours on the palette (a multiply tint can only darken).
- <key>_<stem>.png (ramps): the same for a textured kit material, by its source texture's file stem.
- <key>_colormap.png (colormap): the mini-arcade 512 px colour map at 128 px, desaturated and darkened.
- <key>_props.png (swatches): a 128 px palette for the flat-colour kit materials, a 4 x 4 grid of 32 px swatches with
  a little pixel noise. Swatch order = env_places.swatch_order(), shared with build_place_props.py.
RoomSetBuilder copies the terrain tiles into Unity; the rest go in through the props_<key>.blend files.
"""

import colorsys
import random
import sys
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from env_places import ENV, GRID, KENNEY, kits_of, load_places, swatch_order

OUT = ENV / "tiles"
SWATCH = 32
NOISE = 0.06  # +-6% brightness per pixel
COLORMAP_SIZE = 128


def rgb(hex_colour: str) -> tuple[int, int, int]:
    h = hex_colour.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


def source_texture(spec: dict, stem: str) -> Path:
    """The kit texture named <stem>.png, from the first kit the place uses that has one."""
    for kit in kits_of(spec):
        path = KENNEY / kit / "models/Textures" / f"{stem}.png"
        if path.is_file():
            return path
    raise SystemExit(f"{spec['place']}: no kit texture {stem}.png in {kits_of(spec)}")


def ramp(src: Path, dark: str, light: str) -> Image.Image:
    im = (
        Image.open(src).convert("RGBA").convert("RGB")
    )  # palette PNGs with transparency go via RGBA
    raw = im.tobytes()
    lum = [
        0.299 * raw[i] + 0.587 * raw[i + 1] + 0.114 * raw[i + 2]
        for i in range(0, len(raw), 3)
    ]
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


def muted_colormap(saturation: float, value: float) -> Image.Image:
    im = (
        Image.open(KENNEY / "mini-arcade/models/Textures/colormap.png")
        .convert("RGBA")
        .convert("RGB")
    )
    im = im.resize((COLORMAP_SIZE, COLORMAP_SIZE), Image.NEAREST)
    raw = im.tobytes()
    pixels = []
    for i in range(0, len(raw), 3):
        h, s, v = colorsys.rgb_to_hsv(raw[i] / 255, raw[i + 1] / 255, raw[i + 2] / 255)
        r2, g2, b2 = colorsys.hsv_to_rgb(h, s * saturation, v * value)
        pixels.append((round(r2 * 255), round(g2 * 255), round(b2 * 255)))
    out = Image.new("RGB", im.size)
    out.putdata(pixels)
    return out


def palette(colours: list[str], seed: str) -> Image.Image:
    rng = random.Random(seed)
    im = Image.new("RGB", (SWATCH * GRID, SWATCH * GRID), (255, 0, 255))
    px = im.load()
    for i, colour in enumerate(colours):
        base = rgb(colour)
        x0, y0 = (i % GRID) * SWATCH, (i // GRID) * SWATCH
        for y in range(SWATCH):
            for x in range(SWATCH):
                k = 1.0 + rng.uniform(-NOISE, NOISE)
                px[x0 + x, y0 + y] = tuple(min(255, round(c * k)) for c in base)
    return im


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    for key, spec in load_places().items():
        written = []
        for slot, (src, dark, light) in spec.get("terrain", {}).items():
            ramp(ENV / src, dark, light).save(OUT / f"{key}_{slot}.png")
            written.append(slot)
        for stem, (dark, light) in spec.get("ramps", {}).items():
            ramp(source_texture(spec, stem), dark, light).save(
                OUT / f"{key}_{stem}.png"
            )
            written.append(stem)
        if "colormap" in spec:
            muted_colormap(
                spec["colormap"]["saturation"], spec["colormap"]["value"]
            ).save(OUT / f"{key}_colormap.png")
            written.append("colormap")
        colours = swatch_order(spec)
        if colours:
            palette(colours, seed=key).save(OUT / f"{key}_props.png")
            written.append(f"props({len(colours)})")
        print(f"[env_textures] {key}: {', '.join(written)}")


if __name__ == "__main__":
    main()
