# Atmospheric sky and daytime weather

The playable main scene uses `config/world/atmospheric_sky.tres` and
`WorldWeather` instead of the former gradient-only sky. No terrain or cave
generation code is involved.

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

- Single sky shader, only visible background pixels; no extra full-screen
  cloud pass, ray marching, geometry, or per-chunk sky materials.
- One shared seamless 512x512 noise texture with mipmaps, generated once
  by Godot. Four filtered texture reads in the cloudy background path;
  clear sky and cubemap path skip the reads.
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
