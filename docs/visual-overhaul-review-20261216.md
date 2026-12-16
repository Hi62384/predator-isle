# Five-system visual-overhaul review — 2026-12-16

**Development branch:** `dev/five-system-quality-20261216`. **PR:** #40 (draft). This is an implementation and validation checkpoint, **not** a visual acceptance report. Do not merge it based on source inspection or unit tests alone.

## Implemented changes and limitations

- **Ocean:** Continued using the existing CPU spectral cascades. Added horizontal orbital Fourier displacement, Jacobian-driven whitecap injection, persistent foam history with periodic group-velocity advection, bounded decay and reset-on-seek. Credited the GodotOceanWaves MIT implementation in `docs/ocean-upstream-attribution.md` and `licenses/GodotOceanWaves.MIT.txt`. The shader now passes the *post-displacement* world position to depth/refraction. The 128- and 256-interval sea meshes share the same continuous altitude remapping, and wave chop no longer turns off abruptly at the LOD switch. The shallow-water retained mesh clips each triangle against both water ownership and depth instead of OR-ing unrelated corner flags. **Remaining:** full upstream GPU-FFT pipeline, rendered verification of the new double-buffered horizontal orbital displacement textures and their normal/foam consistency, wave/shore field parity across every renderer, large-world seam screenshots, final art direction, and frame timings.
- **Terrain:** Spatial material triplanar layer orientation now uses a smooth signed basis and its mixture uses the *canonical* recorded world-surface inclination rather than a lower-detail ring's lighting normal. This targets triangles or whole regions of different apparent texture despite identical biome data. **Remaining:** verify that the original report at (-3193,339,934) actually corresponds to this cause and compare real terrain material captures, texture filtering and close/far LOD.
- **Inventory:** Replaced viewport rendering of dropped 3D resource props with seven dedicated transparent, authored SVG illustrations, imported/cached as Godot `Texture2D` resources; inventory and hotbar share those textures. **Remaining:** in-engine sizing/color/legibility review on all settings; photoreal artwork quality remains subjective and these are vector illustrations, not photoreal raster paintings.
- **Caves:** Added more low/tight passages and reduced repetitive roof height; retained uncommon broad vaults; made excavated micro-chambers more common than major cavities. Extended bounded side-route branching and cross-gallery links, admitted only by existing slope/roof/floor/support solver. **Remaining:** confirm cave collision/traversability, cavern retention, morphology statistics, generation cost and real-world entry location from rendered captures.
- **Clouds:** Removed the altitude-triggered front/back composite switch in both the sky and foreground shaders. The ray's actual intersection distance now orders high and low cloud layers. Jitter samples are world-shell-anchored and bilinear rather than nearest-pixel noise, with increased distant step budget and reduced per-step phase jitter. **Remaining:** full volumetric occlusion with opaque terrain, time-varying blur/noise while flying, atmospheric horizon alignment, performance.
  
## Mandatory acceptance repros

| System | World-space camera location | Inspect |
|---|---|---|
| Terrain | X -3193, Y 339, Z 934 | Four camera headings, nearby texture triangles and rectangular patches, two terrain detail levels, fly/walk through LOD transition |
| Caves | X -3382, Y -2, Z 1040 | Ceiling/width variation, adjacent fork links, non-repeating floor levels, floor/ceiling collisions, entrances |
| Clouds | X -2956, Z 698 at Y 1402 and Y 1969 | Cloud depth ordering, pixels while yawing/pitching, crossing layers continuously |
| Clouds | X -4220, Z -1064 at Y 718 and Y 1093 | Terrain obscuration through cloud volumes, distant lighting line and horizon |
| Ocean | Player's position, shallow coasts, altitude 35m, 135m, 338m, 900m and higher | Sub-camera seams, water geometry/normal/foam consistency, shoreline wetness/refraction, cloud-and-sea horizon |

Repeat with at least seeds 73921 and 2092322397, graphics presets Low/Balanced/High, gl_compatibility/mobile/forward_plus where supported, with motion sweeps. Capture before/after view pairs and frame time distributions. Use **actual game render output** rather than design mockups.

## Test sources / evidence

`dotnet build PredatorIsle.csproj --configuration Debug --nologo -warnaserror` and `dotnet build tools/csharp-runner/PredatorIsle.Checks.csproj --configuration Debug --nologo -warnaserror`.

For engine-enabled runners:

```sh
dotnet run --project tools/csharp-runner/PredatorIsle.Checks.csproj -- ocean-surface ocean-reference gpu-materials terrain-material-distance
dotnet run --project tools/csharp-runner/PredatorIsle.Checks.csproj -- player-world-visual
```

Also use the existing GitHub Actions cave-mesh evidence, procedural cave quality, atmospheric sky, inventory visual and terrain/sea frame pacing jobs. `.github/workflows/visual-feedback-validation.yml` is enabled on this development branch to upload actual GL/Mobile/Vulkan screenshots and logs without changing `main`.

**Status at this checkpoint:** changes published to GitHub; not locally rendered or benchmarked because the connected desktop Godot/.NET test runner is unavailable. GitHub Actions jobs had been queued, not proven passing. Even a complete CI pass would not establish the subjective ocean/terrain visual-acceptance requirements.
