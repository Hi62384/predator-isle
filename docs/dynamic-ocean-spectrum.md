# Time-evolving ocean spectrum

## Established methods

- Jerry Tessendorf, *Simulating Ocean Water*, SIGGRAPH course notes (1999–2004):
  https://paperswelove.org/papers/simulating-ocean-water-4b0ac3c0/
  Real Fourier height fields, dispersion and analytic spectral slopes.
- Dupuy and Bruneton, *Real-time Animation and Rendering of Ocean Whitecaps* (2012):
  https://github.com/jdupuy/whitecaps
  Multiple independent spectral scales and prefiltered coverage. Here a bounded
  curvature proxy is used instead of their full choppy-displacement Jacobian.
- NVIDIA GPU Gems, *Effective Water Simulation from Physical Models*:
  https://developer.nvidia.com/gpugems/gpugems/part-i-natural-effects/chapter-1-effective-water-simulation-physical-models
  Consistent heights and normals and resolution-dependent wave filtering.
- Existing Godot FFT compute addon, https://github.com/tessarakkt/godot4-oceanfft ,
  was researched as an alternative. Its compute requirement is not a fit for
  Compatibility, so no addon code or dependencies were copied.

## Runtime contract

Three 64/128/128 grids cover 307/137/53 metres. A seeded directional spectrum
evolves every Fourier mode with gravity-capillary dispersion. Two complex
inverse FFTs recover height, negative Laplacian and the two analytic slopes.
A smooth cap preserves the established shallow-ground geometry bounds.
Positive crest coverage is averaged into an explicit mip chain before upload.
A single CPU task computes one future snapshot into reusable staging storage.
The main thread uploads into the inactive half of a two-snapshot texture set
and blends with the current frame at 8 simulated updates per second. If the
worker falls behind, playback holds the last ready snapshot rather than
queueing unbounded work or snapping. Headless worlds allocate none of these
textures or tasks. The scene owns and retires the worker and textures.

The original baked spectrum remains an inspector-toggle fallback
(ocean_dynamic_spectrum=false). Deterministic reference views seek the actual
FFT spectrum. All water, breaker and spray shaders use the same snapshot.
The CPU check compares actual FFT outputs to independent direct sums, then
checks finite encoded channels, energy, determinism, animation, slope clipping
and conservation of coverage across mips. Native renderer validation and
hardware profiling are required before claiming a quality or performance win.
