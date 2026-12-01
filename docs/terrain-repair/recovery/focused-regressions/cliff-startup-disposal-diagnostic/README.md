# Cliff cleanup and actual saved-holder lifetime observation

[Run 46747962651](https://github.com/Hi62384/predator-isle/actions/runs/46747962651) on `5aef774a89fefd29e2b2d33e6c744e3bb4973556` remains a **failed baseline**. All five builds were clean; 43 UID, 55 adjudicator, 91 native-guard and 74 capture controls passed. Both imports produced 83 permitted sidecars; all 166 original contents were decoded and hash-verified. Final source, compiled-file and UID guards passed.

## Actual native result

Only baseline PID 3984 ran. It exited 1, joined and drained, retained all 1,364 guarded inputs, and peaked at 1,586,094,080 sampled private bytes under the unchanged 180-second / 2 GiB limits. The only native runtime diagnostic was the original borrowed-texture reference equality assertion, represented by two scanned lines. Candidate and lifetime processes did not run. This is not the narrowly expected optimization rejection.

The complete 105,655-byte false semantic records 333 checks including the failed assertion, all eight cases, thirteen native image-layer comparisons and six canonical hashes. Body and owner cleanup completed. All six textures, saved layers and root remain valid, but counts still fell from 3 to 2.

## Measured cleanup boundaries

All 92 callbacks were retained with zero omissions or observation errors. The compact encoded row string is actually 5,834 bytes under its unchanged 65,536-byte cap. Scoped scans did not change native counts. All cleanup GC counters remained 7/7/7.

Only four private-container disposals changed counts: ordinal 8 released one reference to all six textures; ordinals 16 and 23 each released one to the first texture; ordinal 28 released one to all six. Together they exactly account for 6/4/4/4/4/4 → 2/2/2/2/2/2. No drop occurred during the real _ExitTree, Terrain.Free or generated-resource disposal. Multiple container views can share one payload; direct occurrences are not unique-native-owner counts. This trace does not identify the owner of the initial third saved reference.

## Independent actual holder probe

The actual private `TerrainSavedConfigurationOwner.HeldGraph` was constructed on one new fixture-owned native-leaf Resource. Native counts measured **1 before, 3 after retention, and 2 after holder disposal**, with GC counters 1/1/1 at every boundary. Its root, managed list and ID set cleared; the Resource remained valid. The probe queried no disposed native Array, mutated no saved/global graph and forced no collection.

This directly observes one residual reference after holder disposal. Source review points to owning temporaries in its retain/traversal path; a minimal correction still requires differential proof. The observation does not justify weakening saved-reference equality or claiming the historical native 134/139 failures fixed.

## Evidence and next gate

`semantic.json`, `engine.log` and `job.log` are complete original bytes. The raw job is 1,740,146 bytes, SHA256 `bebc4f9c87f3ebe30231113c1661884b7e8aca0fd032a6559c4745d3e2787b72`. `selected-evidence.json` retains all 36 relay records: 24 complete SHA256-verified payloads and 12 explicit missing later-stage selections. `result.json` records 27 root consistency checks, native/source/PE identities, original artifact identity, exact observations and limitations. Vulkan capability passed with empty stderr; all 16 retained post-install ICD contents were verified.

Keep this baseline failed. Validate the owner correction separately, then rerun the original cliff optimization protocol only against a justified common owner baseline. Rendered motion and whole-workload acceptance remain open.
