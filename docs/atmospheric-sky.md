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
| Sky detail | Economy | Balanced | High | Ultra |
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

## Physically based atmosphere and cloud renderer

- Offline deterministic lookup baking (tools/rendering/bake-atmosphere.mjs):
  spherical Earth-sized atmosphere, Rayleigh and Mie optical depth, ozone
  absorption, ground occlusion, approximate isotropic multiple scattering,
  four altitude slices, six azimuth slices and separate phase-free Rayleigh
  and Mie radiance. The full-resolution shader reconstructs the phase
  functions, solar extinction and sharp HDR disc. Assets are linear data
  with square-root encoding, not color textures.
- Real world-space cloud coordinates in curved shells: condensation base
  1.15 km, variable low-cloud tops up to approximately 6 km, and a separate
  7.2–9 km ice-cloud layer. Tileable 3D Perlin-Worley volume stored as a
  guttered atlas, erosion channels, a spatial coverage/type map with curl
  distortion, and continuous integer-period wind. The 16km weather tile
  and 2km density tile repeat together (exactly eight density periods).
  The runtime reconstructs a 32-cubed density texture and all six true 3D
  mip levels from the existing guttered atlas once per sky (about 150 KiB).
  Its mip filtering averages X, Y and Z together. The earlier separate
  eight-stratum distant field has been removed: the same density model now
  covers overhead and grazing views. Each interval integrates its complete
  vertical profile over two equal geometric halves, independent of the
  texture quadrature positions; this avoids an unequal-interval weighting bias.
  Two Gauss density samples also integrate the nonlinear weather-dependent
  mask and cloud top within every interval. Its one illumination query and
  distance attenuation follow the density-weighted centroid, preventing an
  empty interval midpoint from shading an occupied interval edge. This
  removes the finer radial comb that vertical-profile averaging alone left
  behind, without doubling the nested cloud-shadow queries.
  Longer rays spend more of the bounded sample budget
  near their entry point. Broad distant intervals use the volume mip chain
  and filtered weather instead of revealing camera-centred sampling shells.
  Erosion and jitter are restrained to keep visible cloud surfaces soft.
  Distant opacity and atmospheric haze use physical distance rather than a
  clamped horizon projection.
- Beer-Lambert extinction, cloud self-shadow rays, approximate multiple
  scattering, blue-sky ambient fill and forward scattering, including
  shadowed-air integration beneath the clouds. Direct sky rays and terrain
  cloud shadows share the projected column optical-depth function. The
  terrain integration uses one map sample in RD (Mobile/Forward+) and does
  not add a sampler to Compatibility's constrained terrain shader.
- Directional light and distance haze use a bounded CPU atmospheric optical
  integration at the existing 8 Hz lighting update. Fog is an altitude-aware
  engine exponential approximation, not a full depth-resolved aerial
  perspective volume. A CPU sampler of the same baked density field adds
  local immersion fog when flying inside clouds, including world geometry,
  without per-frame GPU readbacks. Bloom remains an optional graphics setting, enabled
  in High and Ultra. The sky glare is present independently of bloom.
