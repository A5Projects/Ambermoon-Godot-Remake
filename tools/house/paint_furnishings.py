"""Fit complete painted objects back to the original map-258 tile assemblies."""

import json
from collections import deque
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageOps

HERE = Path(__file__).parent
ART = HERE.parents[1] / "game/art/house"
MASTERS = HERE / "paintings/furnishings"
NEAREST = Image.Resampling.NEAREST

# Read each group as it appears in the source map. Repeated centre segments in
# the benches, banquet table and buffet can be laid out at their other lengths.
SHEETS = {
    "bedside": [
        ("cushioned_east", [[389], [390]]),
        ("bedside_table", [[975], [976]]),
        ("cushioned_west", [[387], [388]]),
    ],
    "cabinets": [
        ("bookcase", [[560, 561, 562], [563, 564, 565], [566, 567, 568]]),
        ("wardrobe", [[440, 441], [442, 443], [444, 445]]),
        ("arched_cupboard", [[912, 913], [914, 915], [916, 917]]),
        ("glazed_cupboard", [[918, 919], [920, 921], [922, 923]]),
        ("side_cabinet", [[524], [525], [526], [527]]),
        ("blue_chest", [[1015], [1016]]),
    ],
    "tables": [
        ("banquet", [[408, 409], [410, 411], [412, 413], [414, 415]]),
        ("buffet", [[375, 379, 377, 381], [376, 380, 378, 382]]),
        ("bench_horizontal", [[402, 403, 404]]),
        ("bench_vertical", [[405], [406], [407]]),
        ("green_bench", [[369], [370], [371]]),
        ("kitchen_bench", [[747, 748]]),
    ],
    "seats": [
        ("chair_north", [[397], [398]]),
        ("chair_east", [[395], [396]]),
        ("chair_west", [[393], [394]]),
        ("stool", [[972]]),
        ("round_table", [[971]]),
        ("candle_table", [[973], [974]]),
    ],
    "kitchen": [
        ("cauldron", [[716, 717, 718], [719, 720, 721], [722, 723, 724]]),
        ("casks", [[604, 605], [606, 607]]),
        ("cask", [[603]]),
        ("provisions", [[696, 697], [698, 699]]),
        ("stewpot", [[609]]),
        ("kettle", [[608]]),
    ],
    "decor": [
        ("torch", [[985], [986]]),
        ("sconces", [[987], [988]]),
        ("candles", [[977], [978]]),
        ("books_red", [[521]]),
        ("books_green", [[523]]),
        ("hanging_fish", [[735], [736]]),
        ("ewer", [[743]]),
        ("spilled_ewer", [[750]]),
        ("mirror", [[989], [990]]),
    ],
    "smallwares": [
        ("wall_chest", [[426], [427]]),
        ("small_chest", [[416]]),
        ("serving_table", [[582, 583]]),
        ("small_serving_table", [[580]]),
        ("mirror_small", [[352]]),
        ("crossed_blades", [[353]]),
        ("shield", [[355]]),
        ("brazier", [[602]]),
    ],
    "architecture": [
        ("oven", [[642, 643], [654, 655], [656, 657]]),
        ("inner_door", [[630, 631, 632], [633, 634, 635]]),
        ("front_door", [[636, 637, 638], [639, 640, 641]]),
        ("south_window", [[625, 626, 627]]),
        ("south_badge", [[628, 629]]),
        ("stairs", [[350], [351]]),
    ],
    "textiles": [
        ("sheepskin", [[704, 705], [706, 707]]),
        ("bearskin", [[708, 709, 710], [711, 74, 712], [713, 714, 715]]),
    ],
}


def icon_box(icons, icon, scale, frame=0):
    slot = icons[icon]["slot"] + min(frame, icons[icon]["count"] - 1)
    size = scale * 16
    x, y = slot % 16 * size, slot // 16 * size
    return x, y, x + size, y + size


def assembly(sheet, icons, layout, scale=1, frame=0):
    size = 16 * scale
    group = Image.new("RGBA", (len(layout[0]) * size, len(layout) * size))
    for y, row in enumerate(layout):
        for x, icon in enumerate(row):
            if icon:
                group.paste(sheet.crop(icon_box(icons, icon, scale, frame)), (x * size, y * size))
    return group


