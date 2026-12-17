# Grandfather’s House furnishings

The built-in ImageGen tool painted nine transparent sheets from map 258’s original sprites. These sources contain the 52 object and fixture paintings used in the house atlas.

| Source | Subjects |
|---|---|
| [bedside.png](bedside.png) | Green-upholstered chairs and the candle table at Grandfather’s bedside. |
| [cabinets.png](cabinets.png) | Bookcase, wardrobe, arched cupboard, glazed cabinet and two side cabinets. |
| [tables.png](tables.png) | Long banquet table, buffet, horizontal and vertical benches, green pew and kitchen bench. |
| [seats.png](seats.png) | Three oak dining chairs, stool, round pedestal table and green candle stand. |
| [kitchen.png](kitchen.png) | Circular cooking hearth, single and grouped casks, provisions, stewpot and kettle. |
| [decor.png](decor.png) | Sconces, red candelabrum, bookshelves, hanging herb bundle, water pails and a mirror. |
| [smallwares.png](smallwares.png) | Two chests, two tables with blue crockery, arched mirror, crossed swords, shield and brazier. |
| [architecture.png](architecture.png) | Bake oven, chevron double door, front doors, two window ornaments and pantry stairs. |
| [textiles.png](textiles.png) | Small sheepskin and the large white rug that sits under a table. |

Each master contains one subject per 128 × 128 cell. The subjects were isolated on transparency, reduced to a shared palette of warm woods, stone, linen, brass and muted glazes, then registered to their in-game size. The baker resolves full silhouettes before splitting objects back into foreground tiles. It restores the double sconce’s bright wicks, the green banquet runner and the small original cooking animations at their final pixel scale. A separate drawing supplies the boiling bubbles and drifting steam. [Tile layout and painter](../../paint_furnishings.py)

Regenerate the game art from the workspace with `python -B Ambermoon-Godot-Port/tools/house/draw_surfaces.py`. The master sheets are the saved inputs for that bake.

<details>
<summary>ImageGen briefs and reference images</summary>

For the eight room-fixture sheets, the reference was a grid of the corresponding native objects in row-major order. The following common preface was followed directly by the individual brief.

> Redraw the attached native Ambermoon house sprite atlas as original low-resolution 1990s Amiga/DOS fantasy RPG pixel art for the Godot remake, keeping the SAME grid, SAME order and a transparent background. Each subject is on its own individual transparent cell, centered with generous empty space around it, equal clear gutters. No labels, grid, letters, cast ground plane, scenery or room mockup. Match the tiled game camera and poses of the original exactly. Clean bold silhouettes, flat clustered pixels, small restrained palette, a few stepped bevels and material marks, warm low-key painterly light from upper left. The result will be reduced to only about 20–90 pixels per subject, so use simple broad details, strong value grouping, and a distinct deep umber outline. Keep the look stylized and tactile like the restored Ambermoon cellar.

**cabinets**

> Three columns, two rows. Row one: low broad curved bookcase laden with jewel-colored illustrated volumes in two shelves and a carved central leaf on the curved cornice; tall closed walnut wardrobe with three recessed panels and brass hinges; green arch-topped double cupboard with vertical brass muntins. Row two: golden freestanding glazed display cabinet with pale sky-blue glass inset panels; a long narrow side-on carved wooden cabinet with turquoise glass and an angled chamfered far end as seen in the reference; a small rectangular blue and brass coffer shown narrowly side-on with a hinged lid and scrolling blue panels. Preserve each object's VIEWING ANGLE, hue, proportions, silhouette and relative heights within individual cells. Main woods medium maple, warm walnut and umber shadows; highlights are honey brass, not saturated yellow.

**tables**

> Three columns, two rows. Row one: a narrow LONG feast table viewed along its length with dark fern-green woven runner, subtle gold border and oak end skirt, exact vertical axis of input; low wide oak buffet seen from the front with a teal runner and a white-and-blue folded linen piece hanging over the front edge; long low horizontal carved oak bench. Row two: narrow long oak bench facing up the screen in the vertical direction; narrow long green-upholstered carved pew also facing straight up the screen, with a square wooden end at each end; a squat short workbench with an oak plank on dark legs. Keep the six very different proportions and orientations exactly as pictured. Slightly overhead 3/4 oblique game camera, no isometric grid diagonals.

**seats**

> Three columns, two rows. Row one: three views of the same maple chair with square leather upholstery, plain slat back, carved brass peg finials, NO armrests; first faces us, second faces east with back at LEFT, third faces west with back at RIGHT. Keep strict straight-on elevation/overhead hybrid Amiga RPG framing. Row two: small round oak stool with incised round seat and three legs; small round pedestal table with a brass rim and tripod foot; the same round table with one slim GREEN wax candle on a pale brass saucer. Clearly separate faces, seat planes and legs. Preserve placement, axes, silhouette, negative spaces between legs, exact count. Rust-brown, honey brown, cream brass, restful wood, no floating outlines.

**kitchen**

