# Spannenberg from the English release

The town fixture uses map 263, lab 3 and palette 5 from English Original 1.22 in Immersive Edition 1.2.0. The converter reads the same verified release data as the house converter. It uses the release readers to compose wall overlays, load object animation strips, resolve character visibility in the initial save and evaluate the noon sky. Each map cell retains its wall, object group and event ID. The original Lyramion horizon is 144 × 20 pixels, drawn over the source daytime gradient. The world-map teleport places the party at (15, 28), facing north. [House extraction](../house/README.md)

From the workspace, after obtaining the English extraction in `$raw`, run

```powershell
$env:DOTNET_CLI_HOME = (Resolve-Path .tools/dotnet-home).Path
.tools/dotnet/dotnet.exe run --project Ambermoon-Godot-Port/tools/town/TownExport.csproj -- "$raw" Ambermoon-Godot-Port/game/art/town/original
python Ambermoon-Godot-Port/tools/town/paint_people.py
python Ambermoon-Godot-Port/tools/town/paint_scenery.py
```

The solid park hedge uses the outdoor lab's sky palette index 9 around its leaves. The converter keeps the 128 × 80 source indices and marks those 323 crown texels transparent in the indexed PNG. Its two black index-0 flecks stay opaque. The hedge arch uses the release reader's existing index-0 mask for its foliage and opening. Both native and enlarged versions expose the live sky through these cutouts.

The classic foliage sampler clamps the edges of each hedge texture so the opaque bottom row cannot bleed into the leaves at the top. Run `Check.ps1 hedge` to check the corner against the actual sky and the southern opening against the park behind it in both classic modes.

## Recreated scenery sprites

The 198 stationary objects on map 263 use 26 drawings. The Redrawn town displays these as upright camera-facing sprites by default. **V** switches to the earlier modeled scenery on the same street. Placement, collision, elevation and world dimensions come from the map in either presentation. [Runtime](../../game/TownProps.cs) · [Sprite PNGs](../../game/art/town/scenery/)

The paintings come from the local Ambermoon-Remaster-Lab restoration of lab 3, palette 5. Its artist registered sixfold drawings of the two broadleaf trees, two conifers, five shrubs, barrel, well, column and statue to the original canvases, and restored the smaller rocks, markers and carvings from their original shapes. The port matches by the `source` number on each populated map texture. For example, the well is texture 18 in town and drawing 125 in the Lab. [Lab restoration](../../../Ambermoon-Remaster-Lab/tools/restore_spannenberg.py) · [Lab object artwork](../../../Ambermoon-Remaster-Lab/amberdata/hd/textures/p05/)

The scenery bake averages each two-by-two block of painted pixels into one texel, retains 48 representative colours per drawing and gives leaf edges and outlines a sharp alpha mask. Each sprite is three times the width and height of its original canvas. Lossless mipmaps handle the distant avenue, and nearer leaves are drawn with nearest-pixel sampling. The bake reads the drawings from the Lab and writes only the port’s scenery directory. [Baker](paint_scenery.py)

## Street characters

Map 263 has twelve character records. A fresh game enables six townspeople and four bandits. Otram and Sandire are named conversation partners. Four townspeople refer directly to map text and their artwork depicts an elderly man, a blond youth, a former outlaw and an elderly man with a walking stick. Bandits use the same cloaked figure as the former outlaw. The two inactive monster entries stay hidden. The original records all specify random movement from a single starting tile.

The study gives each actor a repeatable day of wandering, respecting the original collision-class flags and occupied cells. The clock uses eight seconds per five-minute game slot and two seconds to walk one tile. It keeps people on their original tiles at the start of the visit. The study treats bandits as ambient characters. Each figure is one upright, camera-facing sprite. A walking figure cycles through the original three-cel sequence and settles on the middle cel at rest. Changing artwork retains the same frame and feet. [Runtime](../../game/TownPeople.cs)

The four new masters follow the original lineup, proportion, costume, palette and three walking poses. `paint_people.py` registers the torso, arm swing, soles and robe hem to the source cels, and bakes twelve frames at twice the source width and height. The engine displays those pixels at the original mapped world size. The source masters are ready to rebake with Python, Pillow and NumPy. [Painted character masters and brief](paintings/people/README.md)
