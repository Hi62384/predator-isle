# Predator Isle — Terrain Performance, Streaming, Rendering, and Stability Repair

**Repository:** https://github.com/Hi62384/predator-isle
**Target branch:** `main`

## Objective

Investigate and comprehensively fix the current terrain generation performance, chunk scheduling, streaming, rendering, mesh integrity, and game stability issues.

**Do not overhaul or improve the procedural cave-generation architecture in this task.** Cave topology, entrance designs, chamber generation, geological morphology, cave diversity, and cave traversability will be addressed separately.

You may modify cave streaming, scheduling, caching, mesh extraction, resource management, collision publication, and terrain integration where necessary to fix performance or technical defects. Do not intentionally change the generated cave layouts or their design.

Start by inspecting the latest remote repository, recent commits, existing tests, and `AGENTS.md`. The last inspected commit was `e6cee6926a680ca4d77893204673d366150698a2`, but verify the current state before proceeding.

All new runtime implementations and migration checks must be written in C#. Shader changes should use the appropriate Godot shader language. Do not reuse the Hoogie project or its assets.

## 1. Fix the Godot editor crashing when launching the game

The Godot editor has crashed when pressing F5 to launch the game.

Investigate the actual cause rather than assuming it is a particular system.

Inspect:

- `WorldStartup.cs`
- `TerrainShaderPreparation.cs`
- `TerrainPhysicsPreparation.cs`
- `TerrainRingStream.cs`
- `ChunkTerrain.cs`
- `CaveStreamer.cs`
- GPU resource initialization and destruction.
- Native Jolt collision preparation.
- Worker thread initialization, cancellation, and shutdown.
- Resource ownership and disposal.
- Renderer initialization and shader compilation.
- Peak startup memory consumption.
- Embedded game execution within the Godot editor.

Investigate potential race conditions, use-after-free errors, invalid native resource references, unsafe thread interactions, deadlocks, and memory exhaustion.

Add useful startup diagnostics that identify the last completed initialization stage and provide enough information to investigate native crashes.

Ensure that closing, restarting, or interrupting the game during terrain and cave generation does not cause crashes, hangs, resource leaks, or invalid worker operations.

Where possible, reproduce and verify the issue using Windows Godot, both through embedded F5 execution and standalone execution. Test repeated launch and shutdown cycles.

Do not claim the original crash is fixed unless sufficient evidence supports that conclusion. If Windows execution is unavailable, perform all available repository-side investigations and tests and report the remaining platform-specific verification.

## 2. Repair the terrain chunk generation priority system

The current chunk scheduler frequently generates distant chunks while much closer chunks remain missing or unfinished.

Some chunks around the player appear only after chunks farther away have generated. This is unacceptable.

Inspect and repair:

- `TerrainRingStream.cs`
- `ChunkTerrainRings.cs`
- `TerrainPrefetch.cs`
- `TerrainLocalPublication.cs`
- `ChunkTerrainFlightSurface.cs`
- All related terrain scheduling, preparation, collision, and publication systems.

Replace inappropriate round-robin scheduling and stale distance priorities with a dynamic, dependency-aware scheduling system.

The general priority order should be:

1. Missing terrain and collision directly beneath the player.
2. Missing nearby terrain chunks, prioritized by their actual distance from the player.
3. Dependencies preventing nearby completed chunks from becoming visible.
4. Remaining nearby terrain ring chunks.
5. Essential nearby cave surface and collision integration.
6. Predictive prefetching.
7. Distant terrain generation.
8. Nonessential speculative generation and refinement.

Account for genuine dependencies when determining effective priority. A dependency required to publish nearby ground should inherit the priority of that ground.

Update priorities according to the player's actual current position, not merely the camera position recorded when the terrain ring was last recentered.

Do not allow speculative generation or distant work to monopolize workers while urgent nearby terrain remains missing.

