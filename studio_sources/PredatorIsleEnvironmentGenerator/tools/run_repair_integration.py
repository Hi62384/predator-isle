#!/usr/bin/env python3
"""Source-matched 0.9.6 integration checks. Invoke through run_guarded.py.

Passing these CPU checks never constitutes visual or native Windows acceptance.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "reports/tree_repair_096"


def fingerprint():
    files = [ROOT / "project.godot"]
    for directory in ("scripts", "definitions", "scenes", "assets"):
        files.extend(p for p in (ROOT / directory).rglob("*")
                     if p.is_file() and p.suffix in (".gd", ".json", ".tscn", ".png", ".obj", ".txt"))
    return {str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(files)}


def main():
    global OUT
    parser = argparse.ArgumentParser()
    parser.add_argument("--phase", choices=("focused", "catalog", "lifecycle"), default="focused")
    parser.add_argument("--godot", default="/usr/local/bin/godot")
    parser.add_argument("--output", default="reports/tree_repair_096", help="Receipt folder; use a fresh versioned folder for later repair passes")
    args = parser.parse_args()
    OUT = (ROOT / args.output).resolve()
    OUT.mkdir(parents=True, exist_ok=True)
    scripts = {
        "focused": ["TreeSpeciesPipelineTests.gd", "CuratedUIProfileTests.gd", "PropPresetMigrationTests.gd"],
        "catalog": ["CuratedActualUIExports.gd"],
        "lifecycle": ["test_ui_lifecycle.gd", "CacheSafetyTests.gd", "RuntimeDependencyTests.gd", "test_integration.gd"],
    }[args.phase]
    before = fingerprint()
    result = {"phase": args.phase, "started_utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
              "passed": False, "source_before": before, "steps": [],
              "scope": "Headless production integration, not visual or Windows acceptance."}
    receipt = OUT / ("postmerge_" + args.phase + "_suite.json")
    runtime = Path(tempfile.mkdtemp(prefix="prop096_" + args.phase + "_", dir="/tmp"))
    environment = os.environ.copy()
    for key in ("HOME", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME"):
        directory = runtime / key
        directory.mkdir()
        environment[key] = str(directory)
    result["isolated_runtime"] = str(runtime)
    commands = [(name, [args.godot, "--headless", "--path", str(ROOT), "--script", "res://tests/" + name])
                for name in scripts]
    if args.phase == "catalog":
        curated = json.loads((ROOT / "definitions/curated_catalog.json").read_text())
        definitions = {d["prop_id"]: d for d in json.loads((ROOT / "definitions/props.json").read_text())}
        representatives = {}
        for prop_id in curated["base_ids"]:
            representatives.setdefault(definitions[prop_id]["generator_family"], prop_id)
        plan = {"all_ids": list(dict.fromkeys(p for b in curated["base_ids"] for p in curated["variants"].get(b, [b]))),
                "all_lod_seed": 731, "qualities": [0, 1, 2], "representative_ids": list(representatives.values()),
                "representative_seeds": [24681, 785122, 963173], "representative_qualities": [0, 1, 2],
                "family_representatives": representatives, "oak_stage_seeds": [5,0,6],
                "targeted_seed_sets": {"plant_columnar_cactus": [1,2,11,12,14,16,17,25,27], "insect_anthills": [24681,963173]}, "scope": "Current retained grouped IDs only, not hidden legacy registry"}
        (OUT / "final_coverage_plan.json").write_text(json.dumps(plan, indent=2) + "\n")
        commands = []
        for quality in plan["qualities"]:
            label = "all_grouped_q" + str(quality)
            commands.append((label, [args.godot, "--headless", "--path", str(ROOT), "--script",
                                    "res://tests/CuratedActualUIExports.gd", "--", "--quality", str(quality),
                                    "--seed", str(plan["all_lod_seed"]), "--output", str(OUT / label)]))
        for quality in plan["representative_qualities"]:
            for seed in plan["representative_seeds"]:
                label = "families_q%d_s%d" % (quality, seed)
                commands.append((label, [args.godot, "--headless", "--path", str(ROOT), "--script",
                                        "res://tests/CuratedActualUIExports.gd", "--", "--quality", str(quality),
                                        "--seed", str(seed), "--ids", ",".join(plan["representative_ids"]),
                                        "--output", str(OUT / label)]))
        for quality in plan["qualities"]:
            for seed in plan["oak_stage_seeds"]:
                label = "oak_stage_q%d_s%d" % (quality, seed)
                commands.append((label, [args.godot, "--headless", "--path", str(ROOT), "--script",
                                        "res://tests/CuratedActualUIExports.gd", "--", "--quality", str(quality),
                                        "--seed", str(seed), "--ids", "tree_oak",
                                        "--output", str(OUT / label)]))
        for prop_id, seeds in plan["targeted_seed_sets"].items():
            for quality in plan["qualities"]:
                for seed in seeds:
                    label = "target_%s_q%d_s%d" % (prop_id, quality, seed)
                    commands.append((label, [args.godot, "--headless", "--path", str(ROOT), "--script",
                                            "res://tests/CuratedActualUIExports.gd", "--", "--quality", str(quality),
                                            "--seed", str(seed), "--ids", prop_id,
                                            "--output", str(OUT / label)]))
    if args.phase == "focused":
        commands.append(("actual_ui_foliage", [sys.executable, str(ROOT / "tests/test_tree_actual_ui_assets.py")]))
    for name, command in commands:
        log = OUT / ("postmerge_" + name.replace(".gd", "") + ".log")
        start = time.monotonic()
        with log.open("w") as handle:
            run = subprocess.run(command, cwd=ROOT, env=environment, stdout=handle, stderr=subprocess.STDOUT)
        output = log.read_text(errors="replace")
        passed = run.returncode == 0 and "SCRIPT ERROR:" not in output and "ERROR:" not in output
        result["steps"].append({"name": name, "exit_code": run.returncode, "passed": passed,
                                "elapsed_seconds": time.monotonic() - start, "log": str(log.relative_to(ROOT))})
        receipt.write_text(json.dumps(result, indent=2) + "\n")
        print(name, "PASS" if passed else "FAIL", flush=True)
        if not passed:
            break
    after = fingerprint()
    result["source_changed_during_run"] = sorted(k for k in before.keys() | after.keys() if before.get(k) != after.get(k))
    result["passed"] = (len(result["steps"]) == len(commands) and all(s["passed"] for s in result["steps"])
                        and not result["source_changed_during_run"])
    receipt.write_text(json.dumps(result, indent=2) + "\n")
    print("REPAIR_INTEGRATION", args.phase, result["passed"], flush=True)
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
