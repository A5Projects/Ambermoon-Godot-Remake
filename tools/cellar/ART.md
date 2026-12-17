# Grandfather’s cellar artwork

The studies in this directory are local source paintings for the switchable art in map 259. They use the composed Original 1.22 English wall sheets as composition references. The approach follows the stone relief and material treatment in Albion’s Kenget floor comparison. The color grade, texture dimensions and event decorations are specific to Ambermoon.

The object pass covers all 32 cellar props. The restored columns, barrels, well, ladder and chest have camera-facing cutouts alongside the existing pottery, provisions, mineral formations and floor debris. [Object paintings, assignments and rebuild notes](studies/objects/README.md)

The room ceiling has a separate 512 × 512 oak texture spanning four cells in each direction. Its eight staggered plank courses carry long grain across the hardware repeat, with two small knots and a few pegged joints in the full 16-cell area. It uses 128 texels per cell and the original plane uses its normal one-cell repeat. The earlier 128 × 128 oak remains available for the props. The surface baker regenerates both textures. [Ceiling painting](studies/ceiling-grain.png) · [Plank layout](paint_ceiling.py) · [Finished room ceiling](../../game/assets/cellar/redrawn/ceiling_room.png)

## Surface studies

The built-in ImageGen tool produced the following paintings using the native tile as the edit reference. The second wall and grate also used the first finished stone study as a color and style reference. These were the painting briefs.

| Study | Painting brief |
|---|---|
| Wall 01 | Preserve five staggered limestone courses, their ochre mineral streaks and dark mortar. Paint cool, chipped planes with sparse highlights and a few moss-filled crevices. |
| Wall 02 | Match wall 01’s stone facets. Follow the second source tile’s different joints and long ochre calcite tips. |
| Wall 03 | Paint a barred oak door into its original wall footprint. Retain the three dark slots, timber frame and small iron fittings. |
| Wall 04 | Paint the two low vents and hand-forged iron ribs into the original calcite wall. Keep the dark space behind each bar. |
| Wall 12 | Paint six ascending stone steps leading into the black stairwell. Keep the centered vanishing point, broad bottom step and worn nosings. |
| Stone head | Recut the smiling oval relief with closed eyes, arched brows, strong nose and an upturned mouth. Use warm limestone facets and preserve the original expression. |
| Floor | Repaint the four square cellar flags with worn corners, a few gouges and shallow angular cracks. Use earthy red clay, umber mortar and crisp broad value changes. |
| Ceiling | Paint two honey-oak planks with long horizontal grain and one elongated knot. Keep the shapes simple enough to read overhead while walking. |

The source paintings are stored at the target drawing resolution. Each wall uses 256 × 160 pixels. The two planar textures use 128 × 128. The baker maps the images into a shared set of muted stone, warm clay, oak and metal colors, with no diffusion dithering.

## Rebuild

Run `python Ambermoon-Godot-Port/tools/cellar/paint_surfaces.py` from the workspace with Pillow installed. Output goes to `game/assets/cellar/redrawn/`. The project includes these finished game textures.

The floor and ceiling use wrapping edge bands and the native world-space repetition. The switch is drawn from bronze and iron facets. The plaque recuts the original rune strokes, and the moon face is fitted to the native event overlay. Their surrounding wall pixels match their undecorated painted wall. The two web materials use the original alpha at double resolution with a new silk highlight and shadow ramp. Texture imports generate mipmaps for distant surfaces.

The runtime creates one set of room geometry and retains the two textures for each material. The B toggle changes the albedo of these materials together. The original source PNGs also remain the input for the data exporter and classic display mode.

## Cellar furnishings

The redrawn room opens with painted sprites. Press **V** to compare the nine structural fitting types with their dimensional models at the same camera. The two modeled stone pier variants use four painted masonry faces with chipped corners. Four coopered casks have individual staves, hoops and recessed heads, including the open cask and the horizontal cask on a trestle. The remaining models are the low stone well, ladder and metal-bound chest. Their light stays fixed in the room as you circle them. Both treatments share the original collision footprints. Press **B** to see the selected classic artwork.

The models share the redrawn oak and masonry paintings. Run `python -B Ambermoon-Godot-Port/tools/cellar/paint_prop_hardware.py` from the workspace to reproduce the fitted cask heads, hammered-metal swatch and stamped chest panel. [Model construction](../../game/CellarProps.cs) · [Hardware painter](paint_prop_hardware.py)

<details>
<summary>Exact ImageGen prompts and art sources</summary>

