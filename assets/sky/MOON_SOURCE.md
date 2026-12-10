# Lunar surface

moon_surface.png is an original, deterministic near-side approximation (not a NASA image). The offline baker is tools/rendering/bake-moon-fallback.mjs. The texture is a front-facing disc albedo, with projection/phase lighting supplied by the sky shader. No network access is required by the game.

Preferred photographic upgrade: NASA Scientific Visualization Studio CGI Moon Kit (https://svs.gsfc.nasa.gov/4720/), based on Lunar Reconnaissance Orbiter WAC data. Use tools/rendering/import-photographic-moon.py to obtain the official color map and reproject the near side into this disc layout. Credit: NASA's Scientific Visualization Studio / Ernie Wright / LRO mission and WAC teams. No NASA endorsement is implied. The script verifies the published source mirror's pinned SHA-256 before processing.

Cloud reference photography: Poly Haven Kloofendal 48d Partly Cloudy Pure Sky (https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky) and Kloppenheim 03 Pure Sky (https://polyhaven.com/a/kloppenheim_03_puresky), CC0. These are reference images for natural cloud structure and light, not copied into the runtime texture in this checkpoint.
