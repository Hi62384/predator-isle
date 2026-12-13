# Realistic resource art

The ground meshes and inventory thumbnails use the same UV-mapped geometry
and existing PBR maps. World piles retain the existing one-mesh-per-kind cache.
A 192px offscreen studio renders the seven transparent thumbnails once per
HUD and releases its viewport. Stack quantities still affect only scale.

Sources already present in this repository:
- Poly Haven Rock Boulder Cracked (CC0), https://polyhaven.com/a/rock_boulder_cracked .
  Embedded item studio assets/materials/STONE_SOURCE_PROVENANCE.json.
- Embedded environment studio original bark, endgrain, fiber and ore maps:
  assets/material_surfaces/README.md and surfaces.json.
- Embedded item studio original rope/leather and user-owned steel:
  assets/materials/PROVENANCE.json.

No new external binary assets were imported. Mesh geometry uses conventional
swept cross sections, tangent-space UVs, smooth normals and bevels. Actual
desktop and taller inventory screenshots and native mesh/material regressions
remain necessary for acceptance, alongside existing drop/pickup tests.
