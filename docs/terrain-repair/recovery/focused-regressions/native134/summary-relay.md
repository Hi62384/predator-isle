# Preserved summary read and bounded relay

The first summary reader at `d25dd351` compiled with zero warnings/errors and passed the original 35 inspector controls plus 9 summary controls. It read all six requested cohorts from the exact saved inspector artifact. Its result was **incomplete (exit 2)** because the selected console data totaled 9,111,609 bytes, above the declared 2 MiB bound. It retained all selected original JSON and small logs and emitted the three complete critical cave captures; no native outcome was changed.

[Run 46682157365](https://github.com/Hi62384/predator-isle/actions/runs/46682157365) saved the smaller artifact 15506430622: 4,623,081 bytes, SHA256 `6343d4732d223be6922ad0a6f0ba7d975f82c036eed5c59b41616e368af098e3`. The job log and exact source/engine/stderr capture identities are preserved here.

The follow-up reads only that smaller saved output. It checks the earlier reader's complete provenance: original archive identity, all six completed selections, unchanged source archive, original inspector exit 1, and the exact console-overflow-only exit 2. Each cohort is emitted once. Actual native receipts, guard comparisons and non-synthetic findings stay complete. Semantic assembly/MVID fields stay visible; other source/fixture/revision identity entries receive counts/hashes while their full original JSON remains retained.

The relay keeps the existing 2 MiB bound, reports event byte totals if exceeded, and preserves the original failed native evidence. Its 14 source controls and hosted read are pending at this checkpoint. This is a smaller presentation of existing evidence and performs no game execution.
