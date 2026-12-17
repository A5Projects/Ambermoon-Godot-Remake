"""Build the English Original 1.22 world pack for the Godot port (offline)."""
from collections import Counter
from contextlib import ExitStack
from io import BytesIO
import hashlib
import json
from pathlib import Path
import sys
from zipfile import ZipFile, ZIP_DEFLATED

import numpy as np
from PIL import Image, ImageColor, ImageDraw, ImageFilter
from paint_floors import material

PORT = Path(__file__).resolve().parents[2]
GAME = PORT / "game"
SOURCE = PORT.parent / "Ambermoon-Remaster-Lab/amberdata"
RELEASE = PORT.parent / ".tools/ambermoon-world-original"
OUT = GAME / "art/world"
ADVANCED = "--advanced" in sys.argv
if ADVANCED:
    intermediate = PORT.parent / ".tools/ambermoon-advanced-content"
    SOURCE = intermediate / "lab"
    RELEASE = intermediate / "release"
    OUT = GAME / "art/advanced/world"
sys.path.insert(0, str(PORT / "tools/classic2x"))
from bake import double as epx


def load(path):
    return json.loads(path.read_bytes())


def dumps(value):
    return json.dumps(value, separators=(",", ":"), ensure_ascii=False).encode()


def digest(image):
    return hashlib.sha256(image.convert("RGBA").tobytes() + str(image.size).encode()).digest()


def known_paintings():
    pairs = {}
    for folder in (GAME / "assets/cellar", GAME / "art/town/original"):
        town = folder.name == "original"
        art = folder.parent / "redrawn" if town else folder / "redrawn"
        for src in folder.glob("*.png"):
            target = art / ("street.png" if town and src.name == "floor.png" else src.name)
            if town and src.name.startswith("object_"):
                target = folder.parent / "scenery" / src.name
                if not target.exists():
                    target = folder.parent / "people" / src.name
            if target.is_file():
                with Image.open(src) as orig:
                    pairs[digest(orig)] = target
    # The town uses horizontal strips; generic labyrinths store the same
    # native drawings vertically. Other palettes can share the same costume.
    town = GAME / "art/town"
    for entry in load(town / "original/map.json")["textures"]:
        study = town / "people" / entry["texture"]
        if not study.is_file():
            continue
        def vertical(path):
            with Image.open(path) as strip:
                frames = np.split(np.array(strip.convert("RGBA")),entry["frames"],axis=1)
            return np.concatenate(frames)
        original = vertical(town / "original" / entry["texture"])
        painted = vertical(study)
        for sheet in (SOURCE / "textures").glob(f"p*/object{entry['source']}.png"):
            with Image.open(sheet) as bank:
                native = np.array(bank.convert("RGBA"))
            if native.shape != original.shape or not np.array_equal(native[:,:,3],original[:,:,3]):
                continue
            result = painted.copy()
            if not np.array_equal(native,original):
                # Apply the source palette change to each painted shade once.
                mask = original[:,:,3] > 0
                colors, index = np.unique(original[mask,:3],axis=0,return_index=True)
                delta = native[mask,:3][index].astype(int) - colors
                shades, inverse = np.unique(painted[:,:,:3].reshape(-1,3),axis=0,return_inverse=True)
                nearest = ((shades[:,None,:].astype(int)-colors[None,:,:])**2).sum(axis=2).argmin(axis=1)
                result[:,:,:3] = np.clip(shades + delta[nearest],0,255)[inverse].reshape(painted.shape[:2]+(3,))
            pairs[digest(Image.fromarray(native))] = Image.fromarray(result)
    return pairs


def doubled(image, wrap_x=False, wrap_y=False):
    pixels = np.ascontiguousarray(image).view(np.uint32)[:, :, 0]
    return Image.fromarray(epx(pixels, wrap_x, wrap_y).view(np.uint8).reshape(
        pixels.shape[0] * 2, pixels.shape[1] * 2, 4))


def colour_study(study, size):
    reduced = study.convert("RGBa").resize(size, Image.Resampling.BOX).convert("RGBA")
    alpha = reduced.getchannel("A").point(lambda x: 255 if x >= 128 else 0)
    colors = reduced.convert("RGB").quantize(56, dither=Image.Dither.NONE).convert("RGBA")
    colors.putalpha(alpha)
    return colors


