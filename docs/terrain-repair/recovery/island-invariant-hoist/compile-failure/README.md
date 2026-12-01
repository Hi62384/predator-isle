# Island invariant validation: first compile failure

**The first activation failed during the baseline game build. No native process was attempted.** The original [run 46744995716](https://github.com/Hi62384/predator-isle/actions/runs/46744995716) tested [fe797a0a](https://github.com/Hi62384/predator-isle/commit/fe797a0a9ff26b44f9fa87cae6d5720b671aedf5), directly based on d222.

The source boundary and all **61 administrative UID/tracked-file controls passed**. The baseline game compiler then reported zero warnings and six errors caused by two mistakes in the new fixture. It stopped before either runner build, the candidate game build, either import, the 91/74 C# control suites, or any of the five native cases. Both launcher-attempt files are empty.

## Confirmed causes and minimal correction

| Location | Compiler finding | Correction |
|---|---|---|
| TerrainIslandInvariantChecks.cs:252 | `FileAccess` is ambiguous between Godot and System.IO; three constructor-overload errors follow from that ambiguity. | Qualify `System.IO.FileAccess.Read`. |
| TerrainIslandInvariantChecks.cs:462,465 | `Dictionary.Keys` is declared as `ICollection<Variant>`, which cannot be disposed or indexed through that interface. | Use the existing explicit owning view pattern: `using A keys = (A)values.Keys;`. |

The corrected fixture is Git blob `5dc3bbfa074f330e2779e6b90cd40f08007cfff2`, **33,581 bytes**, SHA256 `3c23dbea544d63f0f05d9c12926b88dfd4d44ba5bd5e0e6670f17902e7ed56c7`. Reversing those two lines reconstructs original fixture blob `be66eb7155113c732b04d7acd045351d83f7edee` byte-for-byte.

All other code pins—including runtime `7a6096c2`—remain unchanged. The numerical operations, complete four-ring payloads, original reference, comparison controls, workload, native errors, limits, source/PE guards and cave goldens are untouched. Earlier source reviews were not compilation proof; the correction still requires an actual clean build and every original native gate.

## Failure handling remains strict

Both final role guards checked their source hashes, then failed because the incomplete build had not produced either compiled-file manifest. Their exits remain 1. The proposal-source guard exited 0. Missing compiled evidence was not accepted.

The corrected continuation preserves this result and changes only the two-line fixture plus its pins, ancestry and documentation. It still requires positive strict native0 for original invariants, candidate invariants, sampling, concurrent terrain settings and full cave repair. No later mode follows a failed stage.

## Evidence preserved in Git

- [job.log](job.log): complete original **275,035-byte** job log, SHA256 `2e643924ad6b7aa00d00ef9293252479d57adf13f924b7220e05b40fe1c4bbfe`.
- [selected-evidence.json](selected-evidence.json): all **47 relay metadata records**, including **9 complete original payloads** verified against their original lengths and SHA256, and 38 explicitly missing files.
- [result.json](result.json): exact source/run identity, failed-stage boundaries, compiler causes, correction and remaining requirements.

GitHub's compiler problem matcher prefixed the relayed build-error lines with `##[error]`. The build log's original **3,638 bytes** were recovered by removing only those annotations immediately before the exact known fixture compiler path/line/error pattern. The result exactly matches its original emitted SHA256 `06374761f84c079e317faae3f0d9e2b032666a86f1fbc98a404238983ffa5671`. Every compiler error remains present. The unmodified full job log is preserved separately, and this administrative reconstruction does not reinterpret the failed build.

CI artifact **15539382597** contains 193,374 bytes, SHA256 `de64d00b47ac63c791fc23652f878e44b3c1c1d321ae0f6c1fb6059f3bc80c06`, retained until December 31, 2026. No credential markers were detected in the saved raw job log.

**No native parity, speed improvement, stability fix or performance acceptance has been established for this proposal.**
