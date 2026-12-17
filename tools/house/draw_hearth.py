"""Fit the painted mantel and its four fire cels to the house icon frames."""
from pathlib import Path

from PIL import Image, ImageDraw


PAINTING = Path(__file__).parent / "paintings" / "mantel.png"
# Reading order across the 3 × 3 tile assembly. The northern hearth also
# uses stationary left and right jambs in place of the four-frame jambs.
PANELS = ((458,), (459,), (460,), (504, 461), (505,), (506, 463),
          (464,), (465,), (466,))


def flame(frame):
    """Two offset tongues rise and fall above the painted log bed."""
    layer = Image.new("RGBA", (96, 96))
    draw = ImageDraw.Draw(layer)
    left_tip = [(40, 43), (42, 45), (41, 47), (39, 45)][frame]
    right_tip = [(49, 49), (50, 46), (48, 43), (47, 45)][frame]
    draw.polygon([(39, 57), (37, 54), (38, 51), (39, 52), left_tip,
                  (43, 48), (44, 53), (46, 50), right_tip, (50, 50),
                  (51, 52), (50, 56), (48, 58), (42, 59)], fill="#b13d17")
    draw.polygon([(39, 55), (40, 50 + frame % 2), (41, 52), (41, left_tip[1] + 3),
                  (44, 53), (45, 54), (48, right_tip[1] + 3), (49, 54),
                  (48, 56), (45, 57), (41, 57)], fill="#ef8227")
    draw.polygon([(40, 55), (42, 52), (43, 55), (46, 52 + frame % 2),
                  (46, 55), (44, 57), (41, 56)], fill="#ffbf4a")
    draw.line([(42, 55), (43, 56), (44, 54)], fill="#ffe59a")
    return layer


def paint_hearth(atlas, icons):
    from paint_furnishings import contact_shadow
    tile = 32
    columns = atlas.width // tile
    hearth = Image.new("RGBA", (tile * 3, tile * 3))
    with Image.open(PAINTING) as stone:
        # Palette-reduced to 94 x 62, the exact painted footprint at double scale.
        hearth.alpha_composite(stone.convert("RGBA"), (0, 12))
    animated = [contact_shadow(Image.alpha_composite(hearth, flame(f))) for f in range(4)]
    for panel, source_ids in enumerate(PANELS):
        x, y = panel % 3 * tile, panel // 3 * tile
        for source_id in source_ids:
            icon = icons[source_id]
            for frame in range(icon["count"]):
                slot = icon["slot"] + frame
                tx, ty = slot % columns * tile, slot // columns * tile
                box = (tx, ty, tx + tile, ty + tile)
                atlas.paste(animated[frame].crop((x, y, x + tile, y + tile)), (tx, ty))
