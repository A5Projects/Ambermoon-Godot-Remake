"""Draw the optional furniture sheet at two painted pixels per Amiga pixel."""
from pathlib import Path
from PIL import Image, ImageDraw


# House palette 7. The cushion, oak, brass and red wax each have a flat body
# colour; only silhouette edges and the few surfaces that catch light vary.
INK = "#221111"
DARK = "#443322"
OAK = "#664422"
OCHRE = "#886611"
BRASS = "#ccaa44"
LIGHT = "#eecc66"
CLOTH = "#667755"
SEAM = "#889988"
HOT = "#ee9900"
WAX = "#aa2200"


def chair(facing_left):
    im = Image.new("RGBA", (32, 64))
    d = ImageDraw.Draw(im)

    def poly(points, color):
        d.polygon([(31 - x if facing_left else x, y) for x, y in points], fill=color)

    def box(x0, y0, x1, y1, color):
        poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], color)

    # Floor shadow, crossbar and the returning rear foot.
    poly([(10, 55), (25, 50), (31, 51), (30, 55), (18, 60), (9, 60)], INK)
    box(10, 47, 12, 57, DARK)
    box(9, 53, 24, 55, OAK)
    box(11, 53, 22, 53, OCHRE)
    # Rear stile with a small planed finial and two beads.
    poly([(8, 15), (10, 15), (12, 17), (11, 20), (10, 22), (11, 55),
          (10, 59), (7, 59), (8, 46), (8, 22), (7, 19)], DARK)
    box(8, 20, 9, 54, OCHRE)
    box(8, 22, 8, 38, BRASS)
    box(8, 16, 10, 18, BRASS)
    box(8, 16, 9, 16, LIGHT)
    box(8, 22, 10, 22, OAK)
    # Oak apron and two square feet, their inner faces in shadow.
    poly([(10, 41), (25, 40), (26, 43), (25, 57), (26, 59), (22, 59),
          (22, 46), (11, 46)], DARK)
    box(23, 45, 24, 57, OAK)
    box(10, 43, 24, 44, OCHRE)
    box(8, 56, 9, 57, OAK)
    # A piped, light-green cushion. A solid green octagon carries the shape.
    poly([(10, 35), (22, 34), (25, 35), (26, 41), (25, 43),
          (10, 43), (9, 41)], INK)
    poly([(10, 35), (22, 34), (24, 35), (25, 40), (23, 42),
          (10, 42)], CLOTH)
    poly([(11, 40), (23, 39), (25, 40), (23, 42), (10, 42)], SEAM)
    box(10, 42, 23, 42, CLOTH)
    return im


def candle_table():
    im = Image.new("RGBA", (32, 64))
    d = ImageDraw.Draw(im)
    # Shadow, then the three feet of a turned, single-post pedestal.
    d.polygon([(3, 56), (19, 51), (31, 53), (30, 57), (16, 60), (7, 63), (2, 62)], fill=INK)
    d.polygon([(12, 43), (18, 43), (17, 49), (19, 52), (26, 54),
               (28, 57), (24, 58), (17, 56), (16, 61), (13, 63),
               (11, 62), (12, 55), (6, 58), (2, 58), (3, 55), (11, 51)], fill=DARK)
    d.polygon([(13, 44), (16, 44), (15, 49), (17, 52), (23, 54),
               (25, 56), (18, 54), (15, 54), (15, 60), (13, 61),
               (13, 54), (7, 56), (4, 57), (5, 55), (12, 51)], fill=OAK)
    d.polygon([(13, 46), (15, 46), (14, 50), (16, 52), (14, 54),
               (14, 59), (13, 60), (13, 53), (6, 55), (12, 51)], fill=OCHRE)
    d.line([(6, 54), (11, 52)], fill=BRASS)
    # Brass lip around an untextured, oiled oak top. The flat field leaves the
    # candlestick legible at walking scale and keeps the empty surface quiet.
    d.polygon([(9, 32), (21, 32), (27, 35), (30, 38), (30, 42),
               (27, 45), (21, 47), (9, 47), (4, 45), (2, 42),
               (2, 37), (5, 34)], fill=DARK)
    d.polygon([(9, 32), (21, 32), (26, 34), (29, 37), (29, 41),
               (26, 43), (20, 45), (10, 45), (5, 43), (2, 40), (3, 36)], fill=OCHRE)
    d.polygon([(9, 33), (22, 33), (26, 35), (28, 37), (28, 39),
               (24, 42), (19, 43), (10, 43), (6, 41), (4, 39), (4, 37)], fill=OAK)
    d.line([(3, 40), (6, 43), (11, 45), (20, 45), (25, 43)], fill=BRASS)
    d.line([(7, 34), (11, 32), (19, 32)], fill=BRASS)
    # Foot, drip tray, red taper, and a two-pixel core to its small flame.
    d.polygon([(13, 37), (20, 36), (23, 37), (20, 39), (14, 40)], fill=DARK)
    d.polygon([(12, 36), (17, 36), (19, 38), (16, 39), (12, 39), (11, 38)], fill=OCHRE)
    d.line([(12, 37), (14, 36), (16, 36)], fill=BRASS)
    d.rectangle((14, 31, 16, 37), fill=OCHRE)
    d.line((14, 32, 14, 36), fill=BRASS)
    d.polygon([(11, 30), (19, 30), (18, 32), (16, 33), (14, 33), (12, 32)], fill=BRASS)
    d.line((12, 30, 16, 30), fill=LIGHT)
    d.rectangle((14, 21, 16, 29), fill=WAX)
    d.line((14, 22, 14, 25), fill="#dd6600")
    d.rectangle((14, 20, 16, 21), fill=DARK)
    d.polygon([(16, 15), (16, 17), (17, 18), (16, 20), (14, 20), (14, 18)], fill=HOT)
    d.line((15, 18, 15, 19), fill=LIGHT)
    return im


if __name__ == "__main__":
    sheet = Image.new("RGBA", (96, 64))
    for i, piece in enumerate([chair(False), candle_table(), chair(True)]):
        sheet.alpha_composite(piece, (32 * i, 0))
    target = Path(__file__).resolve().parents[2] / "game/art/house/dining.png"
    sheet.save(target)
