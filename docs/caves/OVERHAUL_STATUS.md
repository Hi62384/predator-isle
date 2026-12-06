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
