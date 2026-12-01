# Baseline-only finalizer diagnostic continuation

The prior candidate passed3,914 live-cave checks and completed shutdown, but its outer workflow stopped on two generated report differences before the baseline game could run. The exact original evidence is preserved at [554073b0](https://github.com/Hi62384/predator-isle/commit/554073b0959c613330dbe411afbcb81767be86ff). Its original failure and the earlier real native134 are retained.

This checkpoint runs **one d222 baseline game only**, with the same read-only runtime observer, after a fresh bounded bootstrap/synthetic capability check. It does not replay the candidate or evaluate performance.

Only the two confirmed generated outputs are excluded from the **post-run** tracked Git check:

- `data/csharp_check_live-procedural-cave_latest.json`
- `data/csharp_runner_latest.json`

The clean-tree/pre-run and post-import checks, compiled PE/PDB checks, source/observer/strict-runner pins, untracked-source restriction, full native input hashes and actual native acceptance remain unchanged. The controller's only source change is its bounded read-only evidence emitter: it now relays actual administrative exit codes, after-guard text and prior-candidate resumption metadata, so a later outer failure is visible without another recovery job.

The original360-second/2,048-MiB game bounds,256-MiB control memory/dump maximum,2-GiB game dump maximum and120-second analyzer budget are unchanged. Private storage release still requires all owned processes joined/drained and private cleanup complete; raw heaps, cores and crash-memory JSON are never uploaded.

Root and the independent renderer reviewer read the exact two-file change. Root verified that removing only the new emitter statements reconstructs the previous Program byte for byte. No native-capture, SOS, storage, environment or acceptance implementation changed. Hosted compilation, controls and the one baseline outcome remain pending at creation of this activation checkpoint.

The full source pins, original result identities and interpretation limits are in `proposal.json`. This is a diagnostic continuation; a clean result alone would not establish the cause or repair of the earlier finalizer abort.
