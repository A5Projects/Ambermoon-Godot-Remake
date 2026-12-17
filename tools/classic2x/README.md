# Classic 2× artwork

The source is the indexed PNGs decoded by this port from English **Original 1.22**, as distributed with Immersive Edition 1.2.0. Classic 2× preserves their palette entries, transparency keys and animation timing. Its 94 PNGs cover the house, cellar and Spannenberg. The town uses the published noon sky bands in both classic treatments. [Game textures](../../game/art/classic2x/) · [Close comparison of four town assets](../../comparison/classic2x/pixel-detail.png)

The baker implements the Scale2x edge rule on palette indices. Each source pixel starts as four pixels of its own colour. A corner takes the neighbouring colour when its two adjoining neighbours agree and the opposite neighbours establish an edge. This refines stair-step outlines on the traveller's cloak, tree branches and cobbles. Flat runs, isolated highlights and alternating dither retain their colours. On transparent sprites the rule treats the transparent index as a distinct value, including where another index has the same RGB colour. [Implementation](bake.py)

The baker reads cel counts from the two 3D map fixtures and separates the overhead player's 17 poses. It processes each foreground tile independently. For the overhead background, it assembles the actual 30 × 30 floor plan before scaling so diagonals can cross tile boundaries. The 3D floors wrap on both axes, and wall textures wrap around horizontal repeats. The floor's original repeat distance and the characters' world sizes come from the runtime. Godot imports the PNGs losslessly, with mipmaps on the 89 perspective textures and nearest pixel sampling in the house.

Run these commands from the workspace with Python, Pillow and NumPy installed.

```powershell
python -B Ambermoon-Godot-Port/tools/classic2x/bake.py
python -B Ambermoon-Godot-Port/tools/classic2x/bake.py --check
python -B Ambermoon-Godot-Port/comparison/classic2x/make_detail.py
```

The check regenerates each index plane in memory and compares its dimensions, pixels, palette and transparency metadata with the installed PNG. It also checks the repeat boundaries of both real floor images, preservation of one-pixel details and separation between animation cels.

To reproduce the [in-game comparison](../../comparison/classic2x/in-game.png), run the two commands below from the workspace. Each pair uses a single camera pose and animation frame. The gallery crops both screenshots at the same coordinates and displays them at their captured resolution.

```powershell
.\Ambermoon-Godot-Port\Check.ps1 pixels
python -B Ambermoon-Godot-Port/comparison/classic2x/make_views.py
```
