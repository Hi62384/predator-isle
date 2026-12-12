# Axe exterior profile revision

Native evidence inspected: `reports/revision/native_family_axes_page3.jpg` (actual running Godot snapshot, not an illustrative rendering).

The previous heads used continuously smoothed rounded rings and compounded beard multipliers. That produced swollen cheek faces, a lumpy poll and exaggerated triangular beards. This revision uses planar cheek sections with narrow perimeter chamfers, distinct taper/grind zones, bounded toe/heel/throat profiles, and coherent low-quality variation rather than sinusoidal face ripples. Named profile defaults now give heavier heads appropriately substantial haft diameters.

Exterior visual references consulted (not distributed as assets):
- Gränsfors Bruk forest axe collection: https://www.gransforsbruk.com/en/c/shop/forest-axes
- Gränsfors Small Forest Axe product photography: https://www.gransforsbruk.com/en/p/small-forest-axe
- Gränsfors splitting axe collection: https://www.gransforsbruk.com/en/c/shop/splitting-axes

These are original exterior game models, not copies of internal mechanisms or fabrication specifications. Technical topology/contact tests do not establish realistic appearance. Actual exported GLB front/oblique renders and a subsequent native review are required; no visual approval is claimed here.

## Verified final pass

`AxePlaneProfilesTest.gd`: 63 profile/material/extreme cases, 336 directed-edge/normal/contact checks passed. The older 135-case material/diameter gate also passed. `AxePlanesExport.gd` now uses the actual public canonical generator and `ItemIO.export_item`, asserting both per-surface finish zones survive the material postpass. All seven profiles exported and four comparison images rendered successfully; see `reports/revision/axe_realism_handoff.json`. Native visual acceptance remains pending.
