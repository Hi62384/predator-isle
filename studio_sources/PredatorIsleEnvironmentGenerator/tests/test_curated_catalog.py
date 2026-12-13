#!/usr/bin/env python3
"""Curated IDs and installed source inputs, not visual/model quality acceptance."""
import collections
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
load = lambda name: json.loads((ROOT / name).read_text())
catalog = load("definitions/curated_catalog.json")
definitions = {row["prop_id"]: row for row in load("definitions/props.json")}
components = load("assets/hybrid_components/components.json")
errors = []
bases = catalog["base_ids"]
visible = []
if len(bases) != len(set(bases)):
    errors.append("Duplicate base IDs")
for base in bases:
    group = catalog["variants"].get(base, [])
    if not group or group[0] != base:
        errors.append("Group must start with base: " + base)
    for prop_id in group:
        visible.append(prop_id)
        if prop_id not in definitions:
            errors.append("Unknown grouped ID: " + prop_id)
            continue
        definition = definitions[prop_id]
        if definition.get("premade_asset_path"):
            errors.append("External premade model in curated group: " + prop_id)
        if prop_id in catalog.get("retired_from_default", {}):
            errors.append("Retired ID in curated group: " + prop_id)
        for component in definition.get("required_components", []):
            asset = components.get(component, "")
            if not asset or not (ROOT / asset.removeprefix("res://")).is_file():
                errors.append("Missing required component: " + prop_id + "/" + component)
if len(visible) != len(set(visible)):
    errors.append("Grouped IDs occur in multiple groups")
for biome in load("definitions/biomes.json"):
    if not any(biome["biome_id"] in definitions[prop_id]["biome_tags"] for prop_id in bases):
        errors.append("Empty curated biome: " + biome["biome_id"])
report = {"passed": not errors, "base_count": len(bases), "grouped_ids": len(visible),
          "families": dict(collections.Counter(definitions[p]["generator_family"] for p in bases)),
          "errors": errors, "scope": __doc__}
(ROOT / "reports/tree_repair_096/curation_data096.json").write_text(json.dumps(report, indent=2) + "\n")
print(json.dumps(report, indent=2))
raise SystemExit(bool(errors))
