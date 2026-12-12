# Original generated tree surface artwork

These five image files were created specifically for Prop Studio using the built-in image generation tool on 2026-10-27. They are not downloaded texture assets, scans, or edited/traced reference photographs. Public botanical photographs informed anatomy review only and are **not** inputs to the image tool or distributed as textures.

- `oak_bark_generated_original.png`: tool output `exec-ebaea840-c341-4117-a577-8d0c7f4ecd45.png`.
- `oak_leaves_generated_original.png`: tool output `exec-23a9a1aa-5ff5-4c8d-a0cf-f714e26630cc.png`.
- `maple_leaves_generated_original.png`: tool output `exec-ed172180-e53b-45ae-aaf3-1a51274c15b3.png`.

This folder is ignored by Godot: original authoring bitmaps are retained for editing/rebuilds, not imported or duplicated in the runtime texture cache. `../author_tree_materials.py` packs the leaf quadrants into reusable 512² atlases with gutters, reduces aperiodic low-frequency bark edge mismatch, and creates conservative approximate normal/roughness maps. The PBR companions are artist approximations, **not measured physical scans**. Runtime generation never synthesizes texture pixels. The script also authors the curved 16-triangle leaf meshes, their identical PCK text companions, and hash manifest.

## Generation prompts

### Bark

Use case: photorealistic-natural. Asset type: a seamless, tileable PBR base-color texture for a realistic 3D oak tree, not a finished render. Create an original orthographic close-up square texture of mature English oak bark, covering a 60 cm by 60 cm area. Irregular rough gray-brown corky bark with broad long vertical fissures, smaller irregular intersecting splits, subtle very sparse gray lichen, granular fibrous surfaces and natural variation. Deep narrow dark fissures between variable-width ridges, roughly 8 to 12 main vertical furrows across the width, not uniform stripes. Unlit diffuse albedo capture with completely uniform soft neutral illumination; no directional shadows, no gloss or highlights, no perspective, no trunk curvature, no surrounding scene. All four edges seamless and tileable. Real photographic organic texture detail, neutral medium gray-brown. Avoid orange wood, tiny repeated shingles, repeated bricks, machined planks, painted illustration, wood-grain swirls, moss carpet, artificial bevels, text, captions, watermark, border. Output one square texture image.

### Oak leaves

Use case: photorealistic-natural. Asset type: original cutout foliage alpha atlas for a realistic game tree. Create one square RGBA atlas with exactly FOUR DIFFERENT real-looking English oak (Quercus robur) leaves, arranged in a perfectly even 2 by 2 grid. Every quadrant contains ONE complete isolated mature summer oak leaf, upper surface facing camera, blade flat for texture capture, tip pointing straight up and very short thin petiole pointing straight down. Each leaf fills 90% of its own quadrant height, centered with transparent margin, no overlap or shadows. Accurate oak shape: irregular smooth rounded lobes and deep rounded sinuses, obovate longer than wide, no sharp serrations and absolutely not maple or holly. Four botanically plausible different asymmetric silhouettes. Photorealistic neutral mature medium-dark desaturated green, very fine subtly visible branching veins following each lobe, tiny natural pigmentation variation and a few subtle blemishes; not yellow lime-green, not decorative graphic. Completely uniform diffuse neutral lighting, no highlights, baked shading or perspective. True transparent background everywhere outside the four blades/petioles. No objects, no text, no borders, no grid lines, no watermark.

### Maple leaves

Use case: photorealistic-natural. Asset type: original foliage alpha texture atlas for realistic game trees. Create one square transparent RGBA atlas with exactly FOUR DIFFERENT real-looking Norway maple (Acer platanoides) summer leaves, laid flat for a top-down texture scan in an even 2 by 2 grid, one complete isolated leaf per quadrant. All tips point straight UP, short visible basal petiole straight DOWN, every whole leaf plus petiole fully inside its quadrant with at least 8% empty transparent margins. Accurate maple leaves with five pointed palmate lobes, narrow pointed serrations on the lobes, prominent palmate veins spreading from basal petiole attachment, broad blade, asymmetry and natural variation. These are MAPLE, not rounded oak lobes. Mature softly desaturated medium green with subtle leathery grain and irregular fine vein networks, minor natural discolorations, four different silhouettes. Completely flat diffuse neutral light with no perspective, no cast shadow, no highlights or directional shading. True transparent background. No text, borders, labels, grid lines, watermark, illustration or plastic appearance.


### Pine shoot

Source `pine_spray_generated_original.png`, built-in output
`exec-d61f72d2-c752-4074-83a6-62308817e9dc.png`. Original prompt requested one
coherent 35 cm Scots pine terminal twig, 4–6 cm paired needles in dense fascicles,
muted gray-green, true transparency, scan-like neutral diffuse lighting, no
broad leaves, fern leaflets, loose disconnected needles, or tree silhouette.

### Oak terminal sprigs

Source `oak_sprays_generated_original.png`, built-in output
`exec-23cb100b-c700-4fb6-82b6-5ce58506af30.png`. Original prompt requested four
separate English oak terminal twig sprigs in a 2×2 transparent atlas, 10–14 small
rounded-lobe blades attached by visible petioles to brown-green twig systems,
varied leaf rotations/cups, neutral diffuse light, no disconnected leaves or
oversized individual blades. Inspection calibrated whole-sprig runtime length
to about 0.42 m rather than relying on the prompt's nominal 55 cm: the largest
visible blade occupies roughly one third of the sprig. Tiny isolated quadrant
edge scraps are discarded by the deterministic alpha packer.

## Dense crown branch textures, 2026-10-27 repair
Original built-in imagegen sources oak_dense_spray_source.png and pine_dense_bough_generated_original.png replace insufficient tiny twig coverage. Prompt: four dense connected oak branch sprays,45–65small rounded-lobed leaves per1m bough, transparent neutral albedo; and one dense Scots pine1m needle-bearing bough, abundant paired5–8cm needles, transparent neutral albedo. Runtime source generation packs original alpha unchanged and resizes to512px with mipmaps. Oak branch mesh scale .90m with4atlas variations; pine branch .95m with broadened physical bough card. No external reference pixels. Pine clean-original alternate is retained as authoring reference but is not a runtime map.

The dense crown revision additionally uses original built-in imagegen sources:
- maple_dense_spray_source.png: four connected dense maple boughs with small palmate maple leaves.
- birch_beech_dense_spray_source.png: upper two birch boughs (triangular serrated leaves), lower two beech boughs (elliptical gently wavy leaves). The species row is duplicated only when packing a reusable four-cell runtime atlas.
- willow_acacia_mangrove_dense_source.png: upper two willow boughs with narrow lanceolate leaves, lower-left acacia with compound pinnate leaflets, lower-right mangrove with leathery oval leaves. Runtime species atlases are packed from their own quadrants, never substituted oak leaves.
All requests specified neutral diffuse albedo lighting, transparent backgrounds, connected twig bases, no text and no external source pixels. Fine branching is represented by the atlas; the reusable paired curved branch mesh is eight triangles. This improves silhouette coverage per triangle while retaining individual leaf scale. Runtime imports explicitly generate mipmaps. These are game-art botanical approximations, not scientific plant scans.

Beech bark source: built-in imagegen, 2026-10-27, original silver-gray smooth bark diffuse texture with horizontal micro-scars, no external source pixels. Runtime512px periodic maps via beech_bark() in author_tree_materials.py; generated source exec-901478f2-3d3b-489e-939e-bbc77a77e090.png.
