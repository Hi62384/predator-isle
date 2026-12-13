# Native / export colour audit — read-only production investigation

The copied native snapshot and current source have identical ShelterTransportProfiles.gd, MaterialLibrary.gd and photographic diffuse map hashes. The photographed pile map is present in native (parent inspected close-up). No production shader, geometry, map or snapshot was changed by this investigation.

Actual generated runtime material diagnostic (`fur_runtime_material_diagnostic.json`) versus actual public GLB:

| Property | Runtime | glTF |
|---|---|---|
| Fur sRGB tint | 0.48, 0.43, 0.36 | linear factor below |
| Fur linear tint | 0.195994, 0.154872, 0.106539 | same |
| UV scale | 3.333333, 3.333333 | same KHR_texture_transform |
| Normal scale after quality | 1.695 | same |
| Roughness after quality | 0.98 | same |

The intended fur tint is brown, not cream. Texture mean before tint is approximately0.9004,0.8137,0.7221. Native's brown pile therefore agrees with the actual material; the cream-like exported screenshot does not indicate a differently authored material.

Lighting/presentation differ substantially: Blender uses three large area lights with powers550/300/420 × asset extent² plus world strength0.65, and AgX. Native uses directional1.0/0.26, ambient0.26 and Godot Filmic. Blender's bright studio exposure and highlight desaturation makes this brown material look cream and olive canvas look pale gray-green. Numeric material parity rules out wrong tint serialization; illumination/tonemapping remain the presentation mismatch.

Bounded recommendation: do not lighten the production fur to compensate for a bright offline screenshot, and do not modify accepted geometry. Standardize preview lighting/colour management against neutral swatches, or label offline previews as differently lit and use actual native renders for colour approval. A diagnostic lower-illumination Blender render uses the same GLB unchanged and a separate output filename; it does not replace canonical/native evidence.

Canvas runtime probe additionally confirms sRGB tint(0.592800,0.642200,0.503880), converted linear(0.310208,0.370043,0.217650), exactly the public GLB factor; UV62.5, normal0.339, roughness0.948 also match. No canvas tint change was made.

Actual diagnostic image `shelter_transport_fur_bedroll_lighting_probe.png` renders the same unchanged GLB with area lights at15% of the original studio powers and world0.25: the fleece is visibly brown and canvas olive, consistent with the native report. This is a controlled presentation comparison, not a replacement for native QA or a claimed exact renderer match.
