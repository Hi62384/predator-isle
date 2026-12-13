# Schema-3 standalone bundle verification

The Windows executable has an embedded Godot PCK. Validation must read that exact pack, not resolve missing resources from the author's project.

After final runtime assets are promoted and the source is frozen, run these through `tools/run_guarded.py` (shared resource lock), using separate output folders:

```sh
python tools/verify_schema3_bundle.py --source-baseline --full-catalog --output reports/revision/final_source_baseline
python tools/verify_schema3_bundle.py --exe build/Windows/PredatorIsleItemStudio.exe --full-catalog --baseline reports/revision/final_source_baseline/runtime.json --output reports/revision/final_windows_bundle
```

The source baseline must be regenerated after any runtime geometry, material, definition or code changes. The bundle verifier:

- Streams the executable and extracts its declared embedded PCK range; rejects malformed footers, unsupported versions and encryption/sparse packs.
- Checks every packed entry's range and directory MD5 and records a SHA-256 inventory. Its source-byte checks cover all definition JSON files and exact imported/raw resource payloads also present in the current source workspace. Compiled scripts are not falsely compared to source `.gd` text, nor imported textures to original image bytes. Exported `.import` files intentionally omit editor-only dependencies/parameters: each retained remap value must match the source and every target must exist in the pack with the exact source-imported payload SHA-256. Incorrect targets, absent payloads and altered payload hashes are rejected by `tests/test_import_remap_validation.py`.
- Creates a temporary project containing only the verifier and manifest. Before mounting, the runtime registry must be absent. Runtime code, models, textures and definitions then come from the extracted pack.
- Verifies 32 equipment families, 48 firearm definitions, 220 profiles, 206 technically available and 14 unavailable. Missing models must not generate substitutes or export.
- Exercises public generation, canonical save/load and GLB/metadata export. In full-catalog mode, compares every generated model's mesh arrays/transforms and triangle counts against the exact-source baseline, yielding/releasing roots between items.
- Records engine diagnostics and fails on script errors, even if the process exits zero.

`tests/test_embedded_pck_extraction.py` creates a tiny real Godot PCK, embeds it behind a deliberately non-executable MZ test prefix, verifies exact extraction and actual Godot remount, and checks malformed inputs. It is a tooling test, not a Windows build.

The footer and v2/v3 parsing follows Godot's official [pack reader](https://github.com/godotengine/godot/blob/4.6-stable/core/io/file_access_pack.cpp) and [pack writer](https://github.com/godotengine/godot/blob/4.6-stable/editor/export/editor_export_platform.cpp).

**A passing result does not mean native Windows execution, GPU-driver behavior, or artistic quality has been tested.** It establishes packed-runtime integrity and source/bundle geometry parity on the Linux validation engine. Native Windows acceptance remains a separate disclosed limit.
