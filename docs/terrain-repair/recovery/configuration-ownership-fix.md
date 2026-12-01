# Deterministic configuration holder references

A prior native probe on the original saved holder measured 1 -> 3 -> 2 native references on a fresh fixture-owned Resource with no GC. The redundant reference belongs to the implicit owning Variant used for Array.Add; the Godot 4.6.1 C# untyped Array indexer also returns owning Variant copies. The correction scopes those temporaries and the recursive property/collection reads in both production configuration holders. Existing traversal and storage selection, deduplication, saved configuration identities, and release boundaries remain intact.

Isolated tested source: [9ac9b480](https://github.com/Hi62384/predator-isle/commit/9ac9b480a611db1ae1b27b3032d4ddb47d3fd23e), based on d222. [Run 46753393732](https://github.com/Hi62384/predator-isle/actions/runs/46753393732), job 143022282392, succeeded: two warning/error-free builds, 91 native guard controls, successful import, and all six strict native modes with original source/compiled-file guards.

- terrain-saved-configuration-owner: 274 assertions, including eight new immediate no-GC ownership cases (both holders, native leaf and repeated nested graph); exact +1 per unique Resource and exact immediate return to baseline, including repeated disposal.
- terrain-resource-scope: 2476 assertions.
- cave-saved-configuration: 589 assertions.
- cliff-refresh-lifetime: passed.
- live-procedural-cave: passed.
- terrain-restart: 226 assertions; six active-world restarts, zero shader interruptions.

The original native diagnostic evidence is [d30dd448](https://github.com/Hi62384/predator-isle/commit/d30dd4486d90688c7580e12476ac3f7b8725aaf1). Original successful regression artifacts: [15545221352](https://github.com/Hi62384/predator-isle/actions/runs/46753393732/artifacts/15545221352), reported archive digest sha256:bc48734178463b18673b61bdbdfe079c5c6292f81f99d9aef803d26392f29eb7, 1132220 bytes. The native launcher pass lines and job result were inspected; complete archived receipts were not independently downloaded in this turn.

Only the two runtime files and existing regression fixture are promoted from that isolated branch. No cave-generation, asset, ring, renderer setting or performance allowance changes. This fixes a measured reference defect, not proof of the earlier intermittent Array finalizer fault, Windows embedded F5, full-world memory, or simultaneous generation and frame-time improvement. The repair branch will run its own comprehensive workflows.
