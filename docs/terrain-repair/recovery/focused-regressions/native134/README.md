# Recovered live-cave finalizer abort

The isolated four-file shape-metadata candidate at `deba1808b4559b6af25845025fb3376d9747049a` remains blocked. Run [46669899124](https://github.com/Hi62384/predator-isle/actions/runs/46669899124) passed all four focused controls and 11 of 12 integration modes; `live-procedural-cave` terminated with native exit 134.

## Exact recovered evidence

The read-only artifact inspector at `222ceea367b3527165c1196f5e31ef2bf08558df` verified the candidate ZIP's expected SHA256 before opening it. Run [46673521611](https://github.com/Hi62384/predator-isle/actions/runs/46673521611) recovered the complete 2,909-byte stderr, preserved alongside the receipt and compiled identity in this directory. Its SHA256 is `886cd8f8e15d442543530009738b2a603cdeb053c2fef5fa367dc1a485240f83`.

The failing stack is an unhandled `System.NullReferenceException` inside `ConcurrentDictionary.TryRemoveInternal`, reached from `Godot.DisposablesTracker.UnregisterDisposable`, `Godot.Collections.Array.Dispose`, and `Array.Finalize`. It identifies a collection finalizer, but neither the wrapper's creation site nor its contents.

PID 3315 ran from 14:44:45.021195Z to native completion 14:44:57.3493352Z on 2026-12-01 UTC. The strict launcher joined it and drained both pipes before comparing 1,362 guarded file hashes; the maps matched exactly. The game PE SHA256 was `6e2dde3b7ca32421e67432003a9816def7685b00a9afafd70a2834ee504354f3`, with MVID `5f086669-50a3-4674-a6cd-5b2db7b3c07a`. The input guard verifies source/configuration/compiled identity at the endpoints; it does not establish transient memory safety.

## Source review

The pinned Godot 4.6.1 source at `14d19694e0c88a3f9e82d899a0400f27a24c176e` maintains a static `ConcurrentDictionary` for non-GodotObject disposable wrappers. A missing entry would trigger Godot's explicit `ArgumentException("Disposable not registered.")`; that is a different exception from the captured failure.

Independent review of the four changed production files found no confirmed double disposal, shared disposer misuse, or escaped private Array view. The only newly explicit Array disposal is in the custom-predecessor fallback of `CaveSurfaceTransaction.commit`; normal live callers provide a typed `CaveSurfaceTransaction` or null and do not reach that fallback. Normal changes scope fresh Variant/Dictionary views while preserving public record Arrays, shared payload Arrays and shape/material/mesh owners.

Existing unscoped temporary Array wrappers can legitimately reach finalization. Their presence does not identify this failing instance or justify claiming an additional cleanup change fixes the crash. Loaded runtime version and GC configuration were not captured in-process, so similar upstream issue reports do not establish an applicable cause.

## Separate findings and pending work

The paired metadata-reference tests retain their result: baseline extra references reproduced with zero observed GC collections; candidate extra counts were all zero with functional and public-alias checks intact. The native 134 remains a separate unresolved acceptance blocker.

The evidence inspector compiled with zero warnings/errors and passed 35 self-checks. It inspected six existing ZIPs without executing game code or archived assemblies. The complete output artifact is 15501338901, 50,485,579 bytes, SHA256 `b445b3b4b00db4d6e8bc87afe756fc5ba11a8b7268e627024b93e5115382e884`. Console budgeting omitted 968 events, including later archive summaries; the original ZIPs and complete inspection JSON are retained in that artifact. The raw audit job log is preserved here, and the remaining summaries require a bounded follow-up read.

No finalizer suppression, forced collection, tracker mutation, native error exemption, performance-threshold change, or merge is justified by these observations.
