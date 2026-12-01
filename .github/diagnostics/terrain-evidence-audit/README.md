# Preserved terrain evidence inspector

This standalone .NET 8 program reads existing GitHub Actions artifacts. It does not build the game, run Godot, execute an archived binary, change a test threshold, or rerun a benchmark.

The workflow triggers only pushes to `dev/terrain-regression-validation` that change its dedicated workflow or this directory. Those paths are outside the focused regression workflow's heavy-job filter, the game's two explicit C# compile globs, and the existing launcher project directory. It needs only `contents: read` and `actions: read`.

## Evidence and outcomes

The manifest pins six artifact IDs and complete ZIP SHA256 values, including the unchanged-runtime shape baseline and the candidate with recorded live-cave native134. The candidate is inspected first; no failure is relabeled. The HTTP client sends the token only to the first GitHub API request and never to a redirect. Redirect destinations and token values are not printed. The exact ZIP digest is verified before any archive entry is opened. Complete original ZIPs are preserved, including a partially downloaded file if a transfer fails.

ZIP member paths, duplicate names, file types and expansion bounds are checked. Every extracted regular member receives a size and SHA256 inventory entry. The files are only read as data; preserved PE files are inspected through System.Reflection.Metadata, never loaded as executable assemblies.

Complete nonempty stderr files up to128KiB are emitted before routine summaries, and all diagnostic log matches retain up to40 preceding and40 following lines. The inspector emits bounded raw receipt records, semantic metadata, full shape/transition/stop-settlement observations when within the explicit console bound, input-map comparison summaries, and native stdout/stderr/engine-log diagnostic lines with context. Full originals and reports remain in the uploaded artifact if a console bound is reached. Every omission is explicit.

Before/after guards compare the recorded file maps plus engine, launcher, override-presence and compiled-source-count metadata. The capture timestamps are expected to differ and are not treated as immutable input identity. Capture errors, malformed inventories, changed entries, nonzero exits, failed semantic/guard flags and native error/leak diagnostics remain failed or incomplete evidence. There is no certificate-store ERROR exemption in this inspection.

Pure guard and lightweight .NET-child counterexamples in the focused artifact are identified by their explicit saved suite scope and `test_process` field. Their original failure values are retained as synthetic observations. This classification does not apply to the actual Godot shape baseline: its native exit1, failed semantic flag and measured reference deltas remain failed evidence. A failed synthetic suite's own top-level receipt is also retained as a failure.

The inspector exits1 for observed failed evidence, exits2 for an otherwise incomplete inspection/evidence set, or exits0 when this inspection found neither. These codes describe the inspection, not new whole-game/native/performance acceptance. The report always sets `native_acceptance_established=false`: endpoint maps do not prove transient immutability, missing art/imported assets are not invented, and absent PE/receipt/completion evidence is explicit. Counts of receipt rows are occurrences, not deduplicated process counts.

## Source and validation status

This proposal is source-only and uncompiled until the parent publishes the isolated workflow. Its self-test covers real tiny ZIP extraction, refusing ZIP reads before digest verification, unsafe and duplicate archive paths, digest mismatch, changed/missing input guards, null actual exits, duplicate JSON keys, leak/error signatures, and retention of native1. It performs no network or Godot work.

Official action pins were resolved from the actions repositories: checkout `11d5960a326750d5838078e36cf38b85af677262`, setup-dotnet `67a3573c9a986a3f9c594539f4ab511d57bb3ce9`, upload-artifact `ea165f8d65b6e75b540449e92b4886f43607fa02`. SDK8.0.428 is pinned to the exact version reported by both completed checkpoint13 Linux jobs. There are no NuGet package dependencies; the inspector's own NuGet.Config clears package sources.
