# Cliff startup: observed borrowed-reference loss

**The diagnostic continuation failed in its original-runtime control.** [Run46739739008](https://github.com/Hi62384/predator-isle/actions/runs/46739739008) executed [03aad20b](https://github.com/Hi62384/predator-isle/commit/03aad20beeb2747f9dd6b9e86acce3301bdc44d6). Candidate startup and lifetime did not launch, and no component is accepted.

This checkpoint preserves the complete workflow log, original semantic bytes, engine log and every bounded relay payload. It changes evidence only.

## What was actually observed

The first baseline process, PID4281, exited1; its strict launcher also exited1. It joined and drained before the after-input snapshot. All1,364 inputs matched, all outer source/compiled/input checks exited0, and the sampled private peak was1,588,539,392bytes within the unchanged180-second/2GiB bounds.

The false semantic identifies executed PE `7d6eff918f1abcabc3d6c6c9651907ac3c58423e3c5aa9d48c85ccb07742ce58` and loaded/disk MVID `3f66a002-ab67-427c-9758-3f50dc3665eb`. It records330 checks including the failing reference assertion,689 source hashes, all8 case observations and13 completed native image-layer comparisons. Six canonical layer hashes are retained in [semantic.json](semantic.json).

All six saved textures began at native reference count3 and finished at2. Their instances, all six saved layer objects and the saved root remained valid. The original exact equality assertion failed. The error scanner found two lines: the same reference exception in stderr and the engine log. This is **not** the permitted optimization-only native1 rejection.

| Phase | Six texture reference counts | GC0/GC1/GC2 |
|---|---|---|
| Before saved startup | 3,3,3,3,3,3 | 1,1,1 |
| Saved startup completed | 3,3,3,3,3,3 | 5,5,5 |
| Custom resource completed | 4,3,3,3,3,3 | 5,5,5 |
| Derived resource completed | 5,3,3,3,3,3 | 5,5,5 |
| Recovery completed | 6,4,4,4,4,4 | 7,7,7 |
| Before owner disposal | 6,4,4,4,4,4 | 7,7,7 |
| After owner disposal and fixture exit | 2,2,2,2,2,2 | 7,7,7 |

The body and owner disposal both returned, but `functional_cases_passed` remainsfalse because the terminal reference assertion failed. The rows locate an observed synchronous release during cleanup. They **do not establish that cleanup wrongly released the initial third reference**: earlier collections occurred while new caches and case objects also acquired references, so phase totals can conceal an earlier temporary release. No speculative ownership runtime patch is included.

## Auxiliary Vulkan environment

The main renderer remained OpenGL Compatibility on llvmpipe, and the saved `compress_with_gpu=true` setting remained unchanged.

The fresh runner's before-install inventory records `libvulkan1` installed, Mesa Vulkan drivers absent, Vulkan tools absent and no system ICD files. The workflow installed the recorded Mesa25.2.8 drivers/tools, selected `/usr/share/vulkan/icd.d/lvp_icd.json`, and ran exactly one non-Godot30-second capability check. That process exited0, reported `VK_KHR_surface`, and emitted no stderr.

This game run emitted none of the preceding Vulkan extension/initialization errors. The old run lacked a before-install inventory, so this does not retroactively prove its exact missing-package cause. All eight original ICD file contents were independently decoded and hash-verified in both post-install inventories.

## Setup and strict guards

All five builds succeeded with zero warnings/errors. The43 administrative UID controls,55 adjudicator controls,91 original native guard controls and74 original capture controls passed. Both imports passed. Each role generated exactly83 permitted sidecars; all166 original contents were independently decoded and hash-verified. Final source, compiled-file and UID/native-pin checks passed.

The candidate's two runtime source changes, all21 fixture assertion call sites, strict error/leak policy, exact expected baseline rejection and180-second/2GiB limits remain intact. The adjudicator rejected this unexpected native failure. Earlier failures remain preserved at97cef233 and its ancestors.

## Durable evidence

- [result.json](result.json): source/run identity, actual native and outer receipts, observations, limits and21 independent consistency checks.
- [semantic.json](semantic.json): original95,794bytes; SHA256 `1e903fc9c1afc2168f7323346fd36ba205330c73f1750bc020c83d81f78e8c87`.
- [engine.log](engine.log): original13,030bytes; SHA256 `63bf8acad34da0d4728cd7afd925703fc3dc8aee22dd64307397964a9d46244e`.
- [selected-evidence.json](selected-evidence.json): all36 relay records, including24 complete hash-verified originals and12 explicitly missing candidate-stage files. Separate semantic/engine files are referenced without reserializing their contents.
- [job.log](job.log): complete1,711,578-byte original workflow log; SHA256 `8929f36a356fbb8b069d2bf6271091ce7165f52489179abaaa3e501832b8a635`.

The complete CI artifact is15537558044,7,367,345bytes, SHA256 `79d0fc913da991e4011c08b21752ffff10d1490e705e6a9c0e1ed846cb5e1bdd`, with retention until2026-12-08. The files above preserve the decisive result in Git independently of artifact expiry. No credential markers were detected in the saved raw log.

## Next gate

Inspect exact cleanup ownership and transient creation references, retaining every original equality and error gate. Only an accepted optimization-only baseline rejection, a clean candidate startup with identical canonical layers, and the unchanged clean lifetime case can authorize the separately reviewed rendered-candidate run. Native stability, the earlier rendered2GiB failure, and performance improvement remain open. The primary repair branch and main are unchanged.
