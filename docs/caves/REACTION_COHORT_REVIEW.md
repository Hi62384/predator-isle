# Frozen reaction-formation visual review

## Result

**This cohort does not establish the requested final morphology.** Ordinary caves
still show conspicuous rounded excavation lobes, blind oval pockets and tubular
interiors. Several also show sharp, regularly triangulated crease ribbons. There
is useful variation in the actual geometry, including asymmetric passages,
shelves, stacked openings and retained arches, but the remaining repeated forms
cannot be dismissed by showing a few better caves.

This is a historical review of the frozen reaction-formation build, not a verdict
on later unreviewed changes. Its assembly SHA-256 is
`d96b243278230e0691b1a5886cea455500e5af86d2905e776a00bbfb55e9584e`;
the erosion-plan source SHA-256 is
`0a6f501de5e7f6a34182dc9799b6255587a0dac66826949a7d74c6a561ed8bdc`.
The subsequent four-metre support, absolute-bed relaxation and short-breach
entrance changes are outside this image snapshot.

The complete case ledger, precise eyes, source-image hashes, source-manifest
hashes and individual observations are in
[cave_reaction_neutral_review.json](../../data/cave_reaction_neutral_review.json).

## Sample and inspection scope

The unchanged deterministic schedule contains 24 actual-world cases, followed by
eight synthetic cases. Every scheduled case is retained:

| Outcome | Actual world | Synthetic | Total |
| --- | ---: | ---: | ---: |
| Mesh image captured and inspected | 19 | 5 | 24 |
| Inactive geology | 4 | 2 | 6 |
| Active geology, recorded camera search found no qualifying air eye | 1 | 1 | 2 |
| Scheduled | 24 | 8 | 32 |

All four cardinal views were inspected for each captured case. The ceiling,
floor and both hydraulic-axis views were additionally inspected for world cases
1, 11 and 21: 108 view directions in total. No inactive case or rejected camera
was replaced with a more favorable cave.

The source images render the actual smoothed production two-metre mesh, with
perspective depth buffering and neutral diagnostic lighting. Each local export
contains at most 64 chunks. These are offline mesh renders, **not in-game
screenshots or flythroughs**.

The camera is checked against canonical air clearance. It is not necessarily at
a supported walking height. Several cardinal panels consequently look mostly
at nearby walls; these panels remain in the review and do not establish a
sealed chamber or an inaccessible network. Pale blue is the bounded export's
background, so it is not evidence of an in-game terrain hole.

The offline renderer uses flat, two-sided diagnostic illumination. A visible
triangular crease is a valid visual concern, but this image alone does not prove
a crack, flipped face, physical spike height or a failure of the interpolated
normal material in the live game. Live culling, lighting, collision and streaming
require their separate checks.

## Representative observations

The table includes ordinary failures and a case with useful retained geometry.
The other cases and their observations are preserved in the complete ledger.

