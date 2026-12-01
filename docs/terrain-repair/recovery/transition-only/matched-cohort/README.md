# Matched transition comparison: clean native cohort, failed startup allowances

The complete d222→af0 cohort finished in the prescribed B1,C1,C2,B2,B3,C3 order with all six strict native and outer exits 0. All before/after source guards, per-capture C# validation, and final preflight checks passed. **The comparison is nevertheless failed:** both complete-terrain startup allowances were exceeded. This candidate is not accepted for promotion.

[Workflow run 46697227356](https://github.com/Hi62384/predator-isle/actions/runs/46697227356) · [Controller checkpoint 45d04e56](https://github.com/Hi62384/predator-isle/commit/45d04e56cccb60397b98ade9ead5e36e732e14df)

## Exact workload and verification

The baseline is `d222ebe6b6aa3db531c5f249e13c26a6a14044e6`; the candidate is its direct child `af0afb981fc2652bcc3914bdfe13890a8fda025d`. The fixture, engine, configuration, shader and cave inputs were unchanged. Runtime changes are limited to transition-output reuse and its three scalar counters; the ownership candidate is excluded. The source-binding contract verified the exact eight-path commit delta and all 36 original shared input hashes.

Both games, the original baseline capture controller, and the offline validator built with zero warnings/errors. All 74 unchanged capture controls, 93 original offline controls, and 28 additive binding controls passed. Both world imports and their restoration guards passed before measurement. Each native run retained the original 180-second / 2 GiB sampled-private bounds. No sample was retried or substituted.

Every run started with 312 requested/active owners and ended with 299 requested owners; all six recorded 441 completed jobs, 387 fresh surface builds, 54 reused surface builds, 0 cancelled jobs and 0 logical coverage holes. These are observed equal counts, not a normalization rule. The route remains the original 420 m flight. Its movement coverage and terminal revision predicate do not add independent physical rays or stronger endpoint-settlement proof.

## All six observations

| Run | First visible ms | Complete terrain ms | Cave discovery ms | Streaming P95 ms | P99 ms | Process CPU ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| baseline-transition-1 | 1431 | 8491 | 1708 | 7.363 | 15.517 | 41420 |
| candidate-transition-1 | 1544 | 10418 | 1797 | 6.917 | 13.673 | 48390 |
| candidate-transition-2 | 1528 | 10664 | 1821 | 6.779 | 14.186 | 49380 |
| baseline-transition-2 | 1389 | 8814 | 1635 | 8.419 | 13.335 | 42390 |
| baseline-transition-3 | 1519 | 9269 | 1789 | 8.153 | 14.519 | 44200 |
| candidate-transition-3 | 1449 | 8686 | 1684 | 7.955 | 15.278 | 41830 |

## Median and range

| Metric | Baseline median (min–max) | Candidate median (min–max) | Median change |
| --- | ---: | ---: | ---: |
| first_visible_ms | 1431 (1389–1519) | 1528 (1449–1544) | 6.78% |
| nearby_terrain_ms | 1481 (1456–1602) | 1578 (1499–1594) | 6.55% |
| terrain_complete_ms | 8814 (8491–9269) | 10418 (8686–10664) | 18.20% |
| initial_complete_ms | 8814 (8491–9269) | 10418 (8686–10664) | 18.20% |
| cave_discovery_ms | 1708 (1635–1789) | 1797 (1684–1821) | 5.21% |
| streaming_p50_ms | 0.391 (0.356–0.4) | 0.371 (0.35–0.397) | -5.12% |
| streaming_p95_ms | 8.153 (7.363–8.419) | 6.917 (6.779–7.955) | -15.16% |
| streaming_p99_ms | 14.519 (13.335–15.517) | 14.186 (13.673–15.278) | -2.29% |
| streaming_worst_ms | 32.833 (28.083–45.413) | 25.994 (23.944–31.571) | -20.83% |
| process_cpu_ms | 42390 (41420–44200) | 48390 (41830–49380) | 14.15% |
| sampled_peak_working_set_bytes | 854929408 (853602304–902213632) | 890085376 (830300160–904134656) | 4.11% |
| controller_sampled_peak_private_bytes | 1278844928 (1257861120–1319510016) | 1322393600 (1255993344–1358553088) | 3.41% |
| managed_process_allocated_bytes | 1910408400 (1879437840–1920164648) | 1902487440 (1900047496–1907340104) | -0.41% |
| managed_worker_allocated_bytes | 874815448 (873488640–876074872) | 875927432 (871883576–876464296) | 0.13% |

Complete terrain and current initial completion coincide in this cohort. Each has median 10,418 ms versus baseline 8,814 ms, above the unchanged maximum 9,945.4 ms. These are two failed allowance checks on the same measured endpoint here. The other four allowances pass; `allowances_passed=false` and aggregate exit1 are retained.

The streaming P95 median is lower by 15.16%, while startup is higher by 18.20% and process CPU by 14.15%. Managed allocation is lower by only 0.41% for the complete process. These measurements do not establish the requested simultaneous improvement. Three samples are descriptive; the candidate's third startup observation overlaps the baseline range. The failed median gates are not discarded because of that overlap.

## Attribution limits and next investigation

The unchanged fixture does not emit the three new exact-reuse counters. These rows therefore do not establish a measured witness-hit count. Its saved raw rows do contain loading progress, loading timing, worker stage timing, main stage timing, and observed publication latencies. Inspect those existing fields before attributing the regression or changing implementation. No new cohort is justified merely to obtain a passing outcome.

All six native outputs have an empty stderr digest, strict guards and validated raw results, but endpoint PE hashes are not loaded MVID evidence. The baseline PE is `ae8141dfda61bf228ec71123a50d0914525b2188ffce92911d6a55cc1a226fca` (430 compile inputs; 1,362 guarded files); candidate PE is `fe48cb82b5323e4f87107fc69061f713165568b9ea63447ddbba22b2fe8f8a97` (431 inputs; 1,364 guarded files). Private memory and working set are different sampled measurements, not instantaneous maxima.

## Preserved evidence

`offline-comparison.json`, `binding-receipt.json`, `sequence.json` and `cohort-exits.txt` preserve the exact emitted bytes, independently rehashed against their relay identities. The parent independently recomputed all min/median/max summaries and all six allowances from the six reported rows. `job-142820473421.log` is the complete 837,631-byte downloaded log.

Artifact 15515465886 is 9,110,136 bytes with SHA-256 `ce6a59b493abf61151f553b9bb0a6568b9dbfa52b4c33843b8ce8e7df8f775c1`. It preserves all 2,590 files including raw native/controller/validator receipts and logs, frozen input maps, exact source, compiled PE/PDB files, detailed raw rows and controls. This docs-only checkpoint does not trigger another measured run or modify the rejected candidate.
