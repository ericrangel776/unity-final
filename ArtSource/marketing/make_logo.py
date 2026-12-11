"""Draws the game's logo and the itch.io cover from code (Pillow only).

    python ArtSource/marketing/make_logo.py [background_shot.png]

Writes ArtSource/marketing/logo.png (transparent) and cover.png (630x500, itch.io's cover size). The cover's
background is a LookDevCapture shot (default TestResults/screens/belfry_04_chime_retro.png): run
LookDevCapture.CaptureBelfry first. Palette: Belfry's colours from docs/design/art-direction.md.
"""

import math
import random
import sys
from collections.abc import Callable
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
FONTS = Path("C:/Windows/Fonts")
DEFAULT_SHOT = ROOT / "TestResults" / "screens" / "belfry_04_chime_retro.png"
# Belfry and Nico together in the default shot (x0, y0, x1, y1), measured from their brass, verdigris and blue pixels.
SCENE_BOX = (700, 150, 1000, 560)

Color = tuple[int, int, int, int]
INK: Color = (22, 20, 30, 255)
IVORY: Color = (239, 230, 210, 255)
BRASS: Color = (184, 145, 58, 255)
BRASS_LIGHT: Color = (240, 206, 116, 255)
VERDIGRIS: Color = (78, 140, 122, 255)
CLUBS: Color = (30, 90, 60, 255)
STONE: Color = (140, 133, 120, 255)
RED: Color = (176, 52, 48, 255)
NIGHT: Color = (14, 12, 22, 255)


def font(name: str, size: int) -> ImageFont.FreeTypeFont:
    return ImageFont.truetype(str(FONTS / name), size)


# ---------- shapes ----------


def dial(
    d: ImageDraw.ImageDraw, cx: float, cy: float, r: float, hours: tuple[float, float]
) -> None:
    """Belfry's clock face: brass rim, ivory face, ticks and two brass hands."""
    rim = max(3, int(r / 10))
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=BRASS, outline=INK, width=rim)
    ri = r * 0.8
    d.ellipse(
        (cx - ri, cy - ri, cx + ri, cy + ri),
        fill=IVORY,
        outline=INK,
        width=max(2, int(r / 18)),
    )
    for i in range(12):
        a = i / 12 * math.tau
        r0, r1 = ri * (0.70 if i % 3 == 0 else 0.82), ri * 0.94
        d.line(
            (
                cx + math.sin(a) * r0,
                cy - math.cos(a) * r0,
                cx + math.sin(a) * r1,
                cy - math.cos(a) * r1,
            ),
            fill=INK,
            width=max(2, int(r / (9 if i % 3 == 0 else 16))),
        )
    hour, minute = hours
    for value, length, width in ((hour / 12, 0.52, r / 6), (minute / 12, 0.8, r / 9)):
        a = value * math.tau
        tip = (cx + math.sin(a) * ri * length, cy - math.cos(a) * ri * length)
        d.line((cx, cy, *tip), fill=INK, width=max(3, int(width)) + 4)
        d.line((cx, cy, *tip), fill=BRASS_LIGHT, width=max(2, int(width)))
    d.ellipse((cx - r * 0.12, cy - r * 0.12, cx + r * 0.12, cy + r * 0.12), fill=INK)


def bell(d: ImageDraw.ImageDraw, cx: float, cy: float, s: float) -> None:
    """A brass bell (Belfry's Bell cards, the heavy 8s and 9s)."""
    pts = [(cx - 0.18 * s, cy - 0.78 * s), (cx + 0.18 * s, cy - 0.78 * s)]
    for i in range(9):  # the flared right side, top to lip
        t = i / 8
        pts.append((cx + (0.22 + 0.5 * t**2.2) * s, cy + (-0.7 + 1.35 * t) * s))
    left = [(2 * cx - x, y) for x, y in reversed(pts[2:])]
    shape = pts + left
    d.polygon(shape, fill=BRASS, outline=INK, width=5)
    d.line(
        (cx - 0.62 * s, cy + 0.5 * s, cx + 0.62 * s, cy + 0.5 * s), fill=INK, width=5
    )
    d.line(
        (cx - 0.08 * s, cy - 0.55 * s, cx - 0.2 * s, cy + 0.35 * s),
        fill=BRASS_LIGHT,
        width=6,
    )  # shine
    d.ellipse(
        (cx - 0.14 * s, cy + 0.6 * s, cx + 0.14 * s, cy + 0.88 * s), fill=INK
    )  # clapper
    d.ellipse(
        (cx - 0.13 * s, cy - 0.98 * s, cx + 0.13 * s, cy - 0.74 * s),
        outline=INK,
        width=6,
    )  # crown loop


