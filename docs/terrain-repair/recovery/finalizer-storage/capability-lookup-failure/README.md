# Fixed dump storage: bootstrap passed, managed analysis failed

[Run 46704510477](https://github.com/Hi62384/predator-isle/actions/runs/46704510477), job 142846803420, at [ee132556](https://github.com/Hi62384/predator-isle/commit/ee132556e46c6885e33889d44c3b3192755cb9e5) remains **failed**. The fixed-capacity dump sinks worked and the harmless bootstrap reached managed code, but the synthetic capability stopped at a concrete SOS output-parsing assumption. No candidate or baseline game was built, imported or launched.

The controller built with zero warnings/errors. Five existing parser controls and eight storage-release controls passed. Both dedicated FAT32 sinks were prepared and verified at their original maxima: 256 MiB for the control and 2 GiB for the game. No process-wide file-size limit was applied to the managed child; all native time, sampled-memory, analyzer and text limits stayed unchanged.

## Observed process and storage results

| Stage | Observed result |
| --- | --- |
| Harmless bootstrap | PID 3656; exit 0; joined/drained; no limit breach; sampled private peak 111,341,568 bytes |
| Bootstrap runtime | Actual .NET 8.0.34; loaded/disk assembly and corelib MVIDs matched; valid runtime receipt |
| Deliberate exception | PID 3673; exit 134; joined/drained; expected exception marker; sampled private peak 109,355,008 bytes |
| Automatic dump | 115,351,552 bytes; exact expected PID; SHA-256 `df3dc2e90777c67ff247d621991f8fa92c4e50d822594327676447fc548864f1` |
| Managed analysis | Incomplete: dictionary and Tables were not inspected |
| Independent native analysis | Completed under the existing context contract; GDB warnings retained |
| Ownership and private cleanup | Completed; raw dump/report removed; neither uploaded |
| Storage release | Both ordinary unmounts, loop detachments and backing-file deletions succeeded |

The bootstrap assembly MVID was `e72f0e20-9d68-44df-a417-ef2d78c5dda3`; its SHA-256 was `1862ed6d626a94a8bbcb0582ccb7b3aa43c84e4cd9f0679f3c3df7cf6c370b13`. This identity describes the standalone diagnostic helper. It does not establish the runtime or GC mode of a later Godot process.

## Exact managed-analysis blocker

SOS recovered the expected synthetic exception and managed stack. Its `name2ee FinalizerDiagnostic.dll NativeFinalizerDiagnostic.SyntheticRoot` output also resolved the requested type:

```text
Module:      00007faa89aacec8
Assembly:    FinalizerDiagnostic.dll
Token:       0000000002000017
MethodTable: 00007faa89b04ce8
Name:        NativeFinalizerDiagnostic.SyntheticRoot
```

The current controller passes that output directly to `ClassAddress`, which requires an `EEClass` line before invoking `dumpclass`. This SOS output contains a method table and no EEClass. The preserved error therefore says “SOS did not resolve the requested tracker type,” although the type lookup itself succeeded. A supported method-table-to-class lookup is required before field inspection.

The correction must preserve strict identity/address validation, missing/malformed/ambiguous rejection, the original dictionary/Tables capability requirements, process ownership and every existing resource bound. This checkpoint does not apply that correction or claim successful analysis.

GDB's warnings about a malformed note, deleted memfd and unavailable matching `libthread_db` remain visible. Its completed context flag does not make managed analysis complete.

## Durable evidence

[Result](result.json), [exact capture receipt](capture.json), [selected evidence with byte-verification records](selected-evidence.json), and the [complete job log](job.log) preserve this failure. All 22 complete relayed files were independently checked against their original byte counts and SHA-256 values. The 109,844-byte createdump log was relayed only as a 24,576-byte prefix; the full original remains in artifact 15516479617 and no full-file verification is claimed for that prefix.

The raw job log contains 179,233 UTF-8 bytes, SHA-256 `49844dc93777923f5d73c1577b9e51133be42d878aa8fa0f6283f8094bfb9131`. The text-only artifact contains 43,442 bytes, SHA-256 `e06ade6497d4e04b30edcc14977c942fedc088055133ad2bcef69690123822e1`.

The earlier pre-entry exit153 failures and the real live-cave finalizer exit134 remain separate recorded failures. This successful bootstrap supports the storage correction; it does not retrospectively supply a signal trace or explain the live-game fault. No production code or native execution changes are introduced by this documentation checkpoint.
