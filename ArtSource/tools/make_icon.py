"""Draws the app icon: Belfry's clock face (the logo's O) on a night tile, cracked across.

    python ArtSource/tools/make_icon.py

Writes Assets/_Project/Art/Icons/app_icon.png (1024 px, transparent corners). ReleaseSettings sets it as the
player's icon. Palette: Belfry's colours from docs/design/art-direction.md.
"""

import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "_Project" / "Art" / "Icons" / "app_icon.png"
SIZE = 1024
SS = 2  # drawn at 2x, then downsampled, for smooth edges

INK = (22, 20, 30, 255)
NIGHT = (30, 27, 44, 255)
IVORY = (239, 230, 210, 255)
BRASS = (184, 145, 58, 255)
BRASS_LIGHT = (240, 206, 116, 255)
VERDIGRIS = (78, 140, 122, 255)


def hand(
    d: ImageDraw.ImageDraw,
    c: float,
    r: float,
    value: float,
    length: float,
    width: float,
) -> None:
    a = value * math.tau
    tip = (c + math.sin(a) * r * length, c - math.cos(a) * r * length)
    d.line((c, c, *tip), fill=INK, width=int(width * 1.9))
    d.line((c, c, *tip), fill=BRASS_LIGHT, width=int(width))


def make_icon() -> Image.Image:
    s = SIZE * SS
    c = s / 2
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # the tile: night with a verdigris rim
    d.rounded_rectangle((0, 0, s - 1, s - 1), int(s * 0.2), fill=INK)
    d.rounded_rectangle(
        (s * 0.03, s * 0.03, s * 0.97, s * 0.97), int(s * 0.18), fill=VERDIGRIS
    )
    d.rounded_rectangle(
        (s * 0.055, s * 0.055, s * 0.945, s * 0.945), int(s * 0.16), fill=NIGHT
    )

    # the dial: a brass rim, an ivory face, quarter ticks bold
    r = s * 0.38
    d.ellipse(
        (c - r - s * 0.02, c - r - s * 0.02, c + r + s * 0.02, c + r + s * 0.02),
        fill=INK,
    )
    d.ellipse((c - r, c - r, c + r, c + r), fill=BRASS)
    rh = r * 0.9  # a light arc along the top of the rim
    d.arc(
        (c - rh, c - rh, c + rh, c + rh),
        205,
        335,
        fill=BRASS_LIGHT,
        width=int(r * 0.07),
    )
    ri = r * 0.8
    d.ellipse(
        (
            c - ri - s * 0.012,
            c - ri - s * 0.012,
            c + ri + s * 0.012,
            c + ri + s * 0.012,
        ),
        fill=INK,
    )
    d.ellipse((c - ri, c - ri, c + ri, c + ri), fill=IVORY)
    for i in range(12):
        a = i / 12 * math.tau
        quarter = i % 3 == 0
        r0, r1 = ri * (0.7 if quarter else 0.82), ri * 0.94
        d.line(
            (
                c + math.sin(a) * r0,
                c - math.cos(a) * r0,
                c + math.sin(a) * r1,
                c - math.cos(a) * r1,
            ),
            fill=INK,
            width=int(s * (0.026 if quarter else 0.012)),
        )
    hand(d, c, ri, 11 / 12, 0.52, s * 0.034)  # hour
    hand(d, c, ri, 7 / 12, 0.8, s * 0.024)  # minute
    d.ellipse((c - s * 0.04, c - s * 0.04, c + s * 0.04, c + s * 0.04), fill=INK)

    # the crack: the world that broke, across the face from the rim
    crack = [
        (0.70, 0.17),
        (0.62, 0.30),
        (0.66, 0.36),
        (0.56, 0.47),
        (0.60, 0.53),
        (0.50, 0.64),
        (0.53, 0.70),
    ]
    pts = [(x * s, y * s) for x, y in crack]
    d.line(pts, fill=INK, width=int(s * 0.016), joint="curve")

    img = img.resize((SIZE, SIZE), Image.LANCZOS)
    return img.filter(ImageFilter.UnsharpMask(radius=1.2, percent=60, threshold=2))


def main() -> None:
    OUT.parent.mkdir(parents=True, exist_ok=True)
    make_icon().save(OUT)
    print(f"wrote {OUT}")


if __name__ == "__main__":
    main()
