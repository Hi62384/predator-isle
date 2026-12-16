# Visual overhaul investigation and acceptance gates

This branch tracks the requested ocean, terrain, inventory icon, cave and atmospheric changes. It is not an assertion that the five appearance problems have been fixed.

## Repository state at branch creation

- Base: `main` at `2d83f6602c2f0f4b54484746e74aa057ef622630`.
- The repository tree contains no `AGENTS.md`; follow `README.md`, the existing source-bound validation tooling, and the relevant subsystem documents.
- **Ocean:** `OceanSpectrumSolver.cs` already implements three CPU inverse FFT cascades for wave heights, slopes and an approximate curvature whitecap mask. `OceanSpectrumPlayback.cs` double-buffers snapshots. This does **not** yet implement the full horizontal displacement/Jacobian foam lifecycle from [GodotOceanWaves](https://github.com/2Retr0/GodotOceanWaves). Any imported code must carry its [MIT license](https://github.com/2Retr0/GodotOceanWaves/blob/main/LICENSE) and copyright notice (© 2024 Ethan Truong). Investigate the camera-centred mesh geometry, matching shader coordinates, nearshore atlas boundaries and overlapping water surfaces before blaming streaming.
- **Terrain:** the material system supports explicit-gradient sampling, footprint-dependent mip selection, numerous independently packed biome control channels and copied shader materials. Reproduce the discontinuity at (-3193, 339, 934) while comparing exact terrain-material channels, world coordinates and triangle/LOD boundaries.
- **Inventory:** `ResourceInventoryIcons.Bake` currently creates a `SubViewport` and renders `ResourcePileMeshes.Build` once per item on inventory open. The seven defined resources are wood, stone, iron ore, iron, fiber, rope, leather. Replace these runtime model photographs with original, persistent transparent icon assets and a single shared resource lookup.
- **Caves:** active C# route-first generation uses `CaveNaturalRouting` and `CaveNetwork`. `CaveNaturalRouting.PassageSize` already introduces several sizes and `Create` bends level corridors; graded reaches and geometric cross-sections need direct rendered/collision inspection before modification. Preserve finite-support and traversability assertions.
- **Clouds:** the depth-composite pass already clips raymarch intervals to opaque depth. However `cloud_scene_composite.gdshader` composites the cirrus layer using a camera-altitude conditional and has a broad downward clear-depth path; probe ordering, cloud grain, atmospheric sky-ocean edge and depth precision separately.

## Required verification before closure

1. Render matching before/after frames at every supplied coordinate, with stationary and camera motion/rotation sequences across multiple seeds and renderer/quality profiles. Preserve actual screenshots, not descriptions.
2. Ocean: compare displacement and normal gradients at grid transitions, geometric shoreline connectivity, foam coverage/advection decay, texture periodicity and frame-to-frame temporal stability; profile CPU and GPU and check license attribution.
3. Terrain: compare per-vertex/fragment world sampling, resolved texture LOD and normal continuity on the reported near-camera rectangles/triangles.
4. Inventory: inspect all seven new icons at slot size, verify identical assets across inventory/hotbar/crafting and that opening the UI does not create a mesh-preview viewport.
5. Caves: traverse connected passage networks, profile generation and collision, and compare ceiling/width/floor distributions against the existing cavern baseline.
6. Clouds: verify correct front-to-back optical depth against opaque terrain and ocean while flying below, inside and above the layers, particularly around (X -2956, Z 698, Y 1402/1969) and (X -4220, Z -1064, Y 718/1093).
7. Run relevant focused Godot 4.6.1 .NET native checks, then regression suites, and record performance/frame pacing. Do not call a visual issue resolved solely from static inspection or headless tests.

## Checkpoint status

Investigation started. No renderer or gameplay acceptance has yet been performed.
