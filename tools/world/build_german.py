"""Build the German text resources alongside the shared Advanced 1.33 campaign."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from zipfile import ZipFile

port = Path(__file__).resolve().parents[2]
tools = port.parent / ".tools"
release = tools / "releases/immersive-v1.2.0/Ambermoon-ImmersiveEdition-1.2.0-Windows-x64"
advanced = port / "game/art/advanced"
destination = advanced / "german"
scratch = tools / "ambermoon-advanced-content/german-localization"
sys.path.insert(0, str(port / "tools/house"))
from extract_data import extract_language


def read(path):
    return json.loads(path.read_bytes())


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":")) + "\n", encoding="utf-8")


def build():
    raw = extract_language(release / "versions.dat", tools / "ambermoon-port-data", True, "German")
    env = {**os.environ, "DOTNET_ROOT": str(tools / "dotnet"), "DOTNET_CLI_HOME": str(tools / "dotnet-home"),
           "NUGET_PACKAGES": str(tools / "dotnet-home/.nuget/packages")}
    project = port / "tools/world/WorldExtract.csproj"
    scratch.mkdir(parents=True, exist_ok=True)
    for mode in ("--language-texts", "--save-template"):
        subprocess.run([tools / "dotnet/dotnet.exe", "run", "--project", project,
                        f"-p:ReleaseDir={release}", "--", raw, mode, scratch], env=env, check=True)
    native = read(scratch / "strings.json")
    maps = native["Maps"]
    places = read(advanced / "world/places.json")
    assert set(maps) == {str(p["Id"]) for p in places}
    shops = {}
    with ZipFile(advanced / "world/world.bin") as archive:
        for place in sorted(places, key=lambda p: p["Id"]):
            key = str(place["Id"])
            base = json.loads(archive.read(f"maps/{key}.json"))
            assert [(p["X"],p["Y"],p["Direction"]) for p in maps[key]["GotoPoints"]] == [
                (p["x"],p["y"],p["direction"]) for p in base.get("gotoPoints", [])]
            for event in base["events"]:
                if event["type"] == "EnterPlace" and event["placeType"] in ("Merchant", "Library"):
                    shops[str(event["merchantDataIndex"] + 1)] = str(event["placeIndex"])
    write(destination / "world/map-texts.json", maps)

    def dialogue(path, table):
        people = read(advanced / path)
        assert {str(n["id"]) for n in people} == set(native[table])
        for person in people:
            local = native[table][str(person["id"])]
            person.update(name=local["Name"], texts=local["Texts"])
        write(destination / path, people)

    dialogue("interface/npcs.json", "Npcs")
    dialogue("party/companions.json", "Party")
    write(destination / "interface/dictionary.json", native["Dictionary"])

    services = read(advanced / "inventory/services.json")
    for key, entry in services.items():
        entry["name"] = native["Places"][key]
    write(destination / "inventory/services.json", services)
    catalog = read(advanced / "inventory/catalog.json")
    for item in catalog["items"]:
        local = native["Items"][str(item["id"])]
        item.update(name=local["Name"], readText=local["ReadText"] or None)
    for group, keys in (("shops", shops), ("foodDealers", {k:k for k in catalog["foodDealers"]})):
        for key, entry in catalog[group].items():
            entry["name"] = native["Places"][keys[key]]
    catalog["hero"]["name"] = native["Party"][str(catalog["hero"]["id"])]["Name"]
    write(destination / "inventory/catalog.json", catalog)

    roster = read(advanced / "combat/roster.json")
    for group, table in (("monsters", "Monsters"), ("spells", "Spells"), ("party", "Party")):
        for entry in roster[group]:
            label = native[table][str(entry["id"])]
            entry["name"] = label["Name"] if group == "party" else label
    write(destination / "combat/roster.json", roster)
    for path in ("save/original-save.bin", "combat/epilogue.bin"):
        target = destination / path
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(scratch / target.name, target)

    journal = {}
    for edition in ([], ["--advanced"]):
        output = scratch / ("journal-advanced.json" if edition else "journal-original.json")
        subprocess.run([sys.executable, "-B", port / "tools/story/import_journal.py",
                        *edition, "--german", str(output)], check=True)
        journal.update(read(output))
    write(destination / "journal.json", journal)
    print(f"German Advanced: {len(maps)} maps, {len(native['Npcs'])} NPCs, {len(native['Party'])} party records")


if __name__ == "__main__":
    build()
