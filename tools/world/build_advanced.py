"""Rebuild the English Advanced world from the published Immersive 1.2.0 data."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from xml.sax.saxutils import escape

port=Path(__file__).resolve().parents[2]
workspace=port.parent
tools=workspace/".tools"
cache=tools/"ambermoon-advanced-content"
issued=workspace/"Ambermoon-immersive-ui"
lab=workspace/"Ambermoon-Remaster-Lab/AmberExport"
art=port/"game/art/advanced"
sys.path.insert(0,str(port/"tools/house"))
from extract_data import extract_english


def build():
    raw=extract_english(issued/"versions.dat",tools/"ambermoon-port-data",advanced=True)
    dotnet=tools/"dotnet/dotnet.exe"
    env={**os.environ,"DOTNET_CLI_HOME":str(tools/"dotnet-home"),
         "NUGET_PACKAGES":str(tools/"dotnet-home/.nuget/packages"),"DOTNET_ROLL_FORWARD":"Major"}
    def run(project,*args):
        subprocess.run([dotnet,"run","--project",project,"--",*args],env=env,check=True)

    # Use the Lab's existing engine-neutral export. Its CLI selects Original,
    # so compile the same exporter with a raw-directory entry point in scratch.
    adapter=cache/"exporter"
    adapter.mkdir(parents=True,exist_ok=True)
    source=(lab/"Program.cs").read_text(encoding="utf-8-sig")
    header=source[:source.index("var options = ")]
    source=source[source.index("using var repo = "):]
    source=source.replace('exporter.ExportAll(options.GetValueOrDefault("maps"), forceAudio: options.ContainsKey("force-audio"));',
                          'exporter.ExportAll(null);').replace('ExportMusic(forceAudio);','')
    (adapter/"Program.cs").write_text(header+"var rawDir=Path.GetFullPath(args[0]);\n"
        +"var outDir=Directory.CreateDirectory(args[1]).FullName;\n"+source,encoding="utf-8")
    release=lab/"bin/Release/net9.0"
    refs="Ambermoon.Common;Ambermoon.Data.Common;Ambermoon.Data.FileSystems;Ambermoon.Data.GameDataRepository;Ambermoon.Data.Legacy;SonicArranger"
    (adapter/"Export.csproj").write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net9.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup><Reference Include="{refs}">
    <HintPath>{escape(str(release))}/%(Identity).dll</HintPath>
  </Reference></ItemGroup>
</Project>''',encoding="utf-8")
    run(adapter/"Export.csproj",raw,cache/"lab")
    world=port/"tools/world/WorldExtract.csproj"
    run(world,raw,cache/"lab/maps",cache/"release")
    run(world,raw,"--transport",cache/"transport")
    run(world,raw,"--map-colours",cache/"colours")
    run(port/"tools/town/TownExport.csproj",raw,cache/"town")
    (art/"transport").mkdir(parents=True,exist_ok=True)
    for sheet in (cache/"transport").glob("vehicles-*.png"):
        shutil.copyfile(sheet,art/"transport"/sheet.name)
    for src,dst in [("transport/transport.json","transport/transport.json"),
                    ("colours/map-colours.json","interface/map-colours.json")]:
        (art/dst).parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(cache/src,art/dst)

    # TownProps draws new and scripted scenery groups through the world atlas.
    # Only groups with bespoke art use the town-specific sheet descriptors.
    town=json.loads((cache/"town/map.json").read_bytes())
    base=json.loads((port/"game/art/town/original/map.json").read_bytes())
    original_groups={g["id"] for g in base["objects"]}
    town["edition"]="Advanced 1.33 English"
    town["objects"]=[g for g in town["objects"] if g["id"] in original_groups]
    dest=art/"town/original/map.json"
    dest.parent.mkdir(parents=True,exist_ok=True)
    dest.write_text(json.dumps(town,separators=(",",":")),encoding="utf-8")
    for script in ("world/bake.py","story/import_journal.py","world/verify.py"):
        subprocess.run([sys.executable,"-B",port/"tools"/script,"--advanced"],check=True)


if __name__=="__main__":
    build()
