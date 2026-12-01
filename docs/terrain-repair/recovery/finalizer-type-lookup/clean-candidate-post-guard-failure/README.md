# Corrected capability passed; candidate clean; outer check failed

[Run 46709360854](https://github.com/Hi62384/predator-isle/actions/runs/46709360854), job 142864289012, at [843cceb9](https://github.com/Hi62384/predator-isle/commit/843cceb9ed7ae852aaaf46f31a8e4864bf6f9702) remains an **overall workflow failure**. The corrected synthetic capability passed, and the one instrumented live-cave candidate exited cleanly. A subsequent workflow check failed before the baseline game was launched. Its exact saved after-guard output and exit-status file are being recovered read-only by this checkpoint.

## What passed

The controller and both exact target game/runner pairs built with zero warnings/errors. All five original parser, eight storage-release and **25 new SOS lookup controls** passed. Both target import steps completed.

The harmless bootstrap reported .NET 8.0.34 and exited 0. The one deliberate synthetic exception exited 134 with its expected marker, producing a 115,376,128-byte dump inside the unchanged 256 MiB storage maximum. The corrected MethodTable→EEClass→dumpclass chain recovered the exact synthetic dictionary and Tables. Managed and native analysis completed; all analyzer ownership joined/drained, and private data was removed.

The actual candidate invocation used **deba1808 plus the unchanged System-only runtime observer**. PID 4607 completed live-procedural-cave with native exit **0**, complete join/drain, zero runtime-error lines, no changed input and all **1,364 guarded hashes matching**. Sampled private bytes peaked at 1,272,004,608 under the unchanged 360-second/2,048-MiB native bounds. Its launcher also exited 0 and joined/drained.

No game dump was produced; the complete private inventory was empty. A single clean instrumented run does not resolve the earlier finalizer exit134, and this observation is not a performance comparison.

## Actual game runtime recorded

The observer recorded the game process itself, rather than inferring its runtime from the installed SDK:

| Identity or setting | Observed value |
| --- | --- |
| Runtime | .NET 8.0.34, X64 |
| CoreLib MVID | `b6887050-424e-49d6-93ea-315d650e204d` |
| ConcurrentDictionary assembly MVID | `e4089531-80c2-4b74-b2a8-7ac0ae78132b` |
| GodotPlugins MVID | `a16f106a-1c3d-4efe-91d6-bc052e6abed1` |
| Game PE SHA-256 | `e62579393193915821243d5b1c97d3acd2463e1cfbdc8d66a8afdcefe0d97b6e` |
| Game MVID | `07ebb55d-8368-4131-93d6-de68fa370790` |
| GC | Workstation, concurrent enabled, one heap, Interactive latency mode |
| Game assembly load context | Noncollectible |
| Requested GC environment | Recorded allowlisted keys unset |

Loaded/disk MVIDs matched for the recorded assemblies. Loaded coreclr/JIT file hashes and the observed GodotPlugins runtimeconfig identity are retained in the result. These observations describe PID 4607; they do not retrospectively identify the exact runtime of the earlier crashed process.

## Remaining failure and recovery

The failed workflow step checks the candidate again after native capture and stops before baseline on any failed diagnostic or after-guard status. The capture itself is passed. The actual saved `candidate-after-guards.txt` and `candidate-exits.txt` were not included in its console relay, so this checkpoint adds a strictly read-only reader for the exact completed artifact.

The reader executes no game, build or archived code and cannot change acceptance. It verifies the original failed run, complete archive digest and known selected text paths, preserving full selected bytes and hashes within fixed bounds. The original candidate result and outer workflow failure remain separate facts. No speculative output exclusion is applied here.

All owned processes completed and both fixed-capacity dump filesystems were ordinarily unmounted, detached and deleted. The baseline was built/imported but not launched.

## Preserved evidence

[Result and actual runtime](result.json), [selected original text with hash verification](selected-evidence.json), and [complete job log](job.log) preserve the outcomes. All **39 complete relayed files** were independently checked against original byte counts and SHA-256 values. The createdump log remains an explicitly incomplete 24,576-byte console prefix of a 109,764-byte original, retained in the artifact.

The 920,779-byte raw log has SHA-256 `33bdcebd1c2177022f9c9ea787b003d25da4c0124303022084c36b06838b7aab`. Artifact 15522277054 is 308,849 bytes, SHA-256 `0bfebf607800892ce4a68f92a914e8eb361c2f2c63e6f1b967942ddb006b9e8e`. The text-only artifact records binary identities but is not a new raw game-assembly archive.

The older native134/139, rendered movement and memory-bound failures, startup performance gates and remaining endpoint/platform work are not cleared by this result. Main and the primary repair head remain unchanged.
