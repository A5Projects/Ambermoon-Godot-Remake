"""Lay out a continuous four-cell square of quarter-sawn oak overhead."""
from pathlib import Path
from random import Random

from PIL import Image, ImageDraw, ImageOps


SIZE = 512
TONES = ("#422f23", "#503927", "#5a402b", "#63452f", "#6d4c32",
         "#775337", "#805b3d", "#8b6443", "#946d4b")
# Butt joints in consecutive plank courses, expressed in world-atlas texels.
COURSES = (
    (60, (71, 365)), (73, (183,)), (53, (39, 300)), (64, (260,)),
    (69, (124, 434)), (55, (221,)), (72, (15, 331)), (66, (165,)),
)


def cut_plank(grain, width, height, index):
    rng = Random(2590 + index)
    crop_width = rng.randint(grain.width // 2, grain.width - 1)
    crop_height = rng.randint(grain.height // 3, 2 * grain.height // 3)
    x = rng.randint(0, grain.width - crop_width)
    y = rng.randint(0, grain.height - crop_height)
    wood = grain.crop((x, y, x + crop_width, y + crop_height))
    if index % 2:
        wood = ImageOps.mirror(wood)
    if index % 3:
        wood = ImageOps.flip(wood)
    wood = wood.resize((width, height), Image.Resampling.BOX)
    middle = rng.uniform(3.9, 5.2)
    tone = wood.point(lambda value: round(middle + (value - 128) / 58))
    tone.putpalette(b"".join(bytes.fromhex(c[1:]) for c in TONES).ljust(768, b"\0"))
    board = tone.convert("RGB")
    edge = ImageDraw.Draw(board)
    # Narrow edge shadows retain board width at the far end of the hall.
    edge.line((0, 0, width - 1, 0), TONES[1])
    edge.line((0, 1, width - 1, 1), TONES[2])
    edge.line((0, height - 1, width - 1, height - 1), TONES[3])
    step = rng.randrange(6, height // 2)
    edge.line([(0, 1), (0, step), (1, step + 1), (1, height - 2)], TONES[1], 2)
    edge.line([(2, step + 3), (2, height - 4)], TONES[3])
    # An oak peg and a short end check occur only on a few of the joints.
    if index in (1, 6, 9):
        py = height * 2 // 3
        edge.polygon([(6, py), (9, py - 1), (10, py + 1), (8, py + 3), (6, py + 2)], TONES[2])
        edge.line((7, py, 8, py), TONES[5])
        edge.line([(0, py + 8), (9, py + 7), (15, py + 7), (19, py + 6)], TONES[3])
    return board


def small_knot(image, x, y):
    draw = ImageDraw.Draw(image)
    # Broken almond and a single end check in the otherwise straight grain.
    draw.line([(x-26,y+1),(x-16,y),(x-7,y-3),(x+3,y-4),(x+12,y-2),(x+19,y-2)], TONES[3])
    draw.polygon([(x-10,y),(x-5,y-2),(x+1,y-2),(x+9,y),(x+5,y+2),(x-2,y+2)], TONES[3])
    draw.line([(x-6,y),(x-2,y-1),(x+2,y-1),(x+4,y)], TONES[2])
    draw.line([(x-11,y+2),(x-4,y+4),(x+3,y+4),(x+10,y+2)], TONES[6])


def paint_ceiling(study_path: Path, destination: Path):
    with Image.open(study_path) as source:
        grain = ImageOps.autocontrast(source.convert("L"), cutoff=1)
    ceiling = Image.new("RGB", (SIZE, SIZE))
    y, index = 0, 0
    for height, joints in COURSES:
        for start, end in zip(joints, (*joints[1:], joints[0] + SIZE)):
            board = cut_plank(grain, end - start, height, index)
            ceiling.paste(board, (start, y))
            if end > SIZE:
                # The same board continues across opposite sides of the atlas.
                ceiling.paste(board, (start - SIZE, y))
            index += 1
        y += height
    small_knot(ceiling, 102, 94)
    small_knot(ceiling, 387, 404)
    ceiling.save(destination, optimize=True)
