# Predator Isle Item Studio — verification record

## Coverage

260 registered blueprints across 16 categories: 107 procedural routes, 31 hybrid routes and 122 assigned fixed-model routes. All 260 generated or loaded nonempty geometry in the final technical census. These counts describe implementation, not a claim that every item is photorealistic or production-art approved.

The 35 supplied firearm foundations remain unchanged, self-contained GLBs: 29 manufactured models load fixed geometry; six handmade models use bounded visual construction changes and logical moving parts. Fourteen armor families generate coordinated complete assemblies. Fixed devices, fieldgear, stations and foods have original Blender sources.

## Appearance and construction

Actual native Godot previews were inspected across representative families and repeatedly corrected: tool-specific profiles, joined handles and blades, coherent boots/masks/harnesses, continuous cloth, fitted food vessels, meaningful species-independent item distinctions, seated building lids, framed windows and more usable stair/ramp defaults. Crystal technology uses physical seats and supports, not invented levitation. The containment case is explicitly a deployed inspection assembly; closed-case storage is not represented.

The fidelity is grounded initial game-asset work, not photographic scans, high-resolution hero art or finished production character rigging. Models retain simplified surfaces and reusable material UVs. Technical availability and native visual-review status are distinct in the UI.

## Automated verification

- All catalog defaults generate or load; saved configurations reconstruct deterministically.
- Every exposed parameter/material/attachment and quality/condition control changes relevant geometry or appearance (1,445 mutation checks).
- Invalid/unknown/non-finite inputs, missing/corrupt assets, material cache isolation and portable scene exports are tested.
- Actual GLB exports reload with matching triangle counts, no mannequin, saved component/socket metadata and retained moving pivots.
- Armor extreme proportions, inspection poses, contact samples and static batching parity are checked; no cloth simulation or universal collision certification is claimed.
- Utility connections are checked against actual triangles and conservative receiving volumes across parameter extrema and detail levels.
- Original fixed-model batching preserves positions, UVs, material assignments and embedded image bytes within declared float32 transform tolerances; draw-submission reductions are not FPS measurements.
- Building Godot scene exports contain static triangle colliders matching visible geometry; exported colliders received vertical physics ray checks. GLB exports contain an explicit collision recipe, not Godot physics nodes. Character-controller traversal remains game-specific.

Exact final test receipts and native renderer measurements are supplied under `reports/`; historical reports are not substitutes for the final release receipts.

## Performance and delivery limits

Default reconstruction/load times were below one second on the bounded build-machine test, with roughly 0.3-second slowest observed cases. This does not guarantee an average computer's cold import, GPU upload, driver performance or rendering frame rate. Fixed authored meshes have no user-selectable authored LOD variants; the detail selector does not simplify them.

The Windows x86-64 executable uses the official matching Godot template and embeds its PCK. Its bundled resources are tested by loading that PCK with the Linux Godot engine. Native Windows execution is not verified in this environment; the executable is unsigned.

The source ZIP omits only 600 reconstructible duplicate firearm PNGs and their import sidecars. A clean import of all 35 unchanged GLBs regenerated all 600 PNGs with byte-identical hashes and loaded every scene. No texture downsampling or lossy compression was used for this reduction. The executable retains its required imported resources.

No game integration, network server, real-device engineering, medical efficacy or protective-equipment certification is included. Gameplay statistics are configurable balancing estimates.

## Actual renderer resource sample

The native six-item probe used Compatibility OpenGL on CPU llvmpipe, not an average gaming GPU. Visible 3D draw submissions were 14 (axe), 32 (Glock 17), 59 (M1911), 38 (AKM), 176 (chitin armor including preview context), and 23 (forge). Armor is still relatively draw-call-heavy. The bounded material cache reduced end-of-sequence texture allocation from 278.21 to 143.21 MiB; this is an allocation measurement, not a hardware-memory or FPS guarantee. Full counters and caveats are in `reports/independent/FINAL_RESOURCE_AUDIT.md`.

## Native interaction and final corrections

Actual native search, item selection, save configuration, switch item, load configuration and GLB export passed. The exported containment case retained the deployed-inspection warning and separately hinged lid metadata. Final storage shells, carry loops, seated lids, cloth continuity, collector supports, stone albedo, optics and crystal supports received multi-angle native review. Evidence is in `reports/final_native_validation_notes.md` and its actual application screenshots.

There are no supplied skinned rigs, animation clips or authored fixed-model LOD variants. Moving nodes are animation-ready organizational pivots only. UV/material reuse is practical for editing but is not a unique texture-bake pipeline. The application is a standalone authoring checkpoint, not a plug-and-play finished game inventory/crafting/network system.

## Stat sanity and energy roles

Mass estimates now use explicit shell thickness for flexible/empty containers rather than the enclosed volume. Representative default game estimates: canteen 0.578 kg / 1.3 L, waterskin 0.336 kg / 3.2 L, kettle 1.784 kg / 4.1 L, hammock 0.949 kg, sleeping mat 1.832 kg, collector 6.688 kg / 23.5 L. These are balancing estimates, not certified specifications. Generator and solar source roles do not display invented battery runtimes; battery storage requires a connected load, and passive cable/distribution devices do not imply energy storage. Fuel, daylight and output behavior remain game-integration settings.

## Final exact-source suite

All eleven final suites passed: 12,761 integration checks, 1,445 exposed-control mutations, eight GLB export examples, 289 UI workflow checks, 149 independent core checks, three portable Godot scene exports, cache lifetime/isolation, 40 building collision checks, 93 batched fixed-asset loads, all-260 bundle census and mass/energy-role sanity. Final receipt: `reports/final_release_checks_receipt.json`; concise results: `reports/FINAL_RELEASE_VERIFICATION.json`.

Final source/PCK parity: all 260 entries, 1,395,762 triangles; slowest bounded CPU reconstruction 242.655 ms in source and 285.401 ms from embedded PCK. Both had zero failures. Native Windows launch remains untested. EXE SHA-256: `1d8a41675e64dd15db678e6db25bdf04ee9b2c0f74ab189fcff2bffa580b0f9d`.
