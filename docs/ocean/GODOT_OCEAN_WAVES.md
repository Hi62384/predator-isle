# GodotOceanWaves spectral adaptation

Source: https://github.com/2Retr0/GodotOceanWaves
Original author: Ethan Truong. MIT license; full text in
`third_party/GodotOceanWaves/LICENSE`.

The pre-existing Predator Isle FFT worker remains the bounded, portable
numerical backend for all supported Godot renderers. Its spectrum excitation
now uses the upstream TMA/JONSWAP fetch-limited density and
Hasselmann/Longuet-Higgins directional spreading, adapted to the existing
positive-conjugate, deterministic Fourier mode convention. It retains
Hermitian pairing, gravity-capillary finite-depth dispersion, packed inverse
FFT derivatives, world-space sampling, and prefiltered whitecap coverage.

This is a *spectral-method adaptation*, not a verbatim port of the upstream
GPU Stockham compute pipeline or its full horizontal choppy displacement /
Jacobian-advected foam solver. Those remain outstanding, as do game-renderer
visual capture and performance validation.

The generated spectrum is normalized to each cascade's established RMS bound
to protect the game's shallow-ground collision envelope; this normalization
means changing the upstream wind/fetch constants changes spectral *shape*
rather than absolute significant wave height. Before enabling higher choppiness,
validate against the game's world bounds and coastal depth attenuation.

Visual regression checklist:
- Player-level foam and displaced mesh at multiple coast depths.
- Distant/surface LOD and shoreline atlas edge at several camera heights.
- Sky-horizon ocean blend, high altitude cloud optical ordering.
- FFT direct-mode numerical parity and finite mip-chain whitecap coverage.
- Native Godot builds, moving-camera captures, CPU/GPU frame pacing.
