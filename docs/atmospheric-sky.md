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

- Continuous 64x64x64 trilinear cloud noise and the existing shared
  seamless 512x512 mipmapped weather map. Real finite-thickness integration
  uses 12 samples in balanced quality and 18 in detailed quality, with early
  exit and empty-density skipping. The horizon uses a continuous filtered
  column approximation, not separated height samples. Economy uses only the
  distant approximation. Clear sky and radiance skip the expensive path.
- Soft horizon projection and atmospheric perspective remove the former
  hard denominator clamp and stacked horizontal cloud bands. God rays are
  broad, cloud-occluded and confined to elevated sun-facing sky; they fade
  to zero near the horizon instead of forming a light curtain.
- Larger luminous disk (~2 degrees), a deeper blue atmospheric gradient
  and stronger cloud shading. The diffuse highlight shoulder retains the
  original near-white validation limit; the disk remains HDR.
- Sky validation now includes rendered flight horizon views at Y=498,
  facing toward and away from the sun, with shaft-disabled comparison
  and a directional high-frequency striping check. Full visual review
  and GPU timing on real hardware are still required.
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
