# Build and verification — schema 3 overhaul

## Toolchain and project

Use Godot **4.6.3**, Compatibility renderer. Blender **4.3.2** is used by original asset-authoring scripts, but is not needed to run the app or import its Godot project.

1. Extract the source folder to a writable location and import `project.godot`.
2. Allow Godot to import its textures and self-contained GLBs, then run the main scene. Source imports are configured sequentially to avoid transient parallel texture-import memory spikes.
3. To build Windows, install the matching official Godot export templates. Run the `Windows Desktop` export preset. Output is `build/Windows/PredatorIsleItemStudio.exe`, with embedded PCK.

Official templates: [Godot 4.6.3 archive](https://godotengine.org/download/archive/4.6.3-stable/). Do not substitute a different engine/template version to conceal a missing build dependency.

## Availability is not visual acceptance

The schema-3 catalog contains 32 equipment families and 48 firearm definitions. At the current technical checkpoint, 206 of 220 family/profile combinations generate or load; 14 exact manufactured firearm assets are explicitly unavailable. Re-run the catalog test for the final frozen source. Missing assets must never silently substitute another gun or generic geometry. A generated/loaded status does not certify art quality, exact replica fidelity or all parameter combinations.

The current runtime copies of all 34 available firearm models match the reviewed promotion receipt at `reports/revision/firearm_promotion_receipt.json`. Promotion preserves backups outside the deliverable and does not replace the separate original firearm pack. Re-check these bytes after any subsequent edits; a prior review does not cover modified geometry or materials.

## Technical gates

The current overhaul suite is:

```sh
python tools/run_schema3_checks.py
```

It runs individually guarded checks, stops on the first failure and records exact script/definition/scene/project-setting hashes before and after. Source mutation during the suite invalidates the aggregate result. Each test rejects engine/script errors even if Godot exits zero. The runner serializes expensive jobs and imposes CPU, memory, disk and timeout bounds; it is a Linux authoring helper, not a Windows runtime requirement.

An individual test can be run on the build machine with:

```sh
python tools/run_guarded.py --receipt reports/check.json --cancel-file /tmp/item_check.cancel --timeout 300 -- python tools/run_godot_test.py res://tests/Schema3CatalogGenerationTest.gd
```

`tools/run_release_checks.sh` and older v0 reports are historical; their legacy catalog assertions are not a schema-3 release gate. Current per-family geometry, contact, material, mutation, export and visual evidence also need review. The compact aggregate suite does not replace those domain-specific gates.

Before release, verify the exact source ZIP and executable contents, resource availability, exported mesh/pivot/material preservation, missing-asset behavior and save/load roundtrips. A Linux engine reading an embedded Windows PCK validates bundle contents, **not native Windows execution or driver behavior**. Native Windows acceptance is separate.

## Performance boundaries

Interactive generation releases previous instances and yields between independent batch items. Caches are bounded; editable instance materials are private, while immutable mesh/texture resources can be shared. Do not retain the whole catalog in memory or interpret sequential cloud benchmarks as an average-PC guarantee. Fixed manufactured models retain their authored geometry and do not yet have dedicated reduced LOD meshes.

## Asset authoring

Preserve original `.blend` files, source scripts, material attribution and exact candidate manifests. Firearm revisions are isolated Item Studio game-art copies; do not overwrite the original separate firearm pack. Scripts must run with Blender `--python-exit-code 1` so script errors fail the job. Verify exported geometry, normals, contacts, UVs and logical moving-part pivots after each authoring pass.

Firearms, archery and traps are nonfunctional visual game assets. No fabrication specifications, internal mechanism simulation or real-world engineering certification is supplied. Armor uses articulated inspection pivots, not a production skinned animation rig; no universal protective-performance claim is made.

Source/runtime tests and scoped visual reviews are distinct. Keep unresolved art gates and exact missing models explicit in the release notes rather than presenting a technical census as blanket visual approval.

## Verify the actual downloadable source ZIP

Use a **fresh nonexistent** destination and an external receipt path. Run this command inside the shared guarded runner on the build machine:

```sh
python tools/verify_source_archive.py --archive /path/Predator_Isle_Item_Studio_Source.zip --destination /workspace/scratch/395fe8e91353/source_release_verify --receipt /workspace/scratch/395fe8e91353/source_release_verify.json --import --catalog
```

The verifier rejects traversal/absolute/duplicate/symlink archive entries, cache/private/build content, missing `reports/.gdignore`, unmanifested files and incorrect sizes/SHA-256 values. It publishes the extracted folder only after complete byte verification. Godot4.6.3 then imports that extracted project and runs its own catalog test there, not against host project files. Source cache absence is checked **before** import; newly created `.godot` files are expected during the clean import. The receipt reports archive hash, import diagnostics and runtime census. A fixture test is not a substitute for running this on the final downloadable artifact.

## Verification evidence

Asset promotion and scoped native default reviews are complete. The promoted-source final 20-test aggregate, full source catalog baseline and isolated executable-bundle catalog parity passed; see reports/revision/clean_export_promotion.json. The final downloadable-ZIP clean import/catalog test produces an external receipt tied to its exact archive SHA256. Do not reuse earlier baseline-assets receipts or treat an interrupted/missing receipt as a pass. Native Windows driver/execution testing remains outside these checks.

The packaging helper includes JSON material provenance alongside text documentation in the Windows ZIP. `python tools/test_packaging_provenance.py` verifies this contract and the `--source-only` option, which preserves an already verified Windows ZIP while restaging source.

For delivery size limits, use `--split-authoring` to put exact editable firearm scenes/manifests in an optional companion ZIP. All runtime GLBs, textures, code and source authoring/provenance remain in the core project. Extract both archives beside each other to merge their PredatorIsleItemGenerator root; the separate AUTHORING_FILE_MANIFEST.json never overwrites the core RELEASE_FILE_MANIFEST.json. Install the companion before rerunning the full curated authoring-package build.
