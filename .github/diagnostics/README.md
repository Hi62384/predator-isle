# Isolated native runtime diagnostics

This controller runs only on pushes to `dev/terrain-native-diagnostics`. It does not alter ordinary acceptance gates or the `main` branch. Both targets use the exact recorded application revisions; diagnostic helpers are separate from production implementation.

## Windows canonical layouts

One Godot 4.6.1 .NET runtime builds original `e6cee6926a680ca4d77893204673d366150698a2` and checkpoint `02a05351d30a07bbcb7a902ec0674329dc23cffe` with the identical test-only C# probe. Four complete Variant payloads are retained. Candidate acceptance requires exact bytes against independently generated original Windows payloads, a clean native exit, no engine errors, unchanged inputs, and matching runtime/assembly identities. No existing golden hash is changed.

The original Linux production golden differs from checkpoint10 Windows at the first region; platform behavior remains a hypothesis until independently compared. A standalone probe that differs from the failed full-suite hash requires further fixture-state investigation.

## Linux native capture

The exact checkpoint10 target runs the original flight arguments once under GDB. Turn runs once only after a complete clean flight capture. Terminal inferior status is recorded separately from debugger status; a handled CLR signal is not treated as a fatal termination. Eight signal snapshots,48 frames per thread,32MiB text,300seconds per mode and2GiB sampled owned-process-tree private memory bound the capture. No core or heap dump is collected. Reports are restored after archiving every outcome.

Existing CI flight/turn produced passing semantic results and completed shutdown stages before exit139. A separate local build29 surface traversal exited139 before a semantic result or shutdown markers. These are distinct observed boundaries; this controller does not assume a common cause or replace the original failure evidence.

## Controller verification

The C# probe API typechecked against both preserved original and checkpoint10 assemblies with their exact internal identity-helper source, with zero warnings/errors. This did not run Godot or source generation. Python AST, merged YAML, Linux shell syntax, fixed target/source identities, and new-file deployment were checked locally. PowerShell and GDB execution remain for the isolated runners.

Diagnostics are not performance acceptance, editor F5 verification, or authorization to merge. Preserve failed outcomes and investigate their evidence before changing production behavior or expected output.
