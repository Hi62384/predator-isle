# Traversable cave and GPU overhaul — work in progress

Development branch: `dev/traversable-cave-gpu-overhaul`.
Base: `c5437d6aca96a99da5ff11832d9e691ccdb04e2b`.

This is an intermediate recovery checkpoint, not a completed or accepted release.

## Reproduced baseline

Godot 4.6.1 .NET / .NET 8.0.428 was provisioned in an isolated Linux checkout.
The untouched baseline compiled with warnings as errors. Existing checks passed:
`cave-streaming-repair` (201,229 assertions), `rings` (6,586,673), and
`gpu-pipeline` (118,984).

The actual rendered `interior-flight=73921` scenario failed after preparing the
entrance at `(10459.121, 9.038135, 520.48846)`: `Entrance timeout awaiting terrain
rim for prepared entrance`. No interior cells were published. Rendering used
Mesa software OpenGL; these results do not measure physical GPU performance.

Code inspection found independent defects: bilinear two-metre cave surface
sampling differs from the triangulated terrain; display-dependent cave fitting
changes render positions without collision; stationary flight scheduling can
discard entrance rim requests; regional generation surveys large geological
cavities before finding walking routes; and the old GPU path screens numerical
samples but does not generate meshes.

## Changes being integrated

- Deterministic traversable routes with bounded geological shaping and influence.
- Shared player capsule dimensions and walking/flying mode.
- Canonical triangulated terrain boundaries and retained entrance rims.
- Independent CPU/GPU/Auto cave selection and asynchronous compute mesh generation.
- Three-dimensional streaming priorities, bounded product reuse and incremental frontiers.
- Opt-in operation and frame timing diagnostics.

An integrated compilation passed during development. Generation admission,
shader execution, local/full field parity, final collision traversal and live
rendering are still under active validation. The first new generation probe
rejected an insufficiently connected plan; this is being corrected, not waived.

Do not merge this checkpoint or treat old geometry hashes as evidence of the
new generator's correctness. Subsequent checkpoints will record exact tested
commits, failures, repairs, performance comparisons, and remaining limitations.

## Second integration checkpoint

The new publication path prepares exact triangle partitions on workers, including
reindexed entrance material atlases. A live cell remains detached until its
mesh, all collision partitions and native collision preparation are complete.
Entrance replacement retains its atomic terrain/cave ownership transaction.
The in-game opt-in diagnostics panel exports geometry, backend, cache, operation
and frame-spike data; Ctrl+Shift+D opens it and Ctrl+Shift+C copies a report.

Development verification (these are not final release results):

- Warnings-as-errors integration build passed with zero warnings/errors.
- Streaming priority, bounded cache, exact partition and real native collision
  checks passed; the expanded atlas test also passed before the local field
  fixture stopped on an inactive production region. The fixture is now the
  independently confirmed active region (0,0), seed73921; parity rerun pending.
- Thirty-two traversable plans passed finite bounds and discovery-order checks,
  including eight entrance-connected networks below Y=-850.
- A real 1.8m by0.35m capsule walked674.26m into and out of the generated cave.
  Three complete final-mesh routes totaling1175.67m passed4194 clearance/floor
  rays; these isolated results still require the final integrated boundary rerun.
- Canonical terrain intersection checks passed five terrain types, then a
  stricter actual-opening test found transition T-junctions. The shared edge
  subdivision repair is included and under verification; it is not waived.
- Actual compute extraction passed styles0–6 under software Vulkan. Testing
  exposed an async readback ordering bug. Bit-preserving input packing also
  handles the field's full uint seed contract; existing production seeds were
  masked to24 bits, so the old numeric packing was not a demonstrated production
  seed defect. Large-coordinate style7 parity is still pending at this checkpoint.

Saved bakes, complete CI, live rendered ownership and controlled performance
comparisons remain outstanding. Main has not been merged.

## Third integration checkpoint

The first stationary entrance exposed a real scheduling deadlock: its hidden
columns were reserved, but neither a committed cut nor a lookahead request yet
registered their canonical terrain rims. Publication required those same rims.
Rim dependencies now include reserved columns and are registered before terrain
worker admission, independently of preview initialization and camera motion.
The exact attached, visible, unmorphed one-metre geometry predicate remains in
place. A rendered run progressed from zero to all 15 required rims. It also
found a material restoration call against a retired terrain mesh with no
remaining surfaces; that lifecycle guard is repaired.

