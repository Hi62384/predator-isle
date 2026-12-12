# Close-range biological surface realism

Base: the fully validated connected-tissue generator (runtime 052f874). The
reference goal is dark organic tissue under a continuous transparent mucus
film, with fine relief, less visible attachment seams and irregular dripping
liquid. This change does not redesign the primary body architectures.

* One rest-space liquid field drives a nonmetallic PBR substrate and secondary
  clearcoat in all tissue shaders. Ordinary opaque membranes now use the same
  opaque shader as the body. Thin membrane optical thickness remains separate
  from hydration; exterior coating disappears at zero hydration.
* Two native 512 x 512 periodic RGBA microstructure tiles add fine pore rims,
  fibers and crevices, independently synthesized from the existing 22-layer
  atlas. The additional CPU image storage is 2 MiB (before mipmaps); textures
  are shared by all organisms and the close-range texture reads fade with LOD.
* Attachment materials interpolate the actual triangle's two dominant tissue
  weights, pigment, hydration and normals. Local modules use the same
  projection result; tube roots and both seated ends are sampled on the
  published host. This improves visible transitions without welding dynamic
  appendages to the shell or changing attachment coordinates.
* Larger non-network tubes get additional radial segments at detailed quality.
  Existing structural network and extraction caps are retained.
* Small permanent mucus strings with swollen terminal menisci are allocated
  from remaining network capacity. Live drips can use up to three sites on
  broad lips; global source, droplet and filament budgets are unchanged.
  Ground residue uses irregular wet menisci rather than periodic stripes.
* The fixture captures 1200 x 900 same-geometry wet/dry and detail-enabled/
  disabled images, plus a separate dark studio presentation. Neutral lab
  captures and both renderer gates are retained. No synthetic concept renders
  or image-specific retouching are used.

Tests check actual texture data, material blending, runtime parameter binding,
rendered wetness and microdetail response, existing topology/deformation and
the 40-seed gallery. Results must be confirmed on the exact revision before
claiming a pass. Visual equivalence to the reference and hardware FPS require
human review and cannot be established by these assertions alone.

Reference implementation concepts: Godot spatial shader and renderer reference
(https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/spatial_shader.html)
and Godot material/triplanar documentation
(https://docs.godotengine.org/en/stable/tutorials/3d/standard_material_3d.html).
The shader and texture synthesis code are original to this project; no
external assets or third-party shader code are imported.

## First CI correction

Run 48947478021 passed compilation and import but stopped on seed 81's
network-motion inheritance assertion. New liquid fringes can grow on static
veils as well as flexible cords. Previously the static branch of the binder
left the appendage's own anchor data untouched. All network meshes now
publish the resolved motion owner's anchor and group, including the static
case; flexible motion retains its original length and phase. The original
assertion remains, with seed and feature diagnostics. Additional checks
verify liquid fringe support membership, root burial, translucent material,
complete inherited motion metadata and CPU deformation agreement over time.

## Surface allocation refinement

The fringe builder reserves 144 triangles per intended strand (12 rings,
6 sides, closed ends) within the unchanged 16,500 triangle cap, scaled by
existing detail controls. This prevents detailed specimens from exhausting
the entire budget before dripping tissue is attempted. Geometry validity and
actual support checks still take priority over a count. Bounded collar queries
certify nearby hits or empty results, instead of scanning distant irrelevant
triangles, and are tested against the existing exact query. The gallery
holds the shared micro atlas lease across specimens. The dielectric hydration
response is monotonic through the full 0–1 control range.

The close-range studio captures additionally use a small original floating-point
panorama of softbox reflection lobes (Godot Environment sky reflection source,
128 radiance cubemap). This is validation lighting only. The regular gray lab
remains unchanged. The renderer also captures the largest material-finished
attachment insertion when the viewpoint is usable and reports permanent liquid
fringe coverage across the rendered population. See Godot 4.6 Environment and
Sky documentation for the IBL mechanism.

## Interactive Blob Lab

Open `res://scenes/labs/blob_lab.tscn` (F6 in the Godot editor). The same
surface generator and shader batches used in the game are used by the lab.
The lab starts in **Reference / wet studio**, using the same HDR reflection
recipe as the validation capture. Neutral studio, daylight and other presets
remain available. The lab uses native viewport scale and restores the previous
gameplay scaling when it exits. Lighting changes never turn an early geometry
pass into the full material pass.

The left inspection panel provides shader-only live wetness, roughness,
microdetail and translucency sliders, plus Restore generated materials. The
right generation panel still controls authored DNA (including wetness-driven
geometry and effects); use Grow with these settings for actual regeneration.
New specimens initialize the live controls from their own generated DNA.
Inspect blended attachment root pauses in exact rest pose and focuses an actual
published material-matched attachment, rather than a nominal body center.
The exact rest and strain toggles persist through regeneration. Counts for
permanent mucus and matched collar vertices describe the current specimen.

The surface-realism branch also incorporates the full main tree at 534d06c;
no blob source conflicts were present. The approved 40-seed generator and its
budgets are unchanged by this lab integration.

The integrated CI smoke fixture loads the actual interactive scene, waits for
its background generation, exercises real UI signals, compares material values
on all batches, switches reference/neutral/clay lighting, focuses a real root,
and regenerates both early and final passes. Scene-local lighting/floor resources
prevent inspection settings leaking into other scene instances. Lab exit must
restore the previous viewport scale. The existing geometry and both renderer
checks continue to run after the focused integration test.
