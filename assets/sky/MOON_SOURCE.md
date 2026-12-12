# Photographic sky texture sources

## Moon

The runtime `moon_surface.png` is now a 256×256 orthographic near-side lunar albedo prepared from NASA's official CGI Moon Kit color map, based on Lunar Reconnaissance Orbiter WAC observations. Source: https://svs.gsfc.nasa.gov/4720/ . Direct input: https://svs.gsfc.nasa.gov/vis/a000000/a004700/a004720/lroc_color_poles_1k.jpg . Credit: NASA's Scientific Visualization Studio / Ernie Wright / LRO mission and WAC teams. No NASA endorsement is implied.

The imported source was checksum-verified; derived PNG SHA-256: `94738cc84e072049ea158ad7720bc6cf2d0ea8e354c772d80e85b8c5b02487b4`. The import script is `tools/rendering/import-photographic-moon.py`. Phase, halo, atmospheric extinction, cloud occlusion and directional light remain dynamic. The original synthetic fallback baker is retained as an offline recovery tool only; do not overwrite the photographic asset during routine map regeneration.

## Cloud occupancy

The runtime `cloud_weather.png` includes a photograph-derived cloud-occupancy channel from Poly Haven's **Kloofendal 48d Partly Cloudy Pure Sky** HDRI (CC0), https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky . The import job verified the source MD5 against the official Poly Haven files API. Its RGB values are not rendered as a static photo: the weather red channel blends the real cloud occupancy with the procedural field, and the original type/curl channels are preserved. Lighting and cloud depth remain world-space volumetric computations. The original `cloud_weather_procedural.png` is preserved for reproducible baking; see `tools/rendering/import-photographic-clouds.py`.

A second visual reference was Poly Haven Kloppenheim 03 Pure Sky (CC0), https://polyhaven.com/a/kloppenheim_03_puresky . No external photographs are downloaded at runtime.

Asset import and preview evidence: https://github.com/Hi62384/predator-isle/actions/runs/48489787319 . The one-time preparation workflow was read-only and is removed after the licensed assets were committed; the offline import scripts remain.
