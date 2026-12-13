#!/usr/bin/env python3
"""Build an embedded Windows package; exercise that package with matching Linux Godot.

Run this entire script through run_guarded.py after all source owners freeze.
This is not Windows-native or graphical UI verification.
"""
from pathlib import Path
import argparse, hashlib, json, os, re, struct, subprocess, tempfile, time

ROOT = Path(__file__).resolve().parents[1]
REPORTS = ROOT / "reports"

def source_hashes():
    result = {}
    for dirname in ["scripts", "assets", "definitions", "scenes"]:
        for path in sorted((ROOT / dirname).rglob("*")):
            if path.is_file() and "__pycache__" not in path.parts:
                result[str(path.relative_to(ROOT))] = hashlib.sha256(path.read_bytes()).hexdigest()
    for name in ["project.godot", "export_presets.cfg"]:
        result[name] = hashlib.sha256((ROOT / name).read_bytes()).hexdigest()
    return result

def run(command, log, *, cwd=ROOT, env=None):
    with log.open("w") as handle:
        completed = subprocess.run(command, cwd=cwd, env=env, stdout=handle, stderr=subprocess.STDOUT)
    output = log.read_text(errors="replace")
    if completed.returncode or "SCRIPT ERROR:" in output or "ERROR:" in output:
        raise RuntimeError(f"Release check failed ({completed.returncode}); inspect {log}")

