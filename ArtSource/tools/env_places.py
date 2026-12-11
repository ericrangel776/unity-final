"""Shared reading of ArtSource/environment/places.json (M5.5), with no Pillow so Blender's Python can import it too."""

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ENV = ROOT / "ArtSource/environment"
KENNEY = ENV / "kenney"
TILES = ENV / "tiles"
PLACES = ENV / "places.json"
GRID = 4  # props palette: GRID x GRID swatches


def load_places() -> dict:
    return {
        k: v
        for k, v in json.loads(PLACES.read_text(encoding="utf-8")).items()
        if not k.startswith("_")
    }


def swatch_order(spec: dict) -> list[str]:
    """The place's unique swatch colours (upper-case hex) in first-seen order: swatches, then per-piece overrides."""
    colours: list[str] = []
    for c in list(spec.get("swatches", {}).values()) + [
        c for o in spec.get("swatch_overrides", {}).values() for c in o.values()
    ]:
        if c.upper() not in colours:
            colours.append(c.upper())
    if len(colours) > GRID * GRID:
        raise SystemExit(
            f"{spec['place']}: {len(colours)} swatch colours, max {GRID * GRID}"
        )
    return colours


def kits_of(spec: dict) -> list[str]:
    kits: list[str] = []
    for p in spec.get("props", []):
        kit = p["piece"].split("/")[0]
        if kit not in kits:
            kits.append(kit)
    return kits


def camel(name: str) -> str:
    """lost_and_found -> LostAndFound, wall_lines -> WallLines, cobblestoneAlternative -> CobblestoneAlternative."""
    return "".join(p[:1].upper() + p[1:] for p in name.split("_") if p)
