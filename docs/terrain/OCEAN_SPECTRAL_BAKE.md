# Directional spectral cascade bake

Three independently seeded directional Fourier fields contain 208 wave modes. Channels are linear displacement, exact horizontal derivatives, and positive crest/wake coverage. Wavelength spectra and periods differ. Reproduce with `node tools/rendering/bake-ocean-spectrum.mjs`.

These are advected narrow-band spectral approximations, not a fully time-evolving FFT simulation. Each band has its own travel velocity and spatial warp. Baked crest coverage remains positive under mip filtering rather than disappearing as signed curvature averages to zero.

```json
[
  {
    "period": 307,
    "modeCount": 56,
    "rmsHeight": 0.2504049381899135,
    "rmsSlope": 0.0674814658859748,
    "maxHeight": 0.5550577964663982,
    "clipFraction": 0,
    "crestFraction": 0.09418487548828125,
    "meanFoam": 0.08036068538722899
  },
  {
    "period": 137,
    "modeCount": 72,
    "rmsHeight": 0.1435355294304161,
    "rmsSlope": 0.1419496271124362,
    "maxHeight": 0.3269626635274278,
    "clipFraction": 0,
    "crestFraction": 0.09044265747070312,
    "meanFoam": 0.08394810678086376
  },
  {
    "period": 53,
    "modeCount": 80,
    "rmsHeight": 0.08326238178314496,
    "rmsSlope": 0.2692550542158018,
    "maxHeight": 0.18854025615529735,
    "clipFraction": 0.00048065185546875,
    "crestFraction": 0.070159912109375,
    "meanFoam": 0.06644431426853917
  }
]
```
