"""Paint map 258 at two art pixels per source pixel. Pillow, no external art dependencies."""
from pathlib import Path
from functools import lru_cache
import json
import random

from PIL import Image, ImageColor, ImageDraw, ImageOps

ART = Path(__file__).resolve().parents[2] / "game/art/house"
CELL = 32
NATIVE = 16
NEAREST = Image.Resampling.NEAREST
STUDY = Path(__file__).with_name("paintings") / "materials.png"

# The quadrants of the original painting supply grain, split slate, moss and
# sandstone. A short ramp per material suppresses the study's fine brush noise.
RAMPS = {
    "oak": (0, ("#463126","#583a28","#67442c","#764f30","#855b34","#966b3c","#ad8150","#bb915b")),
    "slate": (1, ("#344947","#405553","#4b5c58","#53665f","#5d7068","#6b7b70","#7f8979","#929781")),
    "pale": (1, ("#546f77","#607f85","#6c8c8f","#799699","#88a1a0","#95aba6","#a4b4aa","#bac1ad")),
    "kitchen": (2, ("#344b45","#405951","#4d6859","#5d7261","#6b7b65","#79846e","#90937d","#a5a38d")),
    "pantry": (2, ("#263e44","#2d4d52","#365858","#42605e","#4b6a65","#59776f","#6e8277","#809486")),
    "sandstone": (3, ("#775634","#8b6538","#9a733d","#a88045","#b28d50","#c19a5e","#ceac6b","#dfbd7c")),
    "limestone": (3, ("#838a79","#939987","#9da591","#a7af9a","#b1b8a2","#bdc2ad","#c9ccb6","#d1d2bc")),
}


@lru_cache(maxsize=4)
def source_swatches(quadrant):
    with Image.open(STUDY) as im:
        width, height = im.width // 2, im.height // 2
        x, y = quadrant % 2 * width, quadrant // 2 * height
        # A small inset removes the panel divider from the art source.
        swatch = im.crop((x+4, y+4, x+width-4, y+height-4)).convert("L")
        return ImageOps.autocontrast(swatch, cutoff=(1,1))