**Long oak grain for the room ceiling** used the small redrawn ceiling texture as a color reference in the built-in ImageGen tool with an opaque background. The baker cuts the new painting into planks, reduces the wood contrast and draws the joints and knots.

> A single very quiet, full-bleed orthographic OAK PLANK MATERIAL painting, about 3:1 landscape. Use the reference image ONLY as the brown oak color family of the old Amiga cellar. Create an entirely NEW flat square-cut face of one very long aged quarter-sawn oak board. Completely fill the canvas with its wood; grain travels horizontally all the way across. Use soft aged tobacco brown, chestnut, toasted umber and a small touch of muted honey, approximate mid color #775535. Deliberately calm, low-contrast, long straight-to-gently-waving sparse grain with shallow cuts from a plane, the occasional short broken darker ray and a few very subtle lighter medullary flecks. Most of the material is still matte wood. 1990s fantasy game pixel texture, broad intentional clusters at about 300 by 80 pixels. No knots or eyes, concentric rings, cathedral grain, whirlpools, dramatic tiger stripes, high-contrast bright streaks, tiled rows, joints, nailheads, beveled edges, border, vignette, printed text, shadows, props or perspective. This will be cut into long structural ceiling planks several meters above the player; a handful of rare knots and joints will be added to our final atlas independently.

The eight studies below each used a separate built-in ImageGen edit with `transparent_background=false`. Their named input PNGs are the native files in `game/assets/cellar/`. Wall 02 and Wall 04 used the generated Wall 01 before its game-palette conversion as the second reference.

**Wall 01** used `wall_01.png`.

> Edit the supplied 128×80 Amiga cellar masonry tile into a closely registered, hand-painted low-resolution fantasy RPG pixel art texture. Orthographic flat albedo, full bleed 8:5 landscape single game texture. Preserve closely the same positions and number of the FIVE horizontal stone courses, staggered blocks, and dark ochre root streaks descending from the upper edges and side seams, with gray-olive lithic stones. The middle must have plenty of unobstructed cooler stone. Preserve large distinctive stone outlines; make hand-chiselled worn facets, hooked chisel nicks, dry moss crevices and ochre mineral deposits readable, as in an accomplished early 90s painted tile restoration. Use colored pixel clusters, 3-4 broad value steps for each stone face, small sparse glints under upper left light, a restrained earthy palette of warm mushroom gray, toasted-brown grout and subtle sage, no noisy dithering, no excessive gradients, no line outlines around everything. Similar overall brightness and warmth to the reference. Wrap-ready edges for a repeating wall. Render at a virtual pixel grid of roughly 160x100, crisp block pixel edges. No perspective, ceiling, floor, frame, text, illustration border, ornaments, doors, lettering, objects or vignette.

**Wall 02** used `wall_02.png` and the Wall 01 painting.

> The FIRST image is the target to redraw and encodes the exact composition; the SECOND is the style and palette reference (another just-restored tile in this same wall family). Repaint the FIRST full-bleed wall material in the SECOND image's restrained hand-crafted quality: classic fantasy RPG low-res pixel art, broad gray-olive chipped limestone facets, quiet cracked edges, rich dark brown mortar and aged warm amber calcite fingers. Carefully maintain composition of FIRST image, its five courses, positions of joints and all special features. Keep the source's prominent ochre stalactites with long vertical tips on the right half and thin ones at left, and original arrangement of stones. Tile edges connect to same course heights as second. Crisp purposefully clustered pixels at virtual 192×120, no dithering or gradients. One orthographic flat albedo texture (8:5 aspect), no frame, lettering, floor, ceiling, new decor.

**Wall 03** used `wall_03.png`.

> Use the supplied image as the precise edit target for a fantasy RPG art restoration. Repaint a dungeon doorway and the surrounding cellar stone wall from the edit target. Match its layout closely: the waist-high BARRED vertical oak door occupies x≈27%–76%, y≈24%–99% and reaches the bottom edge. Includes a solid wooden header, thick jambs, a port with exactly THREE dark slits between bars, aged oak paneling, tiny dull iron rivets and hinges. Behind it are exactly five staggered courses of warm grey fieldstone in walnut-brown recessed mortar, some rusty mineral stalactites at the outer edges. Preserve its shape; it should feel like a handmade cellar gate below a grandfather's house. Pixel-art handcraft, crisp warm-edged wood facets, gray weathered stone; the door should be lighter than slits and credible. No doorknob, torches, light sources, letters or arch. Orthographic full-bleed flat 8:5 texture, approximate virtual 192×120 pixels and no vignette. No text, graphics UI or labels. A single flat game texture.

**Wall 04** used `wall_04.png` and the Wall 01 painting.