def embedded_images(glb_path):
    raw = glb_path.read_bytes()
    magic, version, length = struct.unpack_from("<4sII", raw)
    assert magic == b"glTF" and version == 2 and length == len(raw)
    size, kind = struct.unpack_from("<II", raw, 12)
    assert kind == 0x4E4F534A
    document = json.loads(raw[20:20+size])
    images = document.get("images", [])
    assert images and all("bufferView" in item for item in images), "All GLB PBR images must be embedded"
    return {"embedded_images": len(images), "alpha_mask_materials": sum(m.get("alphaMode") == "MASK" for m in document.get("materials", [])), "bytes": len(raw)}

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--godot", default="/usr/local/bin/godot")
    parser.add_argument("--expect-version", required=True)
    args = parser.parse_args()
    version = re.search(r'GENERATOR_VERSION = "([^"]+)"', (ROOT / "scripts/core/PropDNA.gd").read_text()).group(1)
    assert version == args.expect_version, (version, args.expect_version)
    run([args.godot, "--headless", "--path", str(ROOT), "--editor", "--import", "--quit"], REPORTS / "release_import.log")
    before = source_hashes()
    run([args.godot, "--headless", "--path", str(ROOT), "--script", "res://tools/ExportLicenses.gd"], REPORTS / "release_licenses.log")
    exe = ROOT / "build/Windows/PredatorIslePropStudio.exe"
    exe.parent.mkdir(parents=True, exist_ok=True)
    run([args.godot, "--headless", "--path", str(ROOT), "--export-release", "Windows Desktop", str(exe)], REPORTS / "release_windows_export.log")
    raw = exe.read_bytes()
    assert raw[:2] == b"MZ" and raw[-4:] == b"GDPC", "Expected PE with embedded PCK"
    runs = []
    isolated = Path(tempfile.mkdtemp(prefix="prop_packed_release_", dir="/tmp"))
    for prop in ["tree_oak", "tree_pine", "plant_ferns", "plant_flowering_bush", "ore_copper"]:
        report_path = REPORTS / f"packed_release_{prop}.json"
        env = os.environ.copy()
        for key, name in [("HOME", "home"), ("XDG_DATA_HOME", "data"), ("XDG_CONFIG_HOME", "config"), ("XDG_CACHE_HOME", "cache")]:
            directory = isolated / prop / name
            directory.mkdir(parents=True, exist_ok=True)
            env[key] = str(directory)
        # The working project contains no source, import cache or assets. Everything
        # res:// must come from this exact embedded package, not the build workspace.
        run([args.godot, "--headless", "--path", str(isolated), "--main-pack", str(exe), "--", "--prop", prop, "--seed", "24681", "--quality", "1", "--self-test", str(report_path)], REPORTS / f"packed_release_{prop}.log", cwd=isolated, env=env)
        report = json.loads(report_path.read_text())
        assert report["passed"] and report["generator_version"] == version and report["prop_id"] == prop
        assert report["dna"]["seed"] == 24681 and report["dna"]["quality"] == 1
        assert report["definitions"] == 870 and report["biomes"] == 36 and report["generator_families"] == 11
        assert not report["startup_errors"] and not report["materials"]["unreadable_textures"]
        # Compact authored foliage reads raw OBJ source at runtime. Ensure packing
        # did not silently remove this optimization's source dependency.
        source_env = env.copy()
        for key in ["HOME", "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME"]:
            directory = Path(env[key] + "_source"); directory.mkdir(parents=True, exist_ok=True); source_env[key] = str(directory)
        source_report_path = REPORTS / f"source_equivalence_{prop}.json"
        run([args.godot, "--headless", "--path", str(ROOT), "--", "--prop", prop, "--seed", "24681", "--quality", "1", "--self-test", str(source_report_path)], REPORTS / f"source_equivalence_{prop}.log", env=source_env)
        source_report = json.loads(source_report_path.read_text())
        assert source_report["passed"] and source_report["dna"] == report["dna"]
        assert source_report["triangles"] == report["triangles"], "Packed/source geometry must have identical optimized triangle counts"
        images = embedded_images(report_path.with_suffix(".glb"))
        if prop in ["tree_pine", "plant_ferns"]:
            assert report["materials"]["alpha_mask_materials"] > 0 and images["alpha_mask_materials"] > 0, "Authored foliage atlas must survive packaged GLB export"
        runs.append({"prop_id": prop, "report": report, "glb": images})
    lod_probe = ROOT / "tools/PackedLODProbe.gd"
    packed_lod = REPORTS / "packed_release_lod_parity.json"
    source_lod = REPORTS / "source_release_lod_parity.json"
    run([args.godot, "--headless", "--path", str(isolated), "--main-pack", str(exe), "--script", str(lod_probe), "--", str(packed_lod)], REPORTS / "packed_release_lod_parity.log", cwd=isolated, env=env)
    run([args.godot, "--headless", "--path", str(ROOT), "--script", str(lod_probe), "--", str(source_lod)], REPORTS / "source_release_lod_parity.log", env=source_env)
    packed_rows = json.loads(packed_lod.read_text())["rows"]; source_rows = json.loads(source_lod.read_text())["rows"]
    assert len(packed_rows) == len(source_rows) == 54
    for packed_row, source_row in zip(packed_rows, source_rows):
        assert {k:v for k,v in packed_row.items() if k != "fresh_geometry_and_build_ms"} == {k:v for k,v in source_row.items() if k != "fresh_geometry_and_build_ms"}, "Packed/source loose-fragment mesh buffers differ"
    benchmark_path = REPORTS / "packed_release_performance.json"
    run([args.godot, "--headless", "--path", str(isolated), "--main-pack", str(exe), "--", "--benchmark-performance", str(benchmark_path)], REPORTS / "packed_release_performance.log", cwd=isolated, env=env)
    benchmark = json.loads(benchmark_path.read_text())
    sample_source = (ROOT / "scripts/performance/PerformanceBenchmark.gd").read_text()
    expected_samples = set(json.loads(re.search(r"const SAMPLES = (\[[^\n]+\])", sample_source).group(1)))
    assert benchmark["generator_version"] == version
    assert {row["prop_id"] for row in benchmark["rows"]} == expected_samples
    assert benchmark["summary"]["cases"] == len(expected_samples) * len(benchmark["seeds"])
    assert benchmark["summary"]["errors"] == 0 and not benchmark["missing"]
    assert benchmark["summary"]["over_one_second"] == 0, "Packed representative medium CPU benchmark exceeded one-second target on this host"
    after = source_hashes()
    assert before == after, "Production source changed during build/test; freeze and rebuild"
    receipt = {"passed": True, "generator_version": version, "built_utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()), "binary_sha256": hashlib.sha256(raw).hexdigest(), "binary_bytes": len(raw), "source_hashes": after, "runs": runs, "isolated_working_directory": str(isolated), "packed_performance_summary": benchmark["summary"], "packed_performance_report": str(benchmark_path), "native_windows_verified": False, "graphical_ui_verified": False, "scope": "Embedded Windows PCK exercised in matching Linux Godot, no source project or imported cache available"}
    (REPORTS / "release_artifact_verification.json").write_text(json.dumps(receipt, indent=2))
    # Retain the historical report name used by the packaging tool.
    (REPORTS / "packed_app_checkpoint_test.json").write_text(json.dumps(runs[0]["report"], indent=2))
    print(json.dumps({k: v for k, v in receipt.items() if k not in ["source_hashes", "runs"]}))

if __name__ == "__main__":
    main()
