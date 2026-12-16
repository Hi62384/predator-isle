# Realistic resource art

World piles use their existing one-mesh-per-kind cache and PBR materials.
Inventory slots, hotbar, resource lists, drag previews and the item inspector
share imported 192 × 192 RGBA textures in `assets/items/icons/`. The resource
cache loads each texture once per game session. To add art for a resource,
place a PNG named after the lowercase `ResourceKind` alongside these icons.

The built-in image generator produced all seven icons. Each prompt called
for a centered, isolated, original photorealistic survival-game inventory
illustration, natural tones, a soft upper-left studio key, a slightly elevated
three-quarter view, a readable silhouette, transparency, and clear margins.
The subjects were split cedar logs, a blue-gray granite cobble, raw hematite,
cast iron ingots, flax fibers, a twisted hemp rope coil, and folded tanned
leather. Each cutout was trimmed and centered with a maximum dimension of
168 pixels on the 192-pixel canvas.

The world-pile material sources are recorded below.

- Poly Haven Rock Boulder Cracked (CC0), https://polyhaven.com/a/rock_boulder_cracked .
  Embedded item studio assets/materials/STONE_SOURCE_PROVENANCE.json.
- Embedded environment studio original bark, endgrain, fiber and ore maps:
  assets/material_surfaces/README.md and surfaces.json.
- Embedded item studio original rope/leather and user-owned steel:
  assets/materials/PROVENANCE.json.

World mesh geometry uses conventional
swept cross sections, tangent-space UVs, smooth normals and bevels. Actual
desktop and taller inventory screenshots and native mesh/material regressions
remain necessary for acceptance, alongside existing drop/pickup tests.