Ensure that every priority level eventually receives processing time when higher-priority demand permits.

### Preserve the nested terrain ring architecture

Do not replace or fundamentally alter the requested ring layout:

- Ring 1: 32 × 32 metre chunks.
- Ring 2: 160 × 160 metre chunks.
- Ring 3: 800 × 800 metre chunks.
- Ring 4 and subsequent distance layers: 4,000 × 4,000 metre chunks.

Preserve the independent ring recentering behaviour. Each ring must update only when the player reaches its designated outermost recentering layer.

Reprioritizing existing work must not unnecessarily recenter rings, regenerate terrain, invalidate cached numerical products, or discard completed meshes.

## 3. Eliminate terrain-generation stalls

Sometimes terrain generation appears to stop completely for several seconds before continuing.

Investigate all causes of these stalls, including:

- Worker starvation.
- Shared terrain and cave worker capacity.
- Long-running jobs.
- Blocking resource operations.
- Collision preparation.
- GPU request queues and readbacks.
- Excessive synchronization.
- Publication dependencies.
- Repeated cancellation and rescheduling.
- Main-thread uploads.
- Terrain stitching.
- Cave surface transactions.
- Resource disposal and garbage collection.
- Incorrect underground detection.

In `CaveWorkload.cs`, discovery currently checks its time budget between operations, but an individual operation can generate an entire geological region.

Ensure that expensive discovery work can cooperate with cancellation and scheduling without changing its deterministic generation results. Where necessary, divide execution into resumable stages while preserving the existing cave-generation algorithms and output.

Implement a coordinated workload scheduler that guarantees sufficient capacity for urgent terrain generation.

Terrain generation must not be globally blocked by unrelated cave discovery, entrance preparation, or collision jobs.

Avoid unnecessary idle periods when runnable work exists. If work must wait, track and expose the specific dependency responsible.

## 4. Fix terrain publication and visible chunk ordering

Generation completion and visible publication are currently separate processes. A chunk may finish its numerical generation but remain hidden while the system waits for other resources.

Inspect `TerrainLocalPublication.cs`, `TerrainRingStream.cs`, and `ChunkTerrainRings.cs`.

Improve the system so that:

- Completed nearby chunks become visible as quickly as safely possible.
- Unrelated terrain can publish independently.
- Missing distant chunks do not delay completed nearby chunks.
- Collision preparation is scheduled early enough to prevent unnecessary publication delays.
- Recentring does not repeatedly invalidate reusable publication work.
- Terrain ownership remains correct across all rings.
- Old terrain remains visible until its replacement is ready.
- Lower-resolution terrain can temporarily provide safe coverage where higher-resolution terrain is not yet available.

Do not introduce terrain overlap, z-fighting, cracks, visual holes, missing collision, or inconsistent ring ownership.

Restrict cave-related publication dependencies to the specific terrain regions they actually affect.

Do not unnecessarily group multiple unrelated cave entrances or terrain patches into one mandatory publication transaction.

Keep the ground intact until a corresponding cave entrance has its replacement mesh and collision ready. Publish the terrain opening, cave lining, and replacement collision atomically.

Remove unnecessary global startup dependencies on cave discovery so ordinary terrain can begin appearing as soon as it is ready.

## 5. Greatly improve terrain generation speed

Audit the entire terrain generation pipeline and identify its largest performance bottlenecks.

The previous benchmark reported:

- First visible terrain increasing from approximately 942 ms to 1,282 ms.
- Complete initial terrain generation increasing from approximately 7,980 ms to 8,451 ms.
- Requested terrain patches increasing from 63 to 299.
- Canonical terrain evaluations increasing from approximately 464,000 to 787,000.

These measurements used an older baseline and do not independently establish which individual changes caused each regression. Perform additional comparisons against the immediate pre-cave-overhaul revision and other relevant checkpoints.

Investigate and optimize:

