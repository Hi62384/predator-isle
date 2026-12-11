# Biological surface overhaul

Visual target: user-supplied dark charcoal/violet amalgamations, reference seeds 23–32. This first checkpoint replaces the unfiltered hash-height bump shader, not the global anatomy architecture yet.

Six original periodic 256×256 RGBA data textures: leathery folds, directional fibers, thin vascular tissue, pustule islands, pitted tissue, and cartilage ridges. RG encodes bounded slopes, B pigment, A motif strength. Mipmap chains are generated before upload to a shared Texture2DArray. The main and membrane shaders sample the same rest-space triplanar field; regional weights are authored on actual geometry in CUSTOM3. Sacs, holes, boils, face/limb collars and vascular roots influence nearby surface masks. Slopes are transformed into the deformed frame and bounded; roughness is clamped away from subpixel mirror highlights. No per-frame texture generation and no third-party assets.

Research references (techniques and API, no copied external code or assets):
- https://docs.godotengine.org/en/4.6/classes/class_texture2darray.html
- https://docs.godotengine.org/en/stable/classes/class_imagetexturelayered.html
- https://docs.godotengine.org/en/stable/classes/class_image.html
- https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/spatial_shader.html
- https://docs.godotengine.org/en/stable/tutorials/3d/particles/process_material_properties.html

Validation: numerical texture/attribute tests plus real rendered seed gallery. This checkpoint has not yet been visually accepted; dedicated seated anatomical modules and improved particle geometry are follow-up work.

## Local mesh architecture

The coarse body now samples only a broad facial seating pocket at 36/48/68 grid resolution. Separate face meshes use a local structured tessellation, actual traced cutout boundaries, raised aperture rings, inward cavity walls, a recessed floor, and a buried backside. The outer collar samples the actual extracted shell triangles in the face's coordinate system and inherits their pigment, tissue and normals. Eye and tooth meshes seat into these local apertures instead of the coarse body. Large hole modules have independent irregular collars and recessed interiors; small pores are texture-driven. The body and all closed local modules retain the existing continuous GPU/CPU deformation field and checked index LODs. Tests validate actual local meshes, aperture depth, interior materials, collar data and eye seating. Unseatable or invalid modules are omitted instead of publishing a floating feature.

## Biological fluids and attachment collars

Purple spheres are replaced by asymmetric tapered droplet meshes, velocity-oriented contact splashes, transparent wet highlights, and soft camera-facing wisps of cavity mist. Mouth anchors come from the actual local mouth meshes. Filaments lengthen, thin, sag and detach into a bounded falling-drop pool; impacts reuse ground/water residue and splash pools. Active sources remain limited to three per blob and 24 globally. Limb roots are buried deeper, smoothly flared, and blend nearby actual shell normals and pigment in the attachment collar. These are visual fluid approximations; not a volumetric fluid solver.

## Bounded rendering and generation work

Vascular patterns now come from a periodic tapered branching graph rather than disconnected sinusoidal stripes. Region influence ellipsoids follow anatomical orientations. Explicit texture gradients permit skipping inactive material overlays without breaking mip filtering; detail fades with distance. Attachment seating certifies the nearest triangle using expanding grid bounds and an exhaustive fallback, and merged render buffers are accumulated once rather than repeatedly concatenated. Statistics separate coarse-body and local-module triangles. Render validation captures cavity close-ups and verifies the shared texture array reached the real materials.

## Render-driven anatomical refinement

The first real close-up exposed an overly circular mask border and stretched mouth-wall triangles. The follow-up widens and irregularizes the buried collar, blends the shell's sampled pigment across the face, follows the authored mouth curvature, smooths cut-cell boundaries with a planar inversion check, and samples a coherent cavity floor rather than lifting individual wall vertices into jagged spikes. Charcoal pigments are slightly brighter to preserve sculpted detail; leather has sparse folded regions instead of an everywhere-uniform scale pattern. Sparse fused mid-size boil clusters are driven by sac/detail controls while microscopic pustules remain shader-based. These changes require fresh rendered review; numerical validation alone does not establish parity with the target art.

## Integrated anatomical silhouettes

Actual contact sheet review at aa613f4 showed repeated mask-like faces, round masses and ball-tipped stalks despite successful CI. This follow-up replaces broad raised facial surfaces with local landmark-driven relief, deeper nonhuman apertures and irregular, widened host-colored collars. Non-mimic profiles get more partial/maw features with varied scale and tilt. Sensory stalks have tapered, split, frond and occasional small pod variants rather than identical large bulbs. Separate closed folded tissue grafts are authored directly on sampled shell triangles, with variable ridged cross sections, buried backs, and continuous collars; the global implicit field never extracts their fine detail. A graft without a supported projection is omitted. This checkpoint needs fresh image and deformation validation.

