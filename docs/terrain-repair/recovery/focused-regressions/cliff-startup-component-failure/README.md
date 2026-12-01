# Cliff startup: first native component failure

[Run 46732808221](https://github.com/Hi62384/predator-isle/actions/runs/46732808221), job `142948490289`, **failed** on commit `ea82db2d54eddc4c7d87eca21660522b80c5af0d`, tree `2660ea93c2e4dc27c4964dcaf6056703197d1a65`, branch `dev/terrain-cliff-startup`. The prior [import failure](../cliff-startup-import-failure/README.md) remains separately preserved.

## What passed

The corrected import bookkeeping worked. Both exact source trees imported successfully; each produced the 83 declared UID sidecars, with no unexpected source or compiled-file changes. All 166 generated UID contents were recovered from their original base64 evidence and independently matched their recorded lengths and SHA-256 values. Before-native and final UID/input guards passed.

All five builds were clean. The 43 new administrative UID controls, 55 adjudicator controls, 91 unchanged native guards and 74 unchanged capture controls passed. The baseline worktree used the exact fetched d222 source objects in its own build directory.

## Actual native failure

Only the first baseline component ran. PID 3917 exited 1, was joined and drained, and retained all 1,364 guarded input hashes. Its sampled private peak was 1,405,427,712 bytes within the original 180-second / 2 GiB bounds. The outer runner returned 1; pre/post input, source and compiled-file guards all returned 0.

The original control was **not accepted**. The completed OpenGL 4.5 Compatibility/llvmpipe process reported these three distinct diagnostics, each present in both stderr and engine log (six scanner lines):

```text
ERROR: Required extension VK_KHR_surface not found.
ERROR: Condition "err != OK" is true. Returning: err
ERROR: System.InvalidOperationException: The fixture's completed startup/cleanup changed native reference counts on borrowed saved textures.
```

The final reference equality assertion is at `CliffStartupFallbackChecks.cs:134`, after the owner block. It did not replace an earlier body exception. Reaching it shows that preceding body control flow completed, but the fixture did not serialize its per-case measurements, exact reference delta or canonical layer hashes before throwing. Those values therefore remain unobserved; source reasoning is not substituted for a successful semantic report.

The source-reviewed Vulkan route is the unchanged empty-layer case's image compression, through Godot's auxiliary GPU compressor and capability probe. The main renderer remained Compatibility. The saved log does not establish whether package availability, ICD selection or another environment detail caused that auxiliary probe to fail.

No mode semantic file was written. The separate C# adjudicator correctly rejected missing evidence. The same exit code 1 that is required by the original optimization control cannot make these unrelated errors and the failed reference assertion acceptable. Candidate startup and unchanged lifetime were never launched.

## Concrete continuation

The next fixture revision will record bounded per-case references/GC observations, saved-source-owner validity and completed measurements before preserving the same terminal equality assertion. Its host will write a false mode semantic for a failure while retaining error output and native exit 1. No reference drop, native error, leak, timeout or missing evidence will be accepted.

The workflow will inspect/provision the software Vulkan compression dependency and record package/ICD capability. It will retain the saved settings, GPU-compression setting, neutral-layer case, renderer, original errors and limits. The count delta's actual sign/cause must be observed before any corresponding runtime change. The rendered candidate remains gated on accepted original-control, candidate-startup and lifetime outcomes.

## Durable evidence

[result.json](result.json) contains the exact process receipt, outer exits, step outcomes, UID audit and limitations. [selected-evidence.json](selected-evidence.json) preserves all 16 complete original relay payloads as text, including both 83-entry UID records; the 12 absent candidate-stage files remain explicit. [engine.log](engine.log) is the complete 3,692-byte native engine log. [job.log](job.log) is the complete 1,541,336-byte workflow log, SHA-256 `01ba01094bf9580941943f7eab1baf6f826780d41923fc1ee94546f76e066fb7`.

Artifact `15534822742` has 7,278,213 bytes and archive SHA-256 `480a45991d62ec0ba4089d3633a652af658ca6a5f2dc40b3684a2dd2677e295f`. Original source/compiled/native evidence remains in that artifact; the selected evidence and full logs are durable independently of artifact expiry. No optimization, memory reduction, rendered motion or historical native-crash resolution is claimed. No primary-branch or repair-PR-head changes are included.
