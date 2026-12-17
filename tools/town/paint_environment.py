"""Fit the outdoor paintings to the timber framing and feature positions in map 263."""
import json
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageOps


HERE = Path(__file__).resolve().parent
ART = HERE.parents[1] / "game/art/town"
SOURCE = HERE / "paintings/environment"
OUT = ART / "redrawn"
SIZE = (256, 160)
LANCZOS = Image.Resampling.LANCZOS
NEAREST = Image.Resampling.NEAREST


def panels(filename):
    with Image.open(SOURCE / (filename + ".png")) as source:
        image = source.convert("RGB")
    half = image.width // 2
    return [image.crop((x+3, y+3, x+half-3, y+half-3))
            for y in (0, half) for x in (0, half)]


stone, wood, cobbles, tiles = panels("stone-oak-street-tiles")
door, window, logs, leaves = panels("door-window-palisade-hedge")


def indexed(image, colors=72):
    alpha = image.getchannel("A") if image.mode == "RGBA" else None
    image = image.convert("RGB").quantize(colors=colors, dither=Image.Dither.NONE).convert("RGB")
    if alpha is not None:
        image.putalpha(alpha)
    return image


def brickwork():
    # Three separate bays of silver fieldstone have their own courses and offsets.
    field = Image.new("RGB", SIZE)
    for bay in range(3):
        tile = stone.transpose(Image.Transpose.FLIP_LEFT_RIGHT) if bay == 1 else stone
        tile = tile.resize((130, 165), LANCZOS)
        tile = ImageChops.offset(tile, 17*bay, 37*bay)
        gray = ImageOps.grayscale(tile)
        cool = ImageOps.colorize(gray,"#3d4447","#bdc4bc")
        tile = Image.blend(cool,tile,.21)
        field.paste(tile.crop((5, 0, 93, 160)), (bay*85, 0))
    return field


def beam(image, a, b, breadth, seed):
    dx,dy = b[0]-a[0], b[1]-a[1]
    length = max(1, round(math.hypot(dx,dy)))
    # Cut a different section out of a single face of sawn oak.
    top = 36 + (seed % 3) * 157
    patch = wood.crop((8,top,wood.width-8,top+69)).resize((length, breadth), LANCZOS)
    patch = ImageEnhance.Color(patch).enhance(.76)
    if seed % 2:
        patch = ImageOps.mirror(patch)
    pen = ImageDraw.Draw(patch)
    pen.line((0,0,length,0),fill="#4f382d")
    pen.line((0,1,length,1),fill="#94704c")
    pen.line((0,breadth-2,length,breadth-2),fill="#54382a")
    pen.line((0,breadth-1,length,breadth-1),fill="#3d3027")
    patch = patch.convert("RGBA")
    patch = patch.rotate(-math.degrees(math.atan2(dy,dx)),resample=NEAREST,expand=True)
    x = round((a[0]+b[0]-patch.width)/2)
    y = round((a[1]+b[1]-patch.height)/2)
    image.paste(patch,(x,y),patch)


def sign(surface, number, original):
    # The two original signs share their wall type but have individual carved marks.
    box = (96,56,160,94) if number == 15 else (112,54,144,108)
    x0,y0,x1,y1 = box
    w,h = x1-x0,y1-y0
    native = original.resize(SIZE,NEAREST).crop(box).convert("RGB")
    plank = wood.crop((10,20,wood.width-10,153)).resize((w,h),LANCZOS)
    plank = ImageEnhance.Brightness(plank).enhance(1.25)
    pen = ImageDraw.Draw(plank)
    pen.rectangle((1,1,w-2,h-2),outline="#4c3429",width=2)
    pen.rectangle((4,4,w-5,h-5),outline="#c89d60",width=1)
    # Lift the legible cut strokes from the small brass source signs.
    inset = native.crop((5,6,w-5,h-5))
    mask = ImageOps.grayscale(inset).point(lambda k: 224 if k < 94 else 0)
    plank.paste("#422f28",(5,6,w-5,h-5),mask)
    surface.paste(plank,(x0,y0))
    pen = ImageDraw.Draw(surface)
    for x in (x0+9,x1-10):
        pen.line((x,y0-4,x,y0+3),fill="#514d43",width=3)
        pen.point((x-1,y0-3),fill="#c9b99b")


