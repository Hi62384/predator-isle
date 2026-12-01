# Terrain streaming and stability repair

## Scope and recovery

- Target: `main`; development branch: `dev/terrain-streaming-repair`.
- Verified starting commit: `e6cee6926a680ca4d77893204673d366150698a2`.
- Complete task specification: [specification.md](specification.md).
- Preserve procedural cave algorithms, layouts, entrance designs, biomes, deterministic caches and physical ring sizes (32 / 160 / 800 / 4000 m).
- Repository-side build/runtime verification uses Godot 4.6.1 .NET and .NET 8.

## Confirmed defects being repaired

1. Ring admission used round-robin level ordering, stationary distant reservations and distances frozen at the last recenter. Publication also waited for unrelated cave discovery and distant startup owners.
2. Nearby entrances shared a global support dependency; one incomplete entrance could hold unrelated ground and other mouths.
3. Underground interest was primarily a height comparison and stopped all surface processing, including useful completed work.
4. A cave discovery budget could encompass an entire region operation. Shutdown joined workers without cooperative cancellation through formation and mesh extraction.
5. Grass switched to hard-coded material averages according to distance and slope; those values did not follow production texture mipmaps or the renderer's colour conversion. Material curvature also depended on the mesh footprint.
6. An interrupted startup could resume its asynchronous method against a freed Control. Native shape cleanup could run on a worker; scene teardown did not promptly release several retained work products.

The original Windows embedded F5 crash has not been reproduced: the Windows connector was unavailable at the start of this task. These are verified code defects and lifecycle risks, not proof of that crash's exact native cause.

## Verification in progress

The work is being checkpointed before the complete integration matrix. Do not treat a checkpoint as final performance or platform certification.

Initial targeted results:

- Build with warnings treated as errors: passed.
- Native terrain rings: 6,573,012 checks passed, including live reprioritization without recentering, exact underfoot ownership, local dependency closure and worker reservations.
- Native collision stream: 421 checks passed, including movement, cache return, source invalidation and cancellation during native preparation.
- Actual-world restart: 127 checks passed in headless Linux; four cancelled startup continuations and six worlds stopped with terrain and cave work active.
- Actual OpenGL Compatibility context: available through Mesa llvmpipe (software rendering). This is not hardware FPS evidence.

Full results, measured performance comparisons and remaining platform limits will be recorded here after integration verification.
