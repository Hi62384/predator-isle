# GodotOceanWaves-derived FFT foam accumulation

Upstream project: https://github.com/2Retr0/GodotOceanWaves
Copyright (c) 2024 Ethan Truong — MIT license in `licenses/GodotOceanWaves.MIT.txt`.

`scripts/csharp/terrain/OceanSpectrumSolver.cs` adapts the upstream
`assets/shaders/compute/fft_unpack.glsl` algorithm's persistent, exp-decayed
foam accumulation to Predator Isle's CPU inverse-FFT and triple-cascade
published-texture architecture. The underlying FFT was already implemented
here; it has **not** been replaced with the upstream GPU pipeline. The
adaptation adds periodic semi-Lagrangian backtrace of prior foam driven by
deep-water group velocity so deposits survive the breaking crest and recede.

Foam formation still uses the game's curvature-based crest compression proxy,
not an exact horizontal displacement Jacobian. This is a bounded step toward
the user-requested spectral ocean overhaul, not a claim of finished water
realism. Dynamic FPS and multi-angle captures still require engine testing.
