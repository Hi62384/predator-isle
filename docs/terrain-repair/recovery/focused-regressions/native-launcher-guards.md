# Strict native launcher and focused controls

This checkpoint starts a diagnostic workflow on `dev/terrain-regression-validation`. The game runtime, shader sources, saved configuration and scenes remain identical to checkpoint 13 (`d615d285a0663b809749a3ace75b12b2b16d8f99`). The workflow checks that boundary explicitly. The shape metadata runtime proposal remains inert under `unapplied-shape-runtime/`.

## Why the launcher changes

The old generic launcher could report a successful mode after a warning-only ObjectDB/RID leak, and it did not scan the completed engine log or preserve before/after source/configuration/PE inventories. Historical generic runner PASS lines therefore do not independently establish the stronger acceptance contract. The archived local strict captures and separate throughput controller have their own stricter verification.

The generic launcher now requires an actual zero native exit, a joined owned process, drained pipes, a nonempty completed engine log, a fresh semantic report for the exact mode and assembly, and unchanged inventoried inputs. Stdout, stderr and the completed engine log are scanned for engine failures and native leak diagnostics. The exact trimmed pre-existing certificate-store exception remains separately recorded; no broader exception is added. Failed launch or cleanup remains a failure, and an unjoined child prevents the next native launch.

Snapshots and guard verdicts are preserved on normal and failed native outcomes. The expected game PE is fixed at launcher startup, and later modes must match the invocation's initial accepted inputs. Actual exit, PID, join/drain state and snapshot timing are recorded. Endpoint inventories do not establish absence of transient changes or cover every imported/art asset; private memory remains sampled.

## Existing rendering configuration

Existing generic rendered checks intentionally create `override.cfg` to bound software-renderer worker threads. The generic adapter preserves and hashes that existing file and rejects content, presence or identity changes. The shared throughput controller retains its original no-override policy unchanged. The focused workflow explicitly requires no override.

The raw shared capture's benchmark-only override policy observation is retained and explicitly distinguished from fatal capture errors by the generic adapter. Every unrelated inventory, hash, executable, preservation or build-contract error remains fatal.

## Predeclared hosted sequence

1. Verify the pinned production boundary and executable identity; build the game and launcher with warnings as errors.
2. Execute the new pure native guard checks and the unchanged throughput controller checks. These test parser decisions and real small-file hashing; their synthetic process observations do not establish actual native lifecycle behavior.
3. Import the saved project and verify the compiled DLL/PDB hashes.
4. Run the original turn/settle mode, stronger stop/ownership/physics mode, exact transition identity diagnostic and native shape metadata lifetime control sequentially. Preserve their original per-mode time/memory limits.
5. Verify compiled hashes even when the runner fails. Preserve raw logs, before/after inventories, guards, native receipts, semantic reports, pure-check evidence and actual launcher/capture/check exit codes.

The unchanged runtime is expected to fail the shape-reference balance control. A useful failing control requires zero collections in each measured interval, successful functional and alias controls, positive unexplained native reference deltas, and the actual semantic/native failure. Automatic GC, unexpected diagnostics or incomplete evidence do not establish the defect. The workflow must retain this expected failure instead of converting it to a successful run.

The transition diagnostic initially requires the redundant identity counterexample with bit-exact numerical output and independent changed-input controls. Its future exact-reuse mode is declared in the fixture; production optimization has not yet been applied.

## Verification status

Source reviews are complete for the fixtures and workflow. New launcher/fixture compilation and execution are pending the first hosted run. A passing semantic line cannot override native failure, input changes, leaks or incomplete cleanup. No new stability or performance improvement is claimed by this checkpoint.
