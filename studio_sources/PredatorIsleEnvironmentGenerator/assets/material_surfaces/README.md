# Original UV PBR surface library

These 16 surface sets (48 PNG maps) are original deterministic mathematical
art created for this project. They contain no photographs, downloaded texture
assets, or third-party artwork. The authoring source is `author_surfaces.py`.
They are supplied for use, editing, and redistribution with this project and
its generated/exported props.

## Runtime and export contract

- Bark, stone, granite, ore, sediment, calcite, endgrain and soil maps are
  512 × 512; smaller organic, foliage, wood/fiber and obsidian maps are 256².
- Each set has independent albedo, tangent-space normal and roughness images.
  Albedo is a neutral sRGB multiplier of the catalogue color, not a baked light
  or shadow image. The normal is derived from a separate height field and uses
  the OpenGL/glTF +Y convention. Roughness is a linear red-channel multiplier
  (mostly 0.8–1.0) of the material's roughness parameter.
- Spatially tiled surfaces use periodic noise and wrap-aware normal gradients.
  Leaf/petal/endgrain are dedicated nonrepeating UV0-domain maps.
- Imported images are lossless with mipmaps. Anisotropic filtering and ordinary
  mesh UV0 work in Godot's Compatibility renderer and glTF PBR export. There is
  no triplanar shader, camera-dependent projection, or runtime texture synthesis.
- Tube U runs around the circumference, V follows growth/arc length. Endgrain
  maps use a disk centered at (0.5, 0.5); leaves use U across the blade and V from
  base to tip. Geological and large organic surfaces provide continuous UVs.
- Authored needle/fern alpha atlases remain wholly separate. Their alpha mask,
  cutoff, double-sided setting, and identity UV transform are preserved.
- Only 16 canonical sets can enter the shared map caches. Material retention is
  bounded to 256 entries, and arbitrary explicitly loaded atlas files to 32.
  Seed and detail changes reuse the original textures, not regenerated copies.
- The exporter corrects two Godot 4.6 serialization discrepancies: missing
  normal-texture UV transforms and unrebiased tangent-Z PNG channels. Corrected
  normal-only copies do not alter images shared with base color or roughness.
  The normal repair uses a shared 64 KiB lookup table and accepts imported maps
  up to 4096 pixels per side, with a combined 32 Mi-pixel budget, 128 MiB source
  file budget, and 256 MiB output budget. Oversized exports fail explicitly with
  a resize/split instruction rather than silently exporting incorrect normals.

## Authoring and verification

```sh
python3 assets/material_surfaces/author_surfaces.py
python3 tests/test_material_surfaces.py
godot --headless --path . --editor --import
godot --headless --path . --script tests/MaterialSurfaceTests.gd
python3 tests/test_material_glb_contract.py
python3 tests/test_material_glb_contract.py reports/material_surfaces/uv_pbr_contract.gltf
godot --headless --path . --script tests/LargeNormalExportTests.gd
python3 tests/test_large_normal_exports.py
```

`surfaces.json` records exact source PNG SHA-256 hashes and color conventions.
`reports/material_surfaces_contact_sheet.png` is a 2D albedo/relief inspection
sheet, not a rendered generated prop. The Godot test exports real GLB material
fixtures and checks image embedding, alpha and KHR_texture_transform scaling.
Actual family prop exports still require visual inspection; high-resolution
PBR maps alone are not evidence that every catalogue asset is photorealistic.

### 0.9.6-dev geology repair
`author_geology_surfaces.py` regenerates only the granite triplet as an original
periodic feldspar/quartz/biotite mineral fabric (not generic per-pixel noise).
Run it after `author_surfaces.py` to retain this revision. The unchanged other
surface maps remain authored by `author_surfaces.py`. `geology_revision.json`
records the exact pixel hashes. No reference photography is shipped.