> Three columns, two rows. Row one: an enormous old STONE CIRCULAR COOKING HEARTH with a metal stockpot hung on a horizontal iron spit and orange fire beneath, plus a small earthenware vessel in front at right; group of three small coopered oak casks with dark iron hoops; ONE upright cask with a visible circular lid and horizontal hoops. Row two: cluster of baskets or bags heaped with red carrots, leafy greens and ochre beans; small low round cooking pot on banked orange embers with a dark rim and ochre stew; a tiny free-standing metal and brass cauldron over embers with pale blue ceramic visible at the top. Keep composition design, locations, proportions and original colors. Distinguish ochre wicker, reddened terracotta, ash-grey stone, gray iron and warm wood.

**decor**

> Three columns, THREE rows. Row one: one small wall sconce with an orange flame and verdigris brass base; two separate matching flames on verdigris sconces side by side; a brass triple candelabrum with three dark red wax candles. Row two: a short wooden wall shelf bearing three tightly spaced red and green leather books; another small wall shelf with one green book laid flat next to two upright books; a blue-green herb bundle hanging by a cord from a peg. Row three: a small dark teal glazed water pail with a faded brass bail; the same pail lying on its SIDE spilling a short powder-blue puddle to the RIGHT; a little rectangular mirror with beveled walnut and brass frame and silvery blue glass. Each cell contains only its designated prop, and all nine silhouettes separated by ample clear gutter.

**smallwares**

> Three columns, THREE rows. Row one: a small wall cabinet with four carved recessed panels, golden brown wood; a small ochre oak hinged chest facing the viewer within a low horizontal rectangle; broad squat wooden dining table with 2 blue-glazed table settings, two thin carved legs visible. Row two: a narrow single place-setting end table with two pieces of blue crockery; small arched freestanding mirror with a brown frame and silvery reflection; two small crossed antique decorative swords on a wall, hilt toward bottom. Row three: small round silver and brass shield with a domed ochre central boss; low crescent-shaped copper bowl of glowing embers; shallow powder-blue glazed saucer. Preserve each subject, arrangement, position, silhouette and viewing angle. Separate every subject. Individual props must be recognizable even at tiny game resolution.

**architecture**

> Three columns, two rows of partial architectural tiling sprites. Precisely reproduce the shapes and framing in the reference, especially the panel boundaries: row one left partial BUILT-IN rounded stone oven with a small fire near its foot, cream-to-brown masonry, with cut stone coping along the very top; center dark walnut double door with chevron timber and small twin round brass handles enclosed between square golden stone jambs; right front doorway with two symmetrical door leaves of grey carved oak and moss-green inset panels retaining short gray and honey masonry strips left/right. Row two: horizontal blue diamond-paned window with warm golden masonry end-posts; a small blue escutcheon inset in a horizontal window band between golden stone posts; a narrow side-on downward stair run built from warm-stained timber and some grey stone, tread nosings heading directly DOWN the canvas as in reference. NO backdrop behind objects. These are architectural TILE INSERTS, showing only the depicted sprite pieces. The cropped sides may be completely straight. Keep window elements in a horizontal rectangular strip. Preserve their original viewing angles and EXACT cropped silhouettes including left/right orientation.

**textiles**

> Two columns, ONE row. Two small fur rugs on the floor, no other subjects. Left is a small slim silver-grey sheepskin pelt with slightly tousled ends in a vertical tapering silhouette. Right is a broad flat oval WHITE BEARSKIN carpet with gently scalloped outline, slightly narrower at the upper end and a low-tufted edge. Give it a CONTINUOUS MUTED IVORY CENTER (the transparent hole in the native reference accommodates another piece of furniture in the game and should be filled with the same fur). No faces, heads, mouths or eyes. These sit on the FLOOR and are seen from overhead, with a light top left. Use warm off-white, silvery gray, cool gray shadow, select groups of angular tufts, larger calm color shapes. Keep textures understated.

The separate bedside commission used the original dining study as its first reference and the finished warm-wood chair sheet as its second.

> Use the first image as the precise design and silhouette guide for a three-object Ambermoon Amiga fantasy RPG pixel art restoration; use the second image as the art direction for the warm walnut furniture, joinery and beautiful clustered details. A clean TRANSPARENT sprite sheet with exactly THREE separated objects arranged in ONE HORIZONTAL ROW in equal cells, front-left chair, round brass-rimmed candle table, front-right chair, the same placements as the first image. Left: a matched solid oak chair seen EXACTLY from THE SIDE, taller wooden back on the left with a carved brass finial, sage/FOREST GREEN upholstered cushion, four turned timber legs. Middle: a round polished brass-rimmed octagonal oak side table with a slender turned pedestal and three curved feet, supporting a bright lit slender red wax taper in a brass saucer. Right: exact mirrored companion chair, seen from THE SIDE, tall carved back on the right, matching green cushion. Source camera: shallow top-down stage, just enough view to read the top surfaces, same angles as reference, no isometric diagonal rotation, no horizon. Classic restrained DOS RPG pixel art, low resolution target of 24×55 pixels per object, broad clean pixel clusters, CRISP blocky carved form, golden brass bevels on dark warm walnut. NO large ornate decoration on backs, keep practical furniture proportions. Light from upper left. No labels, lettering, floor, background, panel marks, connecting shadows, additional pieces or room mockup. Plenty of empty gutter on either side of every sprite. Preserve green seat upholstery vs brown wood contrast. Fully transparent isolated sprites.

</details>
