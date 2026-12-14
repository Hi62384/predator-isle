# Biological blob reference overhaul

This report records the `ea9879a` checkpoint. The subsequent refinement is
documented in [Reference lace and contact slime](REFERENCE_LACE_AND_SLIME.md).

This pass implements the gray/mauve organic direction in the user's
forty-specimen reference: swollen connected tissue, irregular cavities, porous
webs, dependent strands and selective wet highlights. It also addresses the
faceted sheets, exposed ends and plastic-looking surfaces in the four supplied
close-ups. The changes are limited to blobs and their validation workflow.

## Shape and anatomical variation

- Continuous seeded cystic, porous, webbed, fibrous and collapsed tendencies
  vary the ordinary population while preserving explicit profile controls and
  zero-valued feature controls.
- Primary tissue blends more broadly. Swollen sacs stay smoother while folds
  concentrate in loaded lower regions. Smaller, more deeply embedded porous
  mantles interrupt the surface without forming repeated circular plates.
- Broad flat body walls came mainly from very thin load-bearing ellipsoids.
  Those lobes are now narrower and thicker; their upper core is lower and
  fuller, basal contacts are wider, and ordinary height ranges are lower.
  Reserved underbody passages remain open and are checked geometrically.
- Secondary branches sag and attach at varied positions. Hanging tissue has
  fuller cross-sections. Free tube ends round within their existing vertex
  allocation, while occupied sensory-bulb connections remain intact.
- Tube collars keep their tangential width while outward cap sectors bury
  into the parent. Secondary branch roots respect the tapering parent's radius.
- Shell vertices receive two bounded tangential relaxation/projection passes.
  Movement is limited to 0.28 grid cells, with rejection of flipped/collapsed
  triangles. Field-derived normals soften shading without global subdivision.
  Vertex attributes, original LOD prefixes and attachment projection remain.

## Cavities, faces and porous tissue

- Local aperture boundaries round only when their triangles retain valid
  winding and area. Large cavities can split into unequal chambers with a
  shared septum; surrounding pores form offset clusters with varied depths.
- Face and cavity backs now follow the front tissue as a thin conforming shell.
  Perimeter collars bury into the nearest occupied host interval. This avoids
  both exposed flat back caps and crossing a hollow gap to a distant body wall.
- A cavity can legitimately bridge an opening in its host; requiring every
  backing vertex to be inside solid host tissue previously discarded organs.
  Population assertions prevent silently omitting modules from counting as a
  successful build. Ordinary seeds 22–32 retained four faces and 63 cavities.
- Highest-quality fixtures retain both an isolated face and an ordinary
  specimen's embedded face plus many-aperture nest. The ordinary seed-23 nest
  has eight openings and 6,896 front triangles, below the 8,192 front limit.

## Membranes, networks and slime

- Supported membranes retain their rail coordinates and deformation bindings,
  with rounded holes and thicker rims.
- Every network sheet contains four actual openings. Rounded, stretched
  apertures and narrow connecting ligaments replace broad triangular panels.
  Junctions swell locally and free edges scallop between supporting rails.
- Small network sheets use 232 triangles. Explicitly marked broad sheets use
  296 triangles for their opening rims and junctions. Other network pieces
  retain their existing per-piece limits; complete networks remain capped at
  104 pieces and 16,500 triangles.
- Finer cords use fewer rings, allowing the existing budget to support more
  branching and dependent mucus strands. Parent deformation is inherited.
- Hanging liquid develops a narrowing neck and loaded terminal bead before
  detachment. Existing emitter, filament and detached-drop limits remain.

## Material response

- Smoother wet sacs, rougher porous/fibrous tissue, thin translucent membrane
  centers and pooled mucus have different responses to light. Vascular rims
  remain more opaque than membrane centers.
- Wet film coverage is concentrated in channels and pools on the fibrous
  exterior. Sacs and cavity lining keep more continuous gloss, producing
  quieter areas between highlights instead of a uniform plastic finish.
- Mottling, veins and fine relief are restrained on taut sacs. Rest-space
  triplanar sampling and filtered normal slopes preserve surface detail during
  deformation. Wetness controls remain monotonic.
- Surfaces remain dielectric (metallic is zero). The existing 22 mipmapped
  256-pixel atlas layers and two mipmapped 512-pixel microdetail tiles are kept;
  the final wet-film adjustment adds no texture samples.