@lru_cache(maxsize=None)
def grade_tables(material, tint):
    colors = [ImageColor.getrgb(c) for c in RAMPS[material][1]]
    colors_by_value = [colors[max(0,min(7,(v+tint)//32))] for v in range(256)]
    return tuple([rgb[channel] for rgb in colors_by_value] for channel in range(3))


def swatch(material, size, rng):
    source = source_swatches(RAMPS[material][0])
    if material == "oak":
        w, h = rng.randint(245,490), rng.randint(50,125)
    else:
        w, h = rng.randint(190,440), rng.randint(170,400)
    x, y = rng.randrange(source.width-w), rng.randrange(source.height-h)
    gray = source.crop((x,y,x+w,y+h)).resize(size,Image.Resampling.BOX)
    if rng.randrange(2): gray = ImageOps.mirror(gray)
    # A warmer or more weathered cut on neighbouring stones and planks.
    tables = grade_tables(material,rng.choice((-8,0,8)))
    return Image.merge("RGB",tuple(gray.point(table) for table in tables))


def paint_face(im, points, material, rng):
    x=min(p[0] for p in points)
    y=min(p[1] for p in points)
    size=(max(p[0] for p in points)-x+1,max(p[1] for p in points)-y+1)
    mask=Image.new("L",size)
    ImageDraw.Draw(mask).polygon([(px-x,py-y) for px,py in points],fill=255)
    im.paste(swatch(material,size,rng),(x,y),mask)


def boards(size):
    """Planed oak. The divisions, scarf joints and grain continue under the furniture."""
    im = Image.new("RGB", size, "#402c20")
    d = ImageDraw.Draw(im)
    rng = random.Random(25849)
    for row, y in enumerate(range(-3, size[1], 11)):
        x = -rng.randrange(85)
        while x < size[0]:
            length = rng.randrange(56, 106)
            right = x + length - 1
            im.paste(swatch("oak",(length,10),rng),(x,y))
            d.line((x+1, y+1, right-2, y+1), fill="#896239")
            d.line((x+2, y+9, right, y+9), fill="#5c4027")
            d.line((right-1, y+1, right-1, y+8), fill="#573e28")
            d.line((x+1, y+2, x+1, y+7), fill="#947042")
            start = x + rng.randrange(5, 15)
            span = rng.randrange(24, 39)
            d.line([(start,y+5),(start+6,y+5),(start+10,y+4),
                    (start+span-7,y+4),(start+span,y+3)], fill="#805a32")
            d.line([(right-5,y+7),(right-16,y+7),(right-23,y+8)], fill="#65482a")
            figure = rng.randrange(6)
            if figure < 2:
                # The pale outer grain splits around a darker, eye-shaped knot.
                k = x + length//2
                d.polygon([(k-19,y+6),(k-9,y+5),(k-3,y+3),(k+2,y+3),
                           (k+10,y+5),(k+19,y+6),(k+7,y+6),(k+2,y+5),
                           (k-2,y+5),(k-7,y+6)], fill="#89623a")
                d.line([(k-11,y+7),(k-6,y+7),(k-2,y+6),(k+2,y+6),
                        (k+7,y+7),(k+15,y+7)], fill="#60422a")
                d.line((k-1,y+7,k+3,y+7), fill="#533a26")
                d.line((k,y+8,k+4,y+8), fill="#90683b")
            elif figure == 2:
                k = x + length//2
                d.polygon([(k-20,y+7),(k-8,y+7),(k,y+5),(k+5,y+4),
                           (k+16,y+4),(k+8,y+5),(k,y+7),(k-9,y+8)], fill="#866039")
            if rng.randrange(3) != 0:
                d.point((right-4,y+3), fill="#442f23")
                d.point((right-4,y+4), fill="#997345")
            x += length
    return im


def masonry(size, course, widths, colors, seed, material, roughness=1):
    """Offset courses of hand-cut stone, with a top bevel and one fractured shoulder."""
    mortar, shadow, face_light, glint = colors
    im = Image.new("RGB", size, mortar)
    d = ImageDraw.Draw(im)
    rng = random.Random(seed)
    for row, y in enumerate(range(0, size[1], course)):
        x = -(widths[1]//2 if row % 2 else 1)
        while x < size[0]:
            w = rng.randint(*widths)
            r, b = x+w-1, y+course-1
            chamfer = rng.randint(1, roughness+1)
            polygon = [(x+chamfer,y), (r-2,y), (r,y+2),(r,b-2),(r-2,b),(x+1,b),(x,b-2),(x,y+2)]
            d.polygon(polygon, fill=shadow)
            paint_face(im,[(x+chamfer,y),(r-2,y),(r-1,y+2),(r-2,b-2),
                       (r-4,b-1),(x+2,b-1),(x+1,b-2),(x+1,y+2)], material,rng)
            d.line([(x+1,y+2),(x+chamfer+1,y+1),(r-4,y+1)], fill=face_light)
            if rng.randrange(3) == 0:
                end = x + rng.randint(4,max(5,w//2))
                d.line((x+chamfer+1,y+1,end,y+1), fill=glint)
            if roughness > 1:
                if rng.randrange(4) == 0:
                    d.line([(r-5,y+1),(r-6,y+2),(r-6,y+3),(r-8,y+4)], fill=shadow)
                    d.point((r-5,y+3),fill=face_light)
                else:
                    d.line((x+4,b-3,x+rng.randint(5,max(6,w//2)),b-3),fill=face_light)
            x += w+1
    return im


def kitchen(size):
    """Split green slate. Shoulder bevels slant in the direction of the original stones."""
    rng = random.Random(25810)
    im = Image.new("RGB", size, "#31453f")
    d = ImageDraw.Draw(im)
    for row,y in enumerate(range(-1,size[1],11)):
        x = -(13 if row%2 else 4)
        while x < size[0]:
            w = rng.randint(18,33)
            r = x+w
            d.polygon([(x+1,y),(r-5,y),(r-2,y+2),(r,y+7),(r-2,y+9),
                       (x+5,y+10),(x+1,y+8),(x-2,y+3)], fill="#354a48")
            paint_face(im,[(x+1,y),(r-5,y),(r-3,y+2),(r-1,y+6),(r-4,y+8),
                       (x+5,y+8),(x+2,y+6),(x,y+2)],"kitchen",rng)
            d.line([(x,y+2),(x+2,y+1),(r-7,y+1)],fill="#7a8770")
            d.line([(x+5,y+9),(r-4,y+9),(r-1,y+7)],fill="#405a50")
            if rng.randrange(4)==0:
                d.line([(x+5,y+6),(x+8,y+5),(x+13,y+5),(x+15,y+4)], fill="#72816a")
                d.line([(x+6,y+7),(x+8,y+6),(x+13,y+6)], fill="#516b59")
            elif rng.randrange(3)==0:
                d.polygon([(r-9,y+1),(r-7,y+1),(r-7,y+3),(r-4,y+4),
                           (r-7,y+4),(r-9,y+2)],fill="#485f52")
            x += w+1
    return im


def pantry(size):
    colors = ("#253e44", "#28474b", "#476963", "#57746a")
    return masonry(size, 8, (11,20), colors, 25877, "pantry")


def great_hall(size, light=False):
    """Diagonal cut blue flags. Their subtle lozenge joints give the rugs a quiet ground."""
    if light:
        grout, shade = "#607e80", "#6c8c8f"
        top, detail, metal = "#90aaa7", "#759291", "#acb4a1"
    else:
        grout, shade = "#404945", "#47534f"
        top, detail, metal = "#67766c", "#4d5d58", "#95866b"
    rng = random.Random(258151 if light else 258160)
    im = Image.new("RGB",size,grout)
    d = ImageDraw.Draw(im)
    # Register adjacent lozenges along both axes. Outer edges bevel towards the light.
    a,b = (18,12) if light else (24,16)
    for row in range(-1,size[1]//b+2):
        y = row*b
        for col in range(-1,size[0]//(2*a)+2):
            x = col*a*2 + (row%2)*a
            paint_face(im,[(x,y-b+1),(x+a-1,y),(x,y+b-1),(x-a+1,y)],
                       "pale" if light else "slate",rng)
            d.line([(x-a+2,y),(x,y-b+1),(x+a-3,y-1)],fill=top)
            d.line([(x+a-2,y+1),(x,y+b-1),(x-a+2,y+1)],fill=shade)
            if rng.randrange(4)==0:
                # A shallow flake catches light on a small number of naturally split flags.
                d.polygon([(x-12,y+3),(x-7,y),(x-1,y),(x+3,y-2),
                           (x+8,y-2),(x+3,y-1),(x-1,y+1),(x-7,y+1)],fill=detail)
                d.line([(x-9,y+3),(x-6,y+2),(x-3,y+2)],fill=top)
            # Tiny brass pins at a few joints. The heavier ornament belongs to the rugs.
            if (row+col*2)%7 == 0:
                d.polygon([(x,y-b-2),(x+3,y-b),(x,y-b+2),(x-3,y-b)],fill=metal)
                d.line((x,y-b+1,x+1,y-b),fill=shade)
    return im


def parquet(size):
    """Alternating pairs of dark walnut and olive parquet fingers."""
    im = Image.new("RGB", size, "#322e25")
    d = ImageDraw.Draw(im)
    rng = random.Random(25852)
    # The chevrons meet on a straight spine, the slats splay at 45 degrees.
    for col in range(-1,size[0]//16+2):
        x = col*16
        sign = 1 if col%2 else -1
        for y in range(-32,size[1]+32,7):
            ya = y if sign==1 else y+16
            yb = ya+16*sign
            face = rng.choice(("#47442f","#4c4732","#494731","#44412e"))
            d.polygon([(x,ya),(x+15,yb-sign),(x+15,yb-sign+5),(x,ya+5)],fill=face)
            d.line([(x+1,ya+sign),(x+14,yb-2*sign)],fill="#5d583b")
            if rng.randrange(3)==0:
                d.line([(x+4,ya+4*sign+4),(x+9,ya+9*sign+4)],fill="#514d34")
    return im


def shadow(im, amount):
    dark = Image.new("RGB", im.size, "#1c2627")
    return Image.blend(im, dark, amount)


def floor_materials(size):
    return [
        ((49,47), boards(size)), ((10,8), kitchen(size)), ((77,75), pantry(size)),
        ((52,51,50), parquet(size)), ((160,159), great_hall(size)), ((151,150), great_hall(size,True))
    ]


def stonework():
    cap = masonry((160,160),10,(15,27),
                  ("#707566","#88907b","#c3c6b0","#d3d4bf"),628,"limestone")
    cut = masonry((160,160),8,(13,22),
                  ("#634c2e","#816134","#c7a05b","#dcbb74"),62,"sandstone",2)
    wall = Image.new("RGB", (160,64), "#928c71")
    wall.paste(cap.crop((0,0,160,12)),(0,0))
    paint = ImageDraw.Draw(wall)
    paint.rectangle((0,11,159,12),fill="#666d62")
    paint.rectangle((0,13,159,13),fill="#b1ae91")
    paint.rectangle((0,14,159,26),fill="#96967b")
    paint.line((0,25,159,25),fill="#8d8a6e")
    # Scored lozenge frieze, originally expressed in a green and gold dither.
    for x in range(-16,176,16):
        paint.line([(x,18),(x+7,23),(x+14,18)],fill="#85866b")
        paint.line([(x+2,18),(x+7,21),(x+12,18)],fill="#acaa8b")
        paint.polygon([(x+6,16),(x+8,15),(x+10,16),(x+8,17)],fill="#b2a57a")
    paint.rectangle((0,27,159,27),fill="#cbb480")
    paint.rectangle((0,28,159,29),fill="#a79064")
    paint.rectangle((0,30,159,31),fill="#7a6648")
    wall.paste(cut.crop((0,0,160,32)),(0,32))
    paint.line((0,32,159,32),fill="#6b573c")
    paint.line((0,62,159,62),fill="#917349")
    paint.line((0,63,159,63),fill="#69543a")
    return wall, cap


def all_stone_tiles(atlas, icons):
    wall,cap = stonework()
    def stamp(id, im):
        s = icons[id]["slot"]
        atlas.paste(im,(s%16*CELL,s//16*CELL))
    for n,id in enumerate((61,63,65,67)):
        stamp(id, wall.crop((32*n,0,32*n+32,32)))
    for n,id in enumerate((62,64,66,68,69,70,71,72,73)):
        i = n%5
        stamp(id, wall.crop((32*i,32,32*i+32,64)))
    # Map 258's left and right cut wall return six native pixels into the room.
    rail = cap.crop((0,0,12,32))
    d=ImageDraw.Draw(rail)
    d.line((0,0,0,31),fill="#c8c8b3")
    d.line((10,0,10,31),fill="#969a8c")
    d.line((11,0,11,31),fill="#6d7369")
    for id in (616,617,618,619,620,621):
        lower = id in (617,619,621)
        y = 32 if lower else 0
        corner = wall.crop((0,y,32,y+32))
        if id in (616,617,618,619):
            ox = 12 if id in (618,619) else 0
            h = 0 if lower else 12
            corner.paste(shadow(corner.crop((ox,h,ox+6,32)),.42),(ox,h))
            corner.paste(shadow(corner.crop((ox+6,h,ox+9,32)),.18),(ox+6,h))
        if id in (618,619): corner.paste(rail,(0,0))
        if id in (620,621): corner.paste(rail,(20,0))
        stamp(id,corner)
    for id,ox in ((622,0),(623,20)):
        edge = Image.new("RGBA",(32,32))
        edge.paste(rail,(ox,0))
        stamp(id,edge)
    # A two-wythe partition seen in section. Stagger its long capstone joints,
    # then butt its continuous chamfer and quirk against the horizontal cap.
    spine = Image.new("RGB",(32,32),"#899181")
    d = ImageDraw.Draw(spine)
    rng = random.Random(258624)
    for l,r,yt,joint in ((1,15,-9,16),(16,29,-1,22)):
        for n in range(3):
            y=yt+n*joint
            paint_face(spine,[(l+1,y),(r-1,y),(r,y+2),(r,y+joint-3),(r-1,y+joint-2),
                       (l+1,y+joint-1),(l,y+joint-3),(l,y+1)],"limestone",rng)
            d.line([(l+1,y+2),(l+2,y+1),(r-2,y+1)],fill="#c2c6af")
            d.line((l+1,y+3,l+1,y+joint-3),fill="#b7bea7")
            d.line([(r-1,y+joint-4),(r-1,y+joint-2),(r-3,y+joint-2)],fill="#8d9685")
    d.line([(3,12),(5,12),(6,11),(8,11),(9,9)],fill="#979e8b")
    d.line([(4,13),(6,13),(7,12)],fill="#bcc2ac")
    d.line((30,0,30,31),fill="#818a7a")
    d.line((31,0,31,31),fill="#667162")
    stamp(624,spine)
    # Three east/west passages have an overhead cap and a brass sill on edge.
    # Match the upright strip in the source so a walkable opening stays legible.
    passage = masonry((32,96), 10, (13,24),
                      ("#767368","#8d887a","#ccc5af","#d9d3bb"),260,"limestone")
    passage.paste(spine.crop((0,0,32,12)), (0,0))
    sill = ImageDraw.Draw(passage)
    sill.rectangle((9,12,22,63),fill="#584737")
    sill.rectangle((11,12,19,63),fill="#967843")
    sill.line((12,13,12,62),fill="#c1a069")
    sill.rectangle((15,13,17,62),fill="#ad8e56")
    for y in (16,30,44,58):
        sill.polygon([(13,y),(17,y-1),(19,y),(18,y+3),(16,y+2),(13,y+3)],
                     fill="#80704b")
        sill.line((14,y,17,y-1),fill="#d1bb7d")
        sill.line((17,y+2,18,y+2),fill="#654f33")
    for row,id in enumerate((260,261,262)):
        stamp(id,passage.crop((0,row*32,32,row*32+32)))


def register_insets(native, atlas, icons):
    """Repaint the masonry baked into composite windows, arches and door jambs."""
    def frame(sheet, id, size):
        s=icons[id]["slot"]
        x,y=s%16*size,s//16*size
        return sheet.crop((x,y,x+size,y+size))

    top = (61,63,65,67)
    lower = (62,64,66,68,69,70,71,72,73)
    for family, ids in (
        (top,(625,627,628,629,630,631,632,636,638,642,643,666,668,912,913,918,919)),
        (lower,(633,634,635,639,641,654,655,657,667,669,914,915,920,921))
    ):
        for id in ids:
            target = frame(native,id,NATIVE).tobytes()
            def matches(i):
                samples = frame(native,i,NATIVE).tobytes()
                return {p//4 for p in range(0,len(target),4)
                        if target[p+3] and target[p:p+4] == samples[p:p+4]}
            match,base = max(((matches(i),i) for i in family), key=lambda t:len(t[0]))
            # A broad run of identical edge pixels marks composited background.
            # Isolated pixels can have the same colour on the ornament itself.
            connected = set()
            while match:
                root = match.pop()
                todo,group = [root],{root}
                while todo:
                    n=todo.pop()
                    x,y=n%NATIVE,n//NATIVE
                    for nx,ny in ((x+1,y),(x-1,y),(x,y+1),(x,y-1)):
                        p=nx+ny*NATIVE
                        if 0<=nx<NATIVE and 0<=ny<NATIVE and p in match:
                            todo.append(p)
                            group.add(p)
                            match.remove(p)
                if len(group)>=8 and any(n%16 in (0,15) or n//16 in (0,15) for n in group):
                    connected.update(group)
            if connected:
                mask=Image.new("L",(NATIVE,NATIVE))
                mask.putdata([255 if n in connected else 0 for n in range(256)])
                s=icons[id]["slot"]
                atlas.paste(frame(atlas,base,CELL), (s%16*CELL,s//16*CELL), mask.resize((CELL,CELL),NEAREST))


def draw_map(atlas, icons, data):
    n=data["width"]
    size=(n*CELL,data["height"]*CELL)
    background=Image.new("RGBA",size)
    def tile(sheet,id,px):
        slot=icons[id]["slot"]
        x,y=(slot%16)*px,(slot//16)*px
        return sheet.crop((x,y,x+px,y+px))
    for i,id in enumerate(data["back"]):
        background.paste(tile(atlas,id,CELL),(i%n*CELL,i//n*CELL))
    for ids,texture in floor_materials(size):
        for i,id in enumerate(data["back"]):
            if id not in ids: continue
            x,y=i%n*CELL,i//n*CELL
            patch=texture.crop((x,y,x+CELL,y+CELL))
            if id != ids[0]:
                # Near walls the original maps deliberately select shadow variants.
                w={47:21,8:15,75:21,51:9,50:21,159:8,150:8}[id]
                patch.paste(shadow(patch.crop((0,0,w,CELL)),.45),(0,0))
                patch.paste(shadow(patch.crop((w,0,w+3,CELL)),.20),(w,0))
            if i>=n and data["back"][i-n] in {62,64,66,68,69,70,71,72,73}:
                patch.paste(shadow(patch.crop((0,0,CELL,3)),.38),(0,0))
                patch.paste(shadow(patch.crop((0,3,CELL,5)),.15),(0,3))
            background.paste(patch,(x,y))
    return background


def main():
    data=json.loads((ART/"house.json").read_text())
    icons={ic["id"]:ic for ic in data["icons"]}
    native=Image.open(ART/"tiles.png").convert("RGBA")
    atlas=native.resize((native.width*2,native.height*2), NEAREST)
    all_stone_tiles(atlas,icons)
    register_insets(native,atlas,icons)
    from draw_hearth import paint_hearth
    from draw_carpets import paint_carpets
    from paint_furnishings import paint_furnishings
    from draw_characters import paint_beds
    paint_hearth(atlas,icons)
    paint_carpets(atlas,icons)
    paint_furnishings(atlas,icons,native)
    paint_beds(atlas,icons)
    atlas.save(ART/"redrawn_tiles.png", optimize=True)
    assert all(icons[id]["count"] == 1 for id in data["back"])
    draw_map(atlas,icons,data).save(ART/"redrawn_ground.png", optimize=True)


if __name__=="__main__":
    main()
