# Transition reuse: recorded workload attribution

The six-process comparison of d222ebe6b6aa3db531c5f249e13c26a6a14044e6 with its transition-only child af0afb981fc2652bcc3914bdfe13890a8fda025d remains rejected for promotion. All six strict native captures were clean, but the original terrain-complete and initial-complete median gates failed. This note analyzes the existing capture; it does not replace that result or introduce a new acceptance sample.

## What the existing profiles establish

At approximately 8.2 seconds, the slow candidate runs had 170 and 156 products admitted as ready, with 168 and 149 visible. The three baseline runs had 302, 287 and 267 ready at their neighboring samples. Terrain jobs remained active. The late-startup delay therefore appears before ready admission; the recorded visible cut continues to follow available products.

Every run contains 438 observed key/source/generation publication records: 316 from startup and 122 from movement. Those counts are not equivalent to the 312 final startup owners. All 316 startup ready-to-visible intervals are below 405 ms in every run. The slow candidates' medians are 85.0465 and 87.8915 ms; baseline medians range 79.319–102.688 ms. These records do not show a new multi-second publication gate, although publication CPU can still contend with numerical workers.

Here, ready means admission after the numerical task, any required native collision preparation and main-thread collection. The recorded generation_ms interval runs from job start to that admission, so it includes scheduling/preparation/collection delays as well as numerical work. It is not calling-thread CPU time.

The accumulated surface-samples wall-stage median rises from 16787.935 to 20903.716 ms. Numerical collision and filtered-normal stages also rise, while native collision preparation and coverage remask remain close. These are overlapping worker wall intervals, not CPU measurements. The publication Stitch task is outside the numerical worker-stage and allocation counters.

There is also concrete evidence of less replacement work: upload_surface calls are 1094 / 1111 / 1091 in the baseline versus 914 / 912 / 905 in the candidate; retirement calls are 795 / 812 / 792 versus 615 / 613 / 606. Median upload_surface managed allocation falls 17531648→13078080 bytes. These cumulative stage counters cover both startup and movement and do not substitute for exact cache-hit counts. They are consistent with the intended reuse benefit and the observed lower movement P95, without establishing exclusive causality.

Candidate 3 has 8686 ms startup, 41830 ms process CPU and 16351.834 ms surface-samples wall time, overlapping the baseline ranges. This variability does not invalidate the failed predeclared median gates and is not a reason to rerun for a pass.

## Source audit

SampleEdge and Segment are byte-identical between the two revisions. Boundary material-up sampling stays in the original loop. Cold witness construction copies scalar values already resolved by those loops; it does not sample materials again or rebuild water/GPU products twice. Added work consists of witness arrays, entry/weak-reference objects, the two last-cut maps and exact matching. The own-product identity, GPU mode, target indices and exact float-bit comparisons remain required.

The unchanged throughput fixture does not emit the three new exact-reuse hit/witness-byte fields. No existing field isolates publication-thread CPU or witness-copy CPU/allocation. Main-stage GC counters overlap nested regions and cannot provide a whole-process GC or CPU decomposition.

## Next diagnostic, without changing acceptance

Prepare one explicitly diagnostic B→C pair using the same 420 m fixture, seed, resources, quality, workers and strict native controller. Use a separate exact source-overlay binding; leave the original HostedBinding, 93 controls, 45d comparison contract and all six allowances untouched. Do not call an instrumented process an unmodified d222/af0 acceptance run.

Measure numerical/collision calling-thread CPU at existing synchronous stage boundaries. Record queue/start/end/main-collection times. Measure the publication task's whole-Stitch CPU/wall/allocation, normalization phase, and witness-copy blocks; retain scalar hit/copy counts without per-vertex clocks. Use the existing thread CPU clock, preserve thread-migration/unsupported cases explicitly, and record overlapping GC pause context.

Bound the data to scalar aggregates and a fixed maximum of publication/job observations, reporting omissions. Keep no terrain-product or native-resource references. Diagnostic timing and serialization overhead must remain visible; do not subtract it to claim uninstrumented performance. No canonical arithmetic, queues, workers, cache lifecycle, cancellation, native bounds or fixture assertions change.

No production optimization is selected from the current fields alone.

The accompanying JSON contains all six exact raw Git blobs, byte counts and SHA-256 values, source pins, per-run stage/latency evidence and the detailed interpretation limits. No local execution, CI polling or new capture was performed for this analysis.

The exact original profiles are durably preserved at [2a1ce342](https://github.com/Hi62384/predator-isle/tree/2a1ce342b3cf4ac834a831519ab83c59278a378e/docs/terrain-repair/recovery/rendered-motion/first-draw-memory-failure/saved-transition-profiles). The parent independently rechecked all six byte identities and 180 derived comparisons before this documentation checkpoint.
