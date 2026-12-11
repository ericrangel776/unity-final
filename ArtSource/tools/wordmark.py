"""The M5.9 pixel wordmark and the title's three cards (docs/specs/m5.9-ui-brand.md, Wordmark).

Usage (from the repo root): python ArtSource/tools/wordmark.py [--compare DIR]

Both are traced down from our own marketing logo (ArtSource/marketing/make_logo.py), not drawn freehand: the logo's
shapes are rendered large with its own drawing code, then reduced to the 640x360 UI grid and re-inked at 1x.
- Text: each letter's fill is rendered as a mask, box-reduced and thresholded, then given a GoldLight top row, a
  1-px Ink outline and a 1-px Clubs drop shadow. The O of WORLD (a clock face) and the brass rules are redrawn at 1x,
  because a reduced circle or hairline comes out ragged.
- Cards: rendered at the logo's size and tilt, reduced by colour coverage (thin ink and gold lines win over the fill
  they cross, so borders survive), then their silhouette is re-inked.
build_ui_atlas.py writes the results with the rest of the UI kit. --compare writes the logo next to the 1x and 3x
drafts for review.
"""

import argparse
import importlib.util
import math
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
_spec = importlib.util.spec_from_file_location(
    "make_logo", ROOT / "ArtSource" / "marketing" / "make_logo.py"
)
assert _spec is not None and _spec.loader is not None
logo = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(logo)

Color = tuple[int, int, int, int]


