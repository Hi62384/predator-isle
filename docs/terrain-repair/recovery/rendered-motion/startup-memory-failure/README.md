# Rendered-motion diagnostic: startup memory-bound failure

The isolated observer run at `3c4548dbeb3cf5926f6ba40da9a30eba718a5b69` failed before the moving route. Its strict launcher stopped native Godot PID 3138 after sampled private memory reached 2,198,544,384 bytes (about 2,096.7 MiB), above the unchanged 2,048 MiB launcher limit. Native exit 137, joined output, drained pipes, and failure remain authoritative. This is an enforced-bound outcome; it is not evidence of an independent spontaneous native crash.

[Workflow run](https://github.com/Hi62384/predator-isle/actions/runs/46692418449) · [Exact diagnostic source](https://github.com/Hi62384/predator-isle/commit/3c4548dbeb3cf5926f6ba40da9a30eba718a5b69)

## Verified evidence

The game and strict launcher built without warnings or errors, and all 91 native-guard controls passed. The original fixture, runtime, shaders, and configuration were unchanged. All 1,365 guarded before/after inputs matched after the owned native process joined and both pipes drained. The run started at 2026-12-01T16:35:34.3939275Z and the native process completed at 16:35:51.0807033Z, approximately 16.69 seconds later; the 300-second deadline was not exhausted.

Only the observer's START and first startup SNAPSHOT were emitted. At that snapshot, 300 patches were requested, none were committed, active, or staged, and three near numerical jobs reported worker completion without published terrain. The observer's snapshot query took 57.298 ms. There is no moving-route capture and no final semantic report, so this run cannot explain or clear the earlier moving-middle-ring publication failure. One software OpenGL V-Sync warning was preserved; the runtime-error scan found no matching error lines.

## Comparison boundary

The original checkpoint-13 rendered motion was invoked directly by its workflow, with a five-minute step timeout but without the C# launcher's sampled 2 GiB memory guard. The original job also performed preceding GPU/rendered checks; this isolated job did not. Shared cache reuse is possible but unmeasured. No cache-hit or allocation evidence currently establishes the cause of this startup memory use. The two failures must remain distinct.

## Preserved records

`result.json` contains the complete strict receipt, original relay file hashes, all emitted observer evidence, and the first snapshot. `job-142803126201.log` is the complete downloaded job log. Artifact 15514065120 is 4,477,809 bytes with SHA-256 `8ca6ddc45a06e63bae71957d37526e2cdff23fa4d8aa8c94b687c66eb3de526f`; it retains the source/build identities, raw guard maps, logs, and available outputs. The receipt's 3,371-byte identity is `2aeaa166773fb37838ee3dbcaff3dc2b46fdf42900d7eb5e2bc8c200a4dec1dd`.

This checkpoint changes documentation only. No rerun, memory-limit increase, reduced terrain detail, relaxed assertion, or native-failure exemption accompanies it.
