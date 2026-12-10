# Atmospheric sky, day/night and graphics settings

The playable world retains the seven weather presets (clear, sunny, bright blue,
cirrus, partly cloudy, cloudy and overcast), their 90–210 second holds, and
30–50 second transitions. Weather and the celestial clock are independent.

## Day/night

A full day lasts 20 real minutes by default and starts at 14:00. The sun rises
in the east at 06:00 and sets in the west at 18:00. Twilight blends the sky,
clouds, sunlight and distance haze; nighttime has a rotating star field,
galactic dust, a textured moon, and intermittent short meteor trails. Clouds
hide stars and meteors; the moon supplies weak cool directional illumination.
The moon follows an artistic opposite-sun orbit with a fixed gibbous phase,
not an astronomical ephemeris. The same directional light supplies sunlight
and moonlight, so there is no second directional shadow pass.

On the Weather node, use `automatic_day_night`, `start_hour` and
`day_length_seconds` to preview a fixed time or change the day length.
`automatic_weather`, `fixed_weather`, `weather_seed` and
`weather_time_scale` still control weather separately.

## ESC settings

ESC closes an open Tab inventory first. Otherwise ESC opens the graphics panel
and releases the mouse; ESC or Resume applies
pending changes and returns mouse capture. Terrain streaming and the celestial
clock continue while the menu is open, but gameplay controls are suspended.
The quality bar selects Performance, Balanced (default), High, or Ultra.
Manual graphics changes show Custom. Apply commits a staged selection once,
rather than reallocating render targets as a slider is dragged. The reset
button restores Balanced graphics without changing display preferences.

| Option | Performance | Balanced | High | Ultra |
| --- | --- | --- | --- | --- |
| 3D resolution | 65% | 80% | 100% | 100% |
| Anti-aliasing | Off | FXAA | MSAA 2x | MSAA 4x |
| Shadow distance | 180 m | 500 m | 500 m | 850 m |
| Sky detail | Economy | Balanced | Detailed | Detailed |
| Fog | On | On | On | On |
| Glow | Off | Off | On | On |
| Ambient occlusion | Off | Off | Off | Forward+ only |

The menu also includes independent resolution, anti-aliasing, shadows, sky,
haze, glow, AO, FPS cap, VSync and display mode controls. Compatibility uses
AA off in place of FXAA unless the user explicitly selects MSAA; AO is deliberately disabled outside Forward+.
The sky shader converts its linear lighting output for Compatibility's sRGB input,
including its low-luminance night colors. The renderer remains Mobile by default; no renderer restart or change to the
terrain mesh, compute, collision, or streaming settings is required.
Settings are stored in `user://graphics.cfg` and validated at load. The hidden
settings interface is allocated only when first opened. Headless worlds
advance their day/night and weather clocks without allocating a sky or issuing
sky uniform updates; live graphical worlds create one Sky from the authored
atmospheric_sky_material.tres on entering the scene.

## Rendering budget and verification

- One sky shader on background pixels, one seamless 512x512 noise tile.
  Retains the approved daylight sky's shared cloud deck, enlarged ~1.6° sun,
  silver linings, cirrus, and cloud-shadow shafts. Economy integrates two
  layers without shafts, Balanced five layers and four conditional shaft taps,
  Detailed seven layers and six taps. Star and meteor work is skipped in daylight.
- The sky shader avoids TIME, POSITION, and LIGHT built-ins. Visible sun,
  clouds, star rotation and meteors use global uniforms; cubemap radiance
  uses separate local inputs updated at most every 12 seconds in normal play
  (plus weather transition endpoints). The 64px incremental cubemap omits
  stars, individual meteors and cloud texture reads.
- One directional light, environment lighting and fog updated at 8 Hz.
  Balanced preserves the approved daylight scene's filmic tonemapping and distance haze without glow or SSAO;
  extra post-processing is opt-in or on higher tiers.

The Atmospheric sky validation workflow builds C#, checks weather and celestial
timelines, graphics presets and persistence, and renders the real sky/menu on
Mobile and Compatibility using Mesa. PNGs include all daytime weather presets,
dawn, dusk, midnight, moon, sun and the graphics panel. These are functional
checks, not evidence of GPU frame-time performance. Compare on real hardware
at the same camera location, resolution and loaded terrain state.

## Compatibility resource lifetime
Godot 4.6.1 GLES3 queues a dirty Sky pointer when its radiance size/material changes; its RID-free path does not remove a pending dirty-list entry. The renderer reports two 21,844-byte allocations for a 64-pixel RGBA8 mip chain (radiance and raw radiance). This matches the two repeated shutdown diagnostics on the combined ocean/sky PR. The runtime now holds a temporary native reference only until a completed render, including cancellation before the first frame. An interrupted process startup drains the remaining dirty work before releasing those references. The rendered sky test creates and frees detached and just-entered production sky worlds before the first draw, verifies the pending-reference lifecycle, and then retains every existing weather appearance assertion. The renderer leak/error gates remain unchanged. This is a source-supported targeted repair; clean CI exits are still required to verify it.