> The FIRST image is the target to redraw and encodes the exact composition; the SECOND is the style and palette reference (another just-restored tile in this same wall family). Repaint the FIRST full-bleed wall material in the SECOND image's restrained hand-crafted quality: classic fantasy RPG low-res pixel art, broad gray-olive chipped limestone facets, quiet cracked edges, rich dark brown mortar and aged warm amber calcite fingers. Carefully maintain composition of FIRST image, its five courses, positions of joints and all special features. Keep the two original DARK iron-barred vent openings at the base of the wall, reaching up from the bottom. Keep the dripping ochre calcite that partly overlies them, register all openings to their place. Make hand-forged iron ribs and their deep reveals visible. Tile edges connect to same course heights as second. Crisp purposefully clustered pixels at virtual 192×120, no dithering or gradients. One orthographic flat albedo texture (8:5 aspect), no frame, lettering, floor, ceiling, new decor.

**Wall 12** used `wall_12.png`.

> Use the supplied image as the precise edit target for a fantasy RPG art restoration. This pixel art asset is an illusion of an ascending staircase painted directly into a 2D dungeon wall texture, viewed head-on, the functional cellar exit. Repaint exactly this framing. Steep flight of six wide taupe limestone steps climbing into a pitch-black rectangular opening at the top-center, cobbled walls and ochre mineral deposits recede toward that vanishing point on both sides. Dark warm palette, edge highlights on worn nosings. Precise symmetric central one-point perspective, same rise, full width bottom step, no threshold surround border, no arch over the opening, no light outside, no props. Make stone chiseling and weathered corners more readable with crisp pixel clusters and a few angular planar changes. Retain void BLACK at the top and original silhouette registering to reference. Low-res 192×120 virtual pixel art, scale up with nearest. No text, graphics UI or labels. A single flat game texture.

**Stone head** used `wall_07.png`.

> Use the supplied image as the precise edit target for a fantasy RPG art restoration. Edit ONLY the centered round smiling riddle face of the Amiga dungeon wall texture, maintaining the entire texture's exact placement. The stylized carved relief of a round moon-face in stone has two deep-set closed eyes with raised arched brows, a strong triangular nose and a gentle knowing closed crescent smile. Very important, WIDE oval mask centered at (x=56%, y=54%), about 44% of total image width and 59% of image height. Preserve his recognizable expression and silhouette. Render chiselled planes and bevels and weathered cheek/chin in 5-6 steps of warm limestone, small dapples of age in crevices. Rest of image shows the original masonry background and amber mineral streaks with exactly same framing, but primary goal is a better drawing of the moon face. Clean, no typography, moonbeams, eyes with pupils, facial hair, limbs, ornaments, border, vignette or additional objects. Full-bleed 8:5 low-res game texture. Use clearly visible pixel clusters at a virtual size of 192×120 and subtle olive-brown color variation. No text, graphics UI or labels. A single flat game texture.

**Floor** used `floor.png`.

> Use the supplied image as the precise edit target for a fantasy RPG art restoration. Paint the dark reddish-brown worn clay flagstone floor used in a medieval wine cellar. Top-down seamless square game texture, four large square pavers inside one 2×2 square grid. Preserve the source's EXACT two-by-two flagstones, position and wrapping seams, broad rusty terra-cotta and muted umber colors, dark mortar below chipped edges. Give each stone its own asymmetric shallow crack or facet and sparse worn edges, weathered tool gouges. Horizontal and vertical tile boundaries wrap seamlessly. No extra pebbles, no growing moss, no decoration, no gradients. Keep the tones dark and warm like the reference for legibility underfoot. Crisp designed pixel clusters and readable simplified value planes. Native virtual 96×96 pixel art, upscale as chunky pixels. No text, graphics UI or labels. A single flat game texture.

**Ceiling** used `ceiling.png`.

> Use the supplied image as the precise edit target for a fantasy RPG art restoration. Paint the warm honey-oak ceiling from a medieval wine cellar. Orthographic seamless square texture, exactly two broad horizontal sawn planks (top plank with one elongated growth knot, bottom plank predominantly straight grain), no crosswise seams, no frame. Retain the reference composition and directional cues, rich ochre and chestnut in subdued golden light. Weathered grain specified as a few long tapered bands radiating around the knot, small adze facets, tiny sparse nicks, sharp pixel clusters. Planks repeat horizontally and vertically. A restrained pixel art texture at virtual 96×96 for a classic game. Hand-painted with broad warm value shapes, spare highlights, no blurry coarse noise, no modern bolts or objects. No text, graphics UI or labels. A single flat game texture.

</details>
