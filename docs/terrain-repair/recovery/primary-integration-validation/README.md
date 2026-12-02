# Combined primary PR validation and preserved rendered failures

All five ordinary workflows for [draft PR10](https://github.com/Hi62384/predator-isle/pull/10) completed successfully. Every one of the twelve downloaded job logs records checkout **bf8455cc25f346dd7f12cd9f9c482718af8d6264**, the synthetic merge of main **d9a5a5f44bdd83cdad686a5ae4d701178bf3888c** and head **61cd5d89357835ddd0596136a2144a80fb0c4f85**. The merge and head share tree **7dcab0a42e7aa482ee5219b154cb2ec086d119c0**. These are completed ordinary CI outcomes, not completion of the terrain repair.

## Completed workflows

| Workflow | Run | Result |
| --- | --- | --- |
| C# build | [46769158514](https://github.com/Hi62384/predator-isle/actions/runs/46769158514) | Both builds completed |
| Linux and Windows native | [46769158608](https://github.com/Hi62384/predator-isle/actions/runs/46769158608) | Both jobs and every step succeeded |
| Frame/streaming regression | [46769158647](https://github.com/Hi62384/predator-isle/actions/runs/46769158647) | Required checks succeeded; optional full rendered diagnostic failed |
| Cave validation | [46769158510](https://github.com/Hi62384/predator-isle/actions/runs/46769158510) | Existing survey completed |
| Mobile/Forward+ Vulkan | [46769158565](https://github.com/Hi62384/predator-isle/actions/runs/46769158565) | All six matrix jobs succeeded |

The strict-runner logs contain **68 Linux**, **13 Windows**, **11 frame-job**, and **29 Vulkan** successful mode markers. The Linux native workflow has no `continue-on-error` step. Production material-distance checks passed **17,194 assertions per renderer** in Compatibility, Mobile and Forward+. The rendered restart check passed **150 assertions**, with **six active-world restarts** and **three interrupted shader preparations**. Existing renderer-specific limits are preserved; the software Vulkan and explicit Compatibility scene suites use 5,120 MiB and do not prove the separate full-scene 2 GiB gate.

The exact unmodified combined runtime also passed the three additional headless routes. Their stronger identity proof and all 53 original files are preserved at [ef225e8](https://github.com/Hi62384/predator-isle/tree/ef225e85035da0bf350a9a346be6973cadf1a1c0/docs/terrain-repair/recovery/primary-gap-validation). They used one verified loaded game assembly and retained all 1,367 native inputs per process.

## Full rendered setup remains failed

The original optional frame-pacing step reported **“Terrain did not finish test setup”**, then exited **1**. Its last startup report was **181.1 seconds**, **184 active / 244 ready of 300** patches. This was the existing 640×360 Compatibility/Mesa route with `frame-pacing frame-pacing-fixture warm audit-ground` and two software-renderer threads.

That step is explicitly nonblocking in the existing workflow, which explains the overall green result. There is no separate owned native receipt for that direct invocation, no completed movement report, and no hardware FPS or memory-bound acceptance to infer.

The earlier strictly owned full route remains **native exit137** at **2,191,323,136 sampled private bytes** under its unchanged 2 GiB ceiling. Its preserved evidence is at [fa3c170a](https://github.com/Hi62384/predator-isle/tree/fa3c170a739a861f576794a3093da436c8e5777b/docs/terrain-repair/recovery/rendered-motion/verified-ownership-cliff-bound-failure). Neither new green workflows nor successful small renderer fixtures override it.

## Performance evidence is separate

The ordinary workflow compared its original baseline **1ff1a3e442d60d494f7ef89961827d5c12ad5b9a** with the PR merge. Its six native capture markers passed. The existing report gave these descriptive medians:

| Metric | Older baseline | PR candidate |
| --- | ---: | ---: |
| First visible terrain | 958 ms | 1,120 ms |
| Initial terrain complete | 7,584 ms | 6,967 ms |
| Cave discovery | 7,434 ms | 1,322 ms |
| Streaming P95 | 12.327 ms | 7.120 ms |
| Streaming P99 | 16.062 ms | 12.568 ms |

First-visible latency worsened against that older baseline. These existing Python-reported values are preserved as observations, not substituted for the dedicated C# matched comparison or used to claim improvement in every requested dimension.

The newly reviewed exact **dcc1 versus61cd** cohort was started at **8b124b384c2fcbfb2ae7921b0660345b29ee4ec9** on `dev/terrain-final-runtime-throughput`, run **46774282074**. At this evidence checkpoint it is running, with no result or acceptance claimed. It retains all six fresh processes, original limits and allowance rules, and cannot pool or substitute data from the earlier rejected d634 cohort.

The ObjectDB warning in the ordinary throughput job belongs to its deliberately failing synthetic `leak` control before measurement. All six actual game-capture markers are clean. This distinction does not erase the original d634 candidate3 game leak, which remains rejected.

## Durable files and limits

`result.json` records the exact workflow, job, log, artifact, source and scope details. The twelve complete downloaded job logs in `logs/` total **5,995,086 bytes** and are individually SHA256-pinned. Artifact ZIP digests are reported metadata; whole ZIP archives were not independently downloaded and hashed.

`startup-resource-audit.json` and `first-draw-shader-audit.json` preserve source-only allocation and shader-path investigations. They found no second large texture-bank duplication or per-patch/LOD Shader factory in the reviewed route. Backend compilation remains a possible cost, without measured allocator attribution.

Default lifecycle, saved 1920×1080 startup, actual curvature-seam rendering, the separate steep Low interior residual, original embedded Windows F5/native-crash attribution and full rendered motion remain open as applicable. This checkpoint changes evidence only.
