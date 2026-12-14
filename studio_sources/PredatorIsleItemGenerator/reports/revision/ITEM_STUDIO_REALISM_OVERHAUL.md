# Item Studio realism overhaul — development checkpoint

## Implemented

- Shared in-game environment/sun/atmosphere controller and time-of-day preview.
- Canonical rendering seed at 100% quality; preserve selected seed for persistence and use a bounded structural variation pass at lower quality.
- Compact Parts and Design controls, automatic hidden rear-face state in the axe editor, and explicit independent decorative form presets for eligible static profiles.
- Material-aware geometry, raw branch handles with integrated local knots/branch scars and a separate end-grain surface, plus periodic circumference texture coordinates.
- Distinct geology materials from the embedded Environment Studio, including existing licensed Poly Haven CC0 Cliff Side and Rock Boulder Cracked textures; original composite weave and bark artwork; preserve metal base-normal information when applying workmanship.
- Smoothed exterior visual cord paths, shared rounded primitive geometry, material-family exterior contours, spatial oxide roughness/normal relief, and revised static compound-prop art. No real operating mechanisms are introduced.
- Native triplanar mapping with an explicit GLB UV fallback disclosure. Native scene exports retain the Godot projection.

## Verification and acceptance

The first CI pass on bf379bf passed the C# build, game sky, inventory/movement, terrain/cave, embedded scene smoke and three new focused realism checks. It found three cord sweep normal failures and a stale legacy seed fixture; the subsequent checkpoints repair the sweep path and exercise the supported public profile contract instead. Those changes require new test results.

The embedded-studio workflow now runs catalog default generation/contact checks, construction-quality seed parity across available public defaults, material coverage, decorative form, geometry and other regression checks, plus graphical capture using the real Godot Mono renderer. Native capture outputs a manifest and actual viewport PNGs, with unavailable profiles distinguished from failures. Capture is not human visual approval.

The local renderer was inaccessible while these changes were authored. Remaining limitations must not be misrepresented: full individual profile visual approval, new photographic asset acquisition beyond existing licensed sources, complete contact/collision auditing for every material/shape, and exact GLB triplanar baking require verification or further work. Fixed authored assets are preserved and missing exact models are not silently replaced. Decorative forms are scoped to supported static families; not every generator is reauthored. Keep the pull request unmerged until validation and visual review are satisfactory.

## Follow-up: native render inspection and portable surfaces

The 85c8960 artifact contains 357 actual GLES3 Item Studio images and 23 contact sheets. All sheets were visually inspected for broad catalog issues. The inspection exposed bright/white obsidian, tan slate, uniformly pale metals, weak textile detail, and excessive framing distance on horizontal items. The new source calibrates material colors and preserves mesh-local UV transforms, refines the cloth silhouette, and uses a frustum fit rather than a bounding sphere. The previous BoxMesh deformation runtime error is addressed by primitive-vs-array dispatch and atomic staged mesh replacements. New tests cover these changes; final native appearance requires the new render artifact.