def reference_sheet(name, output):
    source = Image.open(ART / "tiles.png").convert("RGBA")
    icons = {icon["id"]: icon for icon in json.loads((ART / "house.json").read_text())["icons"]}
    entries = SHEETS[name]
    if name == "smallwares":
        # Source cel 0 resembles a blue saucer when viewed in isolation. Its
        # remaining cels reveal a bubble; boiling() paints the whole sequence.
        entries = entries + [("blue souvenir", [[1162]])]
    if name == "textiles":
        entries = [entries[0], ("bearskin", [[708, 709, 710], [711, None, 712], [713, 714, 715]])]
    cols = min(3, len(entries))
    step = 256 if name == "bedside" else 240
    reference = Image.new("RGBA", (step * cols, step * ((len(entries) + cols - 1) // cols)))
    for i, (_, layout) in enumerate(entries):
        if name == "bedside":
            with Image.open(ART / "dining.png") as study:
                obj = study.convert("RGBA").crop((i * 32, 0, i * 32 + 32, 64))
        else:
            obj = assembly(source, icons, layout)
        obj = obj.crop(obj.getbbox())
        extent = 195 if name == "bedside" else 192
        factor = min(extent / obj.width, extent / obj.height)
        obj = obj.resize((round(factor * obj.width), round(factor * obj.height)), NEAREST)
        x, y = i % cols * step + (step - obj.width) // 2, i // cols * step + (step - obj.height) // 2
        reference.alpha_composite(obj, (x, y))
    reference.save(output / f"{name}.png")


def bleed_transparency(image):
    """Supply edge colours for registration onto the old stepped silhouettes."""
    w, h = image.size
    result = image.convert("RGB")
    rgb = result.load()
    mask = image.getchannel("A").point(lambda a: 255 if a >= 96 else 0)
    filled = bytearray(mask.tobytes())
    fringe = deque()
    for y in range(h):
        for x in range(w):
            i = y * w + x
            if filled[i] and (
                (x and not filled[i - 1])
                or (x + 1 < w and not filled[i + 1])
                or (y and not filled[i - w])
                or (y + 1 < h and not filled[i + w])
            ):
                fringe.append((x, y))
    while fringe:
        x, y = fringe.popleft()
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h and not filled[ny * w + nx]:
                filled[ny * w + nx] = 255
                rgb[nx, ny] = rgb[x, y]
                fringe.append((nx, ny))
    return result


def fit_to_native(master, source):
    """Register colour art to the old contact point and preserve floor shadows."""
    mask = source.getchannel("A")
    body = Image.new("L", source.size)
    body.putdata([255 if a and (r, g, b) != (34, 17, 17) else 0 for r, g, b, a in source.getdata()])
    target = body.getbbox()
    x, y, r, b = target
    # The originals' solid dark ground shadows sit just behind the paint.
    result = Image.new("RGBA", source.size, "#382b26")
    brush = master.resize((r - x, b - y), Image.Resampling.BOX)
    colour = bleed_transparency(brush).quantize(colors=28, dither=Image.Dither.NONE).convert("RGB")
    colour.putalpha(255)
    drawn = brush.getchannel("A").point(lambda a: 255 if a >= 88 else 0)
    coverage = ImageChops.lighter(drawn, body.crop(target))
    result.paste(colour, target, coverage)
    result.putalpha(mask)
    return result


def put_group(atlas, icons, layout, painted, frame=0):
    for y, row in enumerate(layout):
        for x, icon in enumerate(row):
            if icon and frame < icons[icon]["count"]:
                box = (x * 32, y * 32, (x + 1) * 32, (y + 1) * 32)
                atlas.paste(painted.crop(box), icon_box(icons, icon, 2, frame))


def contact_shadow(painted):
    """Keep inner dark paint and let the wall or floor show at the outer edge."""
    w, h = painted.size
    alpha = painted.getchannel("A")
    material = Image.new("L", (w, h))
    material.putdata([255 if a and max(r, g, b) > 61 else 0
                      for r, g, b, a in painted.getdata()])
    rows = Image.new("L", (w, h))
    cols = Image.new("L", (w, h))
    for y in range(h):
        bounds = material.crop((0, y, w, y + 1)).getbbox()
        if bounds:
            rows.paste(255, (bounds[0], y, bounds[2], y + 1))
    for x in range(w):
        bounds = material.crop((x, 0, x + 1, h)).getbbox()
        if bounds:
            cols.paste(255, (x, bounds[1], x + 1, bounds[3]))
    body = ImageChops.darker(alpha, ImageChops.darker(rows, cols))
    # Light comes from the upper left. Confine the two-pixel shadow to the
    # original footprint, so it remains registered when furniture straddles tiles.
    cast = Image.new("L", (w, h))
    cast.paste(body, (2, 2))
    shadow = Image.new("RGBA", (w, h), (40, 35, 38, 0))
    shadow.putalpha(ImageChops.darker(alpha, cast).point(lambda value: value * 70 // 255))
    shadow.paste(painted, (0, 0), body)
    return shadow


def boiling(atlas, icons, native):
    """Two original clocks drive the expanding bubbles and wisps separately."""
    for icon in (1162, 1163):
        for f in range(icons[icon]["count"]):
            source = native.crop(icon_box(icons, icon, 1, f)).resize((32, 32), NEAREST)
            mask = source.getchannel("A")
            l, t, r, b = mask.getbbox()
            drawing = Image.new("RGBA", source.size)
            pen = ImageDraw.Draw(drawing)
            if icon == 1162:
                # The last cel is the popped ring with a droplet rising underneath.
                base = b - 4 if f >= 2 else b
                pen.ellipse((l + 1, t, r - 2, base - 1), outline="#66969a", width=2)
                pen.arc((l + 2, t + 1, r - 3, base - 2), 166, 278, fill="#c9dbce", width=2)
                if f >= 2:
                    pen.ellipse(((l + r) // 2 - 1, b - 4, (l + r) // 2 + 2, b - 1), fill="#91bfc2")
            else:
                centers = []
                for yy in range(t, b):
                    section = mask.crop((0, yy, 32, yy + 1)).getbbox()
                    if section:
                        centers.append(((section[0] + section[2]) // 2, yy))
                pen.line(centers, fill="#b1bab1", width=3)
                pen.line([(x - 1, y) for x, y in centers[len(centers) // 2 :]], fill="#e0ded1", width=2)
            atlas.paste(drawing, icon_box(icons, icon, 2, f))


def arch_stones(atlas, icons, native):
    """Hand-cut sandstone jambs. Keep the two open ends of the passage separate."""
    for side, layout in enumerate(([[666], [667]], [[668], [669]])):
        base = assembly(atlas, icons, layout, 2)
        old = assembly(native, icons, layout).resize(base.size, NEAREST)
        original = old.load()
        pixels = base.load()
        ramp = ["#5b402a", "#765234", "#926b43", "#b28451", "#c99e63", "#ddba7a", "#eccd91"]
        colors = [tuple(bytes.fromhex(c[1:])) + (255,) for c in ramp]
        for y in range(64):
            for x in range(32):
                r, g, b, a = original[x, y]
                if pixels[x, y] != original[x, y] or not a or r <= g or g - b < 34:
                    continue
                u = x if side == 0 else 31 - x
                luma = (r * 3 + g * 6 + b) // 10
                level = max(0, min(6, (luma - 42) // 26))
                joint = (y + (u // 4 if y < 27 else 0)) % 14
                if joint == 0:
                    level = max(0, level - 2)
                elif joint == 1:
                    level = min(6, level + 1)
                if (u + 7 * (y // 14)) % 21 == 4 and joint in (6, 7):
                    level = max(0, level - 1)
                pixels[x, y] = colors[level]
        put_group(atlas, icons, layout, base)


def paint_furnishings(atlas, icons, native):
    for family, entries in SHEETS.items():
        with Image.open(MASTERS / f"{family}.png") as file:
            sheet = file.convert("RGBA")
        for index, (name, layout) in enumerate(entries):
            cols = min(3, len(entries))
            x, y = index % cols * 128, index // cols * 128
            cell = sheet.crop((x, y, x + 128, y + 128))
            master = cell.crop(cell.getbbox())
            source = assembly(native, icons, layout).resize(
                (len(layout[0]) * 32, len(layout) * 32), NEAREST
            )
            current = assembly(atlas, icons, layout, 2)
            painted = fit_to_native(master, source)
            if family == "bedside":
                # The earlier dining study establishes the chair height and
                # pedestal foot relative to the facing and seating poses.
                with Image.open(ART / "dining.png") as old_study:
                    prior = old_study.convert("RGBA").crop((index * 32, 0, index * 32 + 32, 64))
                l, t, r, b = prior.getbbox()
                brush = master.resize((r - l, b - t), Image.Resampling.BOX)
                ink = brush.convert("RGB").quantize(colors=28, dither=Image.Dither.NONE).convert("RGBA")
                ink.putalpha(brush.getchannel("A").point(lambda a: 255 if a >= 110 else 0))
                painted = Image.new("RGBA", (32, 64))
                painted.paste(ink, (l, t))
            finish_colours(name, painted, source)
            if family in ("bedside", "cabinets", "seats", "tables", "kitchen", "smallwares"):
                painted = contact_shadow(painted)
            if family == "architecture":
                # The wall painter has already replaced embedded game masonry.
                # Preserve its boundary pixels around the window or door inserts.
                diff = ImageChops.difference(current.convert("RGB"), source.convert("RGB"))
                rgb = diff.split()
                keep = ImageChops.lighter(rgb[0], ImageChops.lighter(rgb[1], rgb[2])).point(
                    lambda v: 255 if v else 0
                )
                painted.paste(current, (0, 0), keep)
            put_group(atlas, icons, layout, painted)
            if name == "green_bench":
                flipped_layout = [[372], [373], [374]]
                opposite = assembly(native, icons, flipped_layout).resize((32, 96), NEAREST)
                put_group(atlas, icons, flipped_layout, contact_shadow(fit_to_native(ImageOps.mirror(master), opposite)))
            if name in ("stewpot", "kettle", "oven"):
                paint_heat(atlas, icons, layout, source, painted, native)
    boiling(atlas, icons, native)
    arch_stones(atlas, icons, native)
    # The floor tile is the left cutaway of the pantry stairs behind its rail.
    stair = atlas.crop(icon_box(icons, 350, 2))
    native_back = native.crop(icon_box(icons, 34, 1)).resize((32, 32), NEAREST)
    tones = ImageOps.colorize(ImageOps.grayscale(native_back), "#4a4034", "#cbb58e").convert("RGBA")
    tones.paste(stair.crop((0, 0, 9, 23)), (23, 0))
    atlas.paste(tones, icon_box(icons, 34, 2))


def finish_colours(name, painted, source):
    """Keep the original green textiles and warm wick highlights visible in play."""
    if name == "banquet":
        pixels = painted.load()
        fern = ((44, 58, 43), (52, 72, 48), (64, 83, 53), (79, 99, 62), (99, 111, 72))
        for y in range(22, 93):
            for x in range(12, 48):
                r, g, b, a = pixels[x, y]
                shade = max(0, min(4, ((r + 2 * g + b) // 4 - 38) // 11))
                pixels[x, y] = (*fern[shade], a)
    if name not in ("torch", "sconces", "candles"):
        return
    px = painted.load()
    native = source.load()
    for y in range(source.height):
        for x in range(source.width):
            r, g, b, a = native[x, y]
            if not a:
                continue
            if name == "candles":
                if r >= 136 and r - g >= 100 and b < 55:
                    px[x, y] = (166, 64, 43, 255) if x % 4 == 0 else (118, 43, 38, 255)
                elif g >= 140 and y < 34:
                    px[x, y] = (213, 186, 141, 255)
            elif r >= 210 and g >= 105 and b <= 110:
                # A warm flame core occupies just a few painted pixels.
                px[x, y] = (255, 220, 132, 255) if g > 149 and y % 4 != 3 else (238, 139, 56, 255)


def paint_heat(atlas, icons, layout, source, painted, native):
    # Only the small rising flame or liquid highlight changes between cels.
    # Measure that movement from the source rather than shifting the whole object.
    count = max(icons[id]["count"] for row in layout for id in row)
    for f in range(1, count):
        after = assembly(native, icons, layout, frame=f).resize(source.size, NEAREST)
        drawing = painted.copy()
        src, dst = source.load(), after.load()
        ink = drawing.load()
        for y in range(drawing.height):
            for x in range(drawing.width):
                if src[x, y] == dst[x, y]:
                    continue
                old = src[x, y]
                new = dst[x, y]
                r, g, b, _ = ink[x, y]
                if new[3] and old[3]:
                    shift = (new[0] + new[1] - old[0] - old[1]) // 3
                    ink[x, y] = (
                        max(0, min(255, r + shift)),
                        max(0, min(255, g + shift)),
                        max(0, min(255, b + shift // 2)),
                        255,
                    )
                else:
                    ink[x, y] = (max(58, new[0]), max(45, new[1]), max(37, new[2]), new[3])
        put_group(atlas, icons, layout, drawing, f)
