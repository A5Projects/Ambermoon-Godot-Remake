"""Bake the two new material paintings at the town's game-pixel scale."""
from pathlib import Path

from PIL import Image, ImageEnhance, ImageFilter, ImageOps


HERE = Path(__file__).resolve().parent
OUT = HERE.parents[2] / "game/art/town/props"
ORIGINAL = OUT.parent / "original"
LEAF_INKS = {
    "oak": "263e31 304b35 36573b 446645 51744b 5d8052 668b58 76975f 84a56d 98ae7d a8ba91 bbc99e",
    "spruce": "22372e 2e4736 3a5340 466249 537451 62855d 76996d 84a779 9fb78d bad0a3 cad7b6 e0e4cd",
    "blossom": "30462d 405436 53684a 698463 819674 95a27f a9b092 bebf9c d1d1b3 e6dfc7",
    "fir": "253723 33472a 3d562d 43632f 52753a 60803c 6b9044 829b48 95ad55 abbb6a",
}


def quadrant(sheet, i):
    x, y = i % 2 * sheet.width // 2, i // 2 * sheet.height // 2
    return sheet.crop((x, y, x + sheet.width // 2, y + sheet.height // 2))


def canopy_inks(image, name):
    inks = [bytes.fromhex(color) for color in LEAF_INKS[name].split()]
    values = ImageOps.grayscale(image.convert("RGB"))
    # Give the shadow greens a little more space than the highlights.
    stops = [inks[min(len(inks)-1, int((i / 232) ** .86 * len(inks)))] for i in range(256)]
    return Image.merge("RGB", tuple(values.point([c[channel] for c in stops]) for channel in range(3)))


def foliage():
    with Image.open(HERE / "bough-painting.png") as sheet:
        for i, (name, width) in enumerate(zip(LEAF_INKS, (49, 56, 45, 37))):
            # The young fir uses the same hanging bough structure as the mature
            # tree, with a tighter silhouette and a distinctly deeper palette.
            plant = quadrant(sheet.convert("RGBA"), 1 if name == "fir" else i)
            plant = plant.crop(plant.getchannel("A").point(lambda a: 255 if a > 130 else 0).getbbox())
            plant = plant.resize((width, round(width * plant.height / plant.width)), Image.Resampling.LANCZOS)
            result = canopy_inks(plant, name)
            result.putalpha(plant.getchannel("A").point(lambda a: 255 if a >= 110 else 0))
            result.save(OUT / (name + ".png"), optimize=True)


def surfaces():
    with Image.open(HERE / "material-painting.png") as sheet:
        for i, name in enumerate(("bark", "leaf-core", "limestone", "cut-wood")):
            paint = quadrant(sheet.convert("RGB"), i).resize((80, 80), Image.Resampling.LANCZOS)
            if name == "leaf-core":
                paint = canopy_inks(paint, "oak")
            else:
                paint = ImageEnhance.Color(paint).enhance(.58 if i in (0, 3) else .75)
                if name == "bark":
                    paint = ImageEnhance.Contrast(paint.resize((48,48), Image.Resampling.BOX)).enhance(.62)
                paint = paint.quantize(32, dither=Image.Dither.NONE).convert("RGB")
            paint.save(OUT / (name + ".png"), optimize=True)


def reliefs():
    # Keep the poses, recessed carvings, moss and foot registration of the native
    # sculptures. Three paint pixels per original give the cut edges room to turn.
    for info in (19, 20, 21, 25, 26):
        image = Image.open(ORIGINAL / f"object_{info:02}.png").convert("RGBA")
        resized = image.resize((3 * image.width, 3 * image.height), Image.Resampling.LANCZOS)
        paint = ImageEnhance.Color(resized.convert("RGB")).enhance(.67)
        if info in (19, 25, 26):
            paint = Image.blend(paint, ImageOps.colorize(ImageOps.grayscale(paint), "#383f3d", "#e7dfc9"), .45)
        else:
            paint = Image.blend(paint, ImageOps.colorize(ImageOps.grayscale(paint), "#342a24", "#e4c294"), .32)
        paint = paint.filter(ImageFilter.UnsharpMask(1.0, 50, 5)).quantize(28, dither=Image.Dither.NONE).convert("RGBA")
        paint.putalpha(resized.getchannel("A").point(lambda a: 255 if a > 119 else 0))
        paint.save(OUT / f"carving-{info}.png", optimize=True)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    foliage()
    surfaces()
    reliefs()
