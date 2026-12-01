# Native shape metadata ownership: failing control and candidate

## Confirmed control

Focused run [46666068178](https://github.com/Hi62384/predator-isle/actions/runs/46666068178), commit `d222ebe6b6aa3db531c5f249e13c26a6a14044e6`, built the unchanged checkpoint13 runtime with the new fixtures and guarded launcher. Both builds had zero warnings/errors. The native guard suite passed 91 checks and the unchanged throughput controller suite passed 74.

The native shape lifetime control retained these extra references after subtracting legitimate owners:

| Actual production path | Extra references | Collections in measured interval |
| --- | --- | --- |
| UploadRing / UploadSurface metadata write, eight calls | 8 | 0 / 0 / 0 |
| Collision stage / activate / release, sixteen cycles | 16 | 0 / 0 / 0 |
| GPU-to-CPU metadata copy: prepared shape / CPU payload | 1 / 2 | 0 / 0 / 0 |
| Cave record production | 1 | 0 / 0 / 0 |
| Cave commit / reset: original / clipped shape, eight cycles | 16 / 8 | 0 / 0 / 0 |
| Last public record alias release: missing original / clipped decrement | 1 / 1 | 0 / 0 / 0 |

Geometry/material identity and public aliases were preserved. No forced collection was used. The semantic result was false and the actual native and outer exits were both 1. The failed control remains a failed workflow; it is not converted into a pass. Its complete job log and observations are preserved beside this note. The four compiled DLL/PDB hashes also matched after the failed control.

The other three focused modes passed the guarded launcher: original turn/settle, the stronger endpoint ownership and later physics test, and the transition identity diagnostic. The stopped route verified 300 owners and nine exact current requested-body collisions, with no misses; its committed cave-cut ID was zero. Transition cases reproduced bit-exact payloads with new object/fingerprint identity across both dependency paths and CPU/GPU products, while all changed-input controls remained valid. These results do not establish a performance gain.

## Candidate production changes

The four reviewed runtime files now scope newly created private metadata Variants and native container views. This releases temporary references deterministically after their values have been copied into the intended owner. Public records and borrowed Shape3D, mesh, material, texture and shared numerical resources retain their existing ownership.

- `ChunkTerrainUploads.cs`: scope the temporary prepared-shape metadata value.
- `TerrainCollision.cs`: scope private prepared-shape metadata reads during installation.
- `TerrainGpuGrids.cs`: scope temporary metadata values and payload views in the real GPU-to-CPU conversion/rebind path.
- `CaveSurfaceTransaction.cs`: scope private record element, dictionary and resource-valued temporaries in record creation, inheritance, commit and reset. Preserve escaping baseline/public aliases and copy successor records before releasing temporary views.

Existing worker admission, cancellation, ticket joins, private physics spaces, caches, publication order, shapes, mesh channels and material identities are unchanged. The pinned binding ownership proof and source hashes are in `shape-metadata-proposal.json` and the preserved proposal manifest. The original inert proposal remains available as provenance.

## Paired acceptance

The workflow checks that all game/launcher fixture sources remain byte-identical to `d222ebe6`, that only the four specified runtime files differ from checkpoint13, and that each of those files has the exact reviewed Git blob identity. Shaders, saved configuration, scenes and project files remain unchanged.

It reruns the same four focused modes with the same native deadlines, memory limits and semantic assertions. The shape fixture now must report zero extra references in every measured phase, zero collections, preserved functionality/aliases and a clean native exit. A passing semantic report cannot override native failures, leaks, input changes or incomplete cleanup.

Only after these controls pass does the workflow run existing collision, rings, full cave repair, retained-resource, border, cliff, saved-owner, stopped-stream, stopped-flight, live/deep cave and active-restart integrations. The larger overall job ceiling accommodates those additional modes; individual native bounds are unchanged. Both groups verify compiled DLL/PDB hashes even after failure.

## Current limits

Candidate compilation and execution are pending this checkpoint's hosted run. A separate hosted inspector is being prepared to independently inspect the preserved artifact ZIPs, raw receipts, complete native logs and before/after inventories. The specific retained-reference control does not identify earlier leaked RIDs or establish the cause of historical native139 exits or the original Windows embedded-editor F5 crash. No whole-game speed, memory or frame-time improvement is claimed before a matched measurement.
