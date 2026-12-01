# Cliff startup component: import guard failure

The first isolated component workflow stopped during baseline import bookkeeping, before any of the three native component cases launched. The original workflow remains a failure.

## Exact checkpoint and run

- Branch: `dev/terrain-cliff-startup`.
- Source commit: `456ce80d8a6136310273747226fbb0018b9c4628`; tree: `3f71f18252d450c7870675b0b76f78d08fc18e4c`.
- Direct parent: `d222ebe6b6aa3db531c5f249e13c26a6a14044e6`; tree: `9ea51d6ac1970c3a5589f7f3b8f7c2fe834fc325`.
- [Workflow run 46725803112](https://github.com/Hi62384/predator-isle/actions/runs/46725803112), job `142923306853`: **failure**.

## Verified results

All five builds succeeded with zero warnings and errors. The pure adjudicator passed all 55 controls; the unchanged native guard and capture controller passed their 91 and 74 controls. These are harness checks, not native acceptance of the optimization. The original adjudicator receipt and all three relayed build logs were reconstructed from the saved job log and independently matched their exact UTF-8 lengths and SHA-256 values.

The unchanged authoring-import helper completed for the baseline. Its original protected source hashes, compiled hashes, and exact C# compile-path inventory passed afterward. The next guard then failed:

```text
Unexpected untracked runtime input after import: baseline/scripts/csharp/caves/CaveBorderPreparation.cs.uid
```

The new workflow had allowed only `CliffStartupFallbackChecks.cs.uid`. The pinned d222 tree contains 82 existing C# files under `scripts/csharp` and `tools/csharp` without tracked UID sidecars. The one new fixture adds a possible 83rd. That source-derived eligibility count is not a measurement of how many sidecars the importer actually wrote; the guard stopped at the first unexpected path.

Candidate import, display setup, native pinning, and all three native component cases were skipped. The 18 absent relayed stage files agree with this step history. No baseline semantic rejection or candidate native success is claimed.

## Narrow continuation

This continuation keeps the two runtime files, three fixture files, adjudicator, and three-case native transport unchanged. It replaces the single-sidecar assumption with an exact declaration derived from the pinned C# inputs and their initially absent sidecars. Any generated sidecar must match that declaration, be a regular file, and have its actual contents preserved as base64 with byte length and SHA-256, under a 1,024-byte administrative bound. Both generated contents and continued absence are guarded after import. Existing tracked UID hashes, code hashes, compile inventory, compiled-file hashes, native errors, ownership checks, and the 180-second / 2 GiB limits remain required.

This is a concrete correction to a failed setup guard. The failed run is preserved and is not reclassified. The original control must still produce the specifically recognized failure before candidate startup and the unchanged lifetime case can be accepted.

The baseline is created as an exact detached d222 worktree from the already fetched Git objects. It retains separate source/build directories and the original HEAD, tree and cleanliness checks, while avoiding the redundant download of the same large assets.

## Durable evidence and limits

[The structured result](result.json) records the complete step history, original artifact identity, four verified relay payload identities, and missing stage files. [The full original job log](job.log) is 929775 UTF-8 bytes, SHA-256 `6adad551bb053f502de72fc274fa52ffa09f140230e1e243f368c7ff62866b8d`, Git blob `f0aad11018b61c6681dbe552692283eb9ad06f5c`.

Artifact `15532480419` contains 6,620,776 bytes with archive SHA-256 `2c0d7b813bf39e7c3022129e0dd1546ba86b1eb8ac79109c0d281e49ffe40259`; the durable log remains available independently of its expiry. No native component, rendered movement, process-memory improvement, hardware performance, Windows, or finalizer-cause acceptance follows from these setup results. The primary repair PR head and primary branch remain unchanged.
