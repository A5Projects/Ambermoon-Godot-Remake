"""Bake the map-259 cellar paintings and their registered event variants."""
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw
from paint_ceiling import paint_ceiling


HERE = Path(__file__).resolve().parent
ASSETS = HERE.parents[1] / "game/assets/cellar"
OUT = ASSETS / "redrawn"
STUDIES = HERE / "studies"
NEAREST = Image.Resampling.NEAREST

# Five color ramps shared by the wall, floor, timber, ironwork and markings.
# The darkest ink is also used for the door slots and the distant stairwell.
COLORS = """
09090a 1b1110 2c1a17 40251e 563023 693928 82482c 985b34 ad7143 c89156
251c1c 382a25 4b3830 61473b 795947 906d56 a78365 c5a582 dac4a0
2e291f 423b2a 554d36 696047 7e745a 938a6f aaa183 c0b89b d7cfad ebe0bc
3b2a17 54401e 745326 95652b b48035 cd9847 e5b663 f4d18a
302c2c 494147 645b5c 807775 a49d91 c5beaa dfd9c2
""".split()


def limited(image):
    palette = Image.new("P", (1, 1))
    colors = [bytes.fromhex(color) for color in COLORS]
    palette.putpalette(b"".join(colors + [colors[0]] * (256 - len(colors))))
    return image.convert("RGB").quantize(palette=palette, dither=Image.Dither.NONE)


def wrap(image, axis, depth):
    """Unify isolated paint at the boundary, retaining the plank and mortar lines."""
    if axis == "y":
        image = image.transpose(Image.Transpose.TRANSPOSE)
    w, h = image.size
    for i in range(depth):
        left = image.crop((i, 0, i + 1, h))
        right = image.crop((w - i - 1, 0, w - i, h))
        mix = .5 * (1 - i / depth) ** 2
        image.paste(Image.blend(left, right, mix), (i, 0))
        image.paste(Image.blend(right, left, mix), (w - i - 1, 0))
    return image.transpose(Image.Transpose.TRANSPOSE) if axis == "y" else image


def stone_switch(base):
    image = base.copy()
    d = ImageDraw.Draw(image)
    d.polygon([(104,105),(148,104),(151,107),(151,149),(149,151),(104,150)], "#302c2c")
    d.polygon([(105,105),(149,105),(146,108),(109,109),(108,146),(105,149)], "#a49d91")
    d.rectangle((109,109,146,146), "#645b5c")
    d.line([(109,146),(146,146),(147,110)], "#494147", 2)
    # Hammer marks, the cast-metal washer, boss facets, and four rivets.
    for x,y in [(112,120),(123,113),(133,143),(139,119),(116,139)]:
        d.line((x,y,x+2,y-1), "#807775")
    d.ellipse((115,115,142,143), "#382a25")
    d.ellipse((116,115,140,140), "#745326")
    d.ellipse((117,116,139,138), "#b48035")
    d.polygon([(118,124),(123,118),(131,117),(136,120),(134,124),
               (126,130),(119,129)], "#e5b663")
    d.line([(120,124),(124,120),(130,119)], "#f4d18a", 2)
    d.line([(119,134),(123,137),(132,137),(136,134)], "#95652b", 2)
    for x,y in [(112,112),(141,112),(112,141),(141,141)]:
        d.ellipse((x-2,y-2,x+3,y+3), "#382a25")
        d.rectangle((x-1,y-2,x+1,y), "#c89156")
        d.point((x-1,y-2), "#dfd9c2")
    return image


def riddle_face(base):
    # Scanline extents of the shipped composited overlay give the face silhouette.
    source = Image.open(ASSETS / "wall_01.png").convert("RGB")
    original = Image.open(ASSETS / "wall_07.png").convert("RGB")
    difference = ImageChops.difference(original, source)
    left, top, right, bottom = difference.getbbox()
    mask = Image.new("L", (right - left, bottom - top))
    draw = ImageDraw.Draw(mask)
    for y in range(top, bottom):
        row = difference.crop((left, y, right, y+1)).getbbox()
        if row:
            draw.line((row[0], y-top, row[2]-1, y-top), 255)
    size = (mask.width*2, mask.height*2)
    face = Image.open(STUDIES / "stone-head.png").convert("RGB").resize(size, NEAREST)
    image = base.copy()
    image.paste(face, (left*2,top*2), mask.resize(size,NEAREST))
    return image


def rune_plaque(base):
    image = base.copy()
    d = ImageDraw.Draw(image)
    d.rectangle((80,54,143,85), "#382a25")
    d.polygon([(80,54),(143,54),(139,58),(84,58),(83,80),(80,85)], "#cd9847")
    d.rectangle((84,58,139,81), "#95652b")
    d.line((85,59,138,59), "#b48035")
    d.line((83,82,140,82), "#745326")
    # Re-cut the same two lines of runes. Index 6 is the native engraved stroke.
    source = Image.open(ASSETS / "wall_08.png")
    for y in range(31,41):
        for x in range(44,68):
            if source.getpixel((x,y)) == 6:
                d.rectangle((2*x,2*y,2*x+1,2*y+1), "#40251e")
                if source.getpixel((x,y+1)) != 6:
                    d.line((2*x,2*y+2,2*x+1,2*y+2), "#cd9847")
    return image


def silk_web():
    original = Image.open(ASSETS / "wall_09.png").convert("RGBA")
    alpha = original.getchannel("A").resize((256,160),NEAREST)
    pixels = original.convert("L").resize(alpha.size,NEAREST)
    image = Image.new("RGB", alpha.size, "#554d36")
    d = ImageDraw.Draw(image)
    # Twisted silk has a pale upper-left rim and a warm unlit underside.
    for y in range(alpha.height):
        for x in range(alpha.width):
            if not alpha.getpixel((x,y)):
                continue
            lit = y == 0 or alpha.getpixel((x,y-1)) == 0
            luminance = pixels.getpixel((x,y))
            tone = "#938a6f" if luminance > 100 else "#696047"
            if lit:
                tone = "#dfd9c2" if luminance > 120 else "#c0b89b"
            d.point((x,y),tone)
    image.putalpha(alpha)
    return image


def main():
    OUT.mkdir(exist_ok=True)
    bases = {}
    for name in ("wall_01","wall_02","wall_03","wall_04","wall_12","floor","ceiling"):
        image = Image.open(STUDIES / (name+".png")).convert("RGB")
        if name != "wall_12":
            image = wrap(image,"x",5)
        if name in ("floor","ceiling"):
            image = wrap(image,"y",2)
        bases[name] = image
    bases["wall_05"] = stone_switch(bases["wall_01"])
    bases["wall_07"] = riddle_face(bases["wall_01"])
    bases["wall_08"] = rune_plaque(bases["wall_02"])
    for name, image in bases.items():
        limited(image).save(OUT / (name+".png"),optimize=True)
    web = silk_web()
    for name in ("wall_09","wall_11"):
        web.save(OUT / (name+".png"),optimize=True)
    paint_ceiling(STUDIES / "ceiling-grain.png", OUT / "ceiling_room.png")


if __name__ == "__main__":
    main()