Interior and entrance uploads now share one per-frame cave allowance. A large
native operation can exceed its remaining slice, but it prevents further
publication in that frame. Work resumes with a fresh allowance on the next
frame. The first authoritative local scope covers the player's actual cell;
predictive expansion reuses complete regional plans afterward. Background
discovery does not regenerate owners already being built by that local task,
and incomplete legacy discovery previews cannot replace its authoritative field.
The diagnostics now distinguish actual thread CPU time from elapsed engine
process/render time, and record observed garbage-collection pauses.

Development verification and remaining failures:

- Integration builds passed with zero warnings/errors. The stationary first
  entrance, shared publication allowance, priority, cache, exact mesh/atlas
  partition and native floor checks passed 1,093 assertions. The next expanded
  local/predictive/full decorated-mesh parity test is saved but not yet run.
- The earlier production local/full parity run passed 2,538 assertions,
  including byte-identical final decorated meshes for two cells. Specialized
  crystal/magma scoped-relief tests exposed and repaired a separate global
  biome-floor parameter leak; remote owners no longer alter local geometry.
- The live headless entrance now opens, but still fails its existing timing
  gate. Two contended development runs measured 25.156s and then 14.862s to
  opening. They are not controlled before/after benchmarks and do not certify
  acceptable cold latency. The 960x540 software-rendered run completed only
  about 50 frames before its 90s timeout; its renderer timings dominate and
  cannot establish physical GPU frame rates.
- Actual canonical portal tests pass local flat, hillside, cliff, mountain
  and coastal cases, adjacent openings, native cap collision and a 10km cliff.
  The large-coordinate mountain case exposed an ownership filter that rounded
  a triangle centroid onto the neighboring column. The double-precision
  centroid repair is saved and its full matrix rerun is pending. The original
  missing edges and executed assembly identity are retained in the evidence
  directory; development source hashes are not a frozen-build proof.
- The original complete walking cohort found two collision-facet defects that
  scalar centreline tests missed. A raised neighboring support could enter the
  same two-metre tetrahedron across a lane or beyond a route endpoint. The
  bounded admission guards now cover both influences. The fixed focused cases
  passed; complete decorated collision coverage is still running. Before/after
  triangle and scalar evidence is retained rather than replacing the failures
  with graph-only checks.
- GPU production eligibility and native collision parity are being validated
  in an isolated snapshot. Remaining buffer-growth lifetime and extreme-world
  checks must finish cleanly before that snapshot is integrated.

This remains a recovery checkpoint. Cold latency, complete decorated traversal,
strict large-coordinate boundary/GPU tests, actual rendered inspection, saved
bakes, controlled performance comparisons and full CI are outstanding. Main
has not been merged.

## Fourth integration checkpoint

Traversal revision 4 and world layout 31 are frozen for final geometry surveys.
Deterministic shared border ports now join independently planned neighboring
networks without changing their finite 320 m influence bound. The complete
32-plan survey and the 40-pair connector survey pass; the latter measures
5,274 m of final decorated routes with 19,050 native collision rays. The
separate complete 32-synthetic/eight-production decorated-region survey runs
as four immutable-assembly shards. A standalone C# merger rejects missing,
duplicated, altered or mixed-identity receipts and applies every original
global admission, diversity, deep-route and production-traversal gate.

The canonical matrix passes 3,577,188 rendered assertions after correcting
the mountain camera. Exact double-precision centroid ownership, complete
edge incidence, removal of exact opposing zero-volume faces and delayed
collinear-face repair fix the observed boundary defects without moving
canonical coordinates. The newly translated mixed-opening/frontier case then
exposed a degenerate face near 10 km; its investigation remains a merge gate.
See `CANONICAL_BOUNDARY.md` and the retained red/green
reports for measured vertex, triangle and physical collision errors.

The asynchronous compute path passes 12,177 checks on frozen layout 31, with
1,432/1,639 indexed production cells eligible (87.37%); exact roof and
source-scoped chamber-relief cases select CPU. Sampled current production
cells retain 27.8–79.4% of unique GPU-generated crossings after required
face/precision corrections (the small flat chamber needs the most repairs); final relaxation, production
normals and exact terrain/roof/shore cases remain explicit CPU work. Completed
software-adapter timings, concurrent readbacks, cancellation, queue bounds,
precision regressions and all fallback reasons are documented in
`GPU_COMPUTE.md`. No physical-GPU speedup is claimed.

Publication now separates material creation, mesh upload and collision-shape
construction into distinct budgeted operations. Atlas classification runs on
workers. Diagnostics include same-thread worker CPU/allocations, collection
delay and optional device timestamps; the normal disabled path omits those
measurements. Live workers safely share the retained immutable terrain
snapshot; independent disposal and exact-sample checks pass 2,587 assertions.

