# Exact post-candidate guard failure recovered

The [read-only recovery run46713446394](https://github.com/Hi62384/predator-isle/actions/runs/46713446394), job142878958570, succeeded. It verified the original308,849-byte archive from [run46709360854](https://github.com/Hi62384/predator-isle/actions/runs/46709360854), recovered seven exact text members, and preserved the original workflow conclusion as **failure**. No new game or archived program was executed.

## Recorded outcome

The saved administrative exits are exactly:

```text
diagnostic_exit=0
after_guard_exit=1
```

All four post-run compiled game/runner PE/PDB SHA checks were **OK**. The following two paths were the only tracked differences printed by the failing broad Git check:

- `data/csharp_check_live-procedural-cave_latest.json`
- `data/csharp_runner_latest.json`

They are generated report outputs. The source, compiled identities and strict native input checks remained successful. A future continuation can exclude those two exact output paths from the post-run tracked-diff check while preserving the pre-run clean-tree check, compiled checks, untracked-source restrictions, and full strict guards.

## Candidate evidence

The saved semantic report passed **3,914 checks** with an empty error. Its assembly SHA-256 is `e62579393193915821243d5b1c97d3acd2463e1cfbdc8d66a8afdcefe0d97b6e`, matching the strict receipt and recorded game identity.

The live-cave output includes the completed overhaul measurements and all three final shutdown markers: terrain shutdown starting, cave workers joined, and terrain shutdown completed. Native PID4607 exited0, joined and drained; all1,364 guarded hashes matched and no runtime error lines were recorded. The unchanged360-second/2,048-MiB limit was respected, with sampled private peak1,272,004,608bytes.

This was the exact deba candidate plus the read-only runtime observer, not an uninstrumented performance run. It records the actual game CLR as.NET8.0.34. A clean observation does not diagnose or erase the earlier Array-finalizer native134.

## Baseline remains absent

Both target builds and imports completed in the original run, but the outer post-candidate Git failure stopped execution before the baseline game. The artifact has no baseline-exits file and no baseline capture directory.

The next finite step is a **baseline-only continuation**. Replaying the clean candidate is unnecessary. The capability check and all ownership/storage limits must remain intact.

## Integrity

Every selected original was independently rehashed from its recovered UTF-8 text. All seven byte counts and SHA-256 values matched the pinned archive reader. The exact72,506-byte guard diff, the original semantic report, complete selected bundle, recovery receipt and raw reader log are preserved here. The reader's success does not retroactively make the original workflow successful.
