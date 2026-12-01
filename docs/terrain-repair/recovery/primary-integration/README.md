# Combined terrain repair integration checkpoint

This checkpoint integrates the independently exercised component repairs into the primary development branch, based on `dcc1a766bb1b5d8a1c4ea173142cb38d3421c132`. It remains an intermediate development checkpoint. The combined source must pass its own native verification; the full-world rendered memory and meaningful simultaneous performance gates remain open.

## Production changes

- **Island sampling:** move repeated invariant arithmetic outside the cache-miss sample loop. The isolated original/candidate parity, sampling, worker and cave checks passed in [run46751943612](https://github.com/Hi62384/predator-isle/actions/runs/46751943612). Exact numeric and cave payload equality is recorded at [58abe55b](https://github.com/Hi62384/predator-isle/commit/58abe55b2a8c9245da5f2c2e3011db11927d73d5). No accepted throughput gain is yet claimed.
- **Cliff startup/material ownership:** avoid the superseded initial fallback texture array when the exact built-in configuration succeeds, preserving custom/absent/failure behavior and public aliases. [0829957d](https://github.com/Hi62384/predator-isle/commit/0829957df1d4e1040d8f5449e118c1decbac13bc) preserves the expected original rejection and both strict native candidate passes:332 startup assertions and73 lifetime assertions, identical native texture layers and borrowed-reference counts without forced collection.
- **Material curvature at seams:** carry decoded curvature through the same seam ownership/interpolation as the existing boundary geometry. [e83005c1](https://github.com/Hi62384/predator-isle/commit/e83005c1152d9e1360cdf99f91c9c59024d74046) preserves the exact original assertion failure and the candidate's complete6,583,554-assertion rings pass. Packed payloads and source immutability remain checked. Actual rendered seams and the separate steep low-LOD interior residual require further verification.

The three already-integrated ownership files retain their exact verified blobs. Physical32/160/800/4000m rings, independent recentering, render/collision distance, biome complexity and original cave layouts are unchanged.

## Verification improvements

The generic C# runner now uses the previously tested before/after input guard, actual process-exit/join/drain evidence and complete stdout/stderr/engine-log error/leak scan. Existing modes, default selection, native limits and explicit policy exceptions are preserved. New registrations add only the exact previously exercised island invariant, awaited worker-setting and stronger stopped-cave endpoint fixtures. The latter checks current terrain/cave owners and physical rays; it does not certify capsule traversal or cave design.

The existing native/frame/Vulkan upload steps now retain per-process input snapshots and guard JSON on failure as well as success. Their triggers, commands, environment and acceptance behavior are unchanged. Any existing PR job that checks out a synthetic merge commit must be reported with that actual source/tree identity. The new combined source and PE are not accepted merely because isolated source components passed earlier.

## Known failure retained

The four-file ownership/cliff rendered comparison at `889e3205787155f7bad136023a3068e00895a0ca`, [run46766179696](https://github.com/Hi62384/predator-isle/actions/runs/46766179696), still exited137 when its sampled private memory reached2,191,323,136 bytes under the original2GiB limit. Its1,365 input guards, native join/drain and zero runtime-error scan passed, but there was no final semantic movement report. Captured draw contexts were startup observations. This is an enforced memory-bound failure, not a demonstrated physical OS out-of-memory cause, and the component fixes do not close it.

The earlier six-run island cohort remains rejected for its C3 ObjectDB shutdown-leak warning. No favorable subset, unchanged rerun or altered allowance is accepted. A later matched comparison must retain all six strict processes and demonstrate meaningful generation and frame improvement together.

`source-manifest.json` gives exact expected-before/proposed blobs, protected dependencies, shared fixture requirements, component proof hashes and open gates. The selected game-source inventory is433 C# files with85 eligible missing tracked UID sidecars; future import verification must derive the exact path/blob set from this tree, not reuse an older same-count policy.
