# Coastal dry closure and native survey follow-up

At bb835c1 the full C# build passed, but focused seed 39636828 / region (-4,8) rejected 646 flexible landing attempts, in addition to earlier failures. The measured dry clearance reached 40.23m. The failure did not establish which terrain path is feasible. A separate network-quality process exceeded its 360s deadline at 630MiB. Startup bake also logged a transient Godot HasMethod GCHandle error in the typed cross-region route callback.

The last recovery cohort now plans a dry open state followed by an irreversible buried state. Closure is selected using reachable floor intervals at actual terrain stations, with the existing grade, room, water and support constraints and a two-metre closed-roof margin. The final compiler-based exposure and dry checks still run; the open approach is bounded. Earlier recovery cohorts retain their paths. The fixed world cases and geometry assertions remain mandatory. Added synthetic saddle and flooded-mouth regressions. Typed known C# height callbacks bypass unnecessary native HasMethod reflection, while custom callbacks retain validity checks.

The owned network-quality command runs its 32 synthetic and 8 actual-world cases in two processes, each with the existing 360s and 2GiB bounds. Both cohorts are required, with original aggregate geological-volume, bed, and multiple-world-route checks retained. The direct combined and focused modes remain available. CI gives each cohort its own seven-minute step; two six-minute process allowances no longer share one seven-minute step.

Independent interval simulation (Python translation, no Godot run): the new synthetic coastal saddle is reachable with a bounded natural closure and the configured .14 grade, whereas the forced early roof ramp cannot fit. Of 600 varied synthetic height/clearance profiles, direct smooth witness backtracking found 447 feasible routes with zero dry, grade, terminal-flatness or closed-roof violations in the translated checks. The previous independent fixed-endpoint reconstruction lost 27 of 453 selected endpoints to numerical/interval reconstruction failures. The production change keeps the actual reachable witness, includes a simpler predecessor fallback, and validates every floor against its original envelope. A separate harness compiling the actual C# interval helper also accepted 10,000 constructed-feasible cases without a measured constraint violation. Neither mathematical harness substitutes for the Godot checks below.

## Actual coastal failure and hillside recovery

The original fixed-world regression still failed on the integrated `8bbe630` checkpoint. Capturing all 988 failed natural-closure requests showed that accepted mouth candidates lay on coastal flats only 8.86–9.34m above water. Of these candidates, 789 could not reach a valid terminal landing and 199 could not close under rock within the unchanged 303.75m open-access cap. The best highland target was reached only after roughly 270m of flat coast. This was an entrance-placement failure; the interval solver correctly rejected those paths.

The final recovery now starts from possible buried landings and looks outward for nearby dry lips. It is bounded by a deterministic 24-by-24 grid, sixteen ranked landings, sixteen headings and six distances. Earlier cohorts remain first, so previously admitted layouts keep their geometry. Every new candidate goes through the same lip, water, grade, roof, depth, support and compiled exposure checks, and must connect to a real interior reach before admission. There are no seed-specific exceptions.

The failed world now admits a 160m approach which becomes buried after approximately 62.22m, followed by connected interior passages. It required three additional natural-closure attempts and produced nineteen nodes and eighteen edges. The layout identity is now `cave-layout-49-hillside-dry-access`, invalidating older startup assets.

## Verification checkpoint

The unchanged focused Godot suite passed 324,173 assertions with zero failures, clean native exit, 110.6s elapsed and 389.8MiB sampled private memory. This tested the cleaned hillside recovery before the identity-only revision bump, with assembly SHA-256 `36024d056b7f4c110a7a2592d71f54fc5fb72614d77917ab91c030b8306a243d`.

| Fixed case | Routes | Extracted chunks | Floor rays | Head/shoulder rays | Failed facets |
| --- | ---: | ---: | ---: | ---: | ---: |
| Synthetic 2092322397, region (7,-3) | 9 | 10 | 315 | 315 | 0 |
| Actual world 1747082241, region (-5,6) | 23 | 166 | 13,155 | 13,155 | 0 |
| Actual world 39636828, region (-4,8) | 18 | 138 | 10,290 | 10,290 | 0 |

The route suite also passed 1,220 assertions. The final revision 49 assembly subsequently passed the complete 32-case synthetic cohort (1,333,665 assertions) and eight-case actual-world cohort (236,286 assertions), within the unchanged 360-second/2GiB process bounds. Their sampled private peaks were 381.8MiB and 551.9MiB. It also passed cave authority (3,664 assertions), actual procedural entrance traversal (9,484), deep-start traversal (9,500), and streaming repair (201,162). All owned processes exited cleanly.

All nine startup regions were rebuilt and independently verified with 490 checks. The twenty published cache resources total approximately 20.45MiB; the largest is 3.43MiB. The verifier compares the canonical graph bytes, signatures, mesh payloads and collision sources. Per-mode results and asset SHA-256/Git hashes are recorded in [HILLSIDE_RECOVERY_VALIDATION.json](HILLSIDE_RECOVERY_VALIDATION.json). These results apply to assembly SHA-256 `c8a893346e066515617ab9da1d35ecabfff774e45fb1772ca1d00e9b58fa8c1b`, built from the runtime sources in `998a850`.

## Live visual evidence

The former three-ray capture gate could succeed with one resident cell and photograph temporary dark frontier seals. The capture now waits for the complete configured visible neighborhood, a current canonical bundle and plan, traversal collision, no nearby frontier seals, and three stable physics frames. It retains the existing 120-second deadline and records missing cells and readiness on failure. Each connector/gallery report is retained separately in CI artifacts.

A local software-rendered connector diagnostic for 2092322397 reached 33/33 visible cells, six cave collision ray hits and zero frontier seals inside 160m after 89.9s. The previous nearby flat black cutoff disappeared. This is a diagnostic using a recorded assembly MVID during concurrent development, not exact-checkpoint or physical-GPU performance certification; final CI captures remain required.

The final revision 49 gallery capture used the matching assembly hash recorded above and passed 1,638 checks. It reached 35/35 visible cells, six collision ray hits and no nearby frontier seals after 47.1s. Both the previous black cutoff and bright floor gap disappeared in the loaded game and neutral-material views. The software-rendered process used a sampled private peak of 1,755.1MiB within the established 5,120MiB renderer allowance and shut down cleanly. These are visual and runtime checks; hardware frame rate and the wider GitHub platform matrix remain separate verification.
