"""Draws the M5.9 UI frame kit (docs/specs/m5.9-ui-brand.md, Frames and windows) pixel by pixel.

Usage (from the repo root): python ArtSource/tools/build_ui_atlas.py [--preview DIR]

Every sprite is authored at 1x (one pixel = one UI pixel on the 640x360 grid) as a palette-indexed grid or a small
drawing rule, and written as its own PNG to Assets/_Project/Art/Textures/UI/, with ui_sprites.json next to them:
each sprite's 9-slice border (left, bottom, right, top, in pixels, as Unity's spriteBorder) and whether its centre
tiles. The wordmark and the title cards come from wordmark.py. ArtImportRules reads the borders on import; UiSkinBuilder loads the sprites into the UiSkin. --preview writes a
contact sheet at 6x for review.
"""

import argparse
import json
from pathlib import Path

import wordmark
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "_Project" / "Art" / "Textures" / "UI"

Color = tuple[int, int, int, int]


def hex_color(rgb: int, a: int = 255) -> Color:
    return ((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF, a)


# The UI palette (UI/UiPalette.cs is the source of truth; keep these in step).
CLEAR: Color = (0, 0, 0, 0)
FELT = hex_color(0x1B1B1F)
FELT_RAISED = hex_color(0x26262C)
FELT_LINE = hex_color(0x3A3A42)
IVORY = hex_color(0xEFE6D2)
IVORY_SHADE = hex_color(0xD8CDB4)
INK = hex_color(0x2A2238)
GOLD = hex_color(0xC9A04A)
GOLD_LIGHT = hex_color(0xF0CE74)
CARD_BACK = hex_color(0x5B1F2E)
# The card back's lattice: gold mixed 35% into the card back, so header text on it keeps its contrast.
LATTICE = tuple(round(c + (g - c) * 0.35) for c, g in zip(CARD_BACK[:3], GOLD[:3])) + (
    255,
)
WHITE: Color = (255, 255, 255, 255)
# The tintable plate's bevel: a light grey, so the tint shows a darker edge in any colour.
TINT_SHADE: Color = (200, 200, 200, 255)

KEY = {
    ".": CLEAR,
    "k": INK,
    "f": FELT,
    "r": FELT_RAISED,
    "l": FELT_LINE,
    "i": IVORY,
    "s": IVORY_SHADE,
    "g": GOLD,
    "G": GOLD_LIGHT,
    "c": CARD_BACK,
    "x": LATTICE,
    "w": WHITE,
    "t": TINT_SHADE,
}


def from_rows(rows: list[str]) -> Image.Image:
    """A sprite from equal-length rows of palette keys (top row first)."""
    h, w = len(rows), len(rows[0])
    assert all(len(r) == w for r in rows), "ragged rows"
    img = Image.new("RGBA", (w, h), CLEAR)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            img.putpixel((x, y), KEY[ch])
    return img


def ring_box(w: int, h: int, rings: list[str], fill: str) -> list[str]:
    """Rows of a w x h box: rings[0] is the outermost ring's key, then inward; the rest is fill."""
    rows = []
    for y in range(h):
        row = []
        for x in range(w):
            d = min(x, y, w - 1 - x, h - 1 - y)
            row.append(rings[d] if d < len(rings) else fill)
        rows.append("".join(row))
    return rows


def put(rows: list[str], x: int, y: int, ch: str) -> None:
    rows[y] = rows[y][:x] + ch + rows[y][x + 1 :]


def panel_felt() -> tuple[Image.Image, list[int]]:
    """A felt window: 1-px ink edge, felt, a 1-px gold hairline one pixel in, a gold 2x2 pip in each corner."""
    n = 18
    rows = ring_box(n, n, ["k", "f", "g"], "f")
    for cx, cy in ((4, 4), (n - 6, 4), (4, n - 6), (n - 6, n - 6)):
        for dx in (0, 1):
            for dy in (0, 1):
                put(rows, cx + dx, cy + dy, "g")
    return from_rows(rows), [7, 7, 7, 7]


def page_ivory() -> tuple[Image.Image, list[int]]:
    """Ivory paper: 1-px ink edge, an IvoryShade bevel on the bottom and right."""
    n = 10
    rows = ring_box(n, n, ["k"], "i")
    for i in range(1, n - 1):
        put(rows, n - 2, i, "s")  # right
        put(rows, i, n - 2, "s")  # bottom
    return from_rows(rows), [3, 3, 3, 3]


def slip(fill: str, top: str, bottom: str) -> tuple[Image.Image, list[int]]:
    """A command slot with a notched (chamfered) left end, a 1-px top highlight and bottom bevel."""
    w, h = 14, 14
    rows = ring_box(w, h, ["k"], fill)
    for x in range(3, w - 1):
        put(rows, x, 1, top)
        put(rows, x, h - 2, bottom)
    # The notch: a 2-step chamfer on the left corners, outlined in ink.
    for y in range(h):
        cut = max(0, 3 - y, y - (h - 4))
        for x in range(cut):
            put(rows, x, y, ".")
        if cut:
            put(rows, cut, y, "k")
    return from_rows(rows), [5, 4, 3, 4]


def tab_cardback() -> tuple[Image.Image, list[int]]:
    """A header tab in The House's card back: ink edge, a gold rim, oxblood with a diagonal lattice (tiled centre)."""
    border, period = 3, 7
    inner = period * 2
    n = inner + 2 * border
    rows = ring_box(n, n, ["k", "g", "c"], "c")
    for y in range(border, n - border):
        for x in range(border, n - border):
            u, v = x - border, y - border
            if (u + v) % period == 0 or (u - v) % period == 0:
                put(rows, x, y, "x")
    return from_rows(rows), [border, border, border, border]


def chip_key() -> tuple[Image.Image, list[int]]:
    """A small oxblood tab for a hotkey digit: ink edge, a lattice-tone top highlight."""
    n = 10
    rows = ring_box(n, n, ["k"], "c")
    for x in range(1, n - 1):
        put(rows, x, 1, "x")
    return from_rows(rows), [3, 3, 3, 3]


def plate_tint() -> tuple[Image.Image, list[int]]:
    """A white plate with a 1-px ink edge and a grey bottom/right bevel, tinted per use (buttons, plain tiles)."""
    n = 10
    rows = ring_box(n, n, ["k"], "w")
    for i in range(1, n - 1):
        put(rows, n - 2, i, "t")
        put(rows, i, n - 2, "t")
    return from_rows(rows), [3, 3, 3, 3]


# A Clubs pip, hand-pixelled (at 11 px, lobes drawn from circles merge into a blob): three lobes and a flared stem.
CLUB = [
    "....kkk....",
    "...kGggk...",
    "...kgggk...",
    ".kkkkgkkkk.",
    "kGggkgkGggk",
    "kgggggggggk",
    "kgggkgkgggk",
    ".kkkkgkkkk.",
    "....kgk....",
    "...kgggk...",
    "...kkkkk...",
]


def cursor_club(frame: int) -> tuple[Image.Image, list[int]]:
    """The command-deck cursor: a gold Clubs pip. Frame 1 is the bob's low frame (one pixel down)."""
    rows = list(CLUB)
    blank = "." * len(rows[0])
    rows = rows + [blank] if frame == 0 else [blank] + rows
    return from_rows(rows), [0, 0, 0, 0]


# Glyphs the fonts lack (→ ⋮ ○ ● ◀ ▶ ×), as ivory icons with an ink outline, tinted per use.
ICONS = {
    "icon_arrow_right": [
        "....k...",
        "....kk..",
        "kkkkkwk.",
        "kwwwwwwk",
        "kkkkkwk.",
        "....kk..",
        "....k...",
    ],
    "icon_tri_left": [
        "...kk",
        "..kwk",
        ".kwwk",
        "kwwwk",
        ".kwwk",
        "..kwk",
        "...kk",
    ],
    "icon_tri_right": [
        "kk...",
        "kwk..",
        "kwwk.",
        "kwwwk",
        "kwwk.",
        "kwk..",
        "kk...",
    ],
    "icon_pip_full": [
        "..kkk..",
        ".kwwwk.",
        "kwwwwwk",
        "kwwwwwk",
        "kwwwwwk",
        ".kwwwk.",
        "..kkk..",
    ],
    "icon_pip_empty": [
        "..kkk..",
        ".kwwwk.",
        "kwkkkwk",
        "kwk.kwk",
        "kwkkkwk",
        ".kwwwk.",
        "..kkk..",
    ],
    "icon_ellipsis_v": [
        "kkk",
        "kwk",
        "kkk",
        "kwk",
        "kkk",
        "kwk",
        "kkk",
    ],
    "icon_times": [
        "kk...kk",
        "kwk.kwk",
        ".kwkwk.",
        "..kwk..",
        ".kwkwk.",
        "kwk.kwk",
        "kk...kk",
    ],
}


# ---------- card faces (docs/specs/m5.9-ui-brand.md, Card faces) ----------


def _round(rows: list[str], r: int) -> None:
    """Rounds a box's four corners by r pixels: cut outside, inked on the curve."""
    h, w = len(rows), len(rows[0])
    for cy, sy in ((0, 1), (h - 1, -1)):
        for cx, sx in ((0, 1), (w - 1, -1)):
            for dy in range(r + 1):
                for dx in range(r + 1):
                    x, y = cx + sx * dx, cy + sy * dy
                    if dx + dy < r:
                        put(rows, x, y, ".")
                    elif dx + dy == r:
                        put(rows, x, y, "k")


def card_full() -> tuple[Image.Image, list[int]]:
    """Ivory card stock: 2-px rounded corners, 1-px ink outline, a gold inner frame two pixels in."""
    n = 16
    rows = ring_box(n, n, ["k", "i", "g"], "i")
    _round(rows, 2)
    return from_rows(rows), [4, 4, 4, 4]


def card_hand() -> tuple[Image.Image, list[int]]:
    """A hand card's frame: ink outline and a 3-px ivory border around a clear centre (the element field shows)."""
    n = 12
    rows = ring_box(n, n, ["k", "i", "i", "i"], ".")
    _round(rows, 2)
    return from_rows(rows), [4, 4, 4, 4]


def card_chip() -> tuple[Image.Image, list[int]]:
    """A chip: ink outline around a white centre, tinted to the card's frame colour."""
    n = 6
    rows = ring_box(n, n, ["k"], "w")
    _round(rows, 1)
    return from_rows(rows), [2, 2, 2, 2]


def card_back() -> tuple[Image.Image, list[int]]:
    """The House card back: ink outline, ivory rim, gold frame, oxblood field with a gold lattice (tiled centre)."""
    border, period = 4, 5
    n = period * 2 + 2 * border
    rows = ring_box(n, n, ["k", "i", "g", "c"], "c")
    for y in range(border, n - border):
        for x in range(border, n - border):
            u, v = x - border, y - border
            if (u + v) % period == 0 or (u - v) % period == 0:
                put(rows, x, y, "x")
    _round(rows, 2)
    return from_rows(rows), [border, border, border, border]


FOIL_PERIOD = 12


def foil_band(frame: int) -> Image.Image:
    """One of four foil frames: a tileable 45-degree white hatch, shifted a quarter period per frame."""
    img = Image.new("RGBA", (FOIL_PERIOD, FOIL_PERIOD), CLEAR)
    for y in range(FOIL_PERIOD):
        for x in range(FOIL_PERIOD):
            d = (x + y + frame * FOIL_PERIOD // 4) % FOIL_PERIOD
            if d in (0, 3):
                img.putpixel((x, y), (255, 255, 255, 70))
            elif d in (1, 2):
                img.putpixel((x, y), (255, 255, 255, 150))
    return img


def _stroke(
    p0: tuple[float, float], p1: tuple[float, float], width: float, n: int
) -> set[tuple[int, int]]:
    """The pixels of an n x n grid whose centres lie within width/2 of the segment p0-p1."""
    (x0, y0), (x1, y1) = p0, p1
    dx, dy = x1 - x0, y1 - y0
    length2 = dx * dx + dy * dy or 1.0
    out = set()
    for y in range(n):
        for x in range(n):
            px, py = x + 0.5, y + 0.5
            t = max(0.0, min(1.0, ((px - x0) * dx + (py - y0) * dy) / length2))
            if (px - x0 - t * dx) ** 2 + (py - y0 - t * dy) ** 2 <= (width / 2) ** 2:
                out.add((x, y))
    return out


def _glyph(layers: list[tuple[set[tuple[int, int]], str]], n: int = 16) -> Image.Image:
    """Filled layers (later ones on top) inside one 1-px ink outline."""
    union = set().union(*(m for m, _ in layers))
    rows = [["."] * n for _ in range(n)]
    for x, y in union:
        for ox, oy in (
            (-1, 0),
            (1, 0),
            (0, -1),
            (0, 1),
            (-1, -1),
            (1, -1),
            (-1, 1),
            (1, 1),
        ):
            if 0 <= x + ox < n and 0 <= y + oy < n and (x + ox, y + oy) not in union:
                rows[y + oy][x + ox] = "k"
    for mask, key in layers:
        for x, y in mask:
            rows[y][x] = key
    return from_rows(["".join(r) for r in rows])


def glyph_strike() -> Image.Image:
    """Strike: a short sword, tip to the top right, gold guard and grip."""
    blade = _stroke((5.0, 11.0), (13.2, 2.8), 2.2, 16)
    guard = _stroke((3.0, 8.0), (8.0, 13.0), 1.6, 16)
    grip = _stroke((2.0, 14.0), (5.0, 11.0), 1.6, 16)
    return _glyph([(blade, "i"), (guard | grip, "g")])


def glyph_throw() -> Image.Image:
    """Throw: a dart flying right, ivory head and shaft, gold flights."""
    shaft = _stroke((3.0, 8.0), (11.0, 8.0), 1.4, 16)
    head = {
        (x, y)
        for y in range(16)
        for x in range(16)
        if 10 <= x <= 14 and abs(y + 0.5 - 8) <= (14.5 - x) * 0.8
    }
    flights = _stroke((1.5, 5.0), (4.0, 8.0), 1.4, 16) | _stroke(
        (1.5, 11.0), (4.0, 8.0), 1.4, 16
    )
    return _glyph([(shaft | head, "i"), (flights, "g")])


def glyph_arcana() -> Image.Image:
    """Arcana: a four-point burst (tapered arms around a diamond), ivory, with a gold heart."""

    def inside(x: int, y: int) -> bool:
        dx, dy = abs(x + 0.5 - 8), abs(y + 0.5 - 8)
        arm = dx <= 2.0 * (1 - dy / 8.5) or dy <= 2.0 * (1 - dx / 8.5)
        return arm or dx + dy <= 3

    star = {(x, y) for y in range(16) for x in range(16) if inside(x, y)}
    heart = {
        (x, y)
        for y in range(16)
        for x in range(16)
        if (x + 0.5 - 8) ** 2 + (y + 0.5 - 8) ** 2 <= 2.3
    }
    return _glyph([(star, "i"), (heart, "g")])


# 7-px shape marks for the name bar: white, tinted to the bar's text colour.
SHAPE_MARKS = {
    "mark_strike": [
        "......w",
        ".....w.",
        "w...w..",
        ".w.w...",
        "..w....",
        ".w.w...",
        "w......",
    ],
    "mark_throw": [
        "...w...",
        "....w..",
        ".....w.",
        "wwwwwww",
        ".....w.",
        "....w..",
        "...w...",
    ],
    "mark_arcana": [
        "...w...",
        "...w...",
        "..www..",
        "wwwwwww",
        "..www..",
        "...w...",
        "...w...",
    ],
}

# The rarity set symbol: a House spade, white inside an ink outline, tinted by rarity.
SUIT_RARITY = [
    "...k...",
    "..kwk..",
    ".kwwwk.",
    "kwwwwwk",
    "kwwwwwk",
    ".kkwkk.",
    "..kkk..",
]


def card_sprites() -> dict[str, tuple[Image.Image, list[int], bool]]:
    out: dict[str, tuple[Image.Image, list[int], bool]] = {}
    for name, (img, border) in {
        "card_full": card_full(),
        "card_hand": card_hand(),
        "card_chip": card_chip(),
    }.items():
        out[name] = (img, border, False)
    img, border = card_back()
    out["card_back"] = (img, border, True)
    for f in range(4):
        out[f"foil_band_{f}"] = (foil_band(f), [0, 0, 0, 0], True)
    out["glyph_strike"] = (glyph_strike(), [0, 0, 0, 0], False)
    out["glyph_throw"] = (glyph_throw(), [0, 0, 0, 0], False)
    out["glyph_arcana"] = (glyph_arcana(), [0, 0, 0, 0], False)
    for name, rows in SHAPE_MARKS.items():
        out[name] = (from_rows(rows), [0, 0, 0, 0], False)
    out["suit_rarity"] = (from_rows(SUIT_RARITY), [0, 0, 0, 0], False)
    return out


def sprites() -> dict[str, tuple[Image.Image, list[int], bool]]:
    """name -> (image, border [l, b, r, t], tiled centre)."""
    out: dict[str, tuple[Image.Image, list[int], bool]] = {}
    for name, (img, border) in {
        "panel_felt": panel_felt(),
        "page_ivory": page_ivory(),
        "slip_felt": slip("r", "l", "f"),
        "slip_ivory": slip("i", "i", "s"),
        "chip_key": chip_key(),
        "plate_tint": plate_tint(),
        "cursor_club_0": cursor_club(0),
        "cursor_club_1": cursor_club(1),
    }.items():
        out[name] = (img, border, False)
    img, border = tab_cardback()
    out["tab_cardback"] = (img, border, True)
    for name, rows in ICONS.items():
        out[name] = (from_rows(rows), [0, 0, 0, 0], False)
    out.update(card_sprites())
    # The wordmark and the title fan's cards, traced down from the marketing logo (wordmark.py).
    out["wordmark"] = (wordmark.wordmark(), [0, 0, 0, 0], False)
    for name in wordmark.TITLE_CARDS:
        out[f"title_card_{name}"] = (wordmark.title_card(name), [0, 0, 0, 0], False)
    return out


def preview(all_sprites: dict, path: Path, scale: int = 6) -> None:
    pad = 4
    w = sum(img.width + pad for img, _, _ in all_sprites.values()) + pad
    h = max(img.height for img, _, _ in all_sprites.values()) + 2 * pad
    sheet = Image.new("RGBA", (w, h), (90, 90, 96, 255))
    x = pad
    for img, _, _ in all_sprites.values():
        sheet.alpha_composite(img, (x, pad))
        x += img.width + pad
    sheet.resize((w * scale, h * scale), Image.NEAREST).save(path)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument(
        "--preview", type=Path, help="write ui_kit_preview.png (6x) into this folder"
    )
    args = parser.parse_args()

    all_sprites = sprites()
    OUT.mkdir(parents=True, exist_ok=True)
    index = []
    for name, (img, border, tiled) in all_sprites.items():
        img.save(OUT / f"{name}.png")
        entry = {
            "name": name,
            "border": border,
            "tiled": tiled,
            "width": img.width,
            "height": img.height,
        }
        index.append(entry)
    (OUT / "ui_sprites.json").write_text(
        json.dumps({"sprites": index}, indent=2) + "\n", encoding="utf-8"
    )
    if args.preview:
        args.preview.mkdir(parents=True, exist_ok=True)
        preview(all_sprites, args.preview / "ui_kit_preview.png")
    print(f"{len(all_sprites)} UI sprites -> {OUT}")


if __name__ == "__main__":
    main()