def blank_ring(d: ImageDraw.ImageDraw, cx: float, cy: float, s: float) -> None:
    """The 0, the Blank that breaks anything: an empty red ring."""
    box = (cx - 0.55 * s, cy - 0.72 * s, cx + 0.55 * s, cy + 0.72 * s)
    d.ellipse(box, outline=INK, width=int(0.24 * s))
    inner = (box[0] + 4, box[1] + 4, box[2] - 4, box[3] - 4)
    d.ellipse(inner, outline=RED, width=int(0.24 * s) - 8)


def tower(d: ImageDraw.ImageDraw, cx: float, top: float, bottom: float) -> None:
    """A clock tower: verdigris spire, stone body with courses, a door, and the dial."""
    h = bottom - top
    roof_y, spire_y = top + 0.36 * h, top + 0.08 * h
    half = 0.17 * h
    d.polygon(
        [
            (cx - half, bottom),
            (cx - half * 0.85, roof_y),
            (cx + half * 0.85, roof_y),
            (cx + half, bottom),
        ],
        fill=STONE,
        outline=INK,
        width=5,
    )
    for y in range(int(roof_y + 0.25 * h), int(bottom) - 6, int(0.08 * h)):
        d.line((cx - half * 0.88, y, cx + half * 0.88, y), fill=INK, width=2)
    d.rounded_rectangle(
        (cx - 0.055 * h, bottom - 0.17 * h, cx + 0.055 * h, bottom),
        int(0.05 * h),
        fill=INK,
    )
    d.polygon(
        [(cx - half * 1.3, roof_y + 6), (cx, spire_y), (cx + half * 1.3, roof_y + 6)],
        fill=VERDIGRIS,
        outline=INK,
        width=5,
    )
    d.line((cx, spire_y, cx, top), fill=INK, width=6)
    d.ellipse((cx - 9, top - 9, cx + 9, top + 9), fill=BRASS, outline=INK, width=3)
    dial(d, cx, roof_y + 0.17 * h, 0.13 * h, hours=(10, 2))


# ---------- cards ----------

Art = Callable[[ImageDraw.ImageDraw, int, int], None]


def card(w: int, h: int, index: str, art: Art) -> Image.Image:
    """A playing card: ivory face, ink border, brass inner frame, one corner index, and art in the middle."""
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((0, 0, w - 1, h - 1), 26, fill=INK)
    d.rounded_rectangle((7, 7, w - 8, h - 8), 20, fill=IVORY)
    d.rounded_rectangle((22, 22, w - 23, h - 23), 12, outline=BRASS, width=5)
    if index:
        d.text((40, 30), index, font=font("CASTELAR.TTF", 62), fill=INK)
    art(d, w, h)
    return img


def crack_path(w: int, h: int, seed: int) -> list[tuple[float, float]]:
    """A jagged line from the top edge to the bottom edge, leaning left."""
    rnd = random.Random(seed)
    x, y = w * 0.70, -4.0
    pts = [(x, y)]
    while y < h:
        y += rnd.uniform(0.07, 0.12) * h
        x += rnd.uniform(-0.12, 0.05) * w
        pts.append((x, min(y, h + 4.0)))
    return pts


def broken(
    img: Image.Image,
    crack: list[tuple[float, float]],
    gap: tuple[int, int],
    turn: float,
) -> Image.Image:
    """Splits a card along the crack and pulls the right piece away (shifted by gap, turned by turn degrees)."""
    w, h = img.size
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).polygon(crack + [(w + 10, h + 10), (w + 10, -10)], fill=255)
    right = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    right.paste(img, (0, 0), mask)
    left = img.copy()
    left.putalpha(_min_alpha(img, mask))
    pad = 60
    out = Image.new("RGBA", (w + 2 * pad, h + 2 * pad), (0, 0, 0, 0))
    out.alpha_composite(_edged(left), (pad, pad))
    piece = _edged(right).rotate(
        turn, resample=Image.BICUBIC, center=(w * 0.7, h * 0.1)
    )
    out.alpha_composite(piece, (pad + gap[0], pad + gap[1]))
    return out