## Validation

The frozen production revision was built with Godot 4.6.1 .NET and .NET 8.
Warnings-as-errors builds completed with zero warnings and zero errors.

| Check | Result | Elapsed |
|---|---:|---:|
| Four-seed render review, ordinary and studio lighting | 10,271 passed | 94.34 s |
| Geometry, topology, population, deformation and runtime suite | 53,966 passed | 94.48 s |
| Interactive Blob Lab regeneration and live controls | 109 passed | 24.25 s |
| Highest-quality face and eight-aperture nest regression | 2,463 passed | 26.68 s |
| Full Compatibility render suite | 30,453 passed | 151.13 s |
| Vulkan Forward+ materials, poses and particles | 5,425 passed | 103.19 s |
| Vulkan Mobile materials, poses and particles | 5,425 passed | 94.75 s |

The Compatibility run covers isolated profiles and ordinary seeds 22–32.
Rendered wetness and microdetail changes affect 19,581 and 18,420 sampled
pixels respectively in the controlled seed-28 comparisons. Animated GPU
silhouettes remain one connected visible component across the checked poses.
The interactive checks exercise the actual Lab, including regeneration,
lighting changes, rest inspection and live material controls.

The highest-quality fixtures were added to the harness after the four-seed,
full geometry and interactive runs. Production C# and shader hashes are
identical across those runs and the later harness build. The targeted quality
regression passed separately, and it is also included in the normal geometry
suite for future CI runs. No production source changed during a recorded
final run. No application export was needed.

The workflow additionally checks Mobile because it is the project's default
renderer. Compatibility and Forward+ checks remain in place. Source manifests
record engine arguments, source and assembly hashes, exit status, errors,
elapsed time and rendered artifact hashes. The final four-seed capture was
archived before later suites reused output filenames.

## Geometry and generation cost

These are actual detailed-quality specimens from the final four-seed capture:

| Seed | Total triangles | Body triangles | Module triangles | Network triangles | Visible far-LOD triangles | Generation time |
|---|---:|---:|---:|---:|---:|---:|
| 22 | 102,924 | 38,260 | 17,088 | 16,220 | 36,840 | 8.78 s |
| 23 | 104,208 | 32,372 | 27,168 | 16,260 | 34,264 | 8.26 s |
| 28 | 134,776 | 40,408 | 28,220 | 16,404 | 45,084 | 12.36 s |
| 31 | 92,080 | 39,672 | 8,488 | 16,292 | 30,610 | 9.25 s |

The four specimens have 91–92 network pieces and 16 permanent liquid fringe
pieces each. Draft ordinary seeds 22–32 have 45,704–82,748 total triangles and
took 2.24–5.57 seconds to generate in this environment. Existing LOD, batching,
culling and texture allocation budgets are retained. The conditioning pass
adds measurable CPU generation cost; it does not add body triangles.

These timings were collected in the cloud validation environment with software
graphics. They are generation measurements, not a desktop GPU frame-rate
benchmark. Preserved budgets do not establish unchanged frame time.

## Visual result and limits

The actual engine captures show rounder fused masses, smaller irregular cavity
clusters, open webs, more substantial hanging tissue and varied wetness. The
render review includes neutral lighting, studio lighting, opposite-side views,
close-ups and isolated body/module/network diagnostic views.

The result remains more stylized, smoother and less densely interwoven than
the supplied reference. Some canopy silhouettes and the coarse organization
of procedural webs remain visible, especially close up. The reference's fine
lace, irregular tissue transitions and dense contact slime are not reproduced
exactly. Passing geometry and rendering checks establishes implementation
correctness; the supplied final engine images are the evidence for visual
similarity.

## Recoverable checkpoints

- `5ae874140ce82577f64be4cac72ad2b568463e29`: initial anatomy, porous webs and
  viscous materials. GitHub Actions run `49180593096` completed successfully.
- `de0bb3f26e0d10d7d6afed1fab785700d6f1bd31`: shell conditioning, retained
  anatomical modules, rounded ends and open membrane corrections.

Both checkpoints were published to `dev/blob-surface-realism` and verified on
GitHub. The final commit adds the body proportions, selective wet film,
highest-quality regression, Mobile CI gate and this report. Primary branch
integration remains separate from publishing the development branch.
