"""Composes before | after sheets for a UI checkpoint (docs/specs/m5.9-ui-brand.md, Captures).

Usage (from the repo root): python ArtSource/tools/compare_shots.py BEFORE_DIR AFTER_DIR [--out DIR] [--scale 0.5]

For every PNG name found in both folders, writes BEFORE | AFTER side by side (scaled down, nearest neighbour so pixel
art stays crisp) to --out (default TestResults/screens/m59_compare).
"""

import argparse
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
GAP = 8
BACK = (27, 27, 31)  # felt
LABEL = (201, 160, 74)  # gold


def compose(before: Path, after: Path, scale: float) -> Image.Image:
    a, b = Image.open(before).convert("RGB"), Image.open(after).convert("RGB")
    size = (round(a.width * scale), round(a.height * scale))
    a, b = a.resize(size, Image.NEAREST), b.resize(size, Image.NEAREST)
    sheet = Image.new("RGB", (size[0] * 2 + GAP * 3, size[1] + GAP * 2 + 16), BACK)
    sheet.paste(a, (GAP, GAP + 16))
    sheet.paste(b, (size[0] + GAP * 2, GAP + 16))
    draw = ImageDraw.Draw(sheet)
    draw.text((GAP, 4), f"BEFORE  {before.name}", fill=LABEL)
    draw.text((size[0] + GAP * 2, 4), "AFTER", fill=LABEL)
    return sheet


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument(
        "--out", type=Path, default=ROOT / "TestResults" / "screens" / "m59_compare"
    )
    parser.add_argument("--scale", type=float, default=0.5)
    args = parser.parse_args()

    args.out.mkdir(parents=True, exist_ok=True)
    names = sorted(
        p.name for p in args.before.glob("*.png") if (args.after / p.name).exists()
    )
    for name in names:
        compose(args.before / name, args.after / name, args.scale).save(args.out / name)
    print(f"{len(names)} before | after sheets -> {args.out}")
    new = sorted(p.name for p in args.after.glob("*.png") if not (args.before / p.name).exists())
    if new:
        print(f"{len(new)} new shots with no before (not paired):")
        for name in new:
            print(f"  {name}")


if __name__ == "__main__":
    main()
