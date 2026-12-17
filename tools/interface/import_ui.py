"""Rebuild the English conversation fixtures and small shared UI graphics."""
import argparse
import json
import shutil
from pathlib import Path

from PIL import Image

port = Path(__file__).resolve().parents[2]
source = port.parent / "Ambermoon-Remaster-Lab" / "amberdata"
dest = port / "game/art/interface"
parser = argparse.ArgumentParser()
parser.add_argument("--advanced", action="store_true")
args = parser.parse_args()
if args.advanced:
    source = port.parent / ".tools/ambermoon-advanced-content/lab"
    dest = port / "game/art/advanced/interface"
dest.mkdir(parents=True, exist_ok=True)
ui = source / "textures/ui"
shutil.copyfile(ui / "buttons_atlas.png", dest / "buttons.png")
# Original dialog layout has a complete rope bezel around its transcript.
with Image.open(ui / "layout_02.png") as original:
    original.crop((102, 0, 311, 94)).save(dest / "frame.png")

def read(name):
    return json.loads((source / "gamedata" / name).read_text(encoding="utf-8-sig"))

npcs = read("npcs.json")
portraits = dest / "portraits"
portraits.mkdir(exist_ok=True)
for portrait in {npc["portraitIndex"] for npc in npcs if npc["portraitIndex"]}:
    filename = f"portrait_{portrait:03}.png"
    shutil.copyfile(source / "textures/portraits" / filename, portraits / filename)
for name in ("dictionary.json", "npcs.json"):
    (dest / name).write_text(json.dumps(read(name), separators=(",", ":")), encoding="utf-8")
