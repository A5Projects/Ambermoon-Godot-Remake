# Original world data and Redrawn artwork

The atlas covers all **441 English Original 1.22 maps** available in Immersive Edition 1.2.0. There are 84 first-person locations, 49 overhead interiors and local maps, and 308 connected world sections. The section grids wrap at the edges of Lyramion (16 × 16), Forest Moon (6 × 6) and Morag (4 × 4). Some Lyramion sea sections have no walkable shore. Use flight to explore those sections.

The packed map records include the original 5,715 event nodes and 584 character placements. The release assemblies independently verified the foreground, background, wall, object, border and event indices in every map cell. They also supplied exact on-foot passability, swimmer transitions, sitting and sleeping poses, actor sprite flags, and 22 ceiling sheets missing from the first data export. An atlas arrival selects an original entrance with room to walk. A travel event keeps its original target coordinates and facing.

The map pack contains 1,906 event entry points. Each tile refers to an entry, and each event links to its successor or an alternative branch. Godot follows these links for the opening story, including riddles, yes/no decisions, changes to map tiles and character visibility, locks and removable treasure. Dialogue uses the original speaker, word and item IDs. Saves record changes against the source map. New chapters can reuse these handlers and add support for further event types as needed. [Playable routes and published reference checks](../../comparison/story/README.md)

## Art

Each of the 1,000 packed image sheets has native, Classic 2× and Redrawn artwork. Palette-edge scaling is applied per animation frame or tile. Upright props are camera-facing sprites with their original anchors and proportions. Ground markings lie on the ground plane. The port’s matching scenery and actor paintings are reused. Additional Lab art comes from the matching object paths under `hd/textures`.

The two overhead character banks contain 34 records and 106 cels. Each record supplies its own cel count and starting offset. The export decodes the four map palettes through the release graphics reader, and Godot uses the map character’s animation flags to select its poses. [Character graphics exporter](OverheadResidents.cs)

The Redrawn floors and vaults use this port’s own stone, earth, moss, plank and inlaid temple studies. Each repeating pattern has a physical size in map tiles. Other surfaces use source-registered restorations with broader colour planes and lit edge strokes, or registered paintings from this port. Full interior tileset 4 includes the house’s furniture studies re-registered by icon ID and animation frame.

The world pack is embedded in the Windows export. Crossing a chunk reuses decoded tilesets. Loading a first-person map warms the textures for live B comparisons. The runtime has no dependency on either Lab checkout.

## Rebuild and verify

The playable campaign uses Advanced 1.33 from the published Immersive 1.2.0 release. To rebuild the shared maps, walking and event data, scenery, NPC animation banks, transport rules and English quest data, run the first command below from the shared workspace. The script reuses the Lab exporter in a scratch directory. It verifies all 479 native map grids and decodes all three artwork variants for every world image sheet.

```powershell
python -B Ambermoon-Godot-Port/tools/world/build_advanced.py
python -B Ambermoon-Godot-Port/tools/world/build_german.py
```

The German builder reads the German Advanced entry from the same verified release and matches it to the shared campaign by record ID. It builds the map and travel names, dialogue, words, inventory, spell and monster names, quest texts, ending and native starting save. The port’s German menu and system strings live in [the German interface catalog](../../game/locale/de.json).

Run `WorldExtract <raw language files> --title-art Ambermoon-Godot-Port/game/art/title` to export the original menu panorama. The extractor reads the title graphic and palette through the published intro data reader and writes the same 320 × 200 portion seen on the original menu.

From the shared workspace, run the following against the existing English Original extraction and the read-only Lab raw export.

```powershell
$raw = '.tools/ambermoon-port-data/d5c0c68417e9cdb3f7f960febdf4b29cf386668269e563aaaa40188c28eba62a/original-1.22-english'
$env:DOTNET_CLI_HOME = (Resolve-Path .tools/dotnet-home).Path
.tools/dotnet/dotnet.exe run --project Ambermoon-Godot-Port/tools/world/WorldExtract.csproj -- $raw Ambermoon-Remaster-Lab/amberdata/maps .tools/ambermoon-world-original
python -B Ambermoon-Godot-Port/tools/world/bake.py
python -B Ambermoon-Godot-Port/tools/world/verify.py
```

The verifier decodes all 3,000 PNGs and resolves every placed wall, object, tile and event entry. The rendered `Check.ps1 world` opens all 441 locations through the gameplay controller, steps through every generic map and compares the pixels from all three artwork modes at a fixed camera in each of 38 labyrinth/palette and tileset combinations. It also uses real doorway links to the bespoke scenes, rejects an invalid landing and switches B during a forward stride in the Old Crypt. [Five in-game comparisons](../../comparison/world/world-atlas.jpg)
