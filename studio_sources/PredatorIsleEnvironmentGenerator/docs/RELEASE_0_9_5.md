# Environmental Prop Studio 0.9.5 — performance release

This document supersedes older checkpoint acceptance summaries for the 0.9.5 deliverable. Historical reports and the immutable 0.9.4 snapshot remain evidence of their own versions, not current timings.

## What changed

- Medium is the game-default geometry preset. High is optional close-up detail. Every family still generates real lower-complexity LODs, including previously identical crystal levels where reduction is possible.
- Bundled leaf/petal meshes keep their authored outlines, UVs, normals, placements and materials while removing unnecessary interior tessellation. Custom component replacements bypass this optimization. High broadleaf crowns use a bounded, distributed sample; high fern pinnae use the existing authored alpha masks.
- Branch/cable sampling follows radius and curvature. Structural branch paths, large outlines and animated/resource/interaction metadata are retained.
- Gravel/placer hosts share an aggregate triangle allowance rather than tessellating every pebble as a hero boulder. Mineral regions remain real host surface partitions. Far smaller micro-erosion is reserved for closer detail; geodes no longer build an unused host first.
- Sponge contours use shared cube-edge vertices at the same scalar-field resolution. Pores/canals are preserved, with exact influence-bound culling accelerating field evaluation. Closed directed topology is checked, not assumed. Organic clusters retain member counts while allocating detail by size.
- Runtime cache identities include resolved botanical component content, so changing an authored/imported component cannot silently reuse baked old foliage. Infected vegetation still attaches growth to structural wood/stems, not newly compacted raw leaf meshes.
- The UI displays current worker plus assembly CPU time, explicitly distinguishing fresh, memory and disk routes. The old raw-geometry-only/stale-cache timer is no longer presented as end-to-end performance.
- **Benchmark this computer…** launches a separate process and writes hardware, fresh/cache and main-thread assembly results. No editor, Blender or separate setup is required for the Windows executable.

## Preserved functionality and limits

The catalogue remains 870 definitions: 500 procedural and 186 assembled hybrid definitions are available; 184 definitions still require 174 missing external models. Missing dependencies remain explicit, with no substitute primitives. Imported assets are measured/warned, never silently decimated; their arbitrary content is not covered by the generated-catalogue budget guarantee.

UVs, PBR maps, normal-map export repair, imported component overrides, save/load, cancellation, deterministic variants, GLB/GLTF/OBJ/Godot exports, inactive collision proxies, resource persistence and spatial MultiMesh/LOD integration remain supported. The 12,500-instance demo fixture is rebuilt from 0.9.5 meshes. Its shared resources and LOD switching are tested as CPU data/submission, not as visible GPU frames.

A subsecond build is not hitch-free 60 FPS. Prepare a bounded variant pool asynchronously and instance it; do not rebuild unique meshes for every visible object or frame. Texture overdraw, materials, shadow passes, active physics and GPU memory remain target-game concerns. Per-family triangle/surface targets are visible planning warnings, not universal engine limits.

Realism was compared using actual exported GLBs, the same DNA and fixed shared camera/lighting, not regenerated concept art. Fewer triangles trade some small-scale geometric detail for portable normal/alpha maps. This is a representative game-prop baseline, not photogrammetry or individual art sign-off for all 686 generated definitions.

The Windows PE uses the official Godot 4.6.3 template. Its exact embedded package is exercised using matching Linux Godot in an isolated directory. Native Windows GUI launch, visible GPU performance, and integration into the user's existing Predator Isle game remain unverified. The executable is unsigned; normal platform security policies should remain enabled.

## Evidence

- `reports/regression095_suite.json`: 15 isolated-profile regression stages, strict error scanning and unchanged production source hashes.
- `reports/dense_scene_benchmark.json` and `reports/dense095_guard.json`: rebuilt dense fixture, true LOD/culling, shared meshes, persistence and CPU timings.
- `reports/independent_perf_audit_candidate095_frozen_sources.json`: exact independently frozen source identities.
- `reports/independent_perf_visual_pairs.json`: same-DNA 0.9.4/0.9.5 exported mesh paths, counts and hashes.
- `reports/botanical_budget_tests.json`, `reports/geology_budget_tests.json`, and organic runtime/topology reports: family limits and geometry correctness.
- `reports/organic_sponge_numeric_stability.json`: seven extremely small but valid high-sponge triangles in one sample. Actual float32 GLB has no zero-area/duplicate-position faces; well-conditioned angles and closed topology are retained. Tiny area is reported as an advisory, not hidden or removed at the cost of holes. Any later lossy position quantization needs its own validation.
- `reports/release_artifact_verification.json` and `reports/packed_release_performance.json`: exact exported executable package and its representative fresh/cache probe.

See the final independent performance summary alongside this file for observed CPU distributions, all tested quality levels, explicit budget exceptions, hardware and measurement limits. Cloud timings do not establish an “average computer” guarantee.

## Final packaging and LOD corrections

Godot normally packs imported OBJ meshes without the original OBJ text. Four byte-identical `.obj.txt` companions are therefore included for the authored compact-leaf/petal parser; the original is preferred when present, the fallback requires the same known content hash, and custom replacements are never substituted. Five same-DNA full-application tests compare source versus the exact embedded EXE. The original/companion templates and custom bypass are also checked independently.

The final all-catalogue LOD audit found four loose-fragment profiles whose medium mineral coating was denser than high. A narrow medium-coating cap corrected six affected profiles without changing the accepted high meshes or rendered gallery examples. All 29 loose-fragment definitions × three LODs × three seeds were retested (261 cases). The exact packaged EXE additionally matches source mesh-buffer hashes for all six changed profiles × three LODs × three seeds (54 cases), with monotonic triangle counts.

Audit provenance explicitly distinguishes the exhaustive frozen geometry matrix from these narrow follow-up fixes and their targeted retests. It does not pretend all measurements were collected in one run of the final hash.

A stress-only crystal-host advisory remains at an extreme 12× height stretch: three averaged smooth normals oppose local facet normals. They are finite/unit length and already use the proper inverse-transpose transform; this behavior is also present in the previous release, not new winding corruption. Default catalogue geometry passes the normal/winding checks. Avoid that unrealistic distortion for production assets or re-author the host smoothing for it.
