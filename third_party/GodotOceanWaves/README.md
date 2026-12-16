# GodotOceanWaves spectral-method attribution

Predator Isle's CPU-based three-cascade ocean retains its existing mesh,
shader playback and streaming architecture, while adapting the JONSWAP peaked
spectrum and frequency-dependent directional spread concepts described and
implemented by Ethan Truong in [GodotOceanWaves](https://github.com/2Retr0/GodotOceanWaves).

The upstream project is MIT licensed. Its original license text is preserved
in [LICENSE](LICENSE). No upstream GPU compute shaders or assets are copied;
the numerical implementation is adapted to the existing deterministic CPU FFT.

The current implementation does not yet reproduce GodotOceanWaves' full
horizontal displacement/Jacobian foam solver, GPU Stockham compute pipeline,
or displaced clipmap surface; those require separate renderer integration.
