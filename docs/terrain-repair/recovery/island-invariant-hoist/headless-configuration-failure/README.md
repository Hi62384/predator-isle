# Island validation: graphical expectation on headless modes

[Run46747525422](https://github.com/Hi62384/predator-isle/actions/runs/46747525422) on `e95d50f9f0dd575e61c6115cc1b6894769548e80` failed. Both games and both strict runners built with zero warnings/errors; all61 administrative,91 native-guard and74 capture controls passed. Both imports produced exactly85 eligible sidecars, and all170 original UID contents were independently decoded and hash-verified.

## Actual failure

Only baseline PID3591 ran: native1, joined/drained, all1368 inputs unchanged, sampled peak309747712 bytes under the original180-second/2GiB bounds. Its renderer-expectation exception appears twice across stderr and engine scans. No later native mode ran, and the intended island semantic report is absent.

The workflow supplied `PREDATOR_ISLE_TEST_RENDER_METHOD=gl_compatibility` to five intentionally headless invocations. Migration correctly rejects this explicit graphical expectation before reaching its existing dispatch. The runner's mode flags, headless/report mappings, dispatch and await boundaries are already correct. Its startup failure instead wrote `data/csharp_check_general_latest.json`, which the full tracked-file guard correctly rejected. The general report's contents were not relayed; no numerical check count is inferred.

Baseline source/compiled/UID checks passed before the tracked-file rejection; its final exit was1. Candidate and proposal final guards exited0. Native input identity remained unchanged, but actual exit/errors correctly failed native acceptance.

## Minimal correction

Remove only the renderer-expectation environment entry from this headless workflow. Both island roles, sampling, terrain-worker-settings and cave-streaming-repair are headless. Import85d6, UID guardf1dd and transport824 do not read the setting. All six C# source pins, contractdf9,85-entry policye99, renderer assertion, report allowlists, numerical checks and process limits remain unchanged. No optional mode-attribution edit is included.

## Evidence

`job.log` retains all2651539 original bytes, SHA256 `9ef55b89b21f8d9404e34b708df550015a85bae52d36b91f34245254b59e89e9`. `selected-evidence.json` retains all52 relay records:26 complete SHA256-verified original payloads and26 explicit missing selections. `result.json` records the actual native receipt, source cause, original7259814-byte artifact identity and13 root consistency checks. No original failure is relabeled. The runtime hoist still has no completed numerical parity or performance result.
