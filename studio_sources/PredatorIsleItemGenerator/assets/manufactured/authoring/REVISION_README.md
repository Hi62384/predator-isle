# Item Studio firearm exterior art revision — promoted review checkpoint

This is an Item Studio derivative of the original Predator Isle firearm art. The separate original firearm Library project has not been replaced. These are visual game props, not functional engineering models.

## Current review state

All 34 retained firearms have been promoted into the Item Studio runtime copies after scoped native review of their exact current candidates. The promotion receipt and review gate in `reports/revision/` record the authoritative GLB hashes. Five final sling-support corrections also passed targeted native contact review. Historical candidate handoffs retain their original pending statuses as evidence of the process; the later promotion receipt supersedes those statuses, not the recorded hashes.

These are scoped default-view appearance and assembly checks, not certification of every configuration, photographic realism or exact production replicas. Uzi and MAC-10 retain their original geometry with material/culling improvements. Fourteen additional named firearm definitions remain explicitly unavailable. The original separate firearm Library pack has not been overwritten.

## Source and validation

`source/item_studio_*.py` contains Item Studio-only exterior revisions. Original source modules and original procedural material maps were recovered from the owner's existing firearm source artifact. Primary maker/government reference photographs are used privately for shape comparison, not included or redistributed as textures.

`source/build_realistic_asset.py` builds one candidate, checks its source meshes, UVs and logical animation pivots, then exports GLB. `source/render_original_batch.py` renders actual GLB files with neutral lighting. Run heavy tools only with the main project's `tools/run_guarded.py` and its shared lock/memory/CPU limits.

`tools/firearms/audit_glb.py` and `audit_topology.py` in the main project inspect actual exported triangles, not only Blender polygons. `repair_export_shading.py` changes no triangle winding: it splits only corners with exported vertex normals behind their geometric face and removes exact-zero-area triangles. Original embedded texture bytes, node names, transforms, part roles and pivots are retained. This does not fix silhouette/contact defects; those require source art revisions.

Factory guns retain fixed configurations and recognizable profiles. Seed is not a license to randomly deform a named manufactured firearm. The unusual iron-only SVD/AWM configurations are explicitly game-art adaptations, not claimed standard factory issue. No skin rigging or animation clips are authored; logical moving meshes and pivot metadata remain available for game animation.

The `authoring` tree is excluded from Godot import using `.gdignore`. Native review uses copied snapshots outside the production project. Avoid bundling duplicate baseline/candidate GLBs or rejected diagnostic images in the final user package; retain them locally as QA history.

## Exact-source reproducibility limits

The packaged editable Blender scenes and promoted GLBs are the exact reviewed artifacts. Three historical per-model manifests (Blunderbuss, M14Rifle and SingleShotSurvivalRifle) retain source_sha256 values for earlier script bytes that are not present in the current source snapshots. Their original source-hash history is preserved, not rewritten to imply byte-identical reconstruction. Current shared authoring recipes are provided, but rebuilding those three from scripts is not certified to reproduce the reviewed bytes; use their packaged editable Blender scenes as the authoritative editing starting point.