- Mobile and Forward+ use native quarter-resolution (Economy),
  half-resolution (Balanced/High) and full-resolution (Ultra) cloud passes
  with a full-resolution atmosphere/solar composite. Inactive subpasses
  return transparent immediately. Compatibility uses a bounded
  full-resolution cloud path. Maximum resolved steps: RD 16/32/48/72;
  Compatibility 16/40/56/72. These are maximum counts, not fixed counts:
  short intervals use fewer 75m strata. Each stratum resolves two density
  points and one lighting point. Weather and volume mip filtering,
  erosion suppression and light-depth approximation depend on the actual
  integration footprint. Pixel footprints use derivatives of the actual eye
  ray, including each subpass resolution and camera FOV. Weather-map mip
  selection also accounts for the grazing projection onto the cloud shell,
  preventing small distant coverage features from aliasing into horizontal
  bands. Mobile stores low-resolution cloud opacity in a 10-bit RGB
  channel (rather than Godot's 2-bit alpha), with luminance and red/blue
  chroma reconstruction. A reversible, frame-constant night exposure assigns
  up to sixteen times more precision to low-light cloud luminance and chroma
  while preserving premultiplied bilinear interpolation. Final native-pixel
  dithering masks the remaining display/target quantization without adding
  animated density noise. The lunar disc uses dimmed silver extinction with
  slight horizon warming and a continuous aureole. Solar glare has wider
  atmospheric shoulders, and shafts require actual shadow-edge variation;
  uniform clear or overcast columns do not create an artificial curtain.
  Forward+ keeps full RGB and alpha. This preserves
  the existing reduced-resolution performance strategy.
  Low-density rejection and early transmittance termination reduce work.
  Density quadrature and its lighting centroid are deterministic, with no
  per-frame random flicker. Radiance remains a 64px incremental cubemap with throttled local
  uniforms, and does not execute the cloud march.
- Explicit limitations: Godot's native sky subpass does not expose temporal
  history or depth. Custom temporal reprojection, depth-aware cloud
  upsampling, and a full volumetric aerial-perspective pass are not
  implemented by this change. Cloud shadow
  column depth and multiple scattering are approximations, not a complete
  atmospheric radiative-transfer simulation.

## Regression and visual review

The sky CI runs C# build, deterministic weather, celestial/graphics,
atmospheric extinction, resource ownership and actual rendered fixtures
on Mobile, Compatibility and Forward+. Captures include all weather states,
sun/moon, dawn/dusk, night, flight horizon views with/without shafts at
Y=498, ground/inside/above-cloud heights, local immersion fog, wind wrap
and four quality tiers. Actual rendered contact sheets are included in
the CI evidence and emitted in bounded log chunks for visual review.
Compare rendered images against the approved reference before calling
the appearance final. Mesa software tests do not establish a hardware
GPU frame-time budget or photorealism score.

Reported cloud-edge fixtures include the original ground coordinate in four
directions, both a low-angle 95-degree view and the approximately 36-degree
upward pitch / default 75-degree FOV visible in the user's image. A bounded
64-by-64 FFT classifier checks repeated mid-sky slices regardless of their
orientation. It requires visible contrast, at least three cycles per tile,
and excessive power concentrated in one opposed frequency pair. Smooth
horizons and isolated broad cloud edges are negative controls; slanted and
curved repeated bands are positive controls, run even without a renderer.
The threshold is 0.92; calibration on the original striped screenshot was
approximately 0.96, versus at most 0.85 on the repaired ground captures.
Raw horizontal/vertical curvature remains logged for low-angle views, but
its ratio is not a banding classifier: physical horizon foreshortening and
filtering change that ratio even when absolute high-frequency contrast falls.
The native-resolution companion gate detects fine 5–8-pixel integration
ridges that disappear in a downsampled preview. It isolates visible high
frequencies, requires at least eight cycles per tile, and rejects opposed
peak concentration at or above 0.70 down to 0.10 elevation sine. Its sharp
curved silhouettes, narrow ellipse boundaries, nonperiodic noise, and fine
curved-band controls keep edge contrast separate from repeated ridges.
On the matched upward view, the old midpoint integrator scored 0.856,
density-only two-point integration scored 0.736, and the density-weighted
lighting centroid scored 0.366; a 160-step reference scored 0.358. Optional
`cloud-quadrature-diagnostic` mode in the C# sky scene renders these variants
from temporary expanded shaders, with no diagnostic branches in production.
Use `cloud-variant=Midpoint,Production` to compare just the old and current
integrators. Alpha captures isolate density from illumination.
The warmed matched 960×540 upward-view comparison on local llvmpipe measured
542.713 ms for the old midpoint shader and 796.230 ms for the corrected shader
(six-frame GPU medians). This isolated software-rendered sky is about 47%
more expensive; it is not a game-frame or hardware-GPU measurement. A bounded
Balanced-budget reduction was tested but rejected because its upward capture
reintroduced more visible side-cloud ridges, even though it passed the numerical
banding limits. The production interval budgets therefore remain unchanged.
Native low-angle and night captures also report six-frame median/maximum
render timings after eight warmup frames as evidence, without claiming software-rendered FPS as a
hardware performance guarantee.

## Compatibility resource lifetime
Godot 4.6.1 GLES3 queues a dirty Sky pointer when its radiance size/material changes; its RID-free path does not remove a pending dirty-list entry. The renderer reports two 21,844-byte allocations for a 64-pixel RGBA8 mip chain (radiance and raw radiance). This matches the two repeated shutdown diagnostics on the combined ocean/sky PR. The runtime now holds a temporary native reference only until a completed render, including cancellation before the first frame. An interrupted process startup drains the remaining dirty work before releasing those references. The rendered sky test creates and frees detached and just-entered production sky worlds before the first draw, verifies the pending-reference lifecycle, and then retains every existing weather appearance assertion. The renderer leak/error gates remain unchanged. This is a source-supported targeted repair; clean CI exits are still required to verify it.