def _min_alpha(img: Image.Image, right_mask: Image.Image) -> Image.Image:
    """The left piece's alpha: the card's own alpha outside the right piece."""
    inv = right_mask.point(lambda a: 255 - a)
    return Image.composite(img.getchannel("A"), Image.new("L", img.size, 0), inv)


def _edged(piece: Image.Image) -> Image.Image:
    """Inks the torn edge: an outline wherever the piece's alpha ends."""
    a = piece.getchannel("A")
    edge = a.filter(ImageFilter.MaxFilter(9))
    ink = Image.new("RGBA", piece.size, INK)
    ink.putalpha(edge)
    ink.alpha_composite(piece)
    return ink


# ---------- text ----------


def glow(
    canvas: Image.Image, mask: Image.Image, radius: int, color: Color, strength: float
) -> None:
    halo = Image.new("RGBA", canvas.size, color)
    halo.putalpha(
        mask.filter(ImageFilter.MaxFilter(radius | 1))
        .filter(ImageFilter.GaussianBlur(radius))
        .point(lambda a: int(a * strength))
    )
    canvas.alpha_composite(halo)


def brass_text(
    canvas: Image.Image,
    xy: tuple[float, float],
    text: str,
    f: ImageFont.FreeTypeFont,
    stroke: int,
) -> None:
    """Text in a vertical brass gradient over a thick ink outline and a verdigris drop shadow."""
    w, h = canvas.size
    d = ImageDraw.Draw(canvas)
    d.text(
        (xy[0] + 7, xy[1] + 9),
        text,
        font=f,
        fill=CLUBS,
        stroke_width=stroke,
        stroke_fill=CLUBS,
        anchor="mm",
    )
    d.text(
        xy, text, font=f, fill=INK, stroke_width=stroke, stroke_fill=INK, anchor="mm"
    )
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).text(xy, text, font=f, fill=255, anchor="mm")
    box = mask.getbbox()
    if box is None:
        return
    grad = Image.new("RGBA", (w, h), BRASS)
    gd = ImageDraw.Draw(grad)
    y0, y1 = box[1], box[3]
    for y in range(y0, y1 + 1):
        t = (y - y0) / max(1, y1 - y0)
        top, bottom = (BRASS_LIGHT, BRASS) if t < 0.55 else (BRASS, (150, 112, 40, 255))
        k = t / 0.55 if t < 0.55 else (t - 0.55) / 0.45
        gd.line(
            (0, y, w, y),
            fill=tuple(int(top[i] + (bottom[i] - top[i]) * k) for i in range(3))
            + (255,),
        )
    canvas.paste(grad, (0, 0), mask)


def world(
    canvas: Image.Image, cx: float, cy: float, f: ImageFont.FreeTypeFont, stroke: int
) -> None:
    """WORLD, its O drawn as Belfry's clock face."""
    d = ImageDraw.Draw(canvas)
    parts = ["W", "O", "RLD"]
    widths = [d.textlength(p, font=f) for p in parts]
    gap = 4
    x = cx - (sum(widths) + 2 * gap) / 2
    for p, wd in zip(parts, widths):
        if p == "O":
            r = f.size * 0.41
            ox, oy = x + wd / 2, cy + f.size * 0.01
            d.ellipse((ox - r + 7, oy - r + 9, ox + r + 7, oy + r + 9), fill=CLUBS)
            d.ellipse(
                (
                    ox - r - stroke + 4,
                    oy - r - stroke + 4,
                    ox + r + stroke - 4,
                    oy + r + stroke - 4,
                ),
                fill=INK,
            )
            dial(d, ox, oy, r, hours=(11, 7))
        else:
            brass_text(canvas, (x + wd / 2, cy), p, f, stroke)
        x += wd + gap


# ---------- logo ----------


