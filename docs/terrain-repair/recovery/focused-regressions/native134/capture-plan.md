# Bounded native finalizer diagnostic

This checkpoint activates a diagnostic workflow on `dev/terrain-finalizer-diagnostics`. The production repair remains at d615d285a0663b809749a3ace75b12b2b16d8f99, and no merge is justified by this source-only checkpoint.

The preceding live cave run on deba1808b4559b6af25845025fb3376d9747049a terminated with native exit 134 and an unhandled System.NullReferenceException inside ConcurrentDictionary.TryRemoveInternal, reached from Godot.Collections.Array.Finalize. The full saved stdout, stderr and engine log place the error after LIVE_CAVE_OPENING and before a recorded completion message. They do not identify which Array created the failing wrapper or prove a cause.

## Declared execution

1. Compile the standalone C# controller with warnings as errors and run its parser controls.
2. Cause one deliberate unhandled exception in an isolated BCL control process. Require its exact exception, managed Program stack, static dictionary and Tables, automatic dump and native postmortem. A missing capability stops before gameplay.
3. Run the unchanged live-procedural-cave fixture once at exact candidate deba1808b4559b6af25845025fb3376d9747049a. Run exact baseline d222ebe6b6aa3db531c5f249e13c26a6a14044e6 only after a completely clean candidate. Stop on the first unclean result.

Both games use the same pinned diagnostic-only module initializer and recorded public NuGet restore policy. The original production sources, fixtures, routes, runtime settings and strict native launcher are unchanged. The launcher retains its 360-second / 2048 MiB sampled game limits. Capturing a dump cannot turn an actual native failure into a pass.

The observer records loaded managed/native runtime identities, actual host runtime configuration and effective GC configuration. It makes no Godot calls, requests no collection, and does not manipulate disposable trackers or suppress finalizers. The capture controller uses automatic crash dumps and offline analysis; it attaches no live debugger.

Automatic createdump descendants are outside the controller's per-process memory sampling. Each private game dump has a separate 2 GiB file cap. Analysis has a 120-second running budget plus bounded child join/drain cleanup. Missing or optimized postmortem fields remain explicitly unavailable.

Raw heaps and raw crash-report JSON are excluded from every artifact path. Selected text/JSON, their hashes, and cleanup outcomes are preserved. The console relay is capped below 1 MiB and reports every selected-file omission; it is presentation only. Full source pins and limits are in [.github/diagnostics/finalizer/proposal.json](../../../../../.github/diagnostics/finalizer/proposal.json).

Compilation, synthetic capability and native outcomes are pending when this checkpoint is created. Even two clean native outcomes would be diagnostic observations, not proof that the historical crash is fixed.

## Evidence-reader status

The preceding read-only summary relay built with zero warnings/errors and passed 35 original inspector plus 14 projection controls. It read all six saved cohorts and preserved the original inspector exit 1, but its selected console projection was 8,797,241 bytes and exceeded the unchanged 2 MiB cap. The complete selected JSON and critical native134 logs remain preserved. The repeated native receipt identity inventories still need compact projection; this does not change any game outcome. See the adjacent summary-relay-result.json and raw job log.
