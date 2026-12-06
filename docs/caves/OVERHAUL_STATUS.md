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
  exposed an async readback ordering bug and loss of low seed bits during input
  packing; both are repaired. Large-coordinate style7 parity is still pending.

Saved bakes, complete CI, live rendered ownership and controlled performance
comparisons remain outstanding. Main has not been merged.