- Redundant height, biome, slope, normal, curvature, and material-control sampling.
- Repeated terrain generation across ring transitions.
- Unnecessary terrain refinement.
- Excessive collision preparation.
- Expensive terrain stitching and ownership calculations.
- Repeated noise evaluations.
- Unnecessary resource duplication.
- Excessive managed and native allocations.
- Cache eviction and regeneration.
- Worker initialization overhead.
- GPU upload and readback overhead.
- Shader compilation.
- Repeated scene-tree operations.
- Cave-related terrain refinement and surface-cut reservation sizes.

Reuse immutable numerical products wherever possible. Preserve reusable work across movement, cancellation, and recentering.

Avoid refining entire cave-opening bounding rectangles when only a smaller conservatively determined region requires refinement.

Evaluate GPU acceleration wherever it provides a genuine end-to-end improvement. Do not assume that moving work onto the GPU automatically makes it faster.

Ensure optimizations apply to the shared terrain architecture and every biome, not just grass.

**Improve generation throughput and frame rate simultaneously.** Do not improve FPS by dramatically slowing generation, and do not improve generation speed by causing severe frame-time spikes.

Do not artificially improve benchmark results by reducing terrain detail, render distance, collision coverage, biome complexity, or existing functionality.

## 6. Correct underground detection and cave streaming interference

`ChunkTerrain.cs` currently pauses surface generation when the camera is considered underground.

`CaveStreamer.cs` determines underground interest primarily by comparing the player's vertical position against the sampled terrain height.

This can incorrectly classify the player as underground and unnecessarily interrupt surface generation.

Implement more reliable underground-interest detection using actual cave-field membership, relevant loaded geometry, and streaming state.

Ensure that:

- Ordinary surface movement does not accidentally suspend terrain generation.
- Briefly crossing below an approximate terrain height does not trigger persistent underground mode.
- Players approaching cave exits have the necessary surface terrain loaded.
- Surface and underground streaming cooperate without unnecessary resource competition.
- Underground exploration does not generate irrelevant distant surface terrain unnecessarily.
- Transitioning between surface and underground locations does not repeatedly cancel useful work.

Preserve the current cave layouts and generation behaviour.

## 7. Fix cave streaming artifacts and mesh integrity issues

There have been black surfaces, blue faces, missing geometry, and flashing entrances in and around caves.

Inspect:

- `CaveStreamFrontiers.cs`
- `CaveMesher.cs`
- `CaveMeshRelaxation.cs`
- `CaveRenderIndex.cs`
- `CaveSurfaceRenderer.cs`
- `CaveSurfaceTransaction.cs`
- `CaveStreamer.cs`
- Related terrain-cut and collision systems.

Determine whether each artifact originates from:

- Temporary streaming boundaries.
- Missing neighboring cells.
- Incorrect triangle winding.
- Invalid normals.
- Inconsistent shared-edge sampling.
- Mesh relaxation.
- Backface culling.
- Incorrect material assignment.
- Overlapping geometry.
- Invalid terrain clipping.
- Visual and collision publication occurring at different times.

The black surfaces may be temporary frontier seals created by the cave streaming system. Verify this rather than assuming that every black surface is a frontier.

Improve cave streaming priority and preloading so neighboring cave cells become available before the player reaches temporary boundaries whenever possible.

Remove temporary frontier surfaces and their collision atomically once the relevant neighboring cell is ready.

Do not simply disable safety barriers or remove collision.

Ensure that existing cave meshes remain visually continuous across cell boundaries, without unintended openings into the world void.

These changes must fix technical mesh and streaming defects without redesigning the underlying caves.

## 8. Fix grass biome shading changing with distance

Grass terrain currently appears significantly brighter or differently coloured at a distance. As the player approaches the same terrain, it changes to its normal darker appearance.

This is particularly noticeable on hills and sloped grass surfaces.

Inspect:

