# Visual-systems overhaul investigation (2026-12-16)

This checkpoint records the requested five-part visual overhaul without claiming that a code or screenshot fix has been verified.

## Repository inspection
- `main` baseline: `2d83f6602c2f0f4b54484746e74aa057ef622630`.
- No `AGENTS.md` occurs in the recursively listed `main` tree (13,188 entries).
- A separate active branch `dev/ocean-terrain-caves-clouds-icons-20261216` already contained five commits and modifies inventory illustrations and cloud compositing. Do not overwrite or force-push its work.
- Runtime uses Godot 4.6.1 .NET; the C# systems are authoritative.
- `scripts/csharp/terrain/OceanSpectrumSolver.cs` already contains an independent CPU inverse-FFT sea with three spectral bands, Hermitian packing, slopes, and curvature-derived whitecap proxies. Actual third-party code is **not** yet imported; previous assertions that the repository has only sinusoidal water are inaccurate.
- `scripts/csharp/player/ResourceInventoryIcons.cs` on main bakes icons from dropped 3D models in a temporary viewport, matching the reported problem. Inventory defines seven resources: wood, stone, iron ore, iron, fiber, rope, leather.
- `shaders/cloud_scene_composite.gdshader` uses opaque depth to clip low-cloud raymarch but also combines high/low in an altitude-dependent order; independently investigate occlusion and high cirrus depth.
- Upstream `2Retr0/GodotOceanWaves` is MIT-licensed and includes compute FFT butterfly, spectrum modulation, unpack and transpose shaders. Preserve the upstream LICENSE and author attribution before any code is incorporated.

## Required implementation sequence
1. Capture reproducible baseline screenshots and movement sequences at the supplied ocean, terrain, cave and cloud coordinates. Include different seeds, graphics presets and altitudes.
2. Trace ocean mesh overlap, precision, shader texture-space, LOD continuity and shore/offshore phase agreement before replacing simulation. Compare FFT results against known spectral direct sums.
3. Trace terrain biome weights, material sample coordinates, vertex interpolation, normal continuity and LOD derivatives at X -3193, Y 339, Z 934.
4. Bake or import **original** transparent illustrations for all seven resource kinds and verify real in-engine screenshots and size/alpha. Avoid coupling their UI to dropped meshes.
5. Alter cave topology and true SDF/mesh cross sections rather than surface texture; retain passage clearance and existing cavern variety. Test at X -3382, Y -2, Z 1040.
6. Correct cloud occlusion with depth-aware optical integration, motion stability, and horizon blending at the specified high-altitude positions.
7. Run targeted C# checks, then full `dotnet run --project tools/csharp-runner/PredatorIsle.Checks.csproj -- all`, rendered captures, gameplay navigation and profiling, recording failures honestly.

## Verification state
Source inspection only. No Godot renderer or .NET SDK is present in the current execution container. No screenshots, performance profiles, gameplay simulations, or C# regression runs have been performed. No visual issue is marked fixed.

This checkpoint is intentionally isolated from the other simultaneously advancing development branch.
