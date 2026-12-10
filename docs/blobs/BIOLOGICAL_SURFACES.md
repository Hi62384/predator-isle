# Biological surface overhaul

Visual target: user-supplied dark charcoal/violet amalgamations, reference seeds 23–32. This first checkpoint replaces the unfiltered hash-height bump shader, not the global anatomy architecture yet.

Six original periodic 256×256 RGBA data textures: leathery folds, directional fibers, thin vascular tissue, pustule islands, pitted tissue, and cartilage ridges. RG encodes bounded slopes, B pigment, A motif strength. Mipmap chains are generated before upload to a shared Texture2DArray. The main and membrane shaders sample the same rest-space triplanar field; regional weights are authored on actual geometry in CUSTOM3. Sacs, holes, boils, face/limb collars and vascular roots influence nearby surface masks. Slopes are transformed into the deformed frame and bounded; roughness is clamped away from subpixel mirror highlights. No per-frame texture generation and no third-party assets.

Research references (techniques and API, no copied external code or assets):
- https://docs.godotengine.org/en/4.6/classes/class_texture2darray.html
- https://docs.godotengine.org/en/stable/classes/class_imagetexturelayered.html
- https://docs.godotengine.org/en/stable/classes/class_image.html
- https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/spatial_shader.html
- https://docs.godotengine.org/en/stable/tutorials/3d/particles/process_material_properties.html

Validation: numerical texture/attribute tests plus real rendered seed gallery. This checkpoint has not yet been visually accepted; dedicated seated anatomical modules and improved particle geometry are follow-up work.