| Fixed case | Seed; region | Eye in metres | Observed geometry and remaining concern |
| --- | --- | --- | --- |
| World 1 | 1895931209; (-7, 5) | (-9259.61, -842.61, 8252.94) | Structural views show a steep rounded shaft, a bowl-like cap and a sharply creased join. Cardinal views mostly face close walls. |
| [World 2](evidence/reaction-review/world-interior-002-seed-112501078-region-8-1-depth-interior.png) | 112501078; (8, 1) | (12595.16, -82.86, 1506.95) | Repeated rounded blind pockets and overlapping lobes remain prominent across multiple directions. Widths and directions vary, but the individual rounded excavation shapes remain visible. |
| [World 11](evidence/reaction-review/world-interior-011-seed-40617695-region--6-8-depth-structural.png) | 40617695; (-6, 8) | (-8451.94, -369.23, 12935.24) | Both hydraulic-axis directions end visually in broad oval caps. This is a clear capsule-like interior, rather than evidence that the remaining morphology problem occurs only in rare caves. |
| World 14 | 289251511; (-7, -1) | (-9886.33, -758.15, -1459.34) | The north view shows a long rounded conduit with nested oval forms; south exposes a wider arch. The cross section changes, but the tubular appearance remains. |
| [World 17](evidence/reaction-review/world-interior-017-seed-1796533649-region-1--2-depth-interior.png) | 1796533649; (1, -2) | (1573.57, -751.59, -2289.14) | Stacked openings and retained arches/overhangs provide real useful variation. Larger forms remain rounded, and export clipping limits conclusions about their continuation. |
| [World 18](evidence/reaction-review/world-interior-018-seed-1795857699-region--6--5-depth-interior.png) | 1795857699; (-6, -5) | (-8462.20, -781.04, -7051.40) | A long sawtooth-like triangular crease is conspicuous in the south view. The exact depth renderer preserves it, so it is not a painter-order artifact. Its geometric and shading causes still need to be distinguished. |
| [World 21](evidence/reaction-review/world-interior-021-seed-888801679-region-5-7-depth-interior.png) | 888801679; (5, 7) | (8964.45, -637.88, 11135.29) | The hydraulic-axis views show a relatively uniform rounded rectangular conduit. Repeating triangular creases run along the wall/floor and wall/ceiling transitions. |
| World 23 | 1963339730; (-1, -3) | (-1445.81, -917.27, -3078.93) | Broad curved passages have varying walls and floors, but retain a smooth tube-like overall cross section. |
| [Synthetic 31](evidence/reaction-review/synthetic-interior-031-seed-1684811667-region--8--7-depth-interior.png) | 1684811667; (-8, -7) | (-12207.96, 26.35, -10349.77) | Several strongly rounded blind pockets occur at different elevations, separated by sharp thin ridges. Local asymmetry does not remove the repeated-lobe appearance. |

Other useful variation appears in world 3's shelves and overhangs, world 10's
uneven low gallery, world 13's elevated opening and world 19's broad asymmetric
fork. Those observations do not establish whole-network loops, navigable
bridges, safe drops or mandatory route clearance. Such claims must come from
the generated collision and connectivity checks.

## Missing cases remain visible in the result

Inactive world indices are 4, 5, 15 and 22; inactive synthetic indices are 26 and
30. World 20 (seed 861447601, region (1, -3)) and synthetic 25 (seed 1996926430,
region (5, -1)) have active geology but no qualifying air eye in the recorded
deterministic camera search. They have no substitute image and are not counted
as visually verified caves.

## Relation to the quantitative checks

The four-case reaction preview separately passed its implemented correctness
assertions, but none of its nine narrow-passage trace attempts reached the
48-metre observation length required for the corridor-repetition statistic.
Repetition is therefore **unavailable** for that preview, not zero. The unchanged
four-case baseline has five qualifying traces out of twelve attempts. That
coverage distinction must remain visible; a missing statistic cannot be used
to claim that repetitive geometry is solved. The short preview is not the
required final 48-case comparison.

The frozen 40-case traversal repair reports answer a different question:
four-metre support and the absolute-bed relaxation clamp removed the reproduced
collision defects without changing the fixed inputs or tolerances. Those
reports do not turn the visual concerns in this document into passes. They
also retain the older long entrances and do not verify the later short-breach
entrance generator.

## Work this evidence still requires

The material-axis and world-bedding investigation should be evaluated on the
same ordinary cases, with previous images retained. Rounded end shapes and
repeated narrow conduits need to be judged from actual meshes and comparable
quantitative distributions, not labels or primitive counts. The repeated crease
ribbons need a targeted comparison of canonical field gradients, controller
changes, extracted triangle positions and the live interpolated material before
choosing a geometry or shading correction.

After the runtime changes stabilize, repeat the complete fixed geometry survey,
current production route/collision checks, live neutral and normal-material
inspection, entrance flight and performance checks. This review does not waive
any of those acceptance conditions.
