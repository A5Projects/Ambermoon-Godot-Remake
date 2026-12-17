"""Adapt Spannenberg's matched Lab paintings to the port's pixel-art billboards."""
import json
from pathlib import Path

import numpy as np
from PIL import Image


PORT = Path(__file__).resolve().parents[2]
TOWN = PORT / "game/art/town"
LAB = PORT.parent / "Ambermoon-Remaster-Lab/amberdata/hd/textures/p05"
SCALE = 3


def pixel_art(painting, size):
    # Area-average premultiplied colours before fixing the alpha silhouette.
    # Quantize only visible pixels so invisible canvas colours cost no palette entries.
    sampled = painting.convert("RGBa").resize(size, Image.Resampling.BOX).convert("RGBA")
    mask = sampled.getchannel("A").point(lambda a: 255 if a >= 128 else 0)
    colors = np.asarray(sampled)[np.asarray(mask) != 0, :3]
    strip = Image.fromarray(colors[np.newaxis, :, :])
    palette = strip.quantize(colors=48, dither=Image.Dither.NONE)
    pixels = sampled.convert("RGB").quantize(palette=palette, dither=Image.Dither.NONE).convert("RGBA")
    pixels.putalpha(mask)
    return pixels


def main():
    map_data = json.loads((TOWN / "original/map.json").read_bytes())
    groups = {cell["group"] for cell in map_data["cells"] if cell["group"]}
    placed = {part["info"] for group in map_data["objects"] if group["id"] in groups for part in group["parts"]}
    output = TOWN / "scenery"
    output.mkdir(exist_ok=True)
    for prop in map_data["textures"]:
        if prop["id"] not in placed:
            continue
        filename = prop["texture"]
        with Image.open(TOWN / "original" / filename) as native:
            width, height = native.size
        with Image.open(LAB / f"object{prop['source']:03}.png") as painting:
            if painting.size != (width * 6, height * 6) or prop["frames"] != 1:
                raise ValueError(f"{filename} does not match the registered Lab canvas")
            pixels = pixel_art(painting, (width * SCALE, height * SCALE))
        pixels.save(output / filename, optimize=True)
    print(f"Baked {len(placed)} registered scenery sprites.")


if __name__ == "__main__":
    main()
