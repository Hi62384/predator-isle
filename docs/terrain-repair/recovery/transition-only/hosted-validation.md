# Exact transition reuse: focused hosted verification

[Run 46681581990](https://github.com/Hi62384/predator-isle/actions/runs/46681581990) completed successfully for isolated commit `af0afb981fc2652bcc3914bdfe13890a8fda025d`, based on `d222ebe6`. Both game and launcher built with zero warnings/errors. The unchanged native guard and throughput controller passed 91 and 74 checks.

All five strict native modes passed: exact reuse 198 checks, lifecycle 75, rings 6,582,901, collision 223, and stronger stopped terrain ownership/physics. The preserved workflow retained each mode's original native limits and checked source/compiled hashes after import and every invocation.

The four exact-reuse cases kept the same dependent object/fingerprint while preserving every terrain and nonempty water bit. Baseline and candidate input, changed-input and output hashes match exactly. Changed-owner, height, normal, weights, material-up, dependency removal, own-water and cancellation/recovery controls remained valid.

The additive lifecycle fixture confirmed an actual exact hit before CPU/GPU/CPU switching, clearing both populated cache phases, cold reconstruction, and rejecting another own object with identical revision/content after a real dependency-key miss. Its primitive witness peak was 3,920 bytes for this small fixture.

The stopped route retained 300 current owners across consecutive completed terrain ticks and then verified 9/9 exact requested-body physics hits. Its final cave-cut ID was 0; this is ordinary-ground coverage.

The single warmed API-call allocation observations changed from 373,040/316,872/582,848/514,376 bytes to 166,384/110,208/271,288/202,816 bytes across the four cases. These are narrow fixture observations from separate hosted runs. They do not establish whole-workload throughput, total allocation, peak memory or hardware frame-rate improvement.

Full native receipts, source/PE identities and semantic reports are retained in artifact 15507675105 (5,269,534 bytes; SHA256 `b23205907b1d836a55489923241afed081c37bbc243da71c43cfc11f40197b72`). The job log and exact parsed observations are preserved here. Independent raw-artifact extraction and matched whole-workload measurement remain separate work.

The four metadata ownership changes were not included in this candidate. The separate native 134 remains unresolved; neither this successful isolated run nor its allocation observations clears that failure or authorizes an unverified merge.
