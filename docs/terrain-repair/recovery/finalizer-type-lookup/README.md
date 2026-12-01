# Resolve the SOS method table before class inspection

The corrected controller addresses the exact failed lookup in [run 46704510477](https://github.com/Hi62384/predator-isle/actions/runs/46704510477), preserved at [a95d897b](https://github.com/Hi62384/predator-isle/commit/a95d897b162bbe6a49d964c413218bf95b4f1d4e). That run reached managed bootstrap, captured the expected synthetic exception and completed private cleanup, but did not prove full managed analysis or launch a game.

## Confirmed defect and correction

The captured SOS version resolves the requested type through `name2ee` and emits a **MethodTable**. The controller incorrectly expected an **EEClass** in that output. The pinned [Name2EE source](https://github.com/dotnet/diagnostics/blob/ad724c4b85e7ae775e42f393c6e95a7557a57954/src/Microsoft.Diagnostics.ExtensionCommands/Name2EECommand.cs) confirms the emitted schema; the corresponding [DumpMT and DumpClass implementation](https://github.com/dotnet/diagnostics/blob/ad724c4b85e7ae775e42f393c6e95a7557a57954/src/SOS/Strike/strike.cpp) establishes the explicit class lookup.

The controller now validates the exact assembly, type, module and method table, issues one bounded `dumpmt` query, requires its explicit EEClass for the same type/module, and verifies the subsequent `dumpclass` identity before reading the existing dictionary fields. It never reinterprets one pointer kind as another or searches the full heap.

Missing, malformed, zero, overflowing and duplicate results fail. Invalid duplicate rows also count as ambiguity. Twenty-five new pure controls cover the exact observed result and rejection cases. Constructed dumpmt/dumpclass examples follow the pinned output schema and are not presented as new captured addresses.

## Verification and execution boundary

The full Program and workflow deltas received independent source reviews. The synthetic root, bootstrap, capture/storage/native acceptance and process/environment sections remain unchanged. The workflow delta only updates the reviewed Program hash. All new Git blob readbacks match; compilation and execution of this correction are pending at commit creation.

The extra SOS query shares the existing 120-second running analysis budget, per-child limits and join/drain ownership. The same native memory/deadline, text and fixed dump-storage bounds remain in force. The existing sequence still runs at most one harmless bootstrap and one deliberate exception, then the exact candidate and baseline only when each prerequisite is completely clean.

The original five parser controls and eight storage-release controls remain. The previous pre-entry153 failures, failed lookup capability and live-game134 remain recorded. This change repairs the diagnostic lookup and does not explain or suppress the real game fault. Raw dumps and crash JSON remain private and are removed after completed ownership.

[Machine-readable evidence, source identities and proposal](../../../../.github/diagnostics/finalizer/proposal.json) accompanies the exact source change. Main and the repair PR head are untouched.