The first settled actual-game shallow survey passes 4,920 checks at its fixed
eye with 99 resident cells, 95 wanted cells, no pending work and six cardinal
rays hitting cave collision. The earlier black closures disappear once
neighbors publish. These software-rendered views still show coarse facets and
repeated entrance-corridor shapes; mid/deep views and broader natural-variety
assessment remain required.

All nine startup maps and six owner entrance bakes were regenerated from an
empty cache and verified in a fresh process (226 assertions). A live profile
then found that local discovery bypassed the startup-map check, spending
5.924 s of worker CPU on a needless regional rebuild. The scheduling guard
now gives the existing validated-map check its first lane. Its live latency
rerun reaches an opening in 4.269 s, or 3.711 s after the ground appears.
Both this contended run and the 16.179 s pre-fix opening fail the unchanged
three-second relative-to-ground gate and are retained as failures.

The graphical editor probe exposed legacy GDScript/C# type-inference errors;
explicit return types repair those bridges. A subsequent native launch crash
was in the test harness: Godot 4.6.1 retains quotes in its editor argument
splitter, so the log-file argument contained literal quote characters. After
correcting that argument, real editor Play/Stop cycles reach startup and
active cave work and a published entrance. All three child cycles pass, but
outer editor teardown emits an Android editor-settings access error after
completion. Proper editor-close teardown and the final-runtime rerun remain
pending. This is distinct from the standalone lifetime checks.

This checkpoint is not a merge candidate. Final decorated coverage, new
platform-specific layout baselines, full CI, controlled cold/warm/flight and
revisit measurements, final editor cycles and remaining rendered surveys must
pass before main is updated. The checkpoint explicitly requests independent
Linux/Windows layout captures and a reproducible CI bake/verify commit on this
development branch. That asset job refuses a changed branch head and uses a
normal fast-forward push.
## Concurrent closeout work retained during integration

Source-level repairs since a6a049b (not yet executable validation):

- Compute: retire uniform sets before replacing their bound buffers, keep allocations consistent on failure, register cancellation before enqueue, and reclaim completed queue entries before refusing admission. Eligibility uses local chamber relief, not unrelated regions' aggregate relief. Regression fixtures exercise coarse-to-fine slot growth and scoped relief.
- Local/forecast geometry: require authoritative finite owner coverage before a forecast portal can publish; distinguish unstamped maps with the same region coordinates. Added forecast/full mesh and coverage checks.
- Streaming: retain the current authoritative local bundle during its near-entrance publication when a complete regional result arrives. Retain the full result in the cache and promote when publication finishes or the actor leaves local coverage. Avoid duplicate forecast compilation and prevent background halo work competing with the first local scope under surface demand.

These changes do not by themselves prove the entrance latency or rendered quality gates pass. New bakes, strict collision/mesh checks, rendered and software-Vulkan tests remain required.

## Failed-regression repair checkpoint

The original closeout run 47715243444 tested 094f1f88, not the
subsequent revision-4 runtime. Its failures remain recorded. Run 47718197623
on 53bcacc passed C# compilation, independent Linux and Windows layout capture,
and startup-asset regeneration/verification. Run 47719027417 recovered those
capture reports and the original failure receipts without recalculating expected
hashes on the candidate runtime.

- Revision-4 graph fixtures now pin the independent platform-specific hashes
  and payload lengths; historical cohorts are retained. No runtime tolerance,
  timing threshold or platform rejection is removed.
- A full interior ready queue no longer prevents independent entrance or
  discovery work. Above-ground publication gives the entrance first use of the
  shared budget; underground traversal retains priority. Actual entrance lane
  demand participates in the existing bounded worker allocator. A nearby active
  entrance cannot be displaced by a speculative forecast.
- Exact collinear terrain-to-wall edge splits retain the middle vertex by
  subdividing the incident wall triangle, preserving the original perimeter,
  plane and winding. Mixed-boundary regression coverage exercises this case.
  Successfully repaired wall faces are not retried as terrain faces. Entrance
  bake geometry revision 5 invalidates old mesh caches without changing the
  revision-4 region graph.
- The closeout matrix consumes the single verified bake artifact from its own
  run, preventing stale assets in live timing tests. It also executes the
  canonical boundary scene with a renderer and preserves screenshots and
  semantic failure evidence.

The new repairs require the fresh closeout results. No claim is made that
strict live latency, rendered quality, full collision coverage or Windows
editor teardown are fixed before their respective checks pass. Main remains
untouched.
