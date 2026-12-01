# Original-runtime stopped cave endpoint: verified result

[Run 46730256809](https://github.com/Hi62384/predator-isle/actions/runs/46730256809), job `142939338109`, passed on source commit [92e0eb4beea995967a2907995b3d5656282fd7f8](https://github.com/Hi62384/predator-isle/commit/92e0eb4beea995967a2907995b3d5656282fd7f8), tree `957fc61f8790f83a288074f5814fde0e5f8af406`. The branch is `dev/terrain-cave-stop-validation`.

The full game used exact original runtime `d222ebe6b6aa3db531c5f249e13c26a6a14044e6`, tree `9ea51d6ac1970c3a5589f7f3b8f7c2fe834fc325`, plus the five explicitly pinned test overlays and unchanged runtime observer. Production code, original cave generation/layouts, assets and the four physical terrain rings were unchanged.

## Results

| Verification | Observed result |
|---|---|
| Builds | Three clean builds; zero warnings/errors |
| Diagnostic controls | 5 parser, 8 storage, 25 SOS lookup, 3 fixed-mode dispatch |
| Existing runner controls | 91 native guards and 74 capture controls |
| In-game assertions | **4,564 passed**, including 89 oracle checks |
| Actual native process | PID 4025, exit 0, fully joined and output drained |
| Protected native inputs | All 1,368 before/after file hashes matched |
| Runtime error lines | Zero |
| Native bounds | Original 360 seconds and 2,048 MiB |
| Sampled native private peak | 1,563,889,664 bytes; 1,491.4 MiB |
| Outer diagnostic / post-guard exit | Both 0 |
| Cleanup | All owned processes finished; private data cleanup and ordinary storage release completed |

The harmless bootstrap and deliberate synthetic-crash capability check also passed. The synthetic process exited with its expected 134, both managed and native analysis completed, and the tracker dictionary/tables were located. Its 115,437,568-byte private dump was deleted after analysis. The actual game produced no dump.

The game PE SHA-256 is `400fd8cb4c8cf03d322e5927c90ad86bf57c4682e31be15cc3b0b6047aa9aafb`, with matching loaded/on-disk MVID `1557b438-c89d-486f-9c81-3fdc154da2fd`. The observer identified the actual game CLR as .NET 8.0.34. This later clean process does not identify the cause of the earlier Array-finalizer native134.

## Physical endpoint proof

The unchanged live-cave assertions ran first. The additive test then returned to the same original mouth at `(853.8931, 62.03286, 79.08285)`, in canonical region `(0, 0)`, bundle 2, generation 1. Canonical field sampling chose `(853.8931, 26.03286, 79.08285)` on the first grid column's seventeenth cover sample, in 2 ms. Selection used canonical air/rock conditions and the current committed mouth cell; it did not search for a successful physics ray.

The stopped endpoint retained all 300 exact terrain owners, generation 11, matching partition/committed revisions 11/11, and source revisions 1/1/1. It required consecutive completed terrain ticks 1096 and 1097 after stopped tick 893. Physics became eligible at frame 1264; the actual queries and final identity audit occurred at frame 1266, terrain tick 1099.

Acceptance was **3,981 ms after stopping**, with the complete extension taking 3,986 ms under the original 90-second extension bound. Earlier evidence at 3,049 ms already had all 300 terrain owners and matching revisions, yet remained rejected because the current cave cell request was incomplete. The additional cave oracle therefore prevented premature acceptance based solely on terrain readiness.

Nine ground queries outside the actual 15-column cave cut hit six distinct current requested terrain bodies. Three independent cave-floor queries hit the current cut patch in cell `(13, 0, 1)`, with the same exact current node/body/shape and clipped terrain parent:

| Identity | Exact recorded value |
|---|---|
| Cave node | `86536882717` |
| Cave mesh | `-9223371950435333608` |
| Physics body | `86553659934` |
| CollisionShape3D node | `86570437151` |
| Shape | `-9223371950267561440` |
| Committed cave cut | `-9223371769593719996` |
| Current terrain parent | `(26, 2, 0)` |

The final cave inventory contains 118 records: 114 wanted cells plus four retained cut cells outside that set, 52 enabled mesh/collision cells and 66 completed empty cells. There are 35 cut patches. All four original-mouth columns remain within the 15-column cut.

## Evidence and scope

- [result.json](result.json) records the receipts, measurements, original artifact identity and 31 root consistency checks.
- [semantic.json](semantic.json) preserves the complete original 176,479-byte semantic output, SHA-256 `c4b662c2aafca6cd77d9ae63636bc4076c009e4565b5aad8f1d12e165493dbec`. Its int64 native IDs have not been parsed and reserialized.
- [selected-evidence.json](selected-evidence.json) preserves the other selected original payloads as text, with explicit completeness metadata. All 43 complete relay payloads were independently checked against their original lengths and hashes. The 24,576-byte createdump text prefix is explicitly incomplete; no heap/core/raw crash JSON is included.
- [job.log](job.log) preserves the complete 840,646-byte workflow log, SHA-256 `f2eecee6d880f370911f00a0ac14f23a3e610310c02d9103e8a1418a4e7f1e16`.

An independent source-aware review confirmed the semantic hash, current ownership, source identities, ordering and canonical selection, preserving all 122 unsafe JSON integer tokens as exact strings.

The cave-floor queries start approximately 21.65–21.90 m above the hit floor and share one current cave cell/shape. They establish bounded floor-ray support and current publication ownership. Standing character-capsule support, player clearance and route traversability were not measured. The result also does not establish all-world cave completion, future discovery, cross-halo numerical provenance, hardware rendering, Windows or performance acceptance. Prior native134/139, rendered memory/movement, and startup throughput failures remain separate open work. No merge or primary repair PR-head change is made by this result checkpoint.
