# Item Studio ambientCG surface library

All sources are from [ambientCG](https://ambientcg.com/), [CC0 1.0](https://docs.ambientcg.com/license/). The exact IDs, map formats and visual assignments are recorded in palette.json. Rock030, Rock034 and Rock035 are already bundled using the original 2K source blobs from the game's terrain palette; no terrain files were altered. Granite's Rock030 interim fallback is a rough rock visual approximation, not an exact granite scan. New optional sources are downloaded locally with the installer below. Some ambientCG materials are authored/procedural rather than scanned; inspect actual appearance, not only source labels.

From the repository root, after installing Python 3 and Pillow:

```
python -m pip install Pillow
python studio_sources/PredatorIsleItemGenerator/tools/fetch_ambientcg_palette.py
```

Run before opening Godot so the editor imports textures normally. There is no network access in-game. The CI validation workflow runs this installer, reports all missing assets, and uploads the installed pack as a separate artifact. Wood049 maps are rotated together for long-axis grain, including the OpenGL normal XY channels; other source map bytes are preserved. No scripts or other executable content in downloaded archives are extracted or executed. Fictional/organic materials and authored models keep their appropriate existing surface artwork when no suitable ambientCG source exists; missing exact sources are never represented as exact material assets. All final surface selections still need close-up visual review.

Bark001 is intentionally non-square; its complete matching 2K map set retains the original aspect ratio. Current HDR archives may provide Radiance HDR or OpenEXR; the installer rejects clipped/tonemapped previews and records the exact member and hash. Native acceptance requires the installed HDR panorama to load in the actual Godot renderer. Offline installer regressions run before acquisition.
