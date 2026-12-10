"""Builds the M5.6 FX atlas (docs/specs/m5.6-vfx-restyle.md) from the PVFX Foundry sheets in ArtSource/fx/pvfx.

Usage (from the repo root): python ArtSource/tools/build_fx_atlas.py [--preview DIR]

Per clip: crop the frames from the sheet, keep at most MAX_FRAMES evenly spaced ones, trim them all to the clip's
union bounds, halve clips wider or taller than HALVE_ABOVE px (a pixel stays if any of its 2x2 source pixels is
opaque, so 1 px lines survive), turn them greyscale normalised to white, add a 1 px dark outline, and shelf-pack
everything into one ATLAS x ATLAS png. Writes Assets/_Project/Art/Textures/FX/fx_atlas.png and fx_atlas.json, plus fx_line_dash.png
(one tiling dash cut from the telegraph ring, for line FX: tiling can't wrap inside an atlas rect).
"""

import argparse
import json
import math
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "ArtSource" / "fx" / "pvfx"
OUT = ROOT / "Assets" / "_Project" / "Art" / "Textures" / "FX"
ATLAS = 512
PAD = 1
HALVE_ABOVE = 60
MAX_FRAMES = 6
MAX_LOOP_FRAMES = 8
OUTLINE = (27, 27, 31, 255)  # felt black #1B1B1F (art-direction.md)

# Clip id (used by the game) -> PVFX effect id. Order is the packing order's tie-break only.
CLIPS = {
    "slash": "melee/sword-combo",
    "card_throw": "projectiles/shuriken-flight",
    "fireball": "projectiles/fireball-flight",
    "sigil": "shadow/hex-sigil",
    "frost_nova": "ice/frost-nova",
    "orb": "lightning/ball-lightning",
    "chain_hit": "lightning/static-burst",
    "gust": "wind/wind-gust",
    "hit_spark": "impacts/hit-spark",
    "clash_flash": "impacts/parry",
    "clash_ring": "impacts/shockwave-ring",
    "death_poof": "impacts/death-poof",
    "status_burn": "status/burning-aura",
    "status_chill": "status/frozen-chill",
    "status_shock": "status/electrified",
    "status_slow": "status/slowed",
    "status_stun": "status/stun-stars",
    "heal": "ui/heal-plus",
    "telegraph": "telegraphs/aoe-circle-warn",
    "chime_glint": "telegraphs/attack-glint",
    "speed_lines": "movement/speed-lines",
}


def frame_ms(f: dict) -> float:
    return f["duration"]["numerator_ms"] / f["duration"]["denominator"]


def load(effect: str) -> tuple[dict, list[tuple[Image.Image, float]]]:
    d = SRC / effect
    m = json.loads((d / "manifest.json").read_text())
    sheet = Image.open(d / "sprite-sheet.png").convert("RGBA")
    frames = []
    for f in m["frames"]:
        s = f["sheet"]
        frames.append(
            (
                sheet.crop((s["x"], s["y"], s["x"] + s["width"], s["y"] + s["height"])),
                frame_ms(f),
            )
        )
    return m, frames


