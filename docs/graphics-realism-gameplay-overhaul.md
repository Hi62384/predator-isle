# Graphics realism and inventory overhaul

## Scope and verification gates

The user-reported defects are geometric shore foam outlines, changing world-space foam,
repeating ripple fields, aliasing, cloud strata and shafts, hidden below-camera clouds,
movement hand framing, stack quantity input, and placeholder resource art.

* Clouds: fixed ray-stratum counts per quality tier, decorrelated stratified samples and
  Beer-Lambert integration, local density lighting, filtered optical fields and bounded
  shadowed atmospheric scattering. Flight altitude enables a depth-aware full-screen
  composite. Downward rays are owned by that pass so the sky and transparent sea do not
  hide the clouds. It uses the existing cloud volume and clips against opaque depth.
* Ocean: independently advected directional spectra, linear prefiltered foam coverage,
  world-XZ anchoring across grid snapping, less intense fine slopes and smoother
  specular roughness. Shore coverage is no longer a Voronoi wall field; the absolute
  coordinate projection along the changing shore gradient has been removed. Unknown
  shoreline depth controls coverage, never the phase of fabricated contour waves.
* Hands: timed smooth stow and return, speed hysteresis, no change to idle framing.
* Inventory: one integer quantity shared by slider, editable number and MAX, with
  existing split and drop conservation rules.
* Resource art: see [resource-art-overhaul.md](resource-art-overhaul.md). Seven
  production mesh types with textured materials, and transparent thumbnails derived
  from those meshes. The regression fixture also captures the actual world-pile
  component using inventory debits and all seven resource kinds.

## References / independent implementation

* Godot 4.6 reverse-Z/depth reconstruction: https://docs.godotengine.org/en/stable/tutorials/shaders/advanced_postprocessing.html
* Godot spatial shader depth, color and blending semantics: https://docs.godotengine.org/en/4.6/tutorials/shaders/shader_reference/spatial_shader.html
* GPU Gems, Chapter 1, Effective Water Simulation from Physical Models:
  https://developer.nvidia.com/gpugems/gpugems/part-i-natural-effects/chapter-1-effective-water-simulation-physical-models
* Dupuy and Bruneton, Real-time Animation and Rendering of Ocean Whitecaps (2012):
  prefilter area coverage before shading rather than thresholding averaged slope.
  https://github.com/jdupuy/whitecaps
* Guerrilla Games, Nubis, Evolved (SIGGRAPH 2023): stratified ray marching,
  density-based lighting and cloud composition principles.
  https://www.guerrilla-games.com/read/nubis-evolved
* Material provenance is recorded in the embedded studios and resource-art document.

No third-party shader source was copied verbatim. The ocean now has a portable, time-evolving directional Fourier height solver.
It uses three independent inverse-FFT cascades, exact spectral slopes, a smooth
height cap and area-averaged positive crest coverage. The bounded CPU worker
publishes reusable pairs of mipmapped float textures and interpolates snapshots.
Compatibility does not need RenderingDevice compute. This is not a full 3D
fluid solver or full choppy-wave Jacobian/foam advection, nor is the cloud
renderer temporally reprojected. The flight
composite is bounded to the balanced ray budget and enables above approximately
900 m with a lower 780 m disable threshold. Opaque scene depth is available;
individual transparent foreground layers cannot supply their own depth.
Performance and image quality must be established with actual native-renderer
results and in-game reference views. Static checks or a successful C# build alone
are not visual acceptance. No claim is made that the supplied reference images
have been matched or that a hardware FPS target is met.

## Actual-world evidence

The Compatibility visual workflow additionally launches the normal saved
startup through the owned runner (player-world-visual). It verifies physical
spawn and real live FFT publication, captures the actual terrain and player
at spawn, streams to the reported coastal XZ, and captures 84, 316 and 2809 m
views. Each capture records camera coordinates, terrain publication counts,
render scale and spectral frame count. Ground, coastal and cloud-top views
also record renderer timing samples. These are real main-scene captures,
not synthetic reference geometry. The six-minute owned process deadline and
existing bounded memory allowance still apply; compare the resulting PNGs
with user references before accepting the visual overhaul.

## Regression repair

Base-level crest coverage is concentrated before mipmap construction for both
the baked and evolving Fourier sources; tiny capillary waves no longer emit
independent offshore whitecaps. The unchanged 28% native rendered-coverage
gate now applies to both sources. The inventory amount is one integer-backed
LineEdit synchronized with the slider, MAX and action dispatch; same-frame
split/drop and manual edit/clamping are tested. Stratospheric clouds use a
reduced analytic integration budget, and downward sky rays are not integrated
twice. Unresolved ocean beyond 11km avoids spectral fetches and suspends FFT
work. Existing route, deadline and memory assertions are unchanged.
