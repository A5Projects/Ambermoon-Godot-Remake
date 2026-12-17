"""Verify the shipped world payload independently of the live comparison checkout."""
from collections import Counter
from contextlib import ExitStack
from io import BytesIO
import json
import sys
from pathlib import Path
from zipfile import ZipFile
from PIL import Image

root=Path(__file__).resolve().parents[2]/"game/art/world"
counts=Counter()
advanced="--advanced" in sys.argv
with ExitStack() as stack:
    original=stack.enter_context(ZipFile(root/"world.bin"))
    if advanced: root=root.parents[0]/"advanced/world"
    archive=stack.enter_context(ZipFile(root/"world.bin")) if advanced else original
    files=set(original.namelist())|set(archive.namelist())
    def payload(name):
        return (archive if name in archive.NameToInfo else original).read(name)
    def read(name):
        return json.loads(payload(name))
    places=json.loads((root/"places.json").read_bytes())
    samples={name[9:] for name in files if name.startswith("Original/")}
    assert (len(samples),len(places))==((1374,479) if advanced else (1000,441))
    people=read("npc2d.json")
    columns=people["columns"]
    total_cels=0
    for bank in sorted(people["banks"],key=int):
        for graphic in people["banks"][bank]:
            assert graphic["first"]==total_cels and graphic["count"]>0
            total_cels+=graphic["count"]
    assert total_cels==(110 if advanced else 106)
    for mode in ("Original","Classic2x","Redrawn"):
        assert {n[len(mode)+1:] for n in files if n.startswith(mode+"/")}==samples
        for path in sorted(samples):
            with Image.open(BytesIO(payload(mode+"/"+path))) as image:
                image.load()
                assert image.width>0 and image.height>0
                if path.startswith("textures/sprites2d/npc2d_"):
                    cel_width=image.width//columns
                    assert image.width==cel_width*columns and image.height==((total_cels+columns-1)//columns)*2*cel_width,path
                if mode=="Classic2x":
                    with Image.open(BytesIO(payload("Original/"+path))) as native:
                        assert image.size==(native.width*2,native.height*2),path
    for place in places:
        m=read(f"maps/{place['Id']}.json")
        n=m["width"]*m["height"]
        keys=("kind","element","event") if place["Is3D"] else ("back","front","event")
        assert all(len(m[k])==n for k in keys)
        assert all(0<=idx<=len(m["eventEntries"]) for idx in m["event"])
        assert all(0<=ent["eventIndex"]<len(m["events"]) for ent in m["eventEntries"])
        for event in m["events"]:
            if event["type"] in ("Delay","Shake"):
                field="milliseconds" if event["type"]=="Delay" else "shakes"
                assert event[field]>0, (m["id"],event["index"],field)
                counts[event["type"]]+=1
        if place["Is3D"]:
            bank=read(f"labs/{m['labdata']}-{m['palette']}.json")
            walls={x["index"]:x for x in bank["walls"]}
            groups={x["index"]:x for x in bank["objects"]}
            arts={x["index"]:x for x in bank["objectDescriptions"]}
            for kind,idx in zip(m["kind"],m["element"]):
                if kind==2:
                    wall=walls[idx]
                    assert wall["texture"] in samples or (advanced and m["labdata"]==33 and idx==114 and
                        wall["texture"] is None and wall["blockSight"] and wall["allowedCollisionClasses"]==0)
                if kind==1:
                    for part in groups[idx]["parts"]:assert arts[part["description"]]["texture"] in samples
            assert bank["floorTexture"] in samples
            if bank.get("ceilingTexture"): assert bank["ceilingTexture"] in samples
            counts["3D"]+=1
        else:
            bank=read(f"tiles/{m['tileset']}-{m['palette']}.json")
            assert bank["atlas"] in samples
            icon_ids={i["index"] for i in bank["icons"]}|{0}
            assert set(m["back"]+m["front"])<=icon_ids
            for actor in m["characters"]:
                if actor["useTileset"]: continue
                assert 0<=actor["graphicIndex"]<len(people["banks"][str(m["npcGfxIndex"])]),(m["id"],actor["slot"])
                assert 0<actor["slot"]<=len(people["flags"][str(m["id"])])
            counts["overworld" if place["Surface"] else "interior"]+=1
        counts["recorded events"]+=len(m["events"])
        counts["characters"]+=len(m["characters"])
    if advanced:
        assert (counts["Delay"],counts["Shake"])==(20,2)
    print(f"PASS world pack: {dict(counts)}, {len(samples)*3} decoded art sheets; all references resolve.")
