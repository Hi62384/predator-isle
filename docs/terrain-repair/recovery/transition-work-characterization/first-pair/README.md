# Fixed terrain work characterization pair

## Outcome and scope

[Run 46720144337](https://github.com/Hi62384/predator-isle/actions/runs/46720144337), job 142903012951, completed successfully from source commit `26ae4d87fe9bba95c419a7d676793f660a478b8b`. It ran exactly one instrumented baseline followed by one instrumented candidate. Both actual native processes exited 0, joined and drained, produced one fresh throughput result, retained all guarded inputs, and emitted no runtime error lines.

This is diagnostic evidence. It does not evaluate the six performance allowances, replace the original three-pair comparison, establish a speedup, or resolve the earlier native crashes. The uninstrumented comparison at `45d04e56cccb60397b98ade9ead5e36e732e14df` still fails both startup completion allowances. Instrumented numbers must not be mixed into that cohort.

The original runtime revisions are baseline `d222ebe6b6aa3db531c5f249e13c26a6a14044e6` and transition-only candidate `af0afb981fc2652bcc3914bdfe13890a8fda025d`. Each has the four explicitly approved diagnostic source overlays recorded in its validation file. The unchanged route, native capture controller, 180-second deadline, sampled 2 GiB private-memory bound, 500 ms sampling interval and source/compiled-file guards remain in force.

## Executed checks

All five builds completed with zero warnings and errors. The separate diagnostic passed 61 source/protocol binding checks and 42 scalar measurement/lifecycle checks. The unchanged original 74 strict-capture controls, 93 cohort controls and 28 binding controls all passed. Expected synthetic controller failures remain recorded as rejected controls.

| Native evidence | Baseline | Candidate |
|---|---:|---:|
| PID | 4121 | 4267 |
| Native exit | 0 | 0 |
| Native elapsed, ms | 25,550.17 | 26,764.5306 |
| Guarded inputs | 1,364 | 1,366 |
| Sampled peak private bytes | 1,336,954,880 | 1,289,629,696 |
| Original result initial terrain completion, ms | 12,990 | 14,187 |
| Original result process CPU, ms | 58,900 | 63,950 |
| Original result streaming P95, ms | 10.939 | 9.786 |
| Original result streaming P99, ms | 21.704 | 15.997 |

Both profiles have 312 initial active/requested tiles, 299 final requested tiles, 441 completed jobs, 387 fresh surfaces, 54 reused surfaces, zero cancelled jobs and zero logical holes over 6,480 coverage samples. The original headless fixture's zero `settle_after_flight_ms` remains a weak endpoint metric; this diagnostic does not turn it into physical stopping-point proof or rendered FPS.

The instrumented game assembly hashes are baseline `82fc0f0103b633d79714407e6dfde47316ddd26cce30668f6117a603bf403170` and candidate `a23f4d70f8a7327ce606cb3e8414bfe2f9f38c1fc05d83198306f048121f11f2`. These are guarded on-disk identities. The unchanged throughput fixture did not emit loaded assembly MVIDs.

## Measured work before the fixture result

The table uses the last in-workload scalar snapshot, not the later after-join terminal flush. Every listed synchronous CPU sample used the same thread at both endpoints with no unavailable samples, thread changes or reversed wall intervals.

| Measured scope | Baseline thread CPU, ms | Candidate thread CPU, ms | Baseline / candidate calls |
|---|---:|---:|---:|
| Numerical synchronous work | 24,620.4387 | 27,860.1916 | 441 / 441 |
| Surface samples, within numerical work | 21,228.3219 | 24,147.6905 | 387 / 387 |
| Filtered normals, within numerical work | 1,187.2359 | 1,244.3368 | 387 / 387 |
| Collision arrays, within numerical work | 1,512.7816 | 1,732.6067 | 387 / 387 |
| Native shape preparation | 1,652.55 | 1,613.6263 | 187 / 187 |
| Publication task | 2,644.7651 | 2,993.1746 | 148 / 164 |
| Stitch, within publication | 2,481.0836 | 2,805.3507 | 138 / 149 |
| Normalize boundaries, within Stitch | 821.4332 | 963.6284 | 138 / 149 |
| Candidate edge-witness copying | Not implemented | 6.1812 | 0 / 257 |
| Candidate boundary-witness copying | Not implemented | 1.7396 | 0 / 532 |

These are nested scopes: do not add numerical work to its component stages, or publication to Stitch/normalization/witness copying. The candidate completed 163 publication tasks and superseded one; baseline completed 148. The candidate recorded 148 exact edge hits and 13 exact boundary hits. Its edge/boundary witness sample payloads copied were 398,800 and 463,320 bytes; allocation scopes also include object/container overhead. Baseline exact-cache counters are explicitly unavailable, not observed zeros.

Within this one pair, the largest measured terrain CPU difference is surface sampling (+2,919.3686 ms). The candidate's two witness-copy scopes total approximately 7.9208 ms. Those copies alone do not explain the seconds-long difference. This does not assign a cause to the unchanged sampling implementation, establish a stable cross-run effect, or account for process CPU outside these scopes. Completion order, publication batch composition, caches, runtime/compiler effects and other work can differ; no causal runtime edit is inferred from this one pair.

Queue-to-task-entry wall totals were 645.406934/654.365973 ms over 441 jobs. Native preparation queue totals were 141.500158/119.550487 ms over 187 jobs. These summed overlapping intervals are not a single wall-clock delay and are not CPU. Each role had 38 completed observations without a ready-admission endpoint; those missing endpoints remain explicit. Ready admission includes required native preparation and main-thread collection.

The probes themselves cost time and allocations. Reported overhead is partial and must not be subtracted to invent an uninstrumented result. Global GC pause/count deltas overlap threads and nested scopes and cannot be assigned to individual phases as GC CPU.

## Exact preserved evidence and completed recovery

`selected-evidence.json` retains 32 complete original files with their exact text, original byte counts and SHA-256 hashes. Root independently verified each extracted complete payload. These include both raw throughput profiles, strict native receipts, owned launcher receipts, pre/post checks, detailed validation summaries and the final pair receipt. `job.log` is the complete original job log, unchanged.

The original relay intentionally omitted the two complete histories because each exceeds its 1 MiB per-file relay limit:

| Original history | UTF-8 bytes | SHA-256 |
|---|---:|---|
| Baseline | 1,476,062 | `b503d7729ae619916c309d6a069e74925260d61efd2c64c40c424bc89a588b16` |
| Candidate | 1,744,367 | `6a723048443719697164d1df68a49ced65b4d38c31b23bbe19f482dbdf0934d3` |

Both histories remain complete in artifact 15524554925. Its archive is 9,524,927 bytes with SHA-256 `f9141a056177470cbb4c381aec83fe3c05c6208dd3901826e757c65e0ad08175`. The full job log is 1,651,545 bytes with SHA-256 `563c25990fe8c352bcb225b66fb153c442d707e006f2863bfb7c24494ab7b15c`.

The accompanying read-only recovery copies exactly those two original scalar histories after checking the completed source run, artifact identity, full archive bytes/hash, safe member names and both original history byte/hash identities. It permits at most 4 MiB selected text and 8 MiB encoded console output, including relay markers. It never executes archived code, builds a game or launches a native sample. This makes startup and movement snapshots plus the terminal worst-job/publication records available for inspection without replaying either process.

That read-only recovery completed successfully in run 46723099624. Both original histories and the descriptive startup/subsequent-work analysis are now preserved in [history-recovery](../history-recovery/README.md). Almost all observed numerical CPU difference precedes initial settlement; this does not establish its cause or change the original performance failure. The repair PR head and main are unchanged.