def make_logo() -> Image.Image:
    W, H = 1200, 900
    logo = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cw, ch = 240, 345

    def bell_art(d: ImageDraw.ImageDraw, w: int, h: int) -> None:
        bell(d, w / 2, h / 2 + 18, 95)

    def zero_art(d: ImageDraw.ImageDraw, w: int, h: int) -> None:
        blank_ring(d, w / 2, h / 2 + 10, 112)

    def tower_art(d: ImageDraw.ImageDraw, w: int, h: int) -> None:
        tower(d, w / 2, 70, h - 52)

    big_w, big_h = 290, 418
    middle = card(big_w, big_h, "", tower_art)
    middle = broken(middle, crack_path(big_w, big_h, seed=11), gap=(16, -10), turn=-5)

    layout = [
        (card(cw, ch, "9", bell_art), -18, (W // 2 - 215, 280)),
        (card(cw, ch, "0", zero_art), 18, (W // 2 + 215, 280)),
        (middle, 0, (W // 2 + 4, 240)),
    ]
    for img, angle, (cx, cy) in layout:
        rot = img.rotate(angle, resample=Image.BICUBIC, expand=True)
        shadow = Image.new("RGBA", rot.size, (0, 0, 0, 0))
        shadow.putalpha(rot.getchannel("A").point(lambda a: int(a * 0.5)))
        shadow = shadow.filter(ImageFilter.GaussianBlur(12))
        logo.alpha_composite(
            shadow, (cx - rot.width // 2 + 12, cy - rot.height // 2 + 18)
        )
        logo.alpha_composite(rot, (cx - rot.width // 2, cy - rot.height // 2))

    title = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    td = ImageDraw.Draw(title)
    the = font("CASTELAR.TTF", 58)
    td.text(
        (W // 2, 452),
        "THE",
        font=the,
        fill=IVORY,
        stroke_width=8,
        stroke_fill=INK,
        anchor="mm",
    )
    world(title, W // 2, 560, font("CASTELAR.TTF", 168), 12)
    small = font("BOD_I.TTF", 70)
    tw = td.textlength("that once", font=small)
    for side in (-1, 1):
        x0, x1 = W // 2 + side * (tw / 2 + 26), W // 2 + side * (tw / 2 + 200)
        td.line((x0, 668, x1, 668), fill=INK, width=12)
        td.line((x0, 668, x1, 668), fill=BRASS, width=5)
        td.regular_polygon((x1, 668, 13), 4, fill=BRASS, outline=INK, width=4)
    td.text(
        (W // 2, 662),
        "that once",
        font=small,
        fill=IVORY,
        stroke_width=7,
        stroke_fill=INK,
        anchor="mm",
    )
    brass_text(title, (W // 2, 752), "STOOD", font("CASTELAR.TTF", 134), 12)

    glow(
        logo, title.getchannel("A"), 22, NIGHT, 0.85
    )  # keeps the title readable on any background
    logo.alpha_composite(title)
    box = logo.getbbox()
    return logo.crop(box) if box else logo


# ---------- cover ----------


def make_cover(logo: Image.Image, shot: Path) -> Image.Image:
    W, H = 630, 500
    src = Image.open(shot).convert("RGBA")
    # 1:1 pixels (the DS look survives). The scene (Belfry, and Nico at its feet) sits on the right; the logo on the
    # left. SCENE_BOX is both characters' box in the default shot.
    x0, y0, _, y1 = SCENE_BOX
    # Belfry starts just right of the logo; Nico stands near the right edge.
    left = x0 - int(W * 0.52)
    top = (y0 + y1) // 2 - int(H * 0.5)
    cover = src.crop((left, top, left + W, top + H))

    shade = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shade)
    for x in range(W):  # darken the left side, under the logo
        t = max(0.0, 1 - x / (W * 0.55))
        sd.line((x, 0, x, H), fill=NIGHT[:3] + (int(225 * t**1.1),))
    cover.alpha_composite(shade)
    vig = Image.new("L", (W, H), 255)
    ImageDraw.Draw(vig).ellipse((-W * 0.2, -H * 0.1, W * 1.2, H * 1.25), fill=0)
    dark = Image.new("RGBA", (W, H), NIGHT)
    dark.putalpha(
        vig.filter(ImageFilter.GaussianBlur(70)).point(lambda a: int(a * 0.75))
    )
    cover.alpha_composite(dark)

    lh = int(H * 0.74)
    lw = int(logo.width * lh / logo.height)
    lg = logo.resize((lw, lh), Image.LANCZOS)
    cover.alpha_composite(lg, (8, (H - lh) // 2))
    return cover.convert("RGB")


def main() -> None:
    shot = Path(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT_SHOT
    logo = make_logo()
    logo.save(HERE / "logo.png")
    make_cover(logo, shot).save(HERE / "cover.png")
    print(f"wrote {HERE / 'logo.png'} {logo.size} and {HERE / 'cover.png'}")


if __name__ == "__main__":
    main()
