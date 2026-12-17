"""Fit the painted characters to Ambermoon's original 16 × 32 walking cells."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageOps


SOURCE = Path(__file__).parent / "paintings" / "characters"
ART = Path(__file__).resolve().parents[2] / "game" / "art" / "house"
NEAREST = Image.Resampling.NEAREST
INK = "#302725"
LEATHER = "#73503b"
LEATHER_LIGHT = "#aa7950"
INDIGO = "#45596c"


def master(name):
    with Image.open(SOURCE / (name + ".png")) as bitmap:
        return bitmap.convert("RGBA")


def panel():
    return Image.new("RGBA", (32, 64))


def shadow(image):
    pen = ImageDraw.Draw(image)
    pen.polygon([(8,49),(16,47),(21,48),(28,54),(30,58),(29,60),
                 (25,60),(15,56),(9,53)], fill=(37,30,31,116))
    pen.polygon([(9,50),(20,49),(24,53),(22,55),(14,54),(9,52)], fill=(38,29,25,170))


def front_or_back(name, phase):
    """Keep the collar and hood together. Move each boot and its knee independently."""
    figure = master(name)
    width, height = figure.size
    front = name == "front"
    split = 32 if front else 36
    middle = 12
    rendered = panel()
    shadow(rendered)
    stride = (-1, 0, 1)[phase]
    # The upper pose lifts one paint pixel at the centre of the step.
    x, y = 4, 7 if phase == 1 else 8
    for left, right, side in [(0, middle, -1), (middle, width, 1)]:
        leg = figure.crop((left, split, right, height))
        # Both ankles meet the same sole line in the idle frame.
        original_end = leg.getbbox()[3]
        leg = leg.crop((0, 0, leg.width, original_end))
        length = height - split - 1 + stride * side * 3
        leg = leg.resize((leg.width, length), NEAREST)
        rendered.alpha_composite(leg, (x + left, y + split - 1))
    torso = figure.crop((0, 0, width, split))
    if front and stride:
        # Pull the disconnected forearms up and down under the cape.
        for start, end, side in [(0, 6, -1), (17, width, 1)]:
            arm = torso.crop((start, 21, end, split))
            torso.paste((0,0,0,0), (start, 21, end, split))
            rendered.alpha_composite(arm, (x + start, y + 21 + side * stride * 2))
    rendered.alpha_composite(torso, (x, y))
    return rendered


def boot_leg(draw, hip, knee, ankle, toe, lit):
    """A bent indigo trouser leg ending in a leather cuff, instep and toecap."""
    hx, hy = hip
    kx, ky = knee
    ax, ay = ankle
    tx, ty = toe
    draw.polygon([(hx-2,hy),(hx+2,hy),(kx+2,ky),(ax+2,ay),
                  (ax-2,ay),(kx-2,ky)], fill=INK)
    draw.line([(hx,hy),(kx,ky),(ax,ay-1)], fill=INDIGO if lit else "#344453", width=3)
    if lit:
        draw.line([(hx,hy),(kx-1,ky-1),(kx,ky)], fill="#637889", width=2)
    draw.polygon([(ax-2,ay-2),(ax+2,ay-2),(ax+2,ay+1),
                  (tx+1,ty-1),(tx+2,ty),(tx+1,ty+1),(ax-2,ty+1)], fill=INK)
    draw.polygon([(ax-1,ay-1),(ax+1,ay-1),(ax+1,ay+1),
                  (tx,ty-1),(tx+1,ty),(ax-1,ty)], fill=LEATHER if lit else "#584132")
    if lit:
        draw.line([(ax-1,ay-2),(ax+1,ay-2)], fill=LEATHER_LIGHT)
        draw.line([(tx-1,ty-1),(tx,ty-1)], fill="#987153")


def profile(phase, left=False, sitting=False):
    torso = master("right").crop((0, 0, 21, 37))
    rendered = panel()
    if not sitting:
        shadow(rendered)
    body = panel()
    x, y = (7, 10) if sitting else (5, 6 if phase == 1 else 8)
    hip = (x + 10, y + 31)
    pen = ImageDraw.Draw(body)
    if sitting:
        # The east-facing knees and boot project beyond the seat. The
        # native west-facing frame uses the same pose across its other edge.
        boot_leg(pen, hip, (23,39), (24,46), (26,48), False)
        boot_leg(pen, (18,39), (26,39), (27,47), (29,49), True)
        torso = torso.crop((0, 0, 21, 29))
    elif phase == 1:
        boot_leg(pen, hip, (18,43), (18,48), (21,50), False)
        boot_leg(pen, hip, (14,43), (13,49), (17,52), True)
    else:
        # Raise the passing foot on its swing. The nose and hip are anchored
        # in both poses while the near boot changes sides of the body.
        if phase == 0:
            near = ((21,44), (23,50), (26,52))
            far = ((11,42), (10,46), (12,48))
        else:
            near = ((11,45), (8,50), (11,52))
            far = ((20,41), (22,45), (25,47))
        boot_leg(pen, hip, *far, False)
        boot_leg(pen, hip, *near, True)
    if phase != 1 and not sitting:
        # Re-angle the sleeve about the near shoulder. The master has a clean
        # split between the sleeve and cloak, so the latter stays on the back.
        for row in range(19,34):
            line = torso.crop((9, row, 16, row+1))
            torso.paste((0,0,0,0), (9,row,16,row+1))
            swing = round((row-19) * (1 if phase==2 else -1) / 4)
            body.alpha_composite(line, (x+9+swing,y+row))
    body.alpha_composite(torso, (x,y))
    if left:
        body = ImageOps.mirror(body)
    rendered.alpha_composite(body)
    return rendered


def seated_front():
    figure = master("front")
    rendered = panel()
    pen = ImageDraw.Draw(rendered)
    # The forward-facing knees get broad planes; the feet hang below the rail.
    for x in (11,21):
        boot_leg(pen, (x,43), (x,48), (x-1,54), (x+1,57), True)
        pen.polygon([(x-3,45),(x+1,44),(x+3,46),(x+2,49),(x-2,50),(x-3,48)],fill=INDIGO)
        pen.line((x-2,46,x,45), fill="#69838b")
    rendered.alpha_composite(figure.crop((0,0,23,32)), (4,13))
    return rendered


def seated_back():
    figure = master("back")
    rendered = panel()
    # With his back towards us, the tall chair back masks the centre of
    # the coat. Paint only the head, shoulders and glimpses of each sleeve.
    rendered.alpha_composite(figure.crop((0,0,23,16)), (4,12))
    rendered.alpha_composite(figure.crop((0,16,3,31)), (4,28))
    rendered.alpha_composite(figure.crop((20,16,23,31)), (24,28))
    return rendered


def pillow_head():
    """The young traveller in bed has removed his hood."""
    head = Image.new("RGBA", (15, 20))
    d = ImageDraw.Draw(head)
    d.polygon([(3,3),(5,1),(10,1),(13,4),(14,10),(12,15),(10,16),
               (13,18),(14,19),(0,19),(2,17),(5,16),(2,12),(1,8)],fill="#50382d")
    d.polygon([(3,4),(6,2),(10,2),(12,5),(12,10),(10,13),(6,14),
               (4,12),(3,9)],fill="#cf9870")
    d.polygon([(3,4),(6,2),(10,2),(13,4),(12,7),(10,6),(8,5),
               (7,7),(5,6),(4,9),(3,12),(2,10),(2,6)],fill="#a6763e")
    d.line([(3,7),(4,4),(7,3),(8,3)],fill="#dfb76d")
    d.line([(8,4),(10,3),(12,5)],fill="#d2a35a")
    d.line([(4,8),(6,9)],fill="#614433")
    d.line([(9,9),(11,8)],fill="#614433")
    d.point((7,10), fill="#efd0a0")
    d.line([(6,12),(8,12)], fill="#956448")
    d.polygon([(4,15),(6,16),(8,17),(10,15),(13,18),(12,19),(1,19)],fill="#cbb79c")
    return head


def bed():
    rendered = panel()
    timber = master("bed")
    cast = Image.new("RGBA",timber.size,(48,32,28,0))
    cast.putalpha(timber.getchannel("A").point(lambda a: 104 if a else 0))
    rendered.alpha_composite(cast,(3,1))
    rendered.alpha_composite(timber,(0,0))
    return rendered


def sleeper(elder):
    # Both footboards are permanent scenery. Each occupant is a separate
    # registered layer above the same pillow, with a folded edge of quilt.
    rendered = panel()
    head = master("grandfather") if elder else pillow_head()
    shade = Image.new("RGBA",head.size,(81,62,47,0))
    shade.putalpha(head.getchannel("A").point(lambda a: 95 if a else 0))
    px, py = ((6, 8) if elder else (7, 9))
    rendered.alpha_composite(shade, (px+1,py+1))
    rendered.alpha_composite(head, (px,py))
    pen = ImageDraw.Draw(rendered)
    pen.polygon([(3,26),(8,25),(11,27),(15,29),(19,27),(22,26),
                 (25,27),(25,31),(3,31)], fill="#cfbca1")
    pen.line([(3,26),(8,25),(11,27),(15,29),(19,27),(22,26),(25,27)], fill="#f1ddbd")
    pen.line([(5,28),(8,28),(11,30)], fill="#dfceaf")
    pen.line([(18,30),(22,28),(24,28)], fill="#e1cfb1")
    return rendered


def paint_beds(atlas, icons):
    empty = bed()
    for icon, patch in [(596, empty.crop((0,0,32,32))),
                        (597, empty.crop((0,32,32,64))),
                        (598, sleeper(elder=True).crop((0,0,32,32)))]:
        slot = icons[icon]["slot"]
        atlas.paste(patch, (slot % 16 * 32, slot // 16 * 32))


def walker():
    frames = ([front_or_back("back", step) for step in range(3)] +
              [profile(step) for step in range(3)] +
              [front_or_back("front", step) for step in range(3)] +
              [profile(step, left=True) for step in range(3)] +
              [seated_back(), profile(1, sitting=True), seated_front(),
               profile(1, left=True, sitting=True), sleeper(elder=False)])
    sheet = Image.new("RGBA", (32 * len(frames),64))
    for i, frame in enumerate(frames):
        sheet.paste(frame, (i*32,0))
    return sheet


if __name__ == "__main__":
    walker().save(ART / "redrawn_walker.png", optimize=True)
