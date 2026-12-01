# Rendered process-memory observation: original bound still fails

[Run 46710729308](https://github.com/Hi62384/predator-isle/actions/runs/46710729308), job 142869146501, at [93da1a4a](https://github.com/Hi62384/predator-isle/commit/93da1a4aa1b415e158d9d8ee6e706e375a7ec295) completed with **failure**. The original rendered route was invoked once. It did not reach movement or produce a final semantic report.

Both builds were clean. All **91 original native-guard controls** and **32 new pure procfs-parser controls** passed. All 1,365 before/after guarded inputs matched, the native process was joined and its pipes drained, and the runtime error count was zero. None of those results overrides the failed native memory bound.

## Observed process accounting

The same original 500 ms sampling loop retained all **35 samples**. All six selected procfs fields were valid on every sample. Reading, parsing and process-exit checks took **5.0016 ms total**, excluding record serialization and final receipt flushing. The observer adds overhead; this is not an uninstrumented performance comparison.

| Final retained observation | Bytes |
| --- | ---: |
| Original Process.PrivateMemorySize64 sample | 2,165,231,616 |
| Separate procfs VmData | 2,165,092,352 |
| VmRSS | 1,642,909,696 |
| RssAnon | 1,413,619,712 |
| RssFile | 197,242,880 |
| RssShmem | 32,047,104 |
| VmSize | 283,875,434,496 |

Native PID3466 crossed the unchanged 2,048 MiB limit at sample35, about **17,551.3 ms** after the sample clock began. The owned launcher terminated it and recorded native exit137. The original 300-second deadline remained unchanged. This establishes a guard-triggered failure; it does not establish physical-memory exhaustion.

Resident bytes also rose during the observation. The table contains sequential, approximate accounting values with different scopes. Do not subtract these categories, CLR counters or renderer counters into an exact allocator breakdown.

## Correction to the earlier memory interpretation

The activation manifest and original receipt described the reviewed Linux .NET mapping as VmData alone. That was an incomplete reading of one source layer.

The observed collector is **.NET8.0.34**, with a loaded/disk-matching System.Diagnostics.Process MVID of `37fc637b-171d-45c8-a19e-e1c47c5fa3eb` and SHA-256 `b0d8e4141b30a566fd44cd36fef0f09979a8634e203c3690606c4798424b73c5`. [ProcessManager.Linux.cs](https://github.com/dotnet/runtime/blob/b455eab3a099cbec2bbd8e5b1b4703177c325284/src/libraries/System.Diagnostics.Process/src/System/Diagnostics/ProcessManager.Linux.cs) reads ParsedStatus.VmData, but the underlying [procfs status parser](https://github.com/dotnet/runtime/blob/b455eab3a099cbec2bbd8e5b1b4703177c325284/src/libraries/Common/src/Interop/Linux/procfs/Interop.ProcFsStat.TryReadStatusFile.cs) **adds OS VmData and VmStk into that parsed field**, then converts the sum to bytes.

The enforced measurement therefore represents virtual data and stack accounting in this implementation. It is not a resident-private/PSS/USS measurement. This diagnostic selected six fields and did not retain VmStk. Differences between the two sequential reads cannot establish its exact observed contribution.

The exact upstream parser is preserved as `dotnet8-procfs-status.cs.txt`, Git blob `7663b4ab15d394b1923368250ddce47224fae1a3`, with its license header intact. This correction changes interpretation only. Original receipts, numeric samples, bounds and failure outcomes remain untouched. The collector identity also does not identify Godot's loaded runtime.

## Capped draw observations

| Signal | Engine usec | Managed total bytes | Tracked texture/render-buffer bytes |
| --- | ---: | ---: | ---: |
| First pre-draw | 5,940,167 | 35,718,184 | 482,116,093 |
| First post-draw | 7,574,991 | 20,596,160 | 492,879,013 |
| Second pre-draw | 7,634,750 | 22,517,992 | 442,809,269 |
| Second post-draw | 7,739,043 | 22,517,992 | 442,809,269 |

The first observed draw pair took about1.635seconds and the second104.3ms. Both completed. The four-marker limit was unchanged; silence after that limit is not evidence of a render stall. These draw counters precede the final process sample, so they do not explain its later allocations. The texture-counter reduction is consistent with resource retirement but does not identify a particular RID.

The one detailed startup snapshot reported300 requested patches, no committed or active patches, and three completed numerical jobs not yet collected/admitted. It remains an early snapshot, not a final settlement result.

## Preserved evidence and limits

The exact 33,059-byte strict receipt was independently verified against its original SHA-256 `9726fef21b9f5dd0387b42780f0f8384111d6e41c5f8000b4f34533669199273`. All35 samples and collector identities are in that receipt. The complete raw job log, selected observer events and artifact identity are preserved alongside it.

This result does not clear the original uncapped rendered motion failure, establish compiler/driver ownership, resolve native134/139, or justify changing limits. A separately reviewed source audit has identified a redundant startup cliff-normal upload; that finding needs its own output/fallback regression before any production change is accepted.