def restore(cel, twice, surface, stamp):
    """Keep clusters, cutout & landmarks. Layer in broader planes and lit edge strokes."""
    w, h = cel.size
    size = (w * 3, h * 3)
    base = twice.resize(size, Image.Resampling.NEAREST)
    rgba = np.asarray(base).copy()
    rgb = rgba[:, :, :3].astype(np.float32)
    # A sampled underpainting softens isolated Amiga dither inside colour fields.
    # Edge colour stays registered to the sharpened silhouette at output resolution.
    guide = np.asarray(cel.convert("RGB").filter(ImageFilter.MedianFilter(3)).resize(
        size, Image.Resampling.BILINEAR), dtype=np.float32)
    blend = .29 if surface else .15
    rgb = rgb * (1 - blend) + guide * blend
    luma = rgb @ np.array([.30, .58, .12], dtype=np.float32)
    relief = np.clip((luma - np.roll(luma, (1, 1), (0, 1))) * .33, -10, 14)
    # The port's hand-painted sandstone imparts the chisel texture on surfaces.
    # The stamp is periodic at both edges and imparts no colours or motifs.
    if surface:
        relief += np.tile(stamp, (1+h*3//stamp.shape[0], 1+w*3//stamp.shape[1]))[:h*3, :w*3]
    rgb += relief[:, :, None]
    rgba[:, :, :3] = np.clip(np.round(rgb / 5) * 5, 0, 255).astype(np.uint8)
    rgba[rgba[:, :, 3] == 0] = 0
    return Image.fromarray(rgba)


def dump_image(archive, key, image):
    stream = BytesIO()
    image.save(stream, format="PNG", compress_level=4)
    archive.writestr(key, stream.getvalue())


def bake_art(archive, key, tile_w, tile_h, surface, known, stamp, original=None):
    image = original or Image.open(SOURCE / key).convert("RGBA")
    w,h = image.size
    if w % tile_w or h % tile_h:
        raise ValueError(f"Bad frame grid {key}: {image.size} / {(tile_w,tile_h)}")
    dump_image(archive, "Original/" + key, image)
    custom = known.get(digest(image))
    hd = SOURCE / "hd" / key
    has_study = key.split("/")[-1].startswith("object") and hd.is_file()
    twice = Image.new("RGBA", (w*2, h*2))
    painted = None if custom or has_study else Image.new("RGBA", (w*3,h*3))
    for y in range(0,h,tile_h):
        for x in range(0,w,tile_w):
            cel = image.crop((x,y,x+tile_w,y+tile_h))
            second = doubled(cel, surface, surface and "floor" in key)
            twice.paste(second,(x*2,y*2))
            if painted is not None:
                painted.paste(restore(cel,second,surface,stamp),(x*3,y*3))
    dump_image(archive,"Classic2x/"+key,twice)
    if custom:
        painted = custom if isinstance(custom,Image.Image) else Image.open(custom).convert("RGBA")
    elif has_study:
        painted = colour_study(Image.open(hd),(w*3,h*3))
    if key.endswith("ts04_p07.png"):
        # The house study packed its own smaller atlas. Re-register its painted
        # chairs, beds, decorative tiles and walls to the complete interior bank.
        icons = {i["index"]:i for i in load(SOURCE/"tilesets/tileset_04_p07.json")["icons"]}
        study = Image.open(GAME/"art/house/redrawn_tiles.png").convert("RGBA")
        n = study.width // 16
        for icon in load(GAME/"art/house/house.json")["icons"]:
            for f in range(icon["count"]):
                a,b = icon["slot"]+f,icons[icon["id"]]["atlasSlot"]+f
                x,y = a%16*n,a//16*n
                tile = study.crop((x,y,x+n,y+n)).resize((48,48),Image.Resampling.NEAREST)
                painted.paste(tile,(b%16*48,b//16*48))
    if key.endswith("player2d_p07.png"):
        painted = Image.open(GAME/"art/house/redrawn_walker.png").convert("RGBA")
    surface_study=material(key)
    if surface_study is not None: painted=surface_study
    dump_image(archive,"Redrawn/"+key,painted)
    if surface_study is not None: return "port floor and vault studies"
    return "registered port art" if custom else "Lab object painting" if has_study else "source restoration"


def bit(bits, n):
    return (bits[n // 8] >> (n % 8)) & 1 if n >= 0 and n < len(bits)*8 else 0


def restore_advanced_english_texts(by_id):
    localization = load(Path(__file__).with_name("advanced_english_map_texts.json"))
    for map_id, missing in localization["missing"].items():
        texts = by_id[int(map_id)]["texts"]
        for index in sorted(map(int, missing)):
            if index < len(texts):
                continue
            if index != len(texts):
                raise ValueError(f"Map {map_id}: missing text before index {index}")
            texts.append(missing[str(index)])
    for map_id, untranslated in localization["untranslated"].items():
        texts = by_id[int(map_id)]["texts"]
        for key, entry in untranslated.items():
            index = int(key)
            if hashlib.sha256(texts[index].encode()).hexdigest() == entry["source_sha256"]:
                texts[index] = entry["text"]


def main():
    info = load(SOURCE / "info.json")
    assert (info["version"], info["language"]) == ("v1.33" if ADVANCED else "v1.22","English")
    maps = [load(p) for p in sorted((SOURCE/"maps").glob("map_*.json"))]
    banks = [load(p) for p in sorted((SOURCE/"labdata").glob("*.json"))]
    tilesets = [load(p) for p in sorted((SOURCE/"tilesets").glob("*.json"))]
    assert (len(maps),sum(m["type"]=="Map3D" for m in maps)) == ((479,107) if ADVANCED else (441,84))
    # Cross-check raw map ids, contents and registration against the published
    # release fixtures which this port extracted independently.
    by_id = {m["id"]:m for m in maps}
    if ADVANCED:
        restore_advanced_english_texts(by_id)
    for ref,mid in ((GAME/"art/house/house.json",258),(GAME/"assets/cellar/map.json",259),
                    (GAME/"art/town/original/map.json",263)):
        fixture, m = load(ref), by_id[mid]
        assert (fixture["width"],fixture["height"]) == (m["width"],m["height"])
        if ADVANCED:
            continue  # WorldExtract checked these grids against the v1.33 reader.
        if mid==258:
            assert fixture["back"]==m["back"] and fixture["front"]==m["front"] and fixture["entry"]==m["event"]
        else:
            assert [c["entry"] for c in fixture["cells"]] == m["event"]
            assert all((m["element"][i] == c["wall"]+100 if c["wall"] else m["kind"][i]!=2)
                       for i,c in enumerate(fixture["cells"]))

    save = load(SOURCE/"gamedata/initial_save.json")
    known = known_paintings()
    native_hedge = Image.open(GAME/"art/town/original/wall_13.png").convert("RGBA")
    stamp = Image.open(GAME/"assets/cellar/redrawn/wall_01.png").convert("L").resize((48,48))
    stamp = np.asarray(stamp,dtype=np.float32)
    stamp = np.clip((stamp-np.roll(stamp,1,1))*.13,-3,3)
    textures, custom_native, stats = {}, {}, Counter()
    atlas = []
    OUT.mkdir(exist_ok=True,parents=True)
    pack = OUT/"world.bin"
    with ExitStack() as stack:
        archive=stack.enter_context(ZipFile(pack.with_suffix(".tmp"),"w",ZIP_DEFLATED,compresslevel=3))
        shared=stack.enter_context(ZipFile(GAME/"art/world/world.bin")) if ADVANCED else None
        for m in maps:
            i = m["id"]
            assert m["width"]*m["height"]==len(m["event"])
            atlas.append(dict(Id=i,Name=m["name"],Is3D=m["type"]=="Map3D",World=m["world"],
                Environment=m["environment"],Song=m["song"],Surface="WorldSurface" in m.get("flagsText","")))
            extra=load(RELEASE/f"map-{i}.json")
            for event in m["events"]:
                if event["type"] in ("Delay","Shake"):
                    timing = extra["timing"][str(event["index"])]
                    field = "milliseconds" if event["type"] == "Delay" else "shakes"
                    event[field] = timing[field]
            if extra["sky"]:
                bands=Image.new("RGB",(4,72))
                pen=ImageDraw.Draw(bands)
                for band in extra["sky"]:
                    y=band["y"]
                    pen.rectangle((0,y,3,y+band["height"]-1),fill=band["color"])
                world={"Lyramion":0,"ForestMoon":1,"Morag":2}[m["world"]]
                height=Image.open(SOURCE/f"textures/p{m['palette']:02}/horizon{world}.png").height
                rgb=ImageColor.getrgb(next(b["color"] for b in reversed(extra["sky"]) if b["y"]<72-height))
                mist=tuple(round((.75*c+.25*sum(rgb)/3)*.9) for c in rgb)
                pen.rectangle((0,72-height,3,71),fill=mist)
                dump_image(archive,f"sky/{i}.png",bands)
            for c,actor in zip(m["characters"],extra["actors"],strict=True):
                assert c["slot"]==actor["slot"]
                c.update(hidden=actor["hidden"],useTileset=actor["tileset"],popup=actor["popup"],
                         actorId=actor["id"],x=actor["x"],y=actor["y"])
            if extra["walk"] is not None:
                m.update(walk=extra["walk"],pose=extra["pose"])
            m["ticks"]=extra["ticks"]
            m["landings"]=[dict(x=e["x"],y=e["y"],direction=e["direction"],name="") for other in maps if other["id"]!=i
                           for e in other["events"] if e["type"]=="Teleport" and e["mapId"]==i and e["x"]>0 and e["y"]>0]
            m["disabledEntries"]=[e["index"] for e in m["eventEntries"]
                if bit(bytes.fromhex(save["mapEventBits"][i-1]),e["index"]-1)]
            archive.writestr(f"maps/{i}.json",dumps(m))
        for l in banks:
            if ADVANCED and l["index"]==33 and l["palette"]==6:
                # The three airship maps encode their exterior as wall 114.
                # Its lab has no graphic or wall record. The Original grids
                # independently identify precisely these cells as map border.
                if all(w["index"]!=114 for w in l["walls"]):
                    for m in (m for m in maps if m.get("labdata")==33):
                        old=json.loads(shared.read(f"maps/{m['id']}.json"))
                        assert all((kind==2 and elt==114)==(before==3) for kind,elt,before
                                   in zip(m["kind"],m["element"],old["kind"],strict=True))
                    l["walls"].append(dict(index=114,textureIndex=0,texture=None,transparent=False,
                        blockSight=True,allowedCollisionClasses=0,automapType="None",colorIndex=0,overlays=[]))
            ceiling=RELEASE/f"ceiling-{l['index']}-{l['palette']}.png"
            if ceiling.is_file():
                key="release/"+ceiling.name
                l["ceilingTexture"]=key
                custom_native[key]=Image.open(ceiling).convert("RGBA")
            for w in l["walls"]:
                key = w["texture"]
                if not key: continue
                if w["textureIndex"]==169 and l["palette"]==5 and not w["overlays"]:
                    custom_native[key] = native_hedge
                    w["transparent"] = True
                textures[key] = (*Image.open(SOURCE/key).size,True)
            for d in l["objectDescriptions"]:
                key = d.get("texture")
                if key:
                    textures[key] = (d["frameWidth"],d["frameHeight"],False)
            for slot in ("floorTexture","ceilingTexture"):
                key = l.get(slot)
                if key:
                    size=custom_native[key].size if key in custom_native else Image.open(SOURCE/key).size
                    textures[key] = (*size,True)
            archive.writestr(f"labs/{l['index']}-{l['palette']}.json",dumps(l))
        for t in tilesets:
            textures[t["atlas"]] = (16,16,False)
            archive.writestr(f"tiles/{t['index']}-{t['palette']}.json",dumps(t))
        for p in sorted((SOURCE/"textures/sprites2d").glob("*_p*.png")):
            key=p.relative_to(SOURCE).as_posix()
            textures[key] = (16,16 if "travel" in p.name else 32,False)
            if p.name.startswith("npc2d_"):
                custom_native[key]=Image.open(RELEASE/p.name).convert("RGBA")
        for p in sorted(RELEASE.glob("travel-*.png")):
            key="release/"+p.name
            custom_native[key]=Image.open(p).convert("RGBA")
            textures[key]=(48,48,False)
        for key,(w,h,surface) in sorted(textures.items()):
            if shared and "Original/"+key in shared.NameToInfo:
                # Identical artwork keeps all three port variants, including bespoke restorations.
                image=custom_native.get(key) or Image.open(SOURCE/key)
                with Image.open(BytesIO(shared.read("Original/"+key))) as previous:
                    if digest(image)==digest(previous):
                        stats["shared artwork"]+=1
                        continue
            stats[bake_art(archive,key,w,h,surface,known,stamp,custom_native.get(key))]+=1
        for p in sorted((SOURCE/"textures").glob("p*/horizon*.png")):
            archive.writestr(p.relative_to(SOURCE).as_posix(),p.read_bytes())
        archive.writestr("initial.json",dumps({k:save[k] for k in ("globalVariablesHex","doorUnlockHex","chestUnlockHex","extChestUnlockHex")}))
        archive.writestr("npc2d.json",dumps(load(RELEASE/"npc2d.json")))
    pack.with_suffix(".tmp").replace(pack)
    (OUT/"places.json").write_bytes(dumps(atlas))
    print(f"{len(maps)} maps, {len(banks)} labyrinth/palette combinations, {len(tilesets)} tilesets, "
          f"{len(textures)} unique image sheets in each artwork mode, {stats}, {pack.stat().st_size:,} bytes")


if __name__ == "__main__":
    main()
