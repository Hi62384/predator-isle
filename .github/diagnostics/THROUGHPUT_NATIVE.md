# Bounded native throughput capture

This isolated diagnostic investigates the preserved checkpoint11 throughput
failure. It does not run the completed Windows payload comparison or repeat
the earlier flight/turn controls, and it supplies no performance acceptance.

The two application targets are fixed:

* Historical: `1ff1a3e442d60d494f7ef89961827d5c12ad5b9a`.
* Candidate: `ed550658e3e44e44a0da7ded630e9eb74fcf1623`.

As in the failed CI job, the historical tree receives only the exact candidate
`TerrainThroughputCheck.cs` and `terrain_throughput_check.tscn`. The C# fixture
SHA256 is `17328028636535855599711b86c149f80af6aac4c2cdc367faac493e11d17b6d`;
the scene SHA256 is `6f27811bb35137a300202e11ba29e45421afd63d1771d8a3d6d53f791b9e66bd`.
Both retain their own saved project/configuration/canonical assets. No gameplay,
quality, worker count, route, disposal, GC, or fixture assertions are changed.

The one declared order is `baseline-1`, `candidate-1`, `candidate-2`,
`baseline-2`, `baseline-3`, `candidate-3`. The original failure occurred at the
fifth process. Every process is fresh, and the first unclean or incomplete
capture stops the sequence. There is no retry loop or later substitute result.

## Controller boundary

The existing published `run-native-exit-capture.py` provides process ownership,
PID/birth checks, pidfd cleanup, private-memory sampling and core suppression.
Its exact SHA256 is pinned. The existing GDB command file is unchanged: at most
eight candidate-fatal signal snapshots, 48 frames per thread, signal delivery
preserved, ASLR retained, and no debuginfod/core/heap capture. A handled CoreCLR
signal stop is distinct from the recorded terminal inferior status.

`run-throughput-native-capture.py` only orchestrates that native capture and the
six-label sequence. New result and identity checks are in the standalone,
dependency-free net8.0 C# `ThroughputNativeController`; no controller source is
compiled into either application. Its pure `self-test` mode starts no Godot
process. The two operational commands are:

* `snapshot`: verify the fixed Git revision, exact allowed fixture overlay,
  clean remaining tracked files, absence of unexpected source inputs, source
  freshness, fixed engine, PE/PDB, and a per-file input manifest. A fresh snapshot
  precedes each inferior and must match that target's initially compiled identity.
* `validate`: run afterguards even on a crash, check fresh native output and the
  existing throughput result conditions, and reject all logged engine/native
  errors or leak signatures. A complete raw result is retained but never turns
  a later nonzero/signal exit into a passing process.

The target remains bounded by the original 180-second process ceiling. The
2GiB whole-debugger-tree private-memory and 32MiB text limits are diagnostic
bounds, not original throughput performance gates. Sampling occurs every500ms;
it is not a continuous absolute memory ceiling. Cleanup and pure controller
work have separate finite limits. The job limit allows the bounded capture to
finish and upload evidence.

## Identity and interpretation limits

The fresh diagnostic application PEs have their own SHA256 and on-disk MVIDs.
They are not labelled with the original failed CI PE hashes. The unchanged
throughput fixture emits `THROUGHPUT_RESULT`, not MigrationEvidence, so this
diagnostic does not claim an observed loaded managed MVID. One exact PE/PDB
copy per target is archived, together with their source/input identities.

The manifests include all tracked scripts, tools/csharp, configuration, scenes,
shaders, canonical cave files, and project/global/csproj files. Git rejects
changes elsewhere. Imported-cache contents are not fully manifested. The
authoring import runs before all captures, using the same frozen candidate
import helper as the original comparison. Setup logs are kept independently.

Debugger scheduling, stack inspection and between-process identity checks can
alter reproduction. Six clean exits mean only that this bounded diagnostic did
not reproduce the preserved fault. No medians, timing allowances, platform
normalization, causal attribution, or performance verdict are emitted.

The original baseline-3 raw result and exit139, previous candidate native
failures, and newer working-tree failures remain separate evidence. The
diagnostic targets are not silently advanced to a later candidate.
