# Authored crafting stations

These are original Blender-authored **exterior game props**, not operational machinery or fabrication plans. Their silhouettes, materials and visible supports are designed for grounded survival-game scenes.

Every station has its own purpose-specific geometry. The forge has a masonry hearth and extraction hood; the anvil uses a shaped horn/waist/heel on a stump; the sewing station includes an open-throat cast body, handwheel and treadle; the other stations have distinct assemblies rather than a renamed empty bench.

The `.blend` files are editable authoring sources, and the `.glb` files are fixed game exports with named components. They use metre scale and export to Godot Y-up. Small surface details are restrained; fixtures are static unless later rigged by the game.

Authoring source: `tools/build_station_assets.py`.
Structural audit: `tools/audit_station_assets.py` and `reports/station_asset_audit.json`.

Shared material inputs come from `assets/materials/`, whose provenance notices remain authoritative. Tinted 512px albedo derivatives are stored under `textures/`; base normals and roughness values are reused without synthetic image-generation claims. Appearance still requires actual game lighting and visual review. Structural validation is not a photorealism guarantee.

The fictional research apparatus does not establish any permanent crystal powers. The medical station is visual equipment only and makes no treatment or protective-safety claims.
