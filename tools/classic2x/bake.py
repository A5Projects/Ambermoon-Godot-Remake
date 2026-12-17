"""Rebuild Classic 2× from the indexed images decoded from English Original 1.22."""
from argparse import ArgumentParser
from pathlib import Path
import json

import numpy as np
from PIL import Image


PORT = Path(__file__).resolve().parents[2]
GAME = PORT / "game"
OUTPUT = GAME / "art/classic2x"


def double(indices, wrap_x=False, wrap_y=False):
    """Scale2x on palette indices. A corner moves only when its two neighbors agree."""
    columns = np.pad(indices, ((0, 0), (1, 1)), mode="wrap" if wrap_x else "edge")
    rows = np.pad(indices, ((1, 1), (0, 0)), mode="wrap" if wrap_y else "edge")
    west, east = columns[:, :-2], columns[:, 2:]
    north, south = rows[:-2], rows[2:]
    turn = (north != south) & (west != east)
    height, width = indices.shape
    result = np.empty((height * 2, width * 2), dtype=indices.dtype)
    for y, vertical in enumerate((north, south)):
        for x, horizontal in enumerate((west, east)):
            result[y::2, x::2] = np.where(turn & (vertical == horizontal), vertical, indices)
    return result


def panels(indices, width, height):
    """Each tile or animation cel has its own boundary even when stored in an atlas."""
    rows, columns = indices.shape
    if columns % width or rows % height:
        raise ValueError(f"{columns} × {rows} is not a sheet of {width} × {height} panels")
    result = np.empty((rows * 2, columns * 2), dtype=indices.dtype)
    for y in range(0, rows, height):
        for x in range(0, columns, width):
            part = indices[y:y+height, x:x+width]
            result[2*y:2*(y+height), 2*x:2*(x+width)] = double(part)
    return result


def ground(tiles, fixture, transparent):
    width, height = fixture["width"], fixture["height"]
    slots = {icon["id"]: icon for icon in fixture["icons"]}
    background = np.full((16 * height, 16 * width), transparent, dtype=np.uint8)
    for i, tile in enumerate(fixture["back"]):
        if not tile:
            continue
        icon = slots[tile]
        if icon["count"] != 1:
            raise ValueError("This house background contains an animated tile")
        x, y = 16 * (i % width), 16 * (i // width)
        u, v = 16 * (icon["slot"] % 16), 16 * (icon["slot"] // 16)
        background[y:y+16, x:x+16] = tiles[v:v+16, u:u+16]
    return double(background)


def write_indexed(source, path, transform, check):
    with Image.open(source) as image:
        if image.mode != "P":
            raise ValueError(f"Expected indexed release artwork at {source}")
        native = np.asarray(image)
        pixels = transform(native)
        # Keep distinct opaque/transparent entries even when their RGB values coincide.
        result = Image.frombytes("P", (pixels.shape[1], pixels.shape[0]), pixels.tobytes())
        result.putpalette(image.getpalette())
        if "transparency" in image.info:
            result.info["transparency"] = image.info["transparency"]
        if check:
            if pixels.shape == (2*native.shape[0], 2*native.shape[1]):
                block = pixels.reshape(native.shape[0], 2, native.shape[1], 2)
                retained = (block == native[:, None, :, None]).sum(axis=(1, 3))
                if retained.min() < 2:
                    raise ValueError(f"Lost a source detail in {path.name}")
            with Image.open(path) as on_disk:
                if (on_disk.mode != "P" or on_disk.size != result.size
                        or on_disk.getpalette() != result.getpalette()
                        or on_disk.info.get("transparency") != result.info.get("transparency")
                        or on_disk.tobytes() != result.tobytes()):
                    raise ValueError(f"Stale artwork: {path}")
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            result.save(path, optimize=True)


def check_edges():
    # A thin horizontal line, an isolated highlight, and a checkerboard must
    # survive; only the staircase of a supported diagonal can gain a corner.
    for sample in (
        [[0, 0, 0], [1, 1, 1], [0, 0, 0]],
        [[1, 1, 1], [1, 2, 1], [1, 1, 1]],
        [[0, 1, 0, 1], [1, 0, 1, 0], [0, 1, 0, 1], [1, 0, 1, 0]],
    ):
        grid = np.array(sample, dtype=np.uint8)
        if not np.array_equal(double(grid, True, True), grid.repeat(2, 0).repeat(2, 1)):
            raise AssertionError("Damaged a straight line, highlight or checkerboard")
    diagonal = np.array([[0, 0, 1], [0, 1, 1], [1, 1, 1]], dtype=np.uint8)
    if double(diagonal)[2:4, 2:4].tolist() != [[0, 1], [1, 1]]:
        raise AssertionError("Failed to refine the palette boundary inside a source pixel")
    # Check wrapping with the actual floor. The center copy of a 3 × 3 mosaic
    # must match the standalone floor even across both texture boundaries.
    for source in (GAME/"assets/cellar/floor.png", GAME/"art/town/original/floor.png"):
        with Image.open(source) as image:
            floor = np.asarray(image)
        height, width = floor.shape
        mosaic = double(np.tile(floor, (3, 3)))
        if not np.array_equal(mosaic[2*height:4*height, 2*width:4*width], double(floor, True, True)):
            raise AssertionError(f"Discontinuous repeat in {source.name}")
    strip = np.hstack((diagonal, 8 - diagonal))
    isolated = np.hstack((double(diagonal), double(8 - diagonal)))
    if not np.array_equal(panels(strip, 3, 3), isolated):
        raise AssertionError("Pixels crossed an animation frame boundary")


def bake(check=False):
    count = 0
    for name, folder in (("cellar", GAME / "assets/cellar"), ("town", GAME / "art/town/original")):
        data = json.loads((folder / "map.json").read_text(encoding="utf-8-sig"))
        for path in (data["floor"], data["ceiling"]):
            if path:
                write_indexed(folder/path, OUTPUT/name/path, lambda a: double(a, True, True), check)
                count += 1
        for wall in data["walls"]:
            path = wall["texture"]
            write_indexed(folder/path, OUTPUT/name/path, lambda a: double(a, wrap_x=True), check)
            count += 1
        for sprite in data["textures"]:
            path = sprite["texture"]
            frames = sprite["frames"]
            def sprite_strip(a):
                if a.shape[1] % frames:
                    raise ValueError(f"{path} does not have {frames} equal-width cels")
                return panels(a, a.shape[1] // frames, a.shape[0])
            write_indexed(folder/path, OUTPUT/name/path, sprite_strip, check)
            count += 1
    house = GAME / "art/house"
    data = json.loads((house/"house.json").read_text(encoding="utf-8-sig"))
    with Image.open(house/"tiles.png") as atlas:
        transparent = atlas.info["transparency"]
    for original, filename, transform in (
        ("tiles.png", "tiles.png", lambda a: panels(a, 16, 16)),
        ("tiles.png", "ground.png", lambda a: ground(a, data, transparent)),
        ("walker.png", "walker.png", lambda a: panels(a, 16, 32)),
        ("hero.png", "hero.png", double),
        ("grandfather.png", "grandfather.png", double),
    ):
        write_indexed(house/original, OUTPUT/"house"/filename, transform, check)
        count += 1
    print(f"{'Verified' if check else 'Baked'} {count} indexed textures.")
    if check:
        check_edges()
        print("Verified single-pixel features, palette diagonals, floor repeat boundaries and frame isolation.")


if __name__ == "__main__":
    args = ArgumentParser(description=__doc__)
    args.add_argument("--check", action="store_true", help="compare installed artwork with a fresh bake")
    bake(args.parse_args().check)
