# Actual game inspection: checkpoint 4

These are unchanged Godot viewport captures from three fixed ordinary world cases. Every case uses the same capture pair (06 normal, 07 neutral) after the third eight-metre flight leg. The full reports, flight coordinates, all 42 capture hashes, and executed assembly identity are in `data/cave_actual_live_inspection_checkpoint4.json` and the per-seed live-inspection reports.

The neutral shader uses actual mesh normals, backface culling, the production vertex projection, two fixed view-space lighting directions, and no texture or fog. Normal captures use the production material and lighting. Nothing was painted into these images.

These are failure/diagnostic evidence, not visual acceptance. The retained shelves and walls show repeated triangular teeth; the overall cave forms remain too strongly rounded and axial. Seed 1895931209's camera was selected in a surface-weathering volume. Exact follow-up sampling measured terrain height 438.414371m and vertical cover −2.019833m at its initial eye: this is a surface/open-air case. Its sky is genuine daylight, not by itself evidence of an underground hole. Its initial collision-readiness latency was 111.834 seconds in an uncontrolled software-rendered run.

The camera sweeps each completed 48 m with live physics rays and canonical-air checks. They do not prove walking accessibility, complete streaming coverage, hardware frame pacing or stable 60 FPS. The software renderer was Mesa llvmpipe. No hardware benchmark is claimed.
