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

The route suite also passed 1,220 assertions. The final revision still requires the full 32+8 survey, startup bake and independent verification, and exact-checkpoint renderer/native CI before completion.

## Live visual evidence

The former three-ray capture gate could succeed with one resident cell and photograph temporary dark frontier seals. The capture now waits for the complete configured visible neighborhood, a current canonical bundle and plan, traversal collision, no nearby frontier seals, and three stable physics frames. It retains the existing 120-second deadline and records missing cells and readiness on failure. Each connector/gallery report is retained separately in CI artifacts.

A local software-rendered connector diagnostic for 2092322397 reached 33/33 visible cells, six cave collision ray hits and zero frontier seals inside 160m after 89.9s. The previous nearby flat black cutoff disappeared. This is a diagnostic using a recorded assembly MVID during concurrent development, not exact-checkpoint or physical-GPU performance certification; final CI captures remain required.