def _hex(rgb: int) -> Color:
    return ((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF, 255)


CLEAR: Color = (0, 0, 0, 0)
INK = _hex(0x2A2238)
IVORY = _hex(0xEFE6D2)
IVORY_SHADE = _hex(0xD8CDB4)
GOLD = _hex(0xC9A04A)
GOLD_LIGHT = _hex(0xF0CE74)
GOLD_DARK = _hex(0x96702A)
CLUBS = _hex(0x1E5A3C)
# Card art colours from the logo (Belfry's palette in art-direction.md); not UI tokens.
VERDIGRIS = _hex(0x4E8C7A)
STONE = _hex(0x8C8578)
RED = _hex(0xB03430)

# The wordmark's width in UI pixels (the spec's ~200x116).
WORDMARK_WIDTH = 200
# A title card's width in UI pixels, before its tilt.
CARD_WIDTH = 38

Mask = set[tuple[int, int]]


# ---------- tracing ----------


def trace_mask(mask: Image.Image, size: tuple[int, int], threshold: float) -> Mask:
    """The pixels of a high-res L mask, box-reduced to size, whose coverage reaches threshold."""
    small = mask.resize(size, Image.BOX)
    w, h = size
    px = small.load()
    return {(x, y) for y in range(h) for x in range(w) if px[x, y] >= threshold * 255}


def ring(mask: Mask, diagonal: bool = True) -> Mask:
    """The 1-px ring around mask (8-neighbour by default)."""
    steps = [(-1, 0), (1, 0), (0, -1), (0, 1)]
    if diagonal:
        steps += [(-1, -1), (1, -1), (-1, 1), (1, 1)]
    return {(x + dx, y + dy) for x, y in mask for dx, dy in steps} - mask


def shift(mask: Mask, dx: int, dy: int) -> Mask:
    return {(x + dx, y + dy) for x, y in mask}


def paint(img: Image.Image, mask: Mask, color: Color, dx: int = 0, dy: int = 0) -> None:
    w, h = img.size
    px = img.load()
    for x, y in mask:
        if 0 <= x + dx < w and 0 <= y + dy < h:
            px[x + dx, y + dy] = color


def disc(cx: float, cy: float, r: float) -> Mask:
    """The pixels whose centres lie within r of (cx, cy)."""
    out: Mask = set()
    for y in range(math.floor(cy - r) - 1, math.ceil(cy + r) + 2):
        for x in range(math.floor(cx - r) - 1, math.ceil(cx + r) + 2):
            if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r:
                out.add((x, y))
    return out


def line(x0: float, y0: float, x1: float, y1: float) -> Mask:
    """A 1-px line from (x0, y0) to (x1, y1), pixel centres."""
    n = max(1, round(max(abs(x1 - x0), abs(y1 - y0))))
    return {
        (round(x0 + (x1 - x0) * i / n), round(y0 + (y1 - y0) * i / n))
        for i in range(n + 1)
    }


# ---------- the wordmark ----------


# Every traced letter is rendered with a same-colour stroke: Castellar's hairlines and its engraved inline would
# otherwise vanish or break up at 1/4 size, and the logo itself reads as heavy letters in a thick outline.
BOLD = {"fill": 255, "stroke_width": 5, "stroke_fill": 255}
BOLD_SMALL = {"fill": 255, "stroke_width": 2, "stroke_fill": 255}


def _lines(mask: Mask) -> list[Mask]:
    """Splits mask into its lines of text: runs of rows that hold pixels, cut at empty rows."""
    rows = sorted({y for _, y in mask})
    groups: list[list[int]] = []
    for y in rows:
        if groups and y == groups[-1][-1] + 1:
            groups[-1].append(y)
        else:
            groups.append([y])
    return [{(x, y) for x, y in mask if g[0] <= y <= g[-1]} for g in groups]


class _Layer:
    """High-res fill masks of the logo's title, in the logo's own coordinates (make_logo.make_logo)."""

    W, H = 1200, 900

    def __init__(self) -> None:
        self.gold = Image.new("L", (self.W, self.H), 0)
        self.ivory = Image.new("L", (self.W, self.H), 0)
        self.clock: tuple[float, float, float] = (0.0, 0.0, 0.0)
        self.rules: list[tuple[float, float, float]] = []  # (x0, x1, y)
        cx = self.W // 2
        g, i = ImageDraw.Draw(self.gold), ImageDraw.Draw(self.ivory)
        i.text(
            (cx, 452),
            "THE",
            font=logo.font("CASTELAR.TTF", 58),
            anchor="mm",
            **BOLD_SMALL,
        )
        f = logo.font("CASTELAR.TTF", 168)
        parts = ["W", "O", "RLD"]
        widths = [g.textlength(p, font=f) for p in parts]
        x = cx - (sum(widths) + 8) / 2
        for p, wd in zip(parts, widths):
            if p == "O":
                self.clock = (x + wd / 2, 560 + f.size * 0.01, f.size * 0.41 + 12)
            else:
                g.text((x + wd / 2, 560), p, font=f, anchor="mm", **BOLD)
            x += wd + 4
        small = logo.font("BOD_I.TTF", 70)
        tw = i.textlength("that once", font=small)
        i.text((cx, 662), "that once", font=small, fill=255, anchor="mm")
        for side in (-1, 1):
            x0, x1 = cx + side * (tw / 2 + 26), cx + side * (tw / 2 + 200)
            self.rules.append((min(x0, x1), max(x0, x1), 668))
        g.text(
            (cx, 752),
            "STOOD",
            font=logo.font("CASTELAR.TTF", 134),
            anchor="mm",
            **BOLD,
        )

    def box(self) -> tuple[int, int, int, int]:
        both = Image.new("L", (self.W, self.H), 0)
        both.paste(255, mask=self.gold)
        both.paste(255, mask=self.ivory)
        bx = both.getbbox()
        assert bx is not None
        cx, cy, r = self.clock
        x0 = min(bx[0], *(r0 for r0, _, _ in self.rules), cx - r)
        x1 = max(bx[2], *(r1 for _, r1, _ in self.rules), cx + r)
        return (
            int(x0),
            int(min(bx[1], cy - r)),
            math.ceil(x1),
            int(max(bx[3], cy + r)),
        )


def wordmark() -> Image.Image:
    """THE / WORLD / that once / STOOD at 1x: gold (ivory for THE and "that once"), inked, with a Clubs shadow."""
    layer = _Layer()
    x0, y0, x1, y1 = layer.box()
    scale = (WORDMARK_WIDTH - 4) / (x1 - x0)  # 1 px of outline and shadow each side
    size = (round((x1 - x0) * scale), round((y1 - y0) * scale))

    def reduce(mask: Image.Image, threshold: float) -> Mask:
        return shift(trace_mask(mask.crop((x0, y0, x1, y1)), size, threshold), 2, 1)

    def to_px(x: float, y: float) -> tuple[float, float]:
        return ((x - x0) * scale + 2, (y - y0) * scale + 1)

    gold = reduce(layer.gold, 0.42)
    ivory = reduce(layer.ivory, 0.38)

    # The clock O: gold rim, ivory face, ink ticks and hands (11 and 7 o'clock, as in the logo).
    ccx, ccy = to_px(layer.clock[0], layer.clock[1])
    # Snapped to a pixel centre with a whole radius, so the rings come out even.
    ccx, ccy = math.floor(ccx) + 0.5, math.floor(ccy) + 0.5
    cr = round(layer.clock[2] * scale)
    outer = disc(ccx, ccy, cr)
    face = disc(ccx, ccy, cr - 3)
    cx_px, cy_px = math.floor(ccx), math.floor(ccy)
    clock_ink: Mask = set()
    for i in range(4):  # 12, 3, 6 and 9: two-pixel ticks
        dx, dy = ((0, -1), (1, 0), (0, 1), (-1, 0))[i]
        for k in (cr - 4, cr - 5):
            clock_ink.add((cx_px + dx * k, cy_px + dy * k))
    for value, length in ((11 / 12, 0.5), (7 / 12, 0.75)):
        a = value * math.tau
        tip = (
            cx_px + math.sin(a) * (cr - 3) * length,
            cy_px - math.cos(a) * (cr - 3) * length,
        )
        hand = line(cx_px, cy_px, *tip)
        clock_ink |= hand | (
            shift(hand, 1, 0) if value > 0.75 else set()
        )  # the hour hand is 2 px
    clock_ink |= {
        (cx_px + dx, cy_px + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)
    }  # the hub

    # The brass rules either side of "that once", with diamond end caps.
    rules: Mask = set()
    caps: Mask = set()
    for rx0, rx1, ry in layer.rules:
        (a, y), (b, _) = to_px(rx0, ry), to_px(rx1, ry)
        y = math.floor(y)
        rules |= {(x, y) for x in range(round(a), round(b) + 1)}
        end = round(b) if rx0 > _Layer.W / 2 else round(a)
        caps |= {
            (end + dx, y + dy) for dx, dy in ((0, -1), (-1, 0), (0, 0), (1, 0), (0, 1))
        }

    solid = gold | ivory | outer | rules | caps
    outline = ring(solid)
    img = Image.new("RGBA", (WORDMARK_WIDTH, size[1] + 4), CLEAR)
    shadowed = gold | outer
    paint(img, ring(shadowed) | shadowed, CLUBS, 1, 1)
    paint(img, outline, INK)
    # The logo's brass gradient as bands, per line of text: light at the top, dark at the foot.
    for band in _lines(gold):
        top, bottom = min(y for _, y in band), max(y for _, y in band)
        for x, y in band:
            k = (y - top) / max(1, bottom - top)
            light = k < 0.3 or (x, y - 1) not in gold
            paint(
                img, {(x, y)}, GOLD_LIGHT if light else GOLD if k < 0.75 else GOLD_DARK
            )
    paint(img, ivory, IVORY)
    paint(img, rules | caps, GOLD)
    paint(img, outer, GOLD)
    paint(img, ring(face, diagonal=False) & outer, INK)
    paint(img, face, IVORY)
    paint(img, clock_ink, INK)
    box = img.getbbox()
    return img.crop(box) if box else img


# ---------- the cards ----------

# Logo colour -> UI colour, for classifying the logo's render.
_CARD_CLASSES: list[tuple[tuple[int, int, int], Color]] = [
    (logo.INK[:3], INK),
    (logo.IVORY[:3], IVORY),
    (logo.BRASS[:3], GOLD),
    (logo.BRASS_LIGHT[:3], GOLD_LIGHT),
    (logo.VERDIGRIS[:3], VERDIGRIS),
    (logo.STONE[:3], STONE),
    (logo.RED[:3], RED),
]
# Thin features first: a class wins a pixel once it covers this much of it.
_CARD_PRIORITY: list[tuple[Color, float]] = [
    (INK, 0.30),
    (RED, 0.30),
    (GOLD, 0.30),
    (GOLD_LIGHT, 0.35),
]


def trace_card(src: Image.Image, scale: float) -> Image.Image:
    """Reduces an RGBA render by colour coverage, then inks its silhouette."""
    w, h = src.size
    size = (max(1, round(w * scale)), max(1, round(h * scale)))
    rgb = src.convert("RGB").load()
    alpha = src.getchannel("A").load()
    masks = {c: Image.new("L", (w, h), 0) for _, c in _CARD_CLASSES}
    mpx = {c: m.load() for c, m in masks.items()}
    for y in range(h):
        for x in range(w):
            if alpha[x, y] < 128:
                continue
            r, g, b = rgb[x, y]
            best = min(
                _CARD_CLASSES,
                key=lambda k: (
                    (k[0][0] - r) ** 2 + (k[0][1] - g) ** 2 + (k[0][2] - b) ** 2
                ),
            )
            mpx[best[1]][x, y] = 255
    cover = {c: m.resize(size, Image.BOX).load() for c, m in masks.items()}
    acov = src.getchannel("A").resize(size, Image.BOX).load()
    out = Image.new("RGBA", size, CLEAR)
    opx = out.load()
    solid: Mask = set()
    for y in range(size[1]):
        for x in range(size[0]):
            if acov[x, y] < 128:
                continue
            pick = next(
                (c for c, t in _CARD_PRIORITY if cover[c][x, y] >= t * 255), None
            )
            if pick is None:
                pick = max(cover, key=lambda c: cover[c][x, y])
            opx[x, y] = pick
            solid.add((x, y))
    edge = {(x, y) for x, y in solid if ring({(x, y)}, diagonal=False) - solid}
    paint(out, edge, INK)
    return out


def _card_render(index: str, art: str) -> tuple[Image.Image, float]:
    """One logo card at the logo's size (make_logo.make_logo), and its tilt."""
    cw, ch = 240, 345
    if art in ("bell", "zero"):
        draw = (
            (lambda d, w, h: logo.bell(d, w / 2, h / 2 + 18, 95))
            if art == "bell"
            else (lambda d, w, h: logo.blank_ring(d, w / 2, h / 2 + 10, 112))
        )
        img = logo.card(cw, ch, "", draw)
        # The logo's thin serif index breaks up when reduced: the same corner, set heavier.
        ImageDraw.Draw(img).text(
            (38, 26),
            index,
            font=logo.font("CASTELAR.TTF", 78),
            fill=logo.INK,
            stroke_width=6,
            stroke_fill=logo.INK,
        )
        return img, -18.0 if art == "bell" else 18.0
    big_w, big_h = 290, 418
    middle = logo.card(
        big_w, big_h, "", lambda d, w, h: logo.tower(d, w / 2, 70, h - 52)
    )
    return logo.broken(
        middle, logo.crack_path(big_w, big_h, seed=11), gap=(16, -10), turn=-5
    ), 0.0


def title_card(name: str) -> Image.Image:
    """The title fan's cards: "bell" (the 9), "belfry" (the cracked tower) and "zero" (the red 0), tilted as in the logo."""
    index = {"bell": "9", "zero": "0", "belfry": ""}[name]
    img, angle = _card_render(index, name)
    if angle:
        img = img.rotate(angle, resample=Image.BICUBIC, expand=True)
    trimmed = img.crop(img.getbbox())
    return trace_card(trimmed, CARD_WIDTH / 240)


TITLE_CARDS = ("bell", "belfry", "zero")


def compare(path: Path) -> None:
    """The logo (reduced to the drafts' height) next to the wordmark and cards at 1x and 3x, on felt."""
    mark = wordmark()
    cards = [title_card(n) for n in TITLE_CARDS]
    art = Image.new(
        "RGBA",
        (
            max(mark.width, sum(c.width for c in cards) + 8),
            mark.height + max(c.height for c in cards) + 4,
        ),
        CLEAR,
    )
    x = (art.width - sum(c.width for c in cards) - 8) // 2
    for c in cards:
        art.alpha_composite(c, (x, 0))
        x += c.width + 4
    art.alpha_composite(mark, ((art.width - mark.width) // 2, art.height - mark.height))
    big = art.resize((art.width * 3, art.height * 3), Image.NEAREST)
    src = Image.open(ROOT / "ArtSource" / "marketing" / "logo.png").convert("RGBA")
    src = src.resize(
        (round(src.width * big.height / src.height), big.height), Image.LANCZOS
    )
    pad = 24
    sheet = Image.new(
        "RGBA",
        (src.width + art.width + big.width + 4 * pad, big.height + 2 * pad),
        (0x1B, 0x1B, 0x1F, 255),
    )
    sheet.alpha_composite(src, (pad, pad))
    sheet.alpha_composite(art, (src.width + 2 * pad, pad))
    sheet.alpha_composite(big, (src.width + art.width + 3 * pad, pad))
    sheet.save(path)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument(
        "--compare", type=Path, required=True, help="folder for wordmark_compare.png"
    )
    args = parser.parse_args()
    args.compare.mkdir(parents=True, exist_ok=True)
    compare(args.compare / "wordmark_compare.png")
    print(f"wordmark_compare.png -> {args.compare}")


if __name__ == "__main__":
    main()
