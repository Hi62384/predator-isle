# Atmospheric sky and daytime weather

The playable main scene uses the authored material `config/world/atmospheric_sky_material.tres` and
`WorldWeather` instead of the former gradient-only sky. The existing
`atmospheric_sky.tres` remains a standalone editor-preview Sky resource.
The world constructs its unique 64-pixel incremental Sky only upon entering
the tree, avoiding native Sky template duplication in detached scenes.

## Weather

The C# controller shuffles seven daytime presets without consecutive repeats:
clear deep blue, sunny, bright blue, high cirrus, partly cloudy, cloudy, and
overcast. Each state holds for 90–210 seconds, then blends for 30–50 seconds.
This is daytime weather, not a day/night or precipitation system. A fixed
sun direction keeps the existing shadow orientation. Sun energy, ambient
energy and fog tint follow weather; fog density and shadow distance do not
change.

For a visual preview in the main scene's Weather node Inspector, disable
`automatic_weather` and choose `fixed_weather`. In automatic mode a
nonzero `weather_seed` gives a repeatable sequence; `weather_time_scale`
accelerates the weather clock for testing. Wind continues in fixed previews.

## Render budget

- Single sky shader with a finite-thickness layered cloud deck, only on
  visible sky pixels. Balanced quality integrates at most five cloud layers
  and four conditional cloud-shadow scattering taps. Clear sky and cubemap
  paths skip the cloud reads. No geometry, extra full-screen cloud pass, or
  per-chunk materials. One shared seamless 512x512 mipmapped noise texture.
- The sun is deliberately enlarged to an apparent ~1.6 degree diameter for
  gameplay visibility. Silver cloud edges, darker interiors and atmospheric
  shafts share one density field and the actual directional light direction.
- The shared daylight include exposes economy/balanced/detailed budgets
  for integration with the separate day/night graphics branch; main currently
  uses the balanced path. Real GPU timing and image review remain required.
- Wind and visible weather are global uniforms. The sky shader does not
  reference TIME, POSITION or LIGHT built-ins. Reflection uses a separate
  low-frequency approximation with a 64-pixel incremental cubemap;
  the controller changes its local uniform no more often than every
  12 seconds during a transition, plus the exact endpoint. This intentionally
  trades detailed cloud reflections for a smaller render budget.
- World light and fog tint are throttled to eight updates per second while
  conditions change; stationary weather does not rewrite them.

No GPU frame-time improvement or visual realism score is claimed without
hardware measurements. To compare GPU cost, use the Godot visual profiler
with the same camera position, resolution, renderer, and terrain state
against main; test overhead at a clear sky, overcast sky and inside a cave.

## Regression checks

The Atmospheric sky validation workflow builds the .NET project, runs
deterministic C# weather timeline checks and renders the production sky
on Mobile and OpenGL Compatibility using Mesa. Captured PNGs for every
preset and sun alignment are attached to workflow artifacts. It checks
color separation, white washout, reflection update cadence, sunlight
dimming, texture readiness, and renderer identity. Software rendering
is a functional check, not a GPU performance benchmark.

## Compatibility resource lifetime
Godot 4.6.1 GLES3 queues a dirty Sky pointer when its radiance size/material changes; its RID-free path does not remove a pending dirty-list entry. The renderer reports two 21,844-byte allocations for a 64-pixel RGBA8 mip chain (radiance and raw radiance). This matches the two repeated shutdown diagnostics on the combined ocean/sky PR. The runtime now holds a temporary native reference only until a completed render, including cancellation before the first frame. An interrupted process startup drains the remaining dirty work before releasing those references. The rendered sky test creates and frees detached and just-entered production sky worlds before the first draw, verifies the pending-reference lifecycle, and then retains every existing weather appearance assertion. The renderer leak/error gates remain unchanged. This is a source-supported targeted repair; clean CI exits are still required to verify it.
