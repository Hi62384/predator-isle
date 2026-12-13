# Item surface library

Runtime maps are bundled, precomputed, and reused. Generation never loops over pixels at runtime. StandardMaterial3D uses tangent-space OpenGL normal maps and conventional PBR values, so GLB exports retain materials without a custom shader.

- Walnut, blued-steel and stainless maps are original artwork from the user's Predator Isle firearm source pack. These are not represented as photographic scans.
- Canvas, leather, bone, chitin, rope, polymer, tissue and satin-steel are original deterministic material art from `scripts/materials/author_surfaces.py`. Weave, leather grain, fine directional metal brushing, and longitudinal growth have different structures. They are intentionally subtle rather than uniform heavy noise.
- Stone uses the CC0 Poly Haven Rock Boulder Cracked source. Exact license/source/hash evidence is in `STONE_SOURCE_PROVENANCE.json`. The original normal's six invalid compressed RG pixel pairs were repaired in the inherited source; its remaining pixels were preserved.
- Material identity, game-balancing properties and scalar appearance settings are separate in `definitions/materials.json`.
- Maps named `_roughness_multiplier.png` are normalized local variation around 0.95. This avoids multiplying a roughness value by another absolute roughness value and unintentionally producing a glossy surface. Original absolute maps remain bundled for authoring.
- UV grain direction is the geometry generator's responsibility. No runtime triplanar shader or expensive noise synthesis is required.
- Material density is indicative; other physical-looking properties are normalized gameplay profiles, not fabrication, medical, protection or engineering specifications. Crystal effects are empty/configurable until game canon defines them.

The authoring script requires Python, Pillow and NumPy only if regenerating the original maps. Existing source maps are reused from this folder when the original author workspace is absent.

Canvas defaults to an eightfold UV scale for millimetre-scale weave on metric garment UVs. Backpack generators may override this on duplicated materials for local circumference-based UV charts; they must not multiply the shared scale twice.
