# Sky, shoreline, ocean and hand feedback repair

This change addresses the 39 observations collected from the user's gameplay
screenshots. Several observations describe the same underlying defect; the
implementation is grouped by renderer and interaction rather than duplicating
systems for each observation. The base is main commit `7d1880b`.

## Changes mapped to the report

| Reported issues | Implementation |
| --- | --- |
| 1–5, 12–15: curved cloud layers, player-centred appearance, stretched horizon sheets, grain, inconsistent overhead/peripheral quality | One world-space cloud integration path replaces the eight-slice distant approximation. A 32³ density texture supplies full three-axis mip filtering; each ray segment integrates its vertical profile. Erosion and sampling jitter are reduced while near overhead billows retain the same density source. |
| 6–8: stepped night cloud values and lost cloud depth | Mobile's packed cloud radiance uses a reversible exposure scale, improving low-light luminance/chroma precision without altering its alpha channel. Night lighting still uses the volumetric density and shadow paths. Static native-pixel dithering covers final sky quantization. |
| 9–11: moon halo bands, yellow-white rising moon, atmospheric integration | Continuous halo falloff, final debanding, and a cooler lunar surface. Atmospheric extinction still dims the rising moon, with only a small share of the solar transmission tint. |
| 16–20: small/generic sun, weak scattering, missing godrays, stretched clouds around the light | Stronger multi-scale solar aureole without enlarging the opaque disk. Shafts sample actual cloud-shadow variation through the air below the clouds, reject uniform clear/overcast columns, and fade with angle. The same cloud integration repair applies around the sun. |
| 21: high hands obscuring the view | Both camera-local rigs move down 0.11 m. Mesh size, finger articulation, gait, visibility rules and wall-depth treatment remain intact. Render checks require idle fingertips below 70% screen height and check walking/sprinting as well. |
| 22–28: water islands on sand, clipped/intermittent shore edges, unnatural foam/wet sand, synchronized breaking | A bounded published-terrain field constrains wave displacement, separates connected sea/runup from dry or enclosed land, and rejects missing/cave-excluded coverage. Thin water and foam advance/retreat on actual beach geometry. Wetness persists after retreat. Alongshore phase/group variation and aligned breaker timing replace simultaneous contour-wide breaking. |
| 29–33: fractal/cellular texture, low-resolution detail, noisy crests, pasted-on foam | A deterministic C# baker produces a smooth 512² linear-data texture. Continuous advected foam coverage replaces cellular edges. Fine ripples are much weaker, derivative-selected mip levels suppress aliasing, and foam participates in surface lighting/roughness. |
| 34–39: repetitive offshore waves/reflections, uniform distance, weak swell hierarchy/depth | Six geometric bands are rebalanced toward broad swells. The three largest bands continue as filtered analytical normals beyond the dense grid. Increased roughness and restrained detail/color variation reduce repetitive glare. Existing depth-dependent absorption, grazing reflection, shallow transparency and refraction remain active. |

## Integration and cost controls

- New runtime logic and regression checks are C#. GPU shading remains in the
  project's existing Godot shader resources.
- The cloud interval and shadow-tap limits are unchanged. Each interval now
  integrates two density samples and shades their weighted centre to remove
  fine curved ridges; this adds density work while retaining one illumination
  evaluation per interval. The 3D density texture adds roughly 150 KiB including
  its mip levels. These are work/storage bounds, not a measured hardware
  frame-rate guarantee. The matched warmed 960×540 upward sky fixture on
  llvmpipe measured about 47% more isolated shader time than its old midpoint
  integrator; this is a known quality/cost tradeoff, not a measured change in
  total game frame time. Hardware GPU profiling remains outstanding.
- The ocean remains a 16,641-vertex / 32,768-triangle near grid with the existing
  two-triangle extreme-altitude path. No wider ocean tessellation is added.
- The 512² ocean texture occupies about 1.33 MiB including mip levels. Its baker
  runs offline; no texture generation happens per frame.
- The coast field is an 81×81 RGBA-float image, 104,976 bytes, updated at most
  twice per second. It reads immutable published triangle products by indexed
  lookup, never starts a terrain job, and performs no physics raycasts.
- A shared texture is bound before terrain materials are copied. Texture
  metadata publishes the moving origin and admission state to existing copies.
  Missing data, recentering, cave exclusions and teleports are explicitly handled.
- One game-delta ocean clock keeps swell, foam, curling breakers, spray and beach
  runup in phase. It respects paused terrain processing and resets on world exit.
- Canonical saved terrain/cave settings are not rewritten. Saved-world signature
  and existing cave-water exclusion checks remain part of the ocean fixture.

## Verification

The targeted workflow is `.github/workflows/visual-feedback-validation.yml`.
It builds with warnings treated as errors and tests Godot 4.6.1 on Compatibility,
Mobile and Forward+. Each graphics job captures actual shader output.

- `sky_weather_checks.tscn -- schedule-only`: weather, celestial clock, graphics
  profiles, CPU optics and three-axis volume filtering.
- `shoreline-field`: exact published-triangle interpolation, connected sea,
  berms/pits, missing samples, cave exclusions, wetness retention/drying,
  recentering, amplitude bounds, sample limits and scan timing.
- `player-movement`: actual player movement, flight, inventory and articulated
  hand visibility/asset regression checks.
- Rendered sky: native 3D texture/mip readback, four wide-FOV ground views and
  four upward views matching the report, broad and native-resolution fine-band
  checks, native/direct night cloud precision, moon tint,
  weather/altitude/quality transitions and cloud shadow rays.
- `ocean-surface`: original ocean coverage/refraction/breaker checks, texture
  filtering and distant swell animation, plus connected shoreline phases using
  the production beach material and sand textures.
- `player-hands-visual`: idle, breathing, walking, sprinting and near-wall hand
  visibility measured from actual rendered pixels.

Sky and water timing reports identify renderer, adapter and software fixture
conditions. Their numbers must not be reported as the user's gameplay FPS.
Screenshots and detailed measurements are retained in the workflow artifacts.

The two-worker ocean fixture also drains its pending low-priority work before
requesting exit. Godot's upstream [worker-pool shutdown issue #126038](https://github.com/godotengine/godot/issues/126038)
can otherwise leave the process waiting after every assertion has passed. A
native stack capture and disassembly of the matching 4.6.1 executable located
the observed Mobile stall in the pool's pre-exit idle wait. With this fixture's
single low-priority slot, an owned low-priority FIFO fence completes only after
earlier queued work; the fixture then requests normal shutdown. This does not
change the game's worker configuration or relax timeouts, native exit checks,
runtime-error checks, or visual assertions.

## Practical limits

Beach runup is a terrain-aware visual water film with retained wetness. It is not
a shallow-water fluid simulation and does not add physical water transport.
The existing screen-space refraction cannot reconstruct off-screen scenery.
Final appearance at the user's display settings and sustained hardware frame
time require an in-game comparison; builds and numerical checks do not prove
that artistic acceptance by themselves.