- `shaders/terrain_biomes.gdshader`
- `shaders/terrain_material_sampling.gdshaderinc`
- `TerrainRingMeshGeometry.cs`
- `TerrainDistantNormals.cs`
- `TerrainRingHeightFilter.cs`
- `TerrainRingTransitions.cs`
- `ChunkTerrainStartup.cs`
- Terrain material resources and texture palettes.

The current grass shader blends between actual texture samples and hard-coded palette averages using distance-dependent transitions.

At the current production shader quality, these transitions occur between approximately 35 and 70 metres. Higher-quality configurations use different distances.

Distant texture sampling also depends on surface slope through logic such as:

```glsl
float planar = smoothstep(.94, .999, ground_only)
             * smoothstep(.86, .98, n.y);
```

Consequently, sloped terrain can use a substantially different base colour than flatter terrain at the same distance.

### Required solution

Separate material identity and average colour from expensive visual detail.

Ensure that:

- Grass retains consistent average colour and brightness at all distances.
- Distance-based optimization removes fine detail rather than noticeably changing the underlying material.
- Actual texture mipmaps are used appropriately.
- Any simplified palette averages match the actual production textures in the correct renderer colour space.
- sRGB and linear colour-space handling remains consistent.
- Normal-map detail fades smoothly without introducing large brightness transitions.
- Secondary texture sampling can be reduced without changing the fundamental material appearance.
- Grass-to-rock, grass-to-soil, moisture, and other material transitions remain geographically stable.

Also investigate terrain-ring normal and curvature differences.

Near and distant terrain currently derive these values differently, which can change lighting and material classification when terrain LOD changes.

Where necessary, separate stable material-classification controls from geometric lighting normals.

Do not restore unnecessarily expensive full-detail shader calculations at every distance merely to hide this bug.

Verify the correction across Compatibility, Mobile, and Forward+, every terrain quality preset, and both CPU and supported GPU rendering paths.

Inspect other biomes for similar problems and repair shared causes without unnecessarily changing their intended appearance.

## 9. Improve resource and thread safety

Audit the lifetime and ownership of all resources involved in the affected terrain and cave streaming systems.

Pay particular attention to:

- Godot objects accessed from background threads.
- Native physics resources.
- RenderingServer resources.
- Shared mutable state.
- Resource disposal while jobs remain active.
- Cancellation callbacks.
- Deferred scene-tree operations.
- Stale generation results.
- GPU readback resources.
- Mesh, material, texture, and collision caches.
- Shutdown ordering.

Ensure obsolete jobs cannot publish stale resources after the player changes position, changes worlds, or closes the game.

Prevent unbounded cache growth, worker accumulation, memory leaks, and retained native resources.

Preserve renderer compatibility and safe fallback behaviour.

## 10. Add comprehensive diagnostics

Extend the existing terrain streaming debug tools with actionable information, including:

- Current player and ring positions.
- Requested, queued, generating, prepared, staged, and published chunk counts.
- Current effective job priorities.
- Distance of pending chunks from the player.
- Active worker utilization.
- Terrain and cave worker allocation.
- Current worker operation and elapsed time.
- Pending collision preparation.
- Pending publication dependencies.
- Cancelled and reused jobs.
- Cache hits, misses, and memory consumption.
- Time since the last terrain publication.
- Reasons terrain generation or publication is currently blocked.
- CPU and GPU generation timings.
- Main-thread upload and streaming timings.
- Current renderer and shader quality.
- Underground detection state.

Diagnostics should make it possible to identify why a particular nearby chunk has not generated or become visible.

Avoid introducing significant overhead when diagnostics are disabled.

## 11. Testing and verification

Do not rely exclusively on existing tests. Several previously passing tests did not adequately represent the issues experienced during real gameplay.

Add or expand C# tests covering:

### Stability

- Repeated game startup and shutdown.
- Restarting while terrain and cave jobs are active.
- Cancellation during collision preparation and GPU work.
- Resource lifetime and memory growth.
- Windows embedded editor execution where available.

