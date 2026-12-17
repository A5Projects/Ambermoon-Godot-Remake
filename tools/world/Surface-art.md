# Old Crypt and Burnville

The Old Crypt and the Crypt of Newlake share labyrinth 7, palette 6. Burnville uses labyrinth 8, palette 5. Their Redrawn materials live in `game/art/world/surfaces`. A path there replaces the corresponding surface in the packed art when the player presses B to enter Redrawn.

The crypt masonry follows the dark joints in the original plates. Each face uses a chisel sample from one of five stones painted for Grandfather’s cellar. The wheel’s amber settings occupy the original socket positions. Burnville uses narrow courses, heavy coping stones, iron-pegged oak, ivy and glass panels fitted to its own façade drawings. The timber grain comes from the port’s Spannenberg oak study. The floors and the crypt ceiling repeat once per world tile.

After building the world pack, run `python tools/world/paint_crypt_burnville.py` from the port folder. The generator needs NumPy, Pillow and SciPy. It writes 32 lossless, mipmapped images at three times the source resolution and preserves the alpha mask of each full elevation.

The comparison contains four walkable camera positions from a GPU-rendered run. [Compare the painted surfaces with Classic](../../comparison/world/Crypt-and-Burnville.jpg)
