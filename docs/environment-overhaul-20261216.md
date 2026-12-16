# Environment overhaul verification notes

Development branch: `dev/environment-overhaul-20261216-b`.

## Verified source baseline

- The primary repository main tree contains no AGENTS.md (checked recursively).
- Ocean simulation already uses three deterministic Hermitian spectral bands with inverse FFT, a double-buffer playback path and prefiltered whitecap coverage. It is not a simple sine-only shader.
- The existing evolving wave shader added a half-texel UV offset even though the inverse FFT writes samples at lattice positions x/size. Removing the offset makes sample locations agree with the solver's exact direct-mode verification coordinates. This is a targeted phase-alignment correction, **not** proof that the in-game ocean seams are resolved.
- GodotOceanWaves is MIT licensed, copyright (c) 2024 Ethan Truong. Its GPU compute architecture, dispersion and spectral foam are reference material; no source has been copied or represented as fully integrated here.

## Outstanding validation

Run the game using the reproduction positions in the request. Compare graphics presets, camera movements, water displacement/shoreline intersections, world seeds and frame-time traces. Terrain, inventory art, cave network and clouds still require implementation and rendered verification. Do not mark this overhaul complete based on shader inspection alone.
