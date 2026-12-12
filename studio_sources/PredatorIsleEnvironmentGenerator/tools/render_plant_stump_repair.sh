#!/usr/bin/env bash
# Run only under tools/run_guarded.py; this renders actual exported candidates.
set -euo pipefail
/usr/local/bin/godot --headless --path . --script res://tests/PlantStumpRepairTests.gd
/usr/local/bin/godot --headless --path . --script res://tests/PlantStumpRepairProbe.gd
python tools/prepare_plant_stump_views.py
for id in plant_prickly_pear_cactus plant_barrel_cactus plant_columnar_cactus tree_banana_plant root_vine_tree_stumps root_vine_broken_stumps; do
 /usr/bin/blender -b --python-exit-code 1 -P tools/render_tree_closeups.py -- reports/plant_stump_repair/${id}_input.json reports/plant_stump_repair/grounded_candidates/${id}
done
