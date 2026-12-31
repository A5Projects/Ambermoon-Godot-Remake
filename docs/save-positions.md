# Restoring 3D positions from Ambermoon.net

## Issue found after v0.4.0

The five native Advanced 1.33 files store tile coordinates and facing. Godot also writes precise positions to `Godot-journey.json`. When another game changes the native files, Godot ignores the stale companion file and reconstructs the position from the tile center.

On map 276 (Haus – Keller), native tile (12, 14) becomes (11.5, 13.5) in Godot. A prop blocks that point, although the party can stand beside it on the same tile. The original native files and a copy rewritten by Ambermoon.net both reproduced the failure. The upstream save format did not change.

## Local fix

During 3D load, keep a valid center or an exact off-center position. For a blocked center, sample the same tile on a 1/64-tile grid and use the nearest valid sample. The usual collision, door and lock checks still apply. If no sample fits, reject the load without moving to another tile. Very narrow gaps between samples can still be missed.

This affects the world explorer, Spannenberg and the starting cellar. It leaves 2D movement, normal map transitions and the native file layout unchanged.

## Regression check

Run `./Build.ps1` and then `./Check.ps1 -Mode advanced-native -FromProject -Headless`. The built-in fixture checks the obstructed cellar, repeated loading, exact positions and a solid tile. To exercise a real save, add `-NativeSlot` with a copy of the slot folder. The test reads the native files directly and checks that saving again preserves the tile.
