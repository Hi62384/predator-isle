# Connected tissue overhaul validation

## Revision and scope

Runtime revision: `052f874293615a1e6f3d7271b0de76320fbc3b28` on
`dev/blob-connected-tissue-overhaul`.
Source tree: `00e1adae8824ef050958b48ebe0bf5c8f7d08a31`.

The implementation follows the supplied forty-specimen reference of dark,
grounded biological heaps. It changes the blob generator, shared blob materials,
attachment/rest support, and the blob validation fixture. It does not change
terrain, ocean, sky or player systems.

See [CONNECTED_TISSUE_OVERHAUL.md](CONNECTED_TISSUE_OVERHAUL.md) for the anatomy,
material and budget decisions.

## Verified locally

- Godot 4.6.1 .NET and .NET SDK 8.0.416.
- Final C# Debug build with warnings treated as errors: zero warnings and errors
  (`side-sling-asymmetry-build.log`).
- Exact final source, `blob_visual_checks.tscn -- geometry-only`:
  **43,445 checks passed** (`side-sling-asymmetry-geometry.log`).
- No `ERROR`, `WARNING`, `SCRIPT ERROR`, `CowData` or `Exception` markers in the
  final local geometry/runtime log.
- Actual final body and appendage meshes retain closed oriented topology and
  valid LODs. Tests inspect real support triangles, published tube endpoints,
  shared deformation and connected, perforated sheet topology. Passage tests
  trace three segments through each final extracted corridor/fenestration;
  all must clear the body and at least one must also clear opaque local modules.
- Large web checks verify actual aperture rims beyond the final solid-body
  silhouette, distinct body seats, and both thin membrane layers embedded in
  their supporting tubes. Variable optical thickness and distance culling are
  checked on the published geometry. Atlas checks cover continuity, bounded
  slopes, longitudinal fold direction and sparse interbundle furrows.
- Explicit face, body-profile and limb controls remain covered, including both
  nonhuman mouth variants. Zero controls and the smooth-mimic fixture retain
  their intended behavior.

The eleven ordinary draft specimens (seeds 22–32) contain four specimens with a
facial region, no multi-face specimen, four completed facial modules and 55
completed cavity/nest modules. Their networks include 102 forks and 24 perforated
webs, including ten large canopy webs: nine side slings and one overhead web.
They also contain eight body fenestrations and 190 translucent pieces; the
latter includes both sheets and mucus tissue.

## Observed allocation and generation cost

These measurements come from `side-sling-asymmetry-geometry.log` for ordinary
seeds 22–32 at draft quality. They are observations, not hard limits for every
seed. Times are rounded to the nearest millisecond.

| Measurement | Minimum | Median | Maximum |
| --- | ---: | ---: | ---: |
| Total triangles | 45,704 | 60,002 | 74,164 |
| Body triangles | 14,352 | 22,352 | 27,396 |
| Visible distant triangles | 17,766 | 22,456 | 28,880 |
| Network pieces | 65 | 66 | 66 |
| Network triangles | 14,220 | 14,412 | 14,532 |
| Cold generation time | 2.915 s | 3.460 s | 5.195 s |

The enforced network limits remain 104 pieces, 16,500 triangles in total and
240 triangles per individual piece. The shared tissue atlas remains 22 mipmapped
256 × 256 RGBA layers. Generation remains on a cancellable worker;
these timings do not establish render frame rate or a target-machine benchmark.

## Render validation

