# Visual systems overhaul — investigation and verification

This branch tracks five connected rendering and world-generation tasks. **No visual defect is considered fixed without comparative rendered evidence.**

## Repository instructions and baseline
- The tracked `main` tree at `2d83f6602c2f0f4b54484746e74aa057ef622630` contains no `AGENTS.md` (including nested paths). The project README requires Godot **4.6.1 .NET** and .NET 8, with Godot/C# validation via `tools/csharp-runner/PredatorIsle.Checks.csproj`.
- Do not replace or modify unrelated systems; `main` stays untouched.
- Current ocean is **not merely a handful of sine waves**: `docs/dynamic-ocean-spectrum.md` records a CPU-generated, time-evolving, three-cascade FFT with height, negative Laplacian, analytic slopes, and prefiltered crest coverage. `shaders/ocean_wave_field.gdshaderinc` shares those textures between ocean, breakers and spray. This must be evaluated against the upstream **GodotOceanWaves** GPU compute pipeline before any invasive swap.
- Upstream reference: https://github.com/2Retr0/GodotOceanWaves (MIT, copyright © 2024 Ethan Truong). If source is imported, preserve its full LICENSE and original copyright notice.
- `CavePassageProfile.cs` already varies the cross-section and floor, but its explicit traversal envelope and `Bounds` pair are safety-critical; changing geometry without matching bounds and traversability checks risks missing cave surfaces.
- `cloud_scene_composite.gdshader` already clips low clouds to opaque scene depth but contains conditional high/low cloud ordering at altitude 9 km. Inspect this with ray-compositing and depth tests; never claim it is resolved solely by changing that condition.
- `terrain_material_sampling.gdshaderinc` uses a footprint-dependent shortcut and exact endpoint sample pruning. Discontinuities should be reproduced with material/LOD debug views before attributing them to chunk seams.

## Reproduction matrix
| System | Location / view | Required checks |
| --- | --- | --- |
| Ocean / coastal | Player-level shoreline and deep sea, moving and stationary | Geometry/LOD edges, near-surface patterns, foam travel/decay, offshore transition, transparency, frame pacing |
| Terrain | X -3193, Y 339, Z 934 | Same-biome rectangular/triangular discontinuities while moving, LOD changes and at different graphics settings |
| Items | Inventory, hotbar, crafting; every item kind | Dedicated transparent icon sources, consistent size, cached use independent of dropped meshes |
| Caves | X -3382, Y -2, Z 1040 | Cross-section distribution, network branches, physical traversal, collision, multiple seeds and depth |
| Clouds | (-2956, 1402/1969, 698), (-4220, 718/1093, -1064) | Moving camera, high/low/inside cloud, terrain occlusion, horizon at multiple conditions |

## Acceptance gates
1. Establish comparable **before and after actual Godot-rendered screenshots and moving-camera sequences**, with captured location, seed, graphics settings and camera direction.
2. Test multiple seeds and visual profiles, including a low-quality mode.
3. Run targeted checks first, then a whole-system regression suite; record exact commands and results.
4. Profile CPU/GPU/frame-time variance, memory and longer play movement; record measurements rather than inferring performance.
5. Publish scoped commits and confirm the branch head on GitHub after every checkpoint.
6. Keep any incomplete or unverified category explicitly open in this document and in PR status.

## Status
- [x] Inspected main-tree contents and read project launch/test instructions.
- [x] Identified the established CPU FFT ocean and upstream GPU FFT candidate.
- [ ] Ocean / foam integration and end-to-end visual acceptance.
- [ ] Terrain material discontinuity repair and visual acceptance.
- [ ] Original dedicated item icon images and complete UI adoption.
- [ ] Cave passage/network geological overhaul and traversal acceptance.
- [ ] Cloud compositing / temporal stability / horizon overhaul and visual acceptance.

This file is an investigation checkpoint, **not** evidence that any of the requested five fixes are implemented.