def pick(
    frames: list[tuple[Image.Image, float]], loop: bool
) -> tuple[list[Image.Image], float]:
    """Evenly spaced frames: loops step by a whole stride so they still loop; one-shots span first to last visible."""
    visible = [i for i, (img, _) in enumerate(frames) if img.getbbox()]
    if loop:
        stride = -(-len(frames) // MAX_LOOP_FRAMES)
        idx = list(range(0, len(frames), stride))
    else:
        first, last = visible[0], visible[-1]
        n = min(MAX_FRAMES, last - first + 1)
        idx = [first + round(k * (last - first) / max(1, n - 1)) for k in range(n)]
    total = (
        sum(ms for _, ms in frames[idx[0] : idx[-1] + 1])
        if not loop
        else sum(ms for _, ms in frames)
    )
    return [frames[i][0] for i in idx], total / len(idx)


def union_box(imgs: list[Image.Image]) -> tuple[int, int, int, int]:
    boxes = [b for b in (i.getbbox() for i in imgs) if b]
    return (
        min(b[0] for b in boxes),
        min(b[1] for b in boxes),
        max(b[2] for b in boxes),
        max(b[3] for b in boxes),
    )


def halve(img: Image.Image) -> Image.Image:
    """2x2 -> 1: opaque if any source pixel is, colour = the brightest opaque one (thin bright lines survive)."""
    w, h = (img.width + 1) // 2, (img.height + 1) // 2
    src, out = img.load(), Image.new("RGBA", (w, h))
    dst = out.load()
    for y in range(h):
        for x in range(w):
            best = None
            for dy in (0, 1):
                for dx in (0, 1):
                    sx, sy = 2 * x + dx, 2 * y + dy
                    if sx < img.width and sy < img.height:
                        p = src[sx, sy]
                        if p[3] > 0 and (best is None or sum(p[:3]) > sum(best[:3])):
                            best = p
            dst[x, y] = best if best else (0, 0, 0, 0)
    return out


def luminance(p: tuple[int, int, int, int]) -> float:
    return 0.299 * p[0] + 0.587 * p[1] + 0.114 * p[2]


def greyscale(imgs: list[Image.Image]) -> list[Image.Image]:
    """Greyscale normalised so the clip's brightest pixel is white; alpha is made binary (strict tier already is)."""
    peak = (
        max((luminance(p) for i in imgs for p in opaque_pixels(i)), default=255) or 255
    )
    out = []
    for img in imgs:
        g = Image.new("RGBA", img.size)
        s, d = img.load(), g.load()
        for y in range(img.height):
            for x in range(img.width):
                p = s[x, y]
                if p[3] >= 128:
                    v = min(255, round(luminance(p) * 255 / peak))
                    d[x, y] = (v, v, v, 255)
        out.append(g)
    return out


def outline(img: Image.Image) -> Image.Image:
    """Adds a 1 px border (4-neighbour) of OUTLINE around opaque pixels; the image grows by 1 px each side."""
    w, h = img.width + 2, img.height + 2
    out = Image.new("RGBA", (w, h))
    out.paste(img, (1, 1))
    s, d = out.copy().load(), out.load()
    for y in range(h):
        for x in range(w):
            if s[x, y][3]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and s[nx, ny][3]:
                    d[x, y] = OUTLINE
                    break
    return out


def build_clip(clip_id: str, effect: str) -> dict:
    m, frames = load(effect)
    loop = m["loop_mode"] != "none"
    imgs, ms = pick(frames, loop)
    box = union_box(imgs)
    imgs = [i.crop(box) for i in imgs]
    px, py = m["pivot"][0] - box[0], m["pivot"][1] - box[1]
    scale = 1
    if max(imgs[0].size) > HALVE_ABOVE:
        imgs = [halve(i) for i in imgs]
        scale, px, py = 2, px / 2, py / 2
    imgs = [outline(i) for i in greyscale(imgs)]
    w, h = imgs[0].size
    return {
        "id": clip_id,
        "source": effect,
        "loop": loop,
        "frameMs": round(ms),
        "width": w,
        "height": h,
        # Pivot in the frame, from the bottom-left (Unity's convention), in 0..1.
        "pivotX": round((px + 1) / w, 4),
        "pivotY": round(1 - (py + 1) / h, 4),
        "sourceScale": scale,
        "images": imgs,
    }


# The line dash (user, 2026-12-10: "cut from telegraph"): the dashed ring of aoe-circle-warn's first frame, unwrapped
# into a straight strip. The ring is an ellipse around the pivot; these radii and the centre row were fitted by eye.
DASH_EFFECT = "telegraphs/aoe-circle-warn"
DASH_A, DASH_B, DASH_CY_OFFSET = 37.5, 21.5, -0.5
DASH_ROWS = (-1, 0, 1)
DASH_FILE = "fx_line_dash.png"


def build_line_dash() -> Image.Image:
    """One dash plus its gap, cut from the telegraph ring: unwrapped by angle (one sample per px of perimeter), the
    best-filled period chosen, cropped mid-gap to mid-gap so it tiles, then greyscaled and outlined like a clip."""
    m, frames = load(DASH_EFFECT)
    src = frames[0][0]
    cx, cy = m["pivot"][0], m["pivot"][1] + DASH_CY_OFFSET
    a, b = DASH_A, DASH_B
    n = round(math.pi * (3 * (a + b) - math.sqrt((3 * a + b) * (a + 3 * b))))
    strip = Image.new("RGBA", (n, len(DASH_ROWS)))
    sp, dp = src.load(), strip.load()
    for i in range(n):
        t = 2 * math.pi * i / n
        for row, k in enumerate(DASH_ROWS):
            x = round(cx + math.sin(t) * (a + k))
            y = round(cy - math.cos(t) * (b + k))
            if 0 <= x < src.width and 0 <= y < src.height:
                dp[i, row] = sp[x, y]
    # A column is "on" when most of its rows are opaque; runs of on-columns are the dashes.
    on = [sum(dp[i, r][3] >= 128 for r in range(strip.height)) >= 2 for i in range(n)]
    starts = [i for i in range(n) if on[i] and not on[i - 1]]
    if len(starts) < 2:
        raise SystemExit(f"no dashes found in {DASH_EFFECT}")
    best = None
    for s, e in zip(starts, starts[1:] + [starts[0] + n]):
        length = next(j for j in range(s, e) if not on[j % n]) - s
        fill = sum(
            dp[j % n, r][3] >= 128
            for j in range(s, s + length)
            for r in range(strip.height)
        )
        if best is None or fill > best[0]:
            best = (fill, s, e, length)
    _, s, e, length = best
    gap = e - s - length
    lo = s - gap // 2
    period = Image.new("RGBA", (e - s, strip.height))
    pp = period.load()
    for j in range(e - s):
        for r in range(strip.height):
            pp[j, r] = dp[(lo + j) % n, r]
    # Only the dash itself: stray pixels in the gap would tile as specks.
    for j in range(e - s):
        if not (gap // 2 <= j < gap // 2 + length):
            for r in range(strip.height):
                pp[j, r] = (0, 0, 0, 0)
    out = outline(greyscale([period])[0])
    # The outline grew the strip 1 px each side; trim it horizontally so the period tiles exactly.
    return out.crop((1, 0, out.width - 1, out.height))


def pack(clips: list[dict]) -> bool:
    """Shelf packer, tallest frames first. Returns False if it doesn't fit."""
    items = [(c, k) for c in clips for k in range(len(c["images"]))]
    items.sort(key=lambda it: (-it[0]["height"], it[0]["id"], it[1]))
    x = y = shelf = 0
    for c, k in items:
        w, h = c["width"], c["height"]
        if x + w + PAD > ATLAS:
            x, y, shelf = 0, y + shelf + PAD, 0
        if y + h + PAD > ATLAS:
            return False
        c.setdefault("rects", [None] * len(c["images"]))[k] = (x, y)
        x, shelf = x + w + PAD, max(shelf, h)
    return True


def opaque_pixels(img: Image.Image) -> list[tuple[int, int, int, int]]:
    px = img.load()
    return [
        px[x, y] for y in range(img.height) for x in range(img.width) if px[x, y][3] > 0
    ]


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument(
        "--preview",
        help="also write a 2x preview of the atlas on a dark and a light room colour",
    )
    args = ap.parse_args()
    clips = [build_clip(cid, eff) for cid, eff in CLIPS.items()]
    if not pack(clips):
        raise SystemExit(f"FX frames don't fit a {ATLAS} px atlas")
    atlas = Image.new("RGBA", (ATLAS, ATLAS))
    index = {"size": ATLAS, "clips": []}
    for c in clips:
        frames = []
        for img, (x, y) in zip(c["images"], c["rects"], strict=True):
            atlas.paste(img, (x, y))
            # Unity rects count y from the bottom of the texture.
            frames.append(
                {
                    "x": x,
                    "y": ATLAS - y - c["height"],
                    "w": c["width"],
                    "h": c["height"],
                }
            )
        entry = {k: v for k, v in c.items() if k not in ("images", "rects")}
        entry["frames"] = frames
        index["clips"].append(entry)
    OUT.mkdir(parents=True, exist_ok=True)
    atlas.save(OUT / "fx_atlas.png")
    (OUT / "fx_atlas.json").write_text(json.dumps(index, indent=1) + "\n")
    dash = build_line_dash()
    dash.save(OUT / DASH_FILE)
    print(f"line dash {dash.width}x{dash.height} -> {DASH_FILE}")
    used = max(y + c["height"] for c in clips for _, y in c["rects"])
    print(
        f"{len(clips)} clips, {sum(len(c['images']) for c in clips)} frames, {used}/{ATLAS} px rows used"
    )
    if args.preview:
        prev = Path(args.preview)
        prev.mkdir(parents=True, exist_ok=True)
        for name, bg in (("dark", "#241D3A"), ("light", "#D9CDB0")):
            p = Image.new("RGBA", (ATLAS, ATLAS), bg)
            p.alpha_composite(atlas)
            p.resize((ATLAS * 2, ATLAS * 2), Image.NEAREST).save(
                prev / f"fx_atlas_{name}.png"
            )


if __name__ == "__main__":
    main()
