# Predator Isle

Open `project.godot` in **Godot 4.6.1 .NET** and press **F5** to run the game.
On Windows, double-click **Open Predator Isle.cmd** to build and open the bundled
.NET editor. Opening the project with the standard Godot editor reports
"No loader found" for `.cs` files and cannot launch the game.
Double-click **Run Predator Isle.cmd** to build when inputs have changed, refresh C# registrations and
run the game directly with the bundled .NET engine. This also repairs a missing
C# project flag after the standard editor has saved the project. A "newer scene
format" alert for `world_startup.tscn` can be the standard editor failing to load
its C# script; the scene uses the supported Godot 4 text format.
The standard editor cannot run the migrated C# systems. Install the .NET 8 SDK
and build `PredatorIsle.csproj` before running outside the editor. The local
.NET editor is under `.tools/Godot_v4.6.1-stable_mono_win64/` on this workstation.
The launch scene is `scenes/world_startup.tscn`; the world is `scenes/main.tscn`.

All 142 original runtime modules have C# implementations and bindings under
`scripts/csharp/`. Original GDScript remains as comparison/compatibility source.
The last completed 15-group automated feature suite passed; its scope and measurements are
recorded in `data/feature_validation_latest.json`. The subsequent direct-callback
loading optimization compiles but has no new runtime/timing acceptance yet.
Full scenic/reference-quality
and long underground walking acceptance remain open.
The Hoogie project and its textures are excluded from this work.

Run the C# migration checks after building the game with
`dotnet run --project tools/csharp-runner/PredatorIsle.Checks.csproj -- all`.
The runner manages only its own Godot processes, preserves per-run logs under
`.godot/csharp_checks/`, and records current results under `data/csharp_check_*`
and `data/csharp_runner_latest.json`. Its modes are `general`, `field`, `worker`
and `startup`, with additional focused ring, biome, blob, server and rendering
checks; performance measurements cover their recorded cases.

Mouse movement looks around. **Escape** releases the cursor; click the game
to capture it again. **Backtick (`)** shows or hides terrain diagnostics.

**Tab** opens/closes the player inventory; **Escape** closes it first.
The HUD has nine quick slots (number keys **1–9**, scroll on foot), health,
stamina and armor indicators, and a 30-slot backpack with six equipment slots.
Mouse wheel still adjusts speed in flight mode. Inventory slots are empty UI
placeholders: no pickups, item transfers, armor effects or survival simulation yet.
The open inventory suppresses player movement/flight controls without pausing terrain
streaming. Closing restores the previous cursor mode.

The main world uses four independently anchored, world-aligned 5×5 terrain rings:
32 m, 160 m, 800 m and 4,000 m tiles. Beyond the fourth ring, tile size stays at
4,000 m and residency follows the configured render distance. Movement within the
central three-by-three protected area of each ring does not recenter it; entering
its outer layer triggers an incremental replacement.
The standard profile uses 1 m nearby visual vertices; Low uses 2 m and Ultra 0.5 m.
The one-metre canonical collision window includes a two-cell safety halo outside
the fine visual ring. More distant second-ring collision uses coarser interiors
with matching one-metre edges. Authoritative server collision remains one metre.
Nearby owners can publish while distant work continues. See the source-bound
validation workflows for current correctness and performance results.
The saved world uses a broader biome height blend
(`height_blend = 3`) so mountain borders develop more gradually. Restart after
changing world generation settings.

Ring settings, quality profiles, server residency, canonical height changes and
current limitations are described in [the ring streaming notes](docs/terrain/TERRAIN_RING_STREAMING.md).

The saved profile enables shared GPU terrain grids and automatic selection of
the numerical generation backend. GPU-assisted grassland generation is also available through the
Compatibility renderer using `terrain-generation=gpu` or `terrain-generation=auto`.
GPU numerical readback feeds the terrain/collision pipeline, while headless
authority and unsupported requests
retain CPU generation. Collision shapes are retained until their source changes
or their chunk is released. Backend settings, implementation coverage and fallbacks
are described in [the GPU terrain notes](docs/terrain/GPU_TERRAIN_GENERATION.md);
[the validation report](docs/terrain/GPU_TERRAIN_VALIDATION.md) records measured CPU
improvements, shader comparisons and hardware limits.

| Folder | Contents |
| --- | --- |
| `config/world/` | Saved world generation preset |
| `config/biomes/` | Surface biome settings |
| `config/caves/` | Shared cave settings, registry and cave-biome definitions |
| `config/rendering/` | Ground material and cliff-normal controls |
| `scenes/` | Game launch and main world scenes |
| `scenes/labs/` | Blob development scenes |
| `scripts/` | Runtime terrain, caves, camera and creature code |
| `shaders/` | Runtime shaders and shared shader functions |
| `materials/` | Packed runtime texture banks and materials |
| `assets/` | Source artwork and textures |
| `docs/` | Terrain notes, material controls, creature reports and workflows |
| `data/` | Preview catalogues, provenance and recorded validation summaries |
| `tools/` | Generation checks, benchmarks and diagnostic tooling |

Generated diagnostic images/reports live under tool-specific `artifacts/`
folders, hidden from Godot's resource browser. Historical evidence is retained
without rewriting its original source hashes. The root resource relocation map
is `config/resource_path_migration.json`; a recoverable migration manifest is
under `tools/maintenance/artifacts/`.

Current implementation details and test limits are in
[the terrain notes](docs/terrain/TERRAIN_TUNING.md).

## Player movement

Starting the project normally (F5) now uses an upright first-person player
with terrain/cave collision, gravity, slope handling and jumping. The player
waits for physical terrain before landing.

| Control | Player | Fly |
| --- | --- | --- |
| WASD | Walk (4.5 m/s) | Move in view direction |
| Shift | Sprint (7.5 m/s) | Existing 3× boost |
| Space | Jump | — |
| F | Enable flight | Restore player physics |
| Q / E | — | Descend / ascend |
| Scroll wheel | — | Adjust flight speed (1–500 m/s, 1.2× per notch) |
| Mouse / Esc | Look / release cursor | Look / release cursor |

Flight speed is preserved when switching modes. Flight remains noclip;
switching back to player mode is rejected if the capsule intersects geometry.
Existing diagnostic scenes that instantiate the world directly keep their
previous aerial camera behavior; the production startup scene opts into
player mode. All biome/debug hotkeys remain available.

Run the focused checks after building and importing the Godot project:

```sh
dotnet run --project tools/csharp-runner/PredatorIsle.Checks.csproj --no-build -- player-movement player-world-startup
```