### Terrain scheduling

- Nearby chunks receiving priority over distant chunks.
- Reprioritization during movement without ring recentering.
- Dependency-aware publication.
- Worker utilization and starvation prevention.
- No unnecessary generation stalls.
- Preservation of ring recentering requirements.
- Ordinary movement, direction changes, stopping, and sustained movement.

### Performance

Measure:

- Time to first visible terrain.
- Time to complete nearby terrain.
- Total terrain generation time.
- Individual chunk generation and publication latency.
- CPU and GPU utilization.
- Frame-time P50, P95, P99, and worst-case spikes.
- Memory usage and allocations.
- Cache effectiveness.
- Performance while terrain and cave streaming are simultaneously active.

Use repeatable workloads and multiple runs. Compare against relevant previous commits on equivalent hardware, with equivalent settings and workloads.

Distinguish software-renderer benchmarks from real-hardware performance.

### Mesh and collision integrity

- No terrain coverage holes.
- No unintended cave mesh gaps.
- No missing collision.
- No persistent frontier surfaces after neighboring cells load.
- No entrance flashing.
- No invalid overlapping terrain ownership.
- Stable surface and cave transitions.

### Grass shading

Render the same actual production terrain locations from multiple camera distances and across terrain-ring transitions.

Test flat grass, hillsides, steep terrain, grass-to-rock boundaries, and other biome transitions.

Include the reported grass biome area around:

- X = −7,598, Z = 3,709.
- X = −7,675, Z = 3,688.
- X = −7,704, Z = 3,682.
- X = −8,153, Z = 3,081.

Use the actual world seed and production configuration where possible.

Compare base colour, geometric normals, mapped normals, material weights, and final rendered appearance independently. Distinguish legitimate lighting and atmospheric effects from unintended material changes.

Use actual production textures, not exclusively synthetic test textures.

Test the complete supported shader distance range, including the 35–70 metre and 120–240 metre transitions.

## 12. Preserve existing functionality

Do not remove or regress existing features merely to improve performance.

Preserve:

- All surface and cave biomes.
- Current cave generation algorithms and layouts.
- Existing cave formations and entrances.
- Terrain collision and cave collision.
- Water and biome-specific features.
- Nested terrain ring architecture.
- Terrain render distance and configured quality.
- Deterministic world generation.
- Multiplayer and authoritative collision functionality.
- Supported rendering devices and rendering methods.
- Existing debug and configuration functionality.

Do not unnecessarily invalidate or regenerate the current canonical cave caches. If a technical change requires a cache-format or mesh-payload version update, preserve deterministic cave layouts and verify compatibility.

## 13. Completion requirements

Implement actual production fixes, not prototypes or recommendations.

Work efficiently by batching related investigations and modifications. Run targeted tests first, then comprehensive verification after the related changes are complete.

Push coherent intermediate checkpoints to a dedicated development branch and verify each checkpoint exists on GitHub.

Do not force-push, overwrite unrelated changes, weaken tests, suppress legitimate runtime errors, or manipulate performance acceptance thresholds to obtain passing results.

Fix confirmed issues within the requested scope and address regressions introduced by your changes.

Once all applicable verification passes, merge the completed work into `main`.

Provide a final report including:

- Every issue identified.
- Its confirmed root cause or remaining uncertainty.
- The implemented solution.
- Relevant before-and-after performance measurements.
- Test results.
- Renderer and platform verification.
- Commit hashes and branch information.
- Any remaining limitations.

**Do not consider the task complete merely because the project compiles or existing tests pass. The actual terrain streaming, generation speed, visual consistency, collision integrity, and stability must be meaningfully improved.**

Do not perform any procedural cave-generation redesign, cave-diversity overhaul, entrance-design overhaul, or cave-traversability overhaul during this task. Those changes are explicitly outside its scope.
