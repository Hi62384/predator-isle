# Isolated cliff startup fallback validation

This is a source proposal for a finite component check. It has not been compiled or executed. Activation belongs to the parent repository workflow; no result is presumed from the expected outcomes below.

## Source boundary

The proposed branch is `dev/terrain-cliff-startup`, a direct child of `d222ebe6b6aa3db531c5f249e13c26a6a14044e6` (tree `9ea51d6ac1970c3a5589f7f3b8f7c2fe834fc325`). Its fourteen changed paths consist of two production files, three fixture/integration files and this isolated validation directory/workflow. It inherits neither the separate shape ownership candidate nor transition reuse.

The original runtime control is a separate checkout of that exact parent with only the same three fixture files overlaid. The two changed production files are `ChunkTerrainStartup.cs` and `ChunkTerrainMaterials.cs`. Their exact before/after blobs, together with the unchanged fixture blobs, are in `source-contract.json` and the renderer's complete `runtime-proposal.json`.

The workflow verifies the exact parent, tree, fourteen-path delta and source blobs before building. Both games and their identical strict runners are built before native component checks. Source hashes, C# compile-path inventories and compiled output hashes remain protected. Import uses the unchanged scoped authoring-import helper and restores the project file. If Godot generates `tools/csharp/CliffStartupFallbackChecks.cs.uid`, only that new sidecar is admitted, recorded and added to subsequent source protection. No additional compiled C# input is allowed.

## Predeclared native sequence

| Order | Runtime | Mode | Required actual native outcome |
|---|---|---|---|
| 1 | Original d222 plus identical fixture overlay | `cliff-startup-fallback` | Exit 1 and semantic false, solely for the two expected initial fallback observations, after all functional checks finish |
| 2 | Same fixture plus the two runtime changes | `cliff-startup-fallback` | Exit 0 and semantic true; the same six canonical native layer hashes as the control |
| 3 | Candidate | Unchanged `cliff-refresh-lifetime` | Exit 0, semantic true and all existing ownership/collection assertions |

The new startup fixture uses actual Compatibility rendering through X11, the existing 320 by 180 runner setting, Dummy audio and no frame cap. Each mode retains its existing 180-second bound and the runner's 2 GiB sampled private-memory limit. The lifetime mode remains headless. Software rendering uses `LIBGL_ALWAYS_SOFTWARE=1` and `LP_NUM_THREADS=2`; no project worker-pool override or quality change is introduced.

The candidate is never launched if the original control has an unrelated failure. The workflow stops on the first failed adjudication. There are no retries, added warmups, broader material/motion modes, performance medians or allowance evaluations.

## Expected rejection is retained

The original control's strict runner must remain failed. The adjudicator does not edit the native receipt, its false `passed`, exit 1, guard result or false semantic. It produces a separate evidence classification, `expected_original_runtime_rejection`, with `native_passed=false`.

That classification requires all of the following:

- The actual joined/drained native and outer runner exits are exactly 1. The guard's only failure is the unchanged text `Godot exit code 1.`. A signal, timeout, memory breach, cleanup failure, source change or additional runner error is rejected.
- The completed stdout, stderr and engine log are independently re-evaluated by the unchanged `NativeCheckGuards`. Runtime errors and leak warnings fail. The existing exact certificate-store exception remains the same explicitly recorded policy.
- Before/after input snapshots, the startup-selected PE, source inventory, engine and launcher identities remain consistent. The semantic's executed-module MVID must match the selected on-disk PE, in addition to its SHA256.
- The fresh complete semantic identifies this mode and contains exactly the predeclared optimization failure text. Its original initial fallback booleans must both be false.
- All eight functional cases complete, all thirteen native layer comparisons complete, all four saved LOD material aliases are exercised, and the six borrowed texture reference counts balance.
- The complete native stdout observation equals the semantic measurements.

Candidate startup requires the same evidence, both initial fallback booleans true, no guard or semantic failure, and exactly matching six canonical layer hashes and assertion count. The unchanged lifetime fixture's collection and reference assertions remain decisive.

The standalone adjudicator links only the pinned original `ThroughputCapture.cs` and `NativeCheckGuards.cs`. Its pure controls exercise evidence rejection and parsing; they do not execute a native process. The workflow separately runs the unchanged 91 native guard controls and 74 owning-controller controls before importing/launching the component processes.

## Reproduction interfaces

The workflow compiles `CliffStartupValidation.csproj` and runs:

```text
dotnet CliffStartupValidation.dll checks OUTPUT_JSON
dotnet CliffStartupValidation.dll pin PROJECT baseline|candidate PIN_JSON
dotnet CliffStartupValidation.dll verify PROJECT PIN_JSON OUTPUT_JSON
dotnet CliffStartupValidation.dll audit PROJECT PIN_JSON ROLE MODE OUTER_JSON [BASELINE_AUDIT_JSON] OUTPUT_JSON
```

The shell transport invokes the already built strict runner once per mode. It records the actual synchronous outer exit, runs post-input/source/compiled checks after every outcome, and only then invokes the C# adjudicator. It removes only the exact generated runner journal and semantic report for the next mode. It does not exclude a data directory from validation.

The generated semantic paths are exactly:

- `data/csharp_check_cliff-startup-fallback_latest.json`
- `data/csharp_check_cliff-refresh-lifetime_latest.json`
- `data/csharp_runner_latest.json`

Complete native logs, receipts, input snapshots, semantics, module binaries/PDBs, source manifests, build/import logs and pure controls are retained on every workflow outcome. The always-run read-only relay has a total 2 MiB byte cap, including metadata; any larger original file remains in the artifact with its exact length and SHA256.

## Limits

The first setup observations directly show whether the saved built-in path eagerly loads/binds the superseded fallback. Later cases deliberately load the fallback, so whole-fixture duration or peak memory cannot measure the startup optimization.

Exact native layers, uniforms and material aliases establish material input parity. They do not establish rendered pixel equality, gameplay motion, uninterrupted streaming, Windows embedded F5 behavior or a fix for earlier native crashes. The existing broader rendered material-distance check has its own separately established resource envelope; it is not silently added here or assigned a different limit.

Endpoint source guards cannot establish absence of a transient change between snapshots. The normal guard inventories runtime/build inputs, not every imported art asset. Sampled private memory is not an absolute peak; on the observed .NET 8 Linux collector the underlying parser includes VmData plus VmStk. No subtraction of unrelated memory counters or crash-cause claim is made.
