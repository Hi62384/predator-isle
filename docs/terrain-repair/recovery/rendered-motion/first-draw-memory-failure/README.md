# First-draw memory observation: failure preserved

The one strict rendered run at [7c7deb23](https://github.com/Hi62384/predator-isle/commit/7c7deb239b6d3f7a878f971f6e18c80e31c28ea6) again exceeded the unchanged **2,048 MiB sampled private-memory bound**. [Run 46704498527](https://github.com/Hi62384/predator-isle/actions/runs/46704498527), job 142846761840, is a failure. No movement or final semantic result was produced.

Both builds completed with zero warnings/errors; 91 native-guard controls passed. The owned process joined and its pipes drained, all 1,365 input hashes matched, and final source/compiled guards passed. Native PID 3190 exited 137 after the launcher sampled **2,161,348,608 private bytes** at 12,525.5504 ms. The 300-second deadline, original four arguments, 640×360 software Compatibility route and no-FPS-cap behavior were unchanged.

## First-draw observations

The observer captured its first two pre-draw and post-draw signals. These occur after subscription and are not necessarily the engine's first draws.

| Signal | Engine time (µs) | Managed bytes without collection | Tracked texture/render-buffer bytes | Tracked geometry bytes |
| --- | ---: | ---: | ---: | ---: |
| Pre-draw 1 | 4,961,458 | 66,198,640 | 482,116,093 | 6,618,940 |
| Post-draw 1 | 6,069,748 | 100,528,544 | 492,879,013 | 6,619,500 |
| Pre-draw 2 | 6,122,692 | 103,116,968 | 493,141,157 | 6,619,500 |
| Post-draw 2 | 6,199,385 | 103,116,968 | 493,141,157 | 6,619,500 |

All four signals ran on the observer's managed thread 1. GC was workstation mode; collection counts were 1/1/1. The last-GC heap/committed values describe the last reported collection, not the current managed live heap. Renderer video totals overlap texture and geometry counters. These sequential counters exclude other native allocations and cannot be subtracted into an exact memory breakdown.

The strict receipt retains **all 25** existing private-memory samples. Private bytes grew from 100,532,224 at the first sample to the recorded bound breach. These measurements do not attribute the growth to CLR, assets, LLVM, Jolt, the observer or another allocator. The lower stopped peak than the preceding failed run is not evidence of improvement: each run was terminated by a sampled bound.

The only snapshot is startup: 300 requested patches, zero committed/active/staged/ready patches and three numerical jobs. It does not establish a later publication or collision failure. This experiment has no successful rendered-route conclusion.

## Previously saved evidence recovered

Before the new native run, two bounded readers successfully verified and read existing artifacts without executing archived code:

- Eight startup files, including the complete prior stdout and failed receipt. Seven originals were independently hash-checked from the new relay; the exact receipt was already recovered from the preceding job and independently matches the new reader's selected-member hash. The recovered prior header reports OpenGL 4.5 Core, Mesa 25.2.8-0ubuntu0.24.04.5 and llvmpipe LLVM 20.1.2. Cache warmness remains unproved.
- The exact original comparison and all six complete raw profiles from matched cohort 46697227356. Every selected original byte count and SHA-256 was independently recomputed after recovery. No array or field was omitted.

The six-profile cohort still has clean native captures but **fails both complete-terrain startup allowances**. Its median terrain completion is 8,814→10,418 ms (+18.20%), P95 streaming time is 8.153→6.917 ms (−15.16%), and CPU is 42,390→48,390 ms (+14.15%). These are descriptive medians of three runs per role, not causal attribution. The original detailed comparison is preserved at [8366ee95](https://github.com/Hi62384/predator-isle/commit/8366ee95fbe16e2b9d9d0362b8ae9e6bdc00c5a1).

## Durable evidence

[Result and event records](result.json), [exact strict receipt](strict-receipt.json), [complete raw job log](job.log), [saved startup originals and reader receipt](saved-startup-evidence.json), and [six original profiles with reader receipt](saved-transition-profiles/) preserve failures, byte identities and limitations. The job log is 2,658,369 UTF-8 bytes with SHA-256 `a5e8abd078494c98f7a010dc4d0b0c9ed7686d57533ee618ea47b93aa01b9041`.

The result remains a blocker. No production source changes or native executions are introduced by this documentation checkpoint.
