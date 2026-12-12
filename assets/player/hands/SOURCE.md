# First-person arm assets

Human surface topology, young-adult male morph, skeletal joint definitions and skin weights are derived from MakeHuman's artist-made CC0 assets at commit a8bc2d54ff0ac92e78ff71431b1023eda42bf482:

- https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/3dobjs/base.obj
- https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/targets/macrodetails/caucasian-male-young.target
- https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/rigs/default.mhskel
- https://github.com/makehumancommunity/makehuman/blob/a8bc2d54ff0ac92e78ff71431b1023eda42bf482/makehuman/data/rigs/default_weights.mhw

Copyright (C) 2020 Data Collection AB, Joel Palmius, Jonas Hauquier; source mesh and associated artwork were released under CC0 1.0. The original files contain additional attribution. https://creativecommons.org/publicdomain/zero/1.0/

Only the left and right arm surface groups are retained, in metre-scale hand-local coordinates. One Catmull-Clark subdivision pass preserves the original anatomy and UV seams; skeletal weights are interpolated and normalized to four influences. The resulting glTF files each have an independent wrist, metacarpals, and three joints per finger. The proximal cut lies off-screen in the authored first-person pose. No Hoogie assets are used.

The skin atlas is derived from MakeHuman's CC0 young Caucasian male material (see https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html). The pinned source mirror is https://github.com/vidya-hub/makehuman-core/blob/06e129ac920593f9f315e03d6d5b3f843504de7f/data/skins/young_caucasian_male/young_lightskinned_male_diffuse.png . The source material explicitly identifies the CC0 re-release: https://github.com/vidya-hub/makehuman-core/blob/06e129ac920593f9f315e03d6d5b3f843504de7f/data/skins/young_caucasian_male/young_caucasian_male.mhmat .

The production hand assets have 8,226 vertices and 15,416 triangles each before import optimization, with 22 joints per arm. The atlas is cropped to the used UV regions, unused pixels are neutralized, and island borders are padded for mipmaps. No runtime network fetches, full-body mesh, or primitive-based hand fallback are needed. The original photos are not claimed to be full-resolution scans of the reference image; the game uses their color texture and restrained texture-derived relief.

The runtime C# code loads these imported skinned scenes and applies subtle independent finger flexion, wrist motion, breathing, and gait/sprint blending. Automated render fixtures retain open-air, close-wall, idle, walking, and sprint screenshots for visual review.

The viewmodel pose is framed against the supplied first-person concept: wrist-local models are closer to the eye, angled up/inward, and keep the central aiming region open. Sparse, antialiased forearm hair is an original shader detail applied only to the arm, without extra meshes or draw calls. The result is a real 3D interpretation of the reference, not the generated screenshot itself.

## Follow-up skin detail

The existing MakeHuman CC0 arm topology was refined with position-only, sub-millimetre tendon and approximately 1.2 mm dorsal knuckle sculpting. No additional triangles or changes to the skeleton or weights. The tangent-space anatomical normal maps are original UV-rasterized relief derived from the exact arm geometry, with branched dorsal veins, wrist and palm folds and finger-joint creases. A shared original pore normal tile adds fine relief. These are synthetic anatomical detail maps, not claimed to be scanned skin. All texture sampling uses mipmaps. The offline baker is tools/rendering/bake-hand-relief.mjs; run it only on the original pre-sculpt meshes to avoid applying the sculpt twice.

## Reference-fidelity follow-up

`node tools/rendering/bake-hand-anatomy.mjs` regenerates 1024×1600 tangent-space normal and RGB anatomical masks from the existing skinned geometry (without sculpting it again). Mask channels contain dorsal veins, knuckle/crease pigmentation and nail plate regions, anchored to joints and UV charts. A 256×256 pore tile is separately mip-filtered. Original photographic albedo imports losslessly. The relief is synthetic anatomy, not a new photographic scan. Approved pose and geometry remain unchanged.

## Epidermal refinement

`node tools/rendering/bake-skin-epidermis.mjs` creates the shared 512×512 periodic tangent normal and correlated cavity/pigment/roughness maps. They preserve the original photographic color and the existing UV-aligned anatomical relief; no rig, pose or mesh edits. This is synthetic microstructure, not a newly sourced scan. The shader bounds sharpening to resolved texture footprints and varies skin roughness and cavity together.