Portable GLB export now attempts an export-only, local-space PBR atlas bake derived from the Godot 4.6 BaseMaterial3D triplanar projection method (MIT; https://github.com/godotengine/godot/blob/4.6.1-stable/scene/resources/material.cpp). Atlas resolution and total pixel budget are bounded; it is a sampled approximation rather than pixel-identical native filtering. Unsupported material features or budget-exceeded surfaces retain an explicitly reported UV fallback. The original native scene path still preserves the shader projection. No new exact authored models were located in the repository for the 14 unavailable manufactured definitions; they remain unavailable rather than receiving mislabeled substitutes.

### Follow-up construction and inspection coverage

Version 4 extends coherent seed-dependent silhouettes to baskets/barrels, vessels, bedding, shelters and loose cordage; rectangular joinery keeps its dedicated construction. Workmanship strength now changes continuously up to the canonical 100% endpoint. Native capture includes supported detail views for material/assembly inspection, including the raw-branch axe variants, rather than relying exclusively on full-object framing. These changes require the updated regression and actual-render runs before visual approval.

### Textile follow-up after 25934bc captures

The 378-image native capture completed without capture failures. Inspection confirmed dark obsidian and improved camera framing, but the fabric still looked smooth and rigid. Bag tailoring now uses correctly scaled flap UVs, continuous metric strap UVs, a fitted bound hem and batched stitch geometry. Local folds are adjusted by fabric family. The shared finish application retains materials on surfaces not included in a finish override. A new 15-case tailoring regression exercises all five bag profiles with canvas, leather and waterproof fabric, including contact checks. Latest appearance and test acceptance remain pending.

### Catalog consistency follow-up

The 25934bc archive contains all 206 available default profile perspectives, with 378 total successful captures and 14 unavailable registrations. Review confirmed improvements to obsidian and framing, but overly uniform cladding, pale compound-prop finishes and coarse fabrics remained. Subsequent code preserves selected cordage identities and canonical bag roles, applies face-coherent metre-space texture charts, repairs hollow-vessel seams, improves matte/composite appearance, and adds material-specific cladding layout plus independently selected shelf and window materials. The new visual consistency audit records malformed attributes, material/map gaps, degenerates and opposed normals in the actual generated meshes. Native capture also uses a dedicated object-only viewport mask to reject blank or unintentionally clipped overview renders. Warnings remain review signals, not automatic aesthetic approval. No claim is made that the 14 missing exact source assets were authored or that all material combinations were visually approved.

### Independent material binding correction

The native 8a64acb run captured 392 records with zero capture failures, but the two newly asserted optional roles failed. The public catalog still linked shelf material to the worktop and window material to the frame, overriding the independent backend implementation. The catalog now exposes separate bindings and editable materials. Older partial configurations inherit the former linked material only if they omit the independent role; explicitly saved choices remain independent. The regression covers all three shelf-bearing stations, multiple distinct materials, window frames, enable/disable behavior, backend mappings, source-role preservation, and actual mesh auditing. Native CI acceptance is still required.

### Native follow-up after 2774835

All fourteen focused regression scripts and both embedded launch checks passed on 2774835. The 384 actual viewport captures have zero capture failures and no missing material/UV/PBR warnings. The archive still identified isolated degenerate triangles and opposed shading normals on fixed imported surfaces and tailored armor details. The conservative static repair pass now removes only zero-area triangles, corrects winding when all three normals agree, and splits ambiguous local normals without moving vertices, changing UVs, or mutating source files. The regression exercises both repair paths and confirms source immutability and idempotence. Exact unavailable assets remain unavailable; repair is not an asset authoring substitute. New native CI is required before declaring the cleanup verified.

### Distinct vessel forms and portable export follow-up

The new archive confirms distinct cordage turns and corrected roof/ramp camera angles, while water vessels still shared too much silhouette. Six independent water profiles now have distinct section curves; flattened bodies transition to a round neck, narrow inner walls remain open, and straps, collars and handles are seated against interpolated actual shell sections. Cooking handles, bail and spout use the same exact-section seating. Optional water seals obey the selected component toggle. The new regression exercises every water profile at multiple construction qualities, several cookware defaults, exact contact checks and optional seal geometry.

Portable GLB projection now preflights unique local-space surfaces, reserves minimum atlas capacity before assigning spare resolution, reuses identical surface/material bakes, and omits zero-area faces instead of needlessly falling back for the whole surface. Export metadata records reuse and fallback reasons. Existing pixel limits, unsupported-material fallbacks and approximate (not pixel-identical) native filtering are retained deliberately. The new tests cover reuse and degenerate export geometry. Native execution of this checkpoint remains pending.

### User render feedback — material quality checkpoint

The previous release candidate is explicitly rejected as a visual quality target: loose-looking and clipping axe cord artwork, noise-like granite, flat illumination, a pronounced cheek/edge shading seam, poor compound prop silhouettes, repetitious countertop mapping, and shovel shading. This checkpoint installs a local ambientCG material palette, bundles original 2K rock source blobs already licensed in the project, prefers curated complete source maps, increases stone physical tile coverage, preserves source normal detail, and adds bounded coherent per-piece UV phases. A development/CI installer acquires additional verified source IDs and HDRI without game-time networking. The precise granite asset and other newly selected sources are not yet committed as binary files; their acquisition/appearance is verified by the next CI run. Corrected the previous water-container regression fixture to respect the required seal/closure relation rather than weakening the schema. The next geometry/lighting checkpoint addresses the remaining specific feedback. Do not claim full visual approval.

### User render feedback — lighting and exterior geometry checkpoint

Added a default independent studio inspection environment: ambientCG DayEnvironmentHDRI025 when installed, explicitly identified neutral fallback otherwise, key/fill/rim lights and a matte neutral floor. Original Predator Isle time-of-day presets remain selectable and are lazily initialized. The native capture manifest records lighting and now includes a swatch for each public material. Axe cheek and edge normals are computed across the shared surface before material partitioning; the finish contrast is restrained and stone surfaces have greater angular sampling and controlled smoothing. The separate decorative lower cord path has clearance from the existing neck artwork and a nonfunctional sculpted end detail. Shovel/scoop/spade faces receive continuous grid-derived normals, independent border shading and increased fixed LOD sampling. Compound props received a new exterior-art revision: rounded/sculpted existing decorative panels, refined stock/riser silhouettes and stronger visible PBR detail. Existing mechanisms, attachment interfaces and operating behavior are unchanged; these are static visual-game-asset changes only. Native visual approval still requires the new renders. All work remains in the development branch.

### CI blocker repair checkpoint

Latest CI on 34034c1 failed because the reflection enum was misspelled, Bark001 is non-square, and the HDR archive did not match the previous Radiance-only selection. Corrected the Godot 4.6 reflection enum; the acquisition code validates matching rectangular maps for Bark001 and accepts uniquely selected unclipped HDR or OpenEXR sources without accepting tonemapped previews. Added offline archive and map validation regressions, and require the actual HDR panorama in native CI visual capture. Live archive acquisition and graphical acceptance still require the new workflow. No additional visual approval or exact authored assets are claimed by this checkpoint.