## Root deformation and cold generation

The local chain skin now transitions from the exact shell deformation at buried roots to the independent appendage curve. CPU and GPU use the same continuous collar weight; membrane-support chains keep their shared sheet parameterization. Mesh binding decodes each appendage owner, frame and chain once instead of repeating native dictionary traversal per vertex. Structural preparation uses an incrementally maintained numeric positive-field evaluator in authored feature order, with regression comparisons to the original field. Build stage timings expose anatomy, extraction, refinement, local modules, appendages, binding and LOD cost individually. This is an optimization candidate, not a measured speedup until CI completes.

## Wet interior tissue and batched mucus

Actual cavity close-ups showed exterior pores repeating inside glossy bowls. A seventh original mipmapped material is dedicated to mucosal folds; exterior pore and boil patterns are suppressed within cavities. Rim collars require real shell support and use smoother angular contours. Rest-space macro mottling and subtle live wetness improve regional separation. Mouths select additional spaced sites from their actual local cavity mesh; up to three tapered mucus filaments grow and detach independently per mouth. All hanging and detached drops share one MultiMesh, and all filaments share another, preserving the global three-source/24-source and eight-detached-drop caps without a draw per segment. The actual effect tests validate caps and lifecycle; visual fidelity remains subject to render review.

## Attached tissue fringes and distance detail

The new population now grows bounded, folded hanging flesh around actual facial and porous anatomy. Face fringe roots are projected onto the finished local module, avoid the openings, inherit the module material and normal, and retain buried attachment while their lower portions move in the shared secondary deformation field. Small teeth, eyes, recessed liners, surface grafts and fine connective details are batched separately and can disappear beyond 55 m; major silhouettes, faces, limbs and membranes remain. The statistics expose the far-visible geometry cost separately from raw index LOD totals. Render validation checks actual image changes against the empty studio and exercises a small Forward+ Vulkan specimen set as well as the full Compatibility contact sheet. The Vulkan CI device is software-rendered, so this does not establish in-game hardware FPS or artist-reference parity.

## Reference-directed structural composition

Rendered evidence at 85d5875 showed compact, near-black, glossy bodies and undersized radial mouths. The next revision uses slimmer structural cores, oriented asymmetrically stacked primary masses, real fused broad muscle bands, thicker load-bearing limbs with palms and varied digits, larger angular/organic mouth apertures with uneven tooth groups and stronger hood/jaw profiles, and charcoal-gray versus violet tissue pigments. A new fibrosis layer and a second close-range filtered normal scale add medium folds and varied fine relief; roughness and clearcoat retain dry/viscid regional contrast. Cutout topology fits and records actual apertures before seating organs, including fallback shrink. Explicit roll and smooth-mimic configurations retain their base composition. The Vulkan test uses the repository's bounded worker configuration and safe render thread, retaining the clean-exit requirement; the previous job rendered successfully but timed out during native shutdown. Artistic reference parity is not certified by assertions.

## Chamber clusters, membrane silhouettes and renderer color space

Exposed porous mantles place multiple separated cavities with varied sizes on a common anatomical region. Where a valid projection and at least three real recessed apertures exist, a single closed local nest connects their rims, walls, floors and surrounding tissue; individually lined cavities remain a fallback. The membrane supports now spread asymmetrically into larger scalloped fleshy sails, with optional sealed-through holes and identical CPU/GPU sheet coordinates. Cavity tissue can emit slime as well as mist, using the same global budgets. The palette is authored in linear space and explicitly transformed for the Compatibility renderer (Godot spatial shader OUTPUT_IS_SRGB documentation, https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/spatial_shader.html). Both renderers require new visual review; identical lighting is not guaranteed.

## Reference 40: dominant material regions

The user approved the 40-specimen charcoal/violet blob contact sheet and identified repetitive materials as the main remaining issue. Regions now compose sac and porous anatomy into distinct seeded sectors, respecting explicit zero controls and smooth-mimic/roll fixtures. Local anatomical influence fields no longer paint widespread random pores or pustules; porous regions suppress adjacent pustule fields. The material shader blends normalized regional responses with separate albedo, roughness, normal strength and translucency for leathery flesh, sacs, tendons, pore fields, nodules, cartilage, scars and interior tissue. A darker linear-reflectance palette addresses the washed-out previous render; conversion to the active output color space is performed once (Godot spatial shader OUTPUT_IS_SRGB documentation: https://docs.godotengine.org/en/4.6/tutorials/shaders/shader_reference/spatial_shader.html). Sixteen original shared mipmapped texture layers provide two variants of every tissue family; no external assets or per-creature texture allocation. The lab has a Material regions inspection toggle. These are implementation changes, not a claim of visual parity until actual render review.
