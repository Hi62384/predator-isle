# Harmless finalizer bootstrap: pre-entry failure

The diagnostic controller at `92d062d5608078d94e4e128c3a26ede6daaab869` built with zero warnings and errors; all five parser controls passed. Its single harmless bootstrap child exited 153 before writing a managed-runtime receipt. The controller then stopped before the deliberate exception, game builds, or any Godot launch.

[Workflow run](https://github.com/Hi62384/predator-isle/actions/runs/46694717502)

## Exact observations

PID 3616 joined and both pipes drained. No time or sampled-memory limit was hit; sampled private memory peaked at 18,214,912 bytes. Both stdout and stderr were zero bytes. The recorded command was `/usr/bin/prlimit --core=0 --fsize=268435456 -- /usr/share/dotnet/dotnet <FinalizerDiagnostic.dll> bootstrap <bootstrap-runtime.json>`, with both placeholder paths expanded in the preserved launch receipt. The working directory was the private control directory.

The parent controller reported actual framework .NET 8.0.34 and runtime 8.0.34. That observes the parent, not the failed child's loaded runtime. No child managed identity was produced. Exit 153 is ambiguous without additional evidence: a truncated host status and signal-based termination cannot be distinguished by this receipt alone.

The private dump inventory was empty and complete after the child joined and output drained. Private cleanup succeeded. This differs from the first control's unrecorded inventory; no absence is inferred from that earlier run.

## Preserved evidence

`result.json` includes every emitted evidence record, its original text, byte count, SHA-256, and independent digest verification. `job-142811425836.log` is the complete downloaded job log. Artifact 15514675658 is 13,687 bytes with SHA-256 `2530a8787a6b979ea7fe59e09dfe21bf273f8d90f765028a6e007f636ce2a2b5`.

No real game fault was reproduced or fixed by this failed capability control. The launch path must be understood before another capture is selected; native outcomes, existing bounds, game code, and runtime configuration remain unchanged.