def facade(number, original):
    panel = brickwork()
    if number == 4:
        # Run the boards behind both jambs and the lintel. The exposed reveal
        # belongs to the timber, including between the hinges and the posts.
        panel.paste(door.resize((80,108),LANCZOS),(89,52))
        pen = ImageDraw.Draw(panel)
        pen.line((93,58,163,58),fill="#34251d",width=3)
        pen.line((94,59,94,159),fill="#4a3326",width=2)
        pen.line((162,59,162,159),fill="#523729")
    # Source elevation has three 42.7px-wide bays across each 128px wall.
    if number in (5,15):
        beam(panel,(3,54),(82,159),14,1)
        beam(panel,(92,159),(163,54),14,2)
    if number in (6,16):
        beam(panel,(3,161),(83,19),15,4)
    if number in (8,9):
        beam(panel,(90,107),(164,55),14,3)
    for xlo,xhi in ((0,86),(86,171),(171,256)):
        if not (number in (5,15) and xhi<=171 or number in (6,16) and xlo==0):
            beam(panel,(xlo,52),(xhi,52),13,xlo//13+1)
        if not ((number==4 and xlo==86) or (number in (5,15) and xhi<=171)
                or (number in (6,16) and xlo==0)):
            beam(panel,(xlo,114),(xhi,114),13,xlo//9+1)
    if number==10:
        for x in (11,180):
            panel.paste(window.resize((67,72),LANCZOS),(x,34))
            beam(panel,(x-2,107),(x+69,107),6,x)
    if number==9:
        pen=ImageDraw.Draw(panel)
        pen.rectangle((92,124,159,160),fill="#544d41")
        for x in range(94,159,10):
            beam(panel,(x,125),(x,161),4,x)
    for x in (2,88,169,255):
        beam(panel,(x,12),(x,161),12,x+1)
    beam(panel,(0,11),(256,11),22,0)
    # Dark mortise plugs, with a single lip lit on one side at game zoom.
    p=ImageDraw.Draw(panel)
    for x in (5,88,169,251):
        for y in (10,53,114):
            p.ellipse((x-2,y-2,x+2,y+2),fill="#47352c")
            p.line((x-1,y-1,x,y-1),fill="#967653")
    if number in (15,16):
        sign(panel,number,original)
    return indexed(panel)


def palisade(number):
    panel = logs.resize(SIZE,LANCZOS)
    if number>=2:
        p=ImageDraw.Draw(panel)
        for start,end in ((0,41),(46,119),(124,195),(200,255)):
            p.rectangle((start,20,end,30), fill="#50483e")
            p.rectangle((start,21,end,25), fill="#958b70")
            p.line((start,22,end,22),fill="#beb59b")
            for peg in (start+5,end-5):
                p.ellipse((peg-2,22,peg+2,27),fill="#564e40")
                p.point((peg-1,22),fill="#d0c3a2")
    if number==3:
        panel.paste(ImageOps.mirror(door).resize((101,120),LANCZOS),(78,35))
        p=ImageDraw.Draw(panel)
        p.line((128,37,128,154),fill="#382e27",width=3)
        beam(panel,(62,16),(193,16),21,2)
        for x in (74,181):
            beam(panel,(x,15),(x,157),8,x)
    return indexed(panel)


def hedge(original):
    panel = Image.new("RGB",SIZE)
    sample = leaves.resize((128,165),LANCZOS)
    panel.paste(sample,(0,-5))
    panel.paste(ImageOps.mirror(sample),(128,-5))
    # Preserve the outline of each source twig and the cutout in the garden arch.
    source = original.resize(SIZE,NEAREST).convert("RGBA")
    lower = Image.new("L",(1,160))
    lower.putdata([round(max(0,(k/160)**3)*135) for k in range(160)])
    panel.paste("#2c352a",(0,0,*SIZE),lower.resize(SIZE))
    panel = indexed(panel,55)
    # The opaque hedge sheet painted a wedge of literal blue instead of a key.
    # Clip those few sky pixels so the new hedge meets the actual sky.
    r,g,b,a = source.split()
    sky = ImageChops.subtract(b,g).point(lambda k: 255 if k>50 else 0)
    panel.putalpha(ImageChops.subtract(a,sky))
    return panel


def street():
    # The reference painting follows the silhouette of the map's six-color
    # floor. Alternate it at four orientations and warp the interiors gently.
    source = Image.open(SOURCE/"moss-street.png").convert("RGB").resize((128,128),LANCZOS)
    px = np.asarray(source,dtype=float)
    y,x = np.mgrid[0:512,0:512]
    u,v = x % 128, y % 128
    at_edge = np.sin(np.pi*u/127) * np.sin(np.pi*v/127)
    i = u + np.rint(6*at_edge*np.sin(y*.047+x*.024)).astype(int)
    j = v + np.rint(7*at_edge*np.cos(x*.033-y*.021)).astype(int)
    i = np.where((x//128)%2,127-i,i).clip(0,127)
    j = np.where((y//128)%2,127-j,j).clip(0,127)
    board = px[j,i]
    red,green,blue = (board[:,:,k] for k in range(3))
    moss = ((green-red+7)/20).clip(0,1)
    luma = board @ [ .28,.51,.21 ]
    # Counters sunk into the lane have cooler exposed crowns. Keep the
    # different hues of schist, compressed earth and leaf moss visible.
    stone = .47*board + .53*luma[:,:,None] + [12,16,19]
    moss_color = board * [.85,.90,.70] + [13,15,20]
    road = stone*(1-moss[:,:,None])+moss_color*moss[:,:,None]
    # Pale lichen in the original has bright outlines. Outdoors it should sit
    # in the mortar, below the value of the pale wall stones and sunlit leaves.
    # Compress just those silver marks into subdued olive-grey.
    brightest = ((luma-79)/63).clip(0,1) * (1-moss*.75)
    softened = np.stack((.32*luma+60, .34*luma+64, .30*luma+55),axis=2)
    road += (softened-road)*brightest[:,:,None]*.88
    garden_green = .50*board + .50*luma[:,:,None] + [-4,14,-13]
    growth = .54 + .10*np.sin((x+y)*2*np.pi/128)
    garden = road*(1-growth[:,:,None]) + garden_green*growth[:,:,None]
    def finish(paint):
        return indexed(Image.fromarray(np.uint8(paint.clip(0,255))),80)
    return finish(road),finish(garden)


def planting(data):
    # Deeper moss at hedge edges and around actual tree trunk coordinates.
    scale=16
    w,h=data["width"],data["height"]
    yy,xx=np.mgrid[0:h*scale,0:w*scale]
    x,z=(xx+.5)/scale,(yy+.5)/scale
    mask=np.zeros(x.shape)
    groups={g["id"]:g["parts"] for g in data["objects"]}
    interior=(x>10)&(x<21)&(z>10)&(z<21)
    mask[interior] = .64
    for i,cell in enumerate(data["cells"]):
        cx,cz=i%w,i//w
        if cell["wall"] in (13,14):
            dx=np.maximum(0,np.abs(x-cx-.5)-.5)
            dz=np.maximum(0,np.abs(z-cz-.5)-.5)
            mask=np.maximum(mask,.79*np.clip(1-np.hypot(dx,dz)/.60,0,1))
        for part in groups.get(cell["group"],[]):
            if part["info"] not in (1,2,3,4,5): continue
            root_x = cx+part["x"]/512
            root_z = cz+1-part["y"]/512
            mask=np.maximum(mask,np.clip(1.47-np.hypot(x-root_x,z-root_z)*2.1,0,1))
    # Surface shading blends the two registered road paintings under vegetation.
    return Image.fromarray(np.uint8(255*mask.clip(0,1)))


def sky():
    painted=Image.open(SOURCE/"summer-sky.png").convert("RGB").resize((896,224),LANCZOS)
    colors=np.asarray(painted,dtype=float)
    # Keep sunlit clouds softly ivory, with cooler pale green in the lower sky.
    scale=np.linspace(0,1,painted.height)[:,None,None]
    air=(1-scale)*np.array([63,147,160])+scale*np.array([169,191,180])
    colors=.71*colors+.29*air
    blue=(colors[:,:,2]-colors[:,:,0]).clip(0,140)/140
    colors[:,:,1]+=blue*13
    colors[:,:,2]-=blue*14
    painted=Image.fromarray(np.uint8(colors.clip(0,255)))
    # Turn a late-morning scene into a continuous sky band. The mirrored half
    # preserves cloud edges and colors exactly across north, including mip levels.
    panorama=Image.new("RGB",(1792,224))
    panorama.paste(painted,(0,0))
    panorama.paste(ImageOps.mirror(painted),(896,0))
    return indexed(panorama,96)


def main():
    OUT.mkdir(exist_ok=True,parents=True)
    data=json.loads((ART/"original/map.json").read_text())
    for wall in data["walls"]:
        n=wall["id"]
        with Image.open(ART/"original"/wall["texture"]) as source:
            if n<=3: result=palisade(n)
            elif n in (13,14): result=hedge(source)
            else: result=facade(n,source)
            result.save(OUT/wall["texture"],optimize=True)
    road,garden=street()
    road.save(OUT/"street.png",optimize=True)
    garden.save(OUT/"garden-street.png",optimize=True)
    planting(data).save(OUT/"planting.png",optimize=True)
    sky().save(OUT/"summer-sky.png",optimize=True)
    tile_image=tiles.resize((144,144),LANCZOS)
    tile_image=ImageEnhance.Color(tile_image).enhance(.76)
    indexed(tile_image).save(OUT/"roof.png",optimize=True)
    chimney=ImageOps.colorize(ImageOps.grayscale(stone.resize((64,64),LANCZOS)),"#383d40","#a29986")
    indexed(chimney,36).save(OUT/"chimney.png",optimize=True)
    indexed(wood.resize((128,96),LANCZOS)).save(OUT/"bargeboard.png",optimize=True)
    indexed(leaves.resize((112,112),LANCZOS)).save(OUT/"hedge-top.png",optimize=True)
    # RenderMap3D scales the 72-row noon gradient over the top half of the view.
    # Its outdoor daytime fog covers the bottom 20-row mountain strip completely.
    original_sky = Image.new("RGB",(144,72))
    pen = ImageDraw.Draw(original_sky)
    for band in data["skyBands"]:
        y = band["y"]
        pen.rectangle((0,y,143,y+band["height"]-1),fill=band["color"])
    horizon = Image.open(ART/"original"/data["sky"]).convert("RGBA")
    original_sky.paste(horizon,(0,72-horizon.height),horizon)
    last_color=next(b["color"] for b in reversed(data["skyBands"]) if b["y"]<72-horizon.height)
    rgb=tuple(bytes.fromhex(last_color[1:]))
    gray=sum(rgb)/3
    mist=tuple(round((.75*channel+.25*gray)*.9) for channel in rgb)
    pen.rectangle((0,72-horizon.height,143,71),fill=mist)
    original_sky.save(OUT/"noon-reference.png",optimize=True)


if __name__=="__main__":
    main()
