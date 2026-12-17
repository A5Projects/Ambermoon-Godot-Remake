"""Reassemble the house rugs before splitting them back into their source tiles."""
import json
from pathlib import Path

from PIL import Image, ImageDraw


HERE = Path(__file__).parent
HOUSE = HERE.parents[1] / "game/art/house"
CELL = 32


def rosette(warm):
    """Four loom-symmetric palmettes with a shared diamond at their centre."""
    linen, fleck, leaf, shade, main, light, petal, gold = (
        ("#8b844b", "#9d9458", "#5d693d", "#424b32", "#647848", "#99a163", "#bc963d", "#d4b264")
        if warm else
        ("#b1a68b", "#c5b99b", "#718060", "#263f46", "#376d72", "#749593", "#9aab89", "#c8aa60")
    )
    tile = Image.new("RGBA", (CELL, CELL), linen)
    draw = ImageDraw.Draw(tile)
    for rotation in range(4):
        def turn(x, y):
            for _ in range(rotation):
                x, y = 31 - y, x
            return x, y

        def shape(points, color):
            draw.polygon([turn(x,y) for x,y in points], fill=color)

        shape([(0,0),(6,0),(4,2),(4,4),(2,4),(0,6)], leaf)
        shape([(0,0),(4,0),(3,2),(0,3)], gold)
        shape([(7,2),(9,2),(6,5),(5,5)], fleck)
        shape([(9,7),(11,6),(12,4),(15,2),(16,1),(18,4),(20,5),
               (21,7),(23,8),(20,13),(17,16),(14,16),(10,12)], shade)
        shape([(11,8),(14,5),(16,3),(18,6),(21,8),(20,10),(17,13),(14,13)], main)
        shape([(12,8),(14,7),(15,5),(16,5),(15,8),(12,10)], light)
        shape([(14,10),(16,6),(18,9),(16,12)], petal)
        shape([(15,8),(16,7),(16,10),(15,11)], gold)
    draw.polygon([(15,12),(19,15),(16,19),(12,16)], fill=shade)
    draw.polygon([(15,14),(17,15),(16,17),(14,16)], fill=gold)
    return tile


def border(tile, tile_index, warm):
    """A two-thread selvedge follows the old hem, including its corner masks."""
    mask = tile.getchannel("A")
    left, top, right, bottom = mask.getbbox()
    x_edge, y_edge = [(-1,-1),(0,-1),(1,-1),(-1,0),(1,0),(-1,1),(0,1),(1,1)][tile_index]
    ink, wool, gold, pale = (("#4c4a31","#9f8644","#c7a355","#dfc883") if warm
                             else ("#405e55","#68867a","#b1a377","#c6cec0"))
    painted = Image.new("RGBA",tile.size,wool)
    embroidery = {color: (*bytes.fromhex(color[1:]), 255) for color in (ink, wool, gold, pale)}
    pixels = painted.load()
    for y in range(top,bottom):
        for x in range(left,right):
            dx = x-left if x_edge < 0 else right-1-x
            dy = y-top if y_edge < 0 else bottom-1-y
            d = min(dx if x_edge else CELL, dy if y_edge else CELL)
            along = x if not x_edge or (y_edge and dy < dx) else y
            embroidered = abs(along % 12 - 6) // 2
            if d in (0,1): color = ink
            elif d == 2: color = gold
            elif d == 4 + embroidered: color = pale
            elif d == 6 + embroidered: color = ink
            else: color = wool
            pixels[x,y] = embroidery[color]
    painted.putalpha(mask)
    return painted


def warp_rug(master, size, corners):
    """Map one unbroken drawing across the diagonally placed floor and overlay tiles."""
    (x,y), (ex,ey), (sx,sy) = [(2*a,2*b) for a,b in corners]
    ux,uy = ex-x,ey-y
    vx,vy = sx-x,sy-y
    det = ux*vy-uy*vx
    a,b = master.width*vy/det, -master.width*vx/det
    d,e = -master.height*uy/det, master.height*ux/det
    return master.convert("RGBA").transform(size,Image.Transform.AFFINE,
        (a,b,-a*x-b*y,d,e,-d*x-e*y),Image.Resampling.NEAREST,fillcolor=(0,0,0,0))


def paint_carpets(atlas, icons):
    cols = atlas.width // CELL

    def region(icon):
        slot = icons[icon]["slot"]
        x,y = (slot%cols)*CELL,(slot//cols)*CELL
        return (x,y,x+CELL,y+CELL)

    for center, first_hem, warm in [(132,858,False),(134,866,True)]:
        atlas.paste(rosette(warm),region(center))
        for part in range(8):
            pos = region(first_hem+part)
            atlas.paste(border(atlas.crop(pos),part,warm),pos)

    data = json.loads((HOUSE/"house.json").read_text())
    with Image.open(HERE/"paintings/woven-rug.png") as source:
        teal = source.convert("RGB")
    # The second source rug uses olive and undyed linen for the cooler threads.
    dyes = {"254f50":"545344","376964":"68684f","47847b":"8d8872",
            "699784":"b1ab98","164343":"423e37","94ab8e":"c1bba6"}
    colors = {tuple(bytes.fromhex(a)):tuple(bytes.fromhex(b)) for a,b in dyes.items()}
    olive = teal.copy()
    threads = olive.load()
    for y in range(olive.height):
        for x in range(olive.width):
            thread = threads[x, y]
            threads[x, y] = colors.get(thread, thread)
    carpets = [
        (teal,12,14,6,5,range(115,123),range(841,858),((24.1,1.3),(91.0,26.6),(4.4,52.7))),
        (olive,20,11,5,6,range(135,143),range(874,891),((53.3,4.7),(78.4,70.7),(2.2,24.3))),
    ]
    for master, x0, y0, width, height, backs, fronts, corners in carpets:
        assembly = warp_rug(master,(width*CELL,height*CELL),corners)
        for y in range(height):
            for x in range(width):
                cell = (y+y0)*data["width"] + x+x0
                back, front = data["back"][cell], data["front"][cell]
                icon = back if back in backs else front if front in fronts else 0
                if not icon:
                    continue
                target = region(icon)
                tile = atlas.crop(target)
                patch = assembly.crop((x*CELL,y*CELL,(x+1)*CELL,(y+1)*CELL))
                mask = tile.getchannel("A")
                # The drop shadow extends outside the woven rectangle on one side.
                tile.alpha_composite(patch)
                tile.putalpha(mask)
                atlas.paste(tile,target)
