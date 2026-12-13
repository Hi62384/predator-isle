# Static asset batching

`tools/optimize_fixed_glb_batches.py` reduces mesh/surface submission overhead for the newly authored fixed equipment. It never modifies `.blend` sources or original manufactured firearm/armor assets.

- Static opaque geometry is grouped by **exact material index and vertex attribute layout**.
- World transforms are baked to float32 positions/normals. Triangle ordering within each original primitive and UVs are retained. No decimation, remeshing, texture recompression or material substitution occurs.
- Original logical nodes remain with their names, transforms and extras; batched source details are embedded as metadata. Sidecars retain the full original node hierarchy.
- `CrystalModule`, moving/pivot subtrees and transparent mesh nodes remain separately addressable. This preserves crystal finish changes, sockets and transparent sorting.
- Unsupported skins, animations, morphs and primitive metadata are rejected, not silently discarded.

## Evidence

`reports/static_batch_optimization.json` maps source/output SHA256, component names, counts, position/normal error, bounds, triangle winding, exact material/image identity and preserved accessors for each file. `reports/static_batch_source_hierarchy/` contains original hierarchy sidecars. `reports/static_batch_godot_load.json` verifies actual Godot GLTF loading, current output hashes and imported surface counts.

Counts represent potential surface submissions, **not measured GPU draw calls or FPS**. Metadata and uint32 indices can slightly increase file size. Runtime rendering still depends on scene composition, materials and hardware.

## Rebuilding authored assets

Authoring `.blend`/Python source exports unbatched GLBs. Run the optimizer after approved geometry revisions. Keep heavy work serialized through `tools/run_guarded.py` using the shared lock.

1. Dry-run a named subset with `--only item_id ...`.
2. Inspect the receipt and actual output.
3. Apply with `--apply --only item_id ...`.
4. When an already optimized item has a genuinely new authored source, also pass `--new-source-revision`. This retains the old original under a content-addressed backup filename. Optimized input is rejected as a new authored source.
5. Run `godot --headless --path . --script tests/StaticBatchLoadAudit.gd` through the guard.

Original unoptimized binaries are under `build/private/static_batch_originals/`; candidates under `build/private/static_batch_candidates/`. These are private build intermediates, not runtime assets. Never run a broad authoring rebuild during a batching job, and never overwrite `.blend` sources with batched mesh geometry.
