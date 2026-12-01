# Exact combined-runtime headless gap validation

Run [46772046700](https://github.com/Hi62384/predator-isle/actions/runs/46772046700), job **143087801109**, completed successfully. The executed administrative checkpoint is **3585c4a8adb92f0b62129ebc48299b4485ffc43b** (tree **bf8cc33d36624739883e9a8db1fe8bf40dd2ce0d**). Its separate, unmodified game checkout is **61cd5d89357835ddd0596136a2144a80fb0c4f85**, tree **7dcab0a42e7aa482ee5219b154cb2ec086d119c0**. This documentation checkpoint adds evidence only.

## Native results

| Existing strict route | Assertions | Native PID | Native / outer exit | Sampled private peak |
| --- | ---: | ---: | --- | ---: |
| Island invariants | 88,332 | 3482 | 0 / 0 | 365,240,320 bytes |
| Worker settings | 83 | 3592 | 0 / 0 | 458,727,424 bytes |
| Stopped-cave endpoint | 6,635 | 3707 | 0 / 0 | 1,389,391,872 bytes |

Each process joined and drained completely, retained all **1,367** guarded inputs, had empty stderr and zero strict native error/leak findings, and passed its unchanged C# semantic and after-exit guards. Original limits remain **180 / 180 / 360 seconds**, **2 GiB**, and **500 ms** memory sampling. The completed build contains **433** game C# files and **85** eligible generated UID files. All final source, compiled-output, UID and administrative guards exited zero.

All three processes report matching loaded/on-disk game SHA256 **882d7501f4ba10ea466072bdd1219faf76aeffd0e4fd3284690e5e34fe80aae6**, MVID **7c894b4e-0a97-45f5-ad8b-d34f1d66b59e**, and identical **690-entry** semantic source maps. The original **91 native-guard** and **74 capture-controller** controls passed, as did **61 administrative UID controls**. These control counts are separate from native game assertions.

The island suite retains the independent original arithmetic reference: **86,669** reference assertions across **60** cases, with exact matching numeric digest **18BBFA6A5A0742695C3BF89B3BA6DDD47905E648BF348BE6A99D08A7D6A26519**. The cave endpoint retains **89** oracle checks, **300** current terrain owners, **nine** physical ground hits, and **three** current cave-cut floor hits after settling at the unchanged mouth. It is a point-ray/current-ownership proof, not a standing player capsule or all-world traversal test.

## Durable evidence

- `result.json`: the original C# outcomes, source/assembly identities, artifact reference, scope limits and **39** root administrative correspondence checks.
- `originals.json`: all **53 of 53** complete relayed files, each recovered from the original job log and independently verified against its stated UTF-8 byte count and SHA256. This preserves exact original semantic text, including large Godot IDs.
- `job.log`: the complete downloaded job log, SHA256 **e136cf5e3d3a3b64bcbcd2d79ea4d4ee6087db7eba7fced9bf4277a2ef767189**.

Artifact **15553656632** contains all original files, including full native input snapshots and compiled identities. Its reported ZIP digest is **7bc3ad861ba6fcbf0b3b3a14f300b460c1d5d8c2585a75ce34bbdfb0b9fe18bb**; the whole ZIP was not independently downloaded and hashed. No relayed original was omitted.

## Remaining gates

The separate full rendered-motion result remains **native exit 137** at **2,191,323,136 sampled private bytes** under the unchanged 2 GiB bound. PR10's optional full rendered diagnostic also failed setup at about **181.1 seconds**, with **184 active / 244 ready of 300** terrain patches. The ordinary workflow's green conclusion does not override either failure.

Default `lifecycle` and the 1920×1080 `startup` route remain outstanding under that blocker. These three successful headless checks make no claim about whole-world throughput, rendered FPS, hardware performance, or resolution of the original F5/finalizer crashes. Earlier rejected performance cohorts remain rejected.
