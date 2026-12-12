#!/usr/bin/env python3
"""The optimized raw-OBJ parser must have identical source bytes inside a PCK."""
import hashlib
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
source = (ROOT / "scripts/geometry/BotanicalGeometry.gd").read_text()
block = source.split("static func compact_foliage", 1)[1].split("var templates:", 1)[0]
expected = dict(re.findall(r'"([a-z0-9_]+)"\s*:\s*"([a-f0-9]{64})"', block))
errors = []
if not expected:
    errors.append("Raw parser whitelist not found; update test for the implementation")
for name, digest in expected.items():
    original = ROOT / "assets/hybrid_components" / (name + ".obj")
    companion = original.with_name(original.name + ".txt")
    if not original.is_file() or not companion.is_file():
        errors.append(name + ": source/packed companion missing")
    elif original.read_bytes() != companion.read_bytes():
        errors.append(name + ": source/packed parser bytes differ")
    elif hashlib.sha256(original.read_bytes()).hexdigest() != digest:
        errors.append(name + ": parser whitelist hash does not match authored component")
report = {"passed": not errors, "optimized_component_count": len(expected), "errors": errors,
          "scope": "Raw parser dependency contract. Actual embedded PCK generation parity still required."}
(ROOT / "reports/tree_repair_096/packed_component_source_contract.json").write_text(json.dumps(report, indent=2) + "\n")
print(json.dumps(report, indent=2))
raise SystemExit(bool(errors))
