# Rebuild the house and dialogue fixtures

The converter reads a local copy of Immersive Edition 1.2.0. It loads the Original 1.22 German base and English overlay, selected by their metadata in `versions.dat`. The shipped C# assemblies provide the production map, initial-save, event, graphic, NPC and palette readers. Only the artwork used by this slice is packed into the Godot project.

Run these commands from the workspace containing the release and the port.

```powershell
$release = Resolve-Path Ambermoon-immersive-ui
$raw = python Ambermoon-Godot-Port/tools/house/extract_data.py "$release/versions.dat" .tools/ambermoon-port-data
$env:DOTNET_CLI_HOME = (Resolve-Path .tools/dotnet-home).Path
.tools/dotnet/dotnet.exe run --project Ambermoon-Godot-Port/tools/house/HouseData.csproj -- "$raw" Ambermoon-Godot-Port/game/art/house
```

The extractor verifies the release data SHA-256 before writing to its digest- and edition-specific cache. A release in another directory can supply the assemblies through the MSBuild property `ReleaseDir`. The runtime uses the generated fixture and does not require the converter or release DLLs.

## Fixture

Map 258 has 30 × 30 cells. Array index `x + 30*y` selects a zero-based cell. Each map cell spans 16 × 16 native pixels. The initial save puts the hero at cell (1,14), facing east. His sprite's bottom centre is (24,240). The desktop window shows three output pixels per native pixel. The top-left camera position at spawn is (0,144).

The foreground and background arrays preserve source icon IDs. Each icon retains the source graphic index, ordered frames, first atlas slot and raw flags. `walk` is the production tile's `AllowMovement` result for foot travel. `pose` is its source tile type. The grandfather is actor 1 with tileset icon 598 at (2,13). The adjacent table at (6,15) rejects walking. The published cellar event occupies both (1,2) and (1,3), and the return lands at (2,3) facing east.

The tiles, 17 player frames and two portraits are indexed PNGs decoded from the player's English Original data. Map art uses palette 7. Portraits use the release's primary UI palette and its color key. NPC 1's English texts and production event graph provide the first conversation. Dictionary words 0 and 1 are *Hello* and *Wine*. The artworks and dialogue retain their original game provenance.

## Dining furniture study

The early `dining.png` study establishes the scale and seating positions for the final bedside group. The script `draw_furniture.py` draws a brass-rimmed oak pedestal table, red taper and paired green-cushioned chairs from polygons and hand-placed highlights. It uses eleven colors from palette 7, with transparent gaps around the feet and stays. Run `python Ambermoon-Godot-Port/tools/house/draw_furniture.py` with Pillow to regenerate it.

The sheet spans 96 × 64 painted pixels. Each panel replaces one 16 × 16 native tile with 32 × 32 painted pixels. From west to east, the upper panels correspond to source tileset icons 389, 975 and 387. The lower panels correspond to 390, 976 and 388. Other instances of those exact chair icons in the dining hall share the drawing. The upper and lower halves retain their original foreground order and chair seating flags. Press **B** during exploration to see the original sprites.

## House floors and walls

Run `python -B Ambermoon-Godot-Port/tools/house/draw_surfaces.py` from the workspace with Pillow installed. It reads the exported house map and native tiles and writes `game/art/house/redrawn_ground.png` and `redrawn_tiles.png`.

The floor plan uses honey oak in the bedroom, blue slate in the hall, pale flags, olive kitchen stones, pantry cobbles and darker parquet. The painter lays out boards and staggered stone courses in map coordinates so their seams continue across tile boundaries. Grain, saw marks, small pegs, facets and worn edges follow each piece. Wall faces, scored friezes and the pale partition tops are drawn on the same grid. Original outlines register apertures and foreground ornaments to their room.

The four quadrants of `paintings/materials.png` are an original ImageGen painting made for this pass. Its brief called for honey-colored walnut with grain and knots, deep blue-gray split slate, mossy olive stone and golden sandstone, all under upper-left light with grouped pixel marks. The painter samples this sheet through limited material palettes and fits each patch to the shape of an individual board or stone. The hearth and carpet painters fit their paintings and animation frames to the same enlarged atlas before the floor plan is assembled. [Fireplace and rug sources](paintings/README.md)

The ground image spans 960 × 960 painted pixels for the house’s 30 × 30 tiles. Foreground frames occupy 32 × 32 pixels apiece in the enlarged atlas. The game draws both at their original world size and switches the base and foreground artwork together when **B** is pressed.

## Furnishings and decoration

The same house bake now calls `paint_furnishings.py` to fit 52 painted objects and architectural fixtures to the foreground tiles, including the green-upholstered bedside chairs and candle table. The banquet runner and buffet repeat across their original centre sections. The two fur rugs follow their original shapes. The kitchen fire, boiling stock and steam retain their frame counts and timing in the normal tile renderer. [Furniture paintings and ImageGen briefs](paintings/furnishings/README.md)

## Characters and portraits

Run `draw_characters.py` to bake the redrawn player sheet and `paint_portraits.py` to bake the faces used in the header and dialogue. The surface baker places the empty bed, quilt and Grandfather in their original atlas slots. The redrawn sleeping player overlays the pillow while the frame and footboard stay on the map. [Character paintings and poses](paintings/characters/README.md) · [Portrait paintings](paintings/portraits/README.md)
