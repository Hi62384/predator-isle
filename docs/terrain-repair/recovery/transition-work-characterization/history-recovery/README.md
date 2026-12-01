# Exact recovery of both fixed-pair timing histories

## Recovery outcome

[Read-only run 46723099624](https://github.com/Hi62384/predator-isle/actions/runs/46723099624), job 142913576575, succeeded from `07322724bb837594bbef6a9477f285e93644b602`. It downloaded the single pinned original artifact, checked its complete 9,524,927-byte SHA-256 identity, and copied only the two requested scalar timing histories. It did not compile or execute an archived program, run Godot, or replace either original sample.

Root independently checked both emitted original payloads against the byte counts and hashes already recorded by the initial relay. The originals are preserved here unchanged:

| File | UTF-8 bytes | SHA-256 |
|---|---:|---|
| `baseline-observations.json` | 1,476,062 | `b503d7729ae619916c309d6a069e74925260d61efd2c64c40c424bc89a588b16` |
| `candidate-observations.json` | 1,744,367 | `6a723048443719697164d1df68a49ced65b4d38c31b23bbe19f482dbdf0934d3` |

The recovery receipt records all 2,518 source archive entries and the two selected originals. Its complete encoded relay was 3,720,938 bytes, below its 8 MiB bound, with 3,220,429 bytes of selected UTF-8 text below its 4 MiB bound. The complete reader job log is identified by its 3,736,647-byte length and SHA-256 `8daeb91d3e043435c413b8ae52bc3af737b72ed0a5b4b628604075fd8d2674ee`; the exact histories and receipt are saved here without a second escaped copy of their text.

The original run remains [46720144337](https://github.com/Hi62384/predator-isle/actions/runs/46720144337), one instrumented baseline followed by one instrumented candidate. Its complete receipts and 32 other recovered original files are in [the first-pair checkpoint](../first-pair/README.md). This recovery does not change any native outcome or performance gate.

## Separating initial settlement from subsequent work

For each role, the analysis selects the first progress snapshot in initial generation 2 with all 312 requested patches both ready and published, zero terrain jobs and no publication task. This is an observed complete-plan boundary. It is not an assertion that every numeric terrain job is one unique patch, and its stream-relative clock differs from the unchanged fixture's startup stopwatch.

Baseline reaches that snapshot at sequence 24, stream elapsed 12,589.522819 ms; candidate at sequence 27, 13,800.025284 ms. The original fixture independently reports initial completion at 12,990/14,187 ms. No cross-clock subtraction is used as a causal timing measure.

Both boundary snapshots contain 316 completed terrain observations: 312 fresh surfaces and four coverage remasks. Both have 66 native shape preparations. Their later in-workload snapshots contain 441 terrain observations; the subsequent interval therefore contains the same 125 jobs in each role, including 75 fresh surfaces and 50 remasks.

| Synchronous thread CPU scope | Baseline through initial settlement, ms | Candidate through initial settlement, ms | Baseline subsequent interval, ms | Candidate subsequent interval, ms |
|---|---:|---:|---:|---:|
| Numerical work | 23,126.0298 | 26,360.8571 | 1,494.4089 | 1,499.3345 |
| Surface samples, within numerical work | 20,740.4301 | 23,676.2088 | 487.8918 | 471.4817 |
| Native shape preparation | 494.4298 | 495.4474 | 1,158.1202 | 1,118.1789 |
| Publication task | 1,676.7825 | 1,994.071 | 967.9826 | 999.1036 |
| Stitch, within publication | 1,645.8463 | 1,944.1167 | 835.2373 | 861.234 |
| Normalize boundaries, within Stitch | 585.6568 | 714.7781 | 235.7764 | 248.8503 |

Almost all the observed numerical CPU difference occurs before initial settlement: +3,234.8273 ms there, versus +4.9256 ms subsequently. Nested initial surface sampling differs by +2,935.7787 ms; subsequent surface sampling is slightly lower in the candidate. This localizes the observed difference in this pair. It does not show that the transition cache caused unchanged sampling code to consume more CPU, nor establish a reproducible machine-independent effect.

Startup publication batch counts differ: baseline 84 completed; candidate 100 completed plus one superseded. The later interval has 64/63 completed tasks. Stitch runs in 84/95 startup tasks and 54/54 later tasks. These different compositions matter when comparing totals. Summed plan entries are repeated work across publication batches, not unique patch counts.

Candidate witness copying consumes 7.0816 ms of thread CPU through initial settlement and 0.8392 ms subsequently. The original baseline has no such scopes. The measured copies alone do not account for the startup difference. The candidate records 91 exact edge hits and one exact boundary hit by initial settlement, rising to 148/13 by the final workload snapshot.

## Queue and collection evidence

During startup, terrain queue-to-entry wall totals are 496.122621/535.583225 ms over 316 tasks, and task-end-to-first-collection totals are 3,462.87309/3,404.310108 ms. Native queue totals are 55.468002/42.743889 ms over 66 tasks; native-end-to-collection totals are 655.660979/687.778875 ms. These are overlapping sums across jobs, not elapsed startup time and not CPU.

The bounded worst-job records retain the 32 largest queued-to-final-collection terrain intervals. They do not retain every terrain row. The maximum retained baseline interval is 556.987539 ms, with roughly 553.097405 ms inside numerical work. The maximum candidate interval is 759.178190 ms, with roughly 744.667663 ms inside numerical work. Their nested surface CPU is 371.6732/595.0264 ms for those particular, different patch keys. Comparing those two maxima is descriptive only; they are not a matched-patch causal experiment.

Both histories retain all publication records, with zero snapshot or publication omissions. Baseline has 49 progress snapshots plus one terminal after-join snapshot; candidate has 52 plus one. The terminal record is outside the workload interval. Its cleared ready map is a shutdown state, not a late workload hole.

## Verification and limits

`analysis.json` includes the selected boundaries, cumulative differences, complete startup/subsequent publication sums, worst-row projections, original identities and 36 independent consistency checks over the recovered data. Those checks match PIDs, sequence continuity, last-workload snapshots, publication row counts, row-level CPU sums and boundary counts to the original validation summaries. They are data-consistency checks, not additional native regression tests.

Thread CPU counters are valid at the synchronous endpoints reported here. Scope timings include instrumentation. Numerical stages are nested in numerical work; Stitch, normalization and witness copying are nested in publication. Do not sum overlapping scopes. Global GC deltas overlap concurrent/nested work and are not an attribution of GC CPU. Partial observer overhead must not be subtracted to manufacture an uninstrumented benchmark.

No production change follows solely from this one pair. The original six-run uninstrumented startup-completion failures, native-stability limitations and rendered-motion failure remain open. The recovered data rules out neither runtime/compiler effects nor other causes outside the measured phases. A future source change must have its own concrete rationale and retain the existing whole-workload acceptance contract.
