# Spannenberg’s trees and street objects

The original branch of the comparison uses the object descriptions, group offsets, image registrations and palette 5 sprites from map 263 in English Original 1.22. The park at (15,15) places a well and four individual tree types in one cell. The orchard south of the park alternates two species of broadleaf in the streets between the houses.

The redrawn branch builds 195 mesh instances from 24 of the 26 static object types. The thirty trees comprise fourteen broadleaf trees, seven silver-tipped spruces and nine green saplings. Each broadleaf tree has a foot, flared roots, a branching trunk and individually placed round leafy boughs. Leaf sprays curve around the boughs in world space. Spruce boughs grow in overlapping whorls. Four variations in each recipe break up the rows of trees. The human figures carved into the two statue designs use restored camera-facing sprites. Living residents have their own sprite sheets and animation.

The spiral pillars have continuous helical stone ribs. The park well has three staggered courses, bevelled coping and recessed water. The upright casks have a recessed head and separate hoops. The smaller objects include flowering bushes, grass tufts, rocks, cut posts, a stump, grave tablets and wooden crosses. Collisions use the source placement and the body of each solid object in both art modes, leaving the space under wide canopies walkable.

[Model placement](../../../game/TownProps.cs) · [Tree canopies](../../../game/TownTrees.cs) · [Street fixtures](../../../game/TownFixtures.cs) · [Mesh and material builder](../../../game/TownPropMesh.cs)

## Rebuild the artwork

Run `python -B Ambermoon-Godot-Port/tools/town/props/bake.py` from the workspace with Pillow installed. This writes the small game textures to `game/art/town/props` and registers the five carved relief paintings to the decoded originals. Godot imports the textures with mipmaps and anisotropic nearest filtering. The meshes are built from the same deterministic recipes each time the town is loaded.

The two original source paintings below were made with the built-in ImageGen tool for this port. The bake crops the quadrants, reduces the paint to game scale and maps the foliage to the town's sage, olive and spruce ink ramps. The green saplings use a compact, dark-green rendering of the mature spruce's fan structure.

[Leaf and needle paintings](bough-painting.png) · [Bark, wood, stone and leaf paintings](material-painting.png) · [Texture baker](bake.py)

<details>
<summary>ImageGen briefs</summary>

**Foliage, transparent background**

> Create a production game asset sheet for Ambermoon, the hand-painted 1990s Amiga first-person fantasy RPG. Transparent background. FOUR wholly separated objects in a strict two by two grid of equal quadrants, with lots of empty margin inside each cell. Each object entirely contained in its own quadrant, no labels. Top left a single dense broad round clump of richly overlapping spring oak leaves seen from the SIDE, ragged leafy silhouette, irregular little protruding lobes and small gaps around perimeter; fork of brown twig barely visible along its lower edge, the leaves dominate. Top right a single dense gently downward-curving spruce bough fan seen almost SIDE-ON, long tapered sprays of layered silvery green evergreen needles, older green needles underneath; grows from the upper center to wide drooping feather-shaped tips on both sides. Bottom left a clump of small pale silvery sage-green and cream wild hedge leaves with tiny ivory blossoms; rounded irregular crown, dark green at its base. Bottom right a single narrow young fir bough tipped up into the sun with tighter deep green short layered fronds. Each of the FOUR is a small portion of canopy; do not depict complete trees or trunks, pots, soil or cast shadows. Pixel art, flat earthy limited palette, intentionally chunky clustered pixels, compact luminous yellow-green & warm sage highlights on top left of lobes, deeper forest olive cores and muted umber-green shadow on the right, short crisp dense pixel strokes and 3 or 4 clear value clusters, absolutely no smooth gradients, no watercolor, no photography. Native art roughly fifty pixels wide for each object seen in old-school adventure art. 1:1 square sheet.

**Opaque materials**

> A square 2 by 2 atlas of exactly FOUR seamless game material tiles arranged edge to edge, no text, no borders or margin. For a painted pixel art medieval Amiga RPG in the world of Ambermoon. Top left medium golden-brown living oak bark, thick twisting vertical fissures, long islands of amber wood flaking away from the ochre trunk; top right close-up of overlapping bright sap green oak leaf clusters, side-facing, pale yellow-green and olive highlighted crowns, dense deep forest green underside, broad patchwork of foliage and tiny gaps between clusters; lower left old pale grey carved stone with a little greenish age in cracks with blue-grey shaded planes, smooth large limestone surface, no bricks; lower right very close view of vertical honey oak timber grain, a few handmade gouges, calm dark tracks and narrow honey streaks. All edge-to-edge flat, orthographic diffuse material textures, pale ambient daylight, only local relief. Tiny native-like hand-placed square pixel clusters with a limited warm palette, rich iconic 16-bit CRPG finish. Each quadrant would be a beautifully readable pixel-art 64x64 material. No props, no environment, no logos, no labels. Column and tree textures that can be wrapped onto simple RPG meshes.

</details>