**Previous revision validated.**
[Workflow run 48941782623](https://github.com/Hi62384/predator-isle/actions/runs/48941782623)
completed successfully for `40f8a95266a1d6b5f64a29a5b20234b648e51dfd`, including
geometry checks, Compatibility renders, Forward+ renders and the forty-seed
gallery.

That preview showed broader dependent curtains, visible body openings and side
slings in place of repeated overhead handles. Longitudinal folds and layered
tissue were more legible, but paired side rails still looked conspicuously
parallel. Remaining differences from the reference included solid upper masses,
coarser and less densely layered fibers, and prominent hooked extremities.

The final refinement adds 26 lines in `BlobSurfaceNetworks.cs` to give each
lower side-sling rail an independent off-center sag and outward peel, with
unequal, smoothly varying upper/lower radii. Sag smoothly saturates against
available floor clearance, and the lower rail retains a minimum radius of
`0.009 × size`. This correction is limited to side slings; overhead webs, body
geometry, materials and lighting retain the preceding revision's behavior.

**Final CI status: passed.**
[Workflow run 48943078245](https://github.com/Hi62384/predator-isle/actions/runs/48943078245)
completed successfully against the exact final runtime revision above. Its
downloaded logs record:

| Stage | Passing checks |
| --- | ---: |
| Geometry and runtime | 43,445 |
| Compatibility render fixture | 19,970 |
| Forward+ render fixture | 3,598 |
| Forty-seed gallery | 56,624 |

These are assertions within the fixtures, not counts of independent test cases.
The imported-asset, geometry, Compatibility, Forward+ and gallery logs contain
no runtime, native, parse or shader-compilation errors. Compatibility and the
gallery each emit the software driver's unsupported V-Sync-setting warning;
Forward+ and geometry have no warning markers.

The `blob-appearance-evidence` artifact, ID `16603967520`, contains 90 PNG images
and seven logs (97 files total). The exact archive is 31,031,273 bytes with
SHA-256 `a8737340de1234e3145d9d7056a3480ba5146a11f8860187c5c375cd913a3585`.
Its checksum was verified before extraction. The user-facing evidence archive
is named `blob-052f874-render-evidence.zip`.

**Final preview reviewed.** The ten-specimen sheet and both seed-28 views from
`052f874` show less uniform secondary borders and hanging membrane layers.
Their variable thickness, changing separation and off-center droop reduce the
previous side-panel/railing pattern. Broad curtains, visible underbody spaces
and varied silhouettes remain. No obvious new collapse, detached membrane,
inverted sheet or ground-clipping regression is visible in those views; the
physical checks provide stronger attachment and topology evidence.

The remaining artistic gap is substantial enough to state explicitly: some
large supports still trace regular arcs, upper masses remain relatively solid,
and the reference has more branching junctions, finer dense fibers and less
predictable transitions between thick tissue and thin membranes. The neutral
laboratory lighting is also brighter than the supplied reference. The result
is closer in structure, but it is not a visual match or a measured similarity
score. Review of the full forty-seed sheet confirms dense, raised and elongated
variants without a missing or visibly exploded specimen. The Forward+ body
render and Compatibility cavity-closeup/material-region views were also
inspected. These are actual draft-quality
Godot outputs under the existing diagnostic lighting/camera rules.

## Native lifetime investigation

An earlier repeat of the third-pass geometry suite passed its assertions but
logged one native `CowData was modified during destruction` error in
`Godot.Variant.Disposer.Finalize`. That run was not accepted as a clean result.
The exact final local geometry run and all final CI logs completed without
recurrence. Ownership
review found no published-mesh disposal, double disposal, collection cycle, or
shared managed packed buffer in the new anatomy/network code.

The exact Godot 4.6.1 bindings and
[upstream issue 125198](https://github.com/godotengine/godot/issues/125198)
expose native-call argument lifetime gaps. Two confirmed rendering upload sites
now retain their arrays, optional containers and material/mesh resources until
the native calls finish. These fixes do not establish the cause of the earlier
geometry-only message: it occurred before those rendering calls were reached.
The pure-generation event remains unattributed. No error filter or forced-GC
workaround was added; native errors still fail the validation workflow.

## Reproduction

Use a .NET 8 SDK and set `GODOT_BIN` to the Godot 4.6.1 .NET executable. From the
repository root, with the package sources configured, run:

```sh
dotnet build PredatorIsle.csproj --configuration Debug --nologo -warnaserror
bash .github/scripts/import-godot.sh "$GODOT_BIN" . data/ci-blob-import.log
"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/blob_visual_checks.tscn -- geometry-only
"$GODOT_BIN" --path . --audio-driver Dummy --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 800x600 res://tools/csharp/blob_visual_checks.tscn -- render-only
"$GODOT_BIN" --path . --render-thread safe --audio-driver Dummy --rendering-method forward_plus --rendering-driver vulkan --resolution 800x600 res://tools/csharp/blob_visual_checks.tscn -- render-only smoke-render
"$GODOT_BIN" --path . --audio-driver Dummy --rendering-method gl_compatibility --rendering-driver opengl3 --resolution 800x600 res://tools/csharp/blob_visual_checks.tscn -- render-only reference-gallery
```

Images are written under `data/blob-visual-validation/`; the workflow also
captures process logs there. `.github/workflows/blob-visual-validation.yml`
contains the complete Linux display/software-renderer setup and native-error
gates. The laboratory is available at `res://scenes/labs/blob_lab.tscn` for
interactive inspection and regeneration.
