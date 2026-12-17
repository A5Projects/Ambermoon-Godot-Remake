"""Fit the cellar object paintings to their individual map-259 anchors."""
from pathlib import Path

from PIL import Image, ImageDraw

from paint_surfaces import ASSETS, COLORS, OUT, STUDIES


# The crops follow the row-major order of the source painting sheets. World
# anchors live in map.json; the native transparent gutters are part of them.
SHEETS = {
    "rubble": (1, (1, 7)),
    "calcite": (2, (4, 5)),
    "vessels": (2, (9, 10, 11, 12)),
    "tableware": (3, (13, 14, 15, 16, 17, 18)),
    "larder": (4, (19, 20, 21, 22)),
    "sacks": (4, (23, 24, 25, 26)),
}
PAINT = STUDIES / "objects"
# Colors reserved for olive glaze, herbs, wine bottles and the dried fruit.
GLAZE = "252b20 3b4226 4c5835 627043 828b58 a5ad78 cbd09e 62332d 984637 b15b42".split()


def game_palette():
    colors = [bytes.fromhex(color) for color in COLORS + GLAZE]
    palette = Image.new("P", (1, 1))
    palette.putpalette(b"".join(colors + [colors[0]] * (256 - len(colors))))
    return palette


def paint_sprite(painting, source, palette, scale=2):
    """Keep the original contact point, while letting the new outline breathe."""
    sprite = Image.new("RGBA", (source.width * scale, source.height * scale))
    left, top, right, bottom = source.getchannel("A").getbbox()
    bounds = painting.getchannel("A").point(lambda a: 255 if a >= 96 else 0).getbbox()
    ink = painting.crop(bounds)
    size = ((right - left) * scale, (bottom - top) * scale)
    ink = ink.convert("RGBa").resize(size, Image.Resampling.LANCZOS).convert("RGBA")
    color = ink.convert("RGB").quantize(palette=palette, dither=Image.Dither.NONE).convert("RGBA")
    color.putalpha(ink.getchannel("A").point(lambda a: 255 if a >= 106 else 0))
    sprite.paste(color, (left * scale, top * scale))
    return sprite


def ladder_opening():
    """Recessed elliptic opening with cut-stone voussoirs around the rim."""
    dark = "#100e10"
    image = Image.new("RGBA", (64, 64))
    draw = ImageDraw.Draw(image)
    draw.ellipse((0, 0, 61, 61), fill="#382a25")
    # The upper/back lip has depth, as in the original floor painting.
    wedges = ("#795947", "#696047", "#795947", "#61473b", "#795947", "#61473b",
              "#695545", "#906d56", "#795947", "#695545", "#906d56", "#795947")
    for n, stone in enumerate(wedges):
        begin = 8 + n * 30
        draw.pieslice((1, 0, 60, 59), begin + 2, begin + 28, fill=stone)
        draw.arc((2, 1, 59, 57), begin + 4, begin + 25, fill="#a78365", width=1)
    draw.ellipse((4, 8, 58, 57), fill="#40251e")
    draw.arc((4, 8, 58, 57), 182, 329, fill="#251c1c", width=3)
    draw.ellipse((6, 12, 57, 57), fill=dark)
    draw.arc((6, 12, 57, 57), 191, 320, fill="#1b1110", width=2)
    return image


def main():
    OUT.mkdir(exist_ok=True)
    palette = game_palette()
    for name, (columns, ids) in SHEETS.items():
        with Image.open(PAINT / f"{name}.png") as sheet:
            rows = (len(ids) + columns - 1) // columns
            width, height = sheet.width // columns, sheet.height // rows
            for index, object_id in enumerate(ids):
                x, y = index % columns * width, index // columns * height
                art = sheet.crop((x, y, x + width, y + height)).convert("RGBA")
                filename = f"object_{object_id:02}.png"
                with Image.open(ASSETS / filename) as native:
                    painted = paint_sprite(art, native.convert("RGBA"), palette)
                painted.save(OUT / filename, optimize=True)
    ladder_opening().save(OUT / "object_29.png", optimize=True)
    with Image.open(PAINT / "fittings.png") as fittings:
        for i, object_id in enumerate((2, 3, 28, 33, 6, 30, 31, 32)):
            x, y = i % 4, i // 4
            crop = (x*fittings.width//4, y*fittings.height//2,
                    (x+1)*fittings.width//4, (y+1)*fittings.height//2)
            name = f"object_{object_id:02}.png"
            with Image.open(ASSETS / name) as native:
                paint_sprite(fittings.crop(crop).convert("RGBA"), native.convert("RGBA"),
                             palette, scale=3).save(OUT / name, optimize=True)
    with Image.open(PAINT / "well.png") as well, Image.open(ASSETS / "object_27.png") as native:
        paint_sprite(well.convert("RGBA"), native.convert("RGBA"),
                     palette, scale=3).save(OUT / "object_27.png", optimize=True)
    with Image.open(PAINT / "columns.png") as columns:
        faces = columns.convert("RGB").resize((256, 160), Image.Resampling.BOX)
        faces.quantize(palette=palette, dither=Image.Dither.NONE).save(OUT / "column_faces.png", optimize=True)


if __name__ == "__main__":
    main()
