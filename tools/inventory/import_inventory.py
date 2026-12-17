"""Import the Original v1.22 English records and Amiga UI art from the local Lab export."""
import argparse
import json
import shutil
from pathlib import Path
from PIL import Image

port = Path(__file__).resolve().parents[2]
source = port.parent / "Ambermoon-Remaster-Lab" / "amberdata"
dest = port / "game/art/inventory"
parser = argparse.ArgumentParser()
parser.add_argument("--advanced", action="store_true")
args = parser.parse_args()
if args.advanced:
    source = port.parent / ".tools/ambermoon-advanced-content/lab"
    dest = port / "game/art/advanced/inventory"
dest.mkdir(parents=True, exist_ok=True)


def read(path):
    return json.loads((source / path).read_text(encoding="utf-8-sig"))


assert read("info.json")["version"] == ("v1.33" if args.advanced else "v1.22")
assert read("info.json")["language"] == "English"
items = read("gamedata/items.json")
initial = read("gamedata/initial_save.json")
hero = next(person for person in initial["partyMembers"] if person["id"] == initial["activePartySlots"][0])
places = {p["index"]: p for p in read("gamedata/places.json")}
(dest / "services.json").write_text(json.dumps({
    index: {"name": p["name"], "words": [int(p["rawHex"][i:i+4], 16) for i in range(0, 64, 4)]}
    for index, p in places.items()
}, separators=(",", ":")), encoding="utf-8")
shops = {}
food_dealers = {}
for path in sorted((source / "maps").glob("map_*.json")):
    m = read(path)
    for event in m["events"]:
        if event["type"] == "EnterPlace" and event["placeType"] == "FoodDealer":
            place = places[event["placeIndex"]]
            food_dealers[event["placeIndex"]] = dict(name=place["name"].title(), cost=place["word0"])
        if event["type"] != "EnterPlace" or event["placeType"] not in ("Merchant", "Library"):
            continue
        stock = event["merchantDataIndex"] + 1
        library = event["placeType"] == "Library"
        image = 7 if library else {"Morag": 20, "ForestMoon": 21}.get(m["world"], 9)
        shops[stock] = dict(name=places[event["placeIndex"]]["name"].title(), library=library, image=image,
                            slots=initial["merchants"][str(stock)]["slots"])

data = dict(items=items, hero=hero, shops=shops, chests=initial["chests"], foodDealers=food_dealers)
(dest / "catalog.json").write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
if args.advanced:
    shutil.copyfile(source / "textures/ui/items_atlas.png", dest / "items_atlas.png")
    raise SystemExit(0)
for name in ("items_atlas", "layout_01", "layout_02"):
    shutil.copyfile(source / "textures/ui" / (name + ".png"), dest / (name + ".png"))
for index in {2, 10, *(shop["image"] for shop in shops.values())}:
    name = f"pic80_{index:03d}.png"
    shutil.copyfile(source / "textures/event_pix" / name, dest / name)

# Original executable font. Locate the distinctive first four letters instead of
# relying on a particular Amiga hunk address. Glyphs are 5 rows of 5 high bits.
cpu = (source / ".raw/English/AM2_CPU").read_bytes()
start = cpu.index(bytes.fromhex("7088f88888f088f088f07888808078f0888888f0"))
pixels = cpu[start:start + 94 * 5]
assert all((row & 7) == 0 for row in pixels)
atlas = Image.new("RGBA", (16*6, 6*7), (255,255,255,0))
for g in range(94):
    for y, row in enumerate(pixels[g*5:g*5+5]):
        for x in range(5):
            if row & (128 >> x):
                atlas.putpixel((g%16*6+x, g//16*7+y), (255,255,255,255))
atlas.save(dest / "glyphs.png")
chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZÄÜÖß;:,.'\"!?*_()%/#-+=0123456789&"
mapped = {ord(c): i for i,c in enumerate(chars)}
mapped.update((ord(c.lower()), i) for i,c in enumerate(chars[:29]))
mapped[32] = 95  # blank cell after the last rune
lines = [
    'info face="Ambermoon" size=7 bold=0 italic=0 charset="" unicode=1 stretchH=100 smooth=0 aa=1 padding=0,0,0,0 spacing=0,0',
    'common lineHeight=7 base=5 scaleW=96 scaleH=42 pages=1 packed=0',
    'page id=0 file="glyphs.png"', f'chars count={len(mapped)}'
]
for char, g in sorted(mapped.items()):
    lines.append(f'char id={char} x={g%16*6} y={g//16*7} width=5 height=5 xoffset=0 yoffset=0 xadvance=6 page=0 chnl=15')
(dest / "ambermoon.fnt").write_text("\n".join(lines)+"\n", encoding="ascii")
print(f"{len(items)} items, {len(shops)} stores, {len(initial['chests'])} chests, {hero['name']}")
