#!/usr/bin/env python3
"""Prepare isolated QA-only six-tile gallery after source/lighting stabilization."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument("destination")
parser.add_argument("--note", required=True)
parser.add_argument("--tiles",type=int,choices=[4,6],default=6)
parser.add_argument("--no-comparison",action="store_true")
parser.add_argument("--comparison-only",action="store_true")
parser.add_argument("--closeup-last",action="store_true")
parser.add_argument("--review-ids", default="", help="Optional comma-separated focused QA IDs; never alters production catalog")
parser.add_argument("--calibrated-compatibility", action="store_true",
                    help="Candidate-only neutral preview light calibration approved for 3D review")
args = parser.parse_args()
destination = Path(args.destination).resolve()
subprocess.run([sys.executable, str(ROOT / "tools/snapshot_native_candidate.py"),
                str(destination), "--note", args.note], check=True)
qa = destination / "qa"
qa.mkdir()
for name in ("Gallery.gd", "Gallery.tscn"):
    shutil.copy2(ROOT / "tools/qa_native_gallery" / name, qa / name)
review_ids=[x for x in args.review_ids.split(",") if x]
if review_ids:
    script=qa / "Gallery.gd"
    script.write_text(script.read_text().replace("const REVIEW_IDS=[]","const REVIEW_IDS="+json.dumps(review_ids)))
script=qa / "Gallery.gd"
gallery_source=script.read_text().replace("const TILE_COUNT=6","const TILE_COUNT="+str(args.tiles)).replace("const COLUMN_COUNT=3","const COLUMN_COUNT="+str(2 if args.tiles==4 else 3))
if args.closeup_last:gallery_source=gallery_source.replace("const CLOSEUP_LAST=false","const CLOSEUP_LAST=true")
if args.comparison_only:gallery_source=gallery_source.replace("const COMPARISON_ONLY=false","const COMPARISON_ONLY=true")
if args.no_comparison:gallery_source=gallery_source.replace("const ADD_COMPARISON=true","const ADD_COMPARISON=false")
script.write_text(gallery_source)
config = destination / "project.godot"
text = config.read_text().replace('run/main_scene="res://scenes/Main.tscn"', 'run/main_scene="res://qa/Gallery.tscn"')
config.write_text(text)
manifest_path = destination / "QA_SNAPSHOT.json"
manifest = json.loads(manifest_path.read_text())
if args.calibrated_compatibility:
    viewer = destination / "scripts/ui/PropViewer.gd"
    source = viewer.read_text()
    edits = {
        'environment.ambient_light_color = Color("b8c9d2")': 'environment.ambient_light_color = Color.WHITE',
        'environment.ambient_light_energy = 0.52': 'environment.ambient_light_energy = 0.12',
        'key.light_color = Color("fff1dc")': 'key.light_color = Color.WHITE',
        'key.light_energy = 1.5': 'key.light_energy = 1.0',
    }
    for old, new in edits.items():
        assert source.count(old) == 1 or source.count(new) == 1, "Preview light source changed; reconcile: " + old
        source = source.replace(old, new)
    if "\tvar fill = DirectionalLight3D.new()" in source:
        begin = source.index("\tvar fill = DirectionalLight3D.new()")
        end = source.index("\tworld.add_child(fill)", begin) + len("\tworld.add_child(fill)\n")
        source = source[:begin] + source[end:]
    viewer.write_text(source)
    manifest["candidate_only_viewer_calibration"] = {
        "reason": "Root-approved swatch calibration pending full3D native review; production untouched",
        "key_color": "white", "key_energy": 1.0, "shadow_enabled": True,
        "ambient_color": "white", "ambient_energy": 0.12, "fill_light": "removed",
        "tonemap": "unchanged Filmic", "exported_pbr": "unchanged"}
curated=json.loads((destination / "definitions/curated_catalog.json").read_text())
retained={p for b in curated["base_ids"] for p in curated["variants"].get(b,[b])}
extra_candidates=json.loads(re.search(r"const EXTRA_IDS=(\[[^\n]+\])",(qa / "Gallery.gd").read_text()).group(1))
extras=[p for p in extra_candidates if p in retained and p not in curated["base_ids"]]
manifest["qa_gallery"] = {"focused_review_ids": review_ids,"maximum_live_viewports": args.tiles, "base_ids": len(curated["base_ids"]), "extra_variants": len(extras),
                          "seed": 785122, "quality": 1, "comparison_views": 0 if args.no_comparison else 6, "comparison_seeds": [5,0,6], "comparison_bounds_displayed": True, "condition_closeups": ["normal","moss","fungal"],
                          "renderer_environment": "Production PropViewer with separately recorded candidate-only lighting calibration if requested; redraw only on content/camera changes",
                          "runtime_geometry_path": "Production PropGenerator.generate + build_result, normalized default DNA",
                          "release_feature": False}
manifest["candidate_files_sha256"] = {str(p.relative_to(destination)): hashlib.sha256(p.read_bytes()).hexdigest()
                                      for p in destination.rglob("*") if p.is_file() and p.name != "QA_SNAPSHOT.json"}
manifest_path.write_text(json.dumps(manifest, indent=2) + "\n")
print("QA gallery prepared:", config)
