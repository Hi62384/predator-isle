#!/usr/bin/env python3
"""Recover six exact saved profiles; no game, build, archived code or new verdict."""
import hashlib
import importlib.util
import io
import json
import os
import pathlib
import re
import secrets
import stat
import sys
import time
import zipfile

COMMON_NAME = "read-saved-startup-evidence.py"
COMMON_SHA256 = "755e65831c30b13ef21c5d7b9e865cbb3d952bcdd52cd3166e41a534cf67f335"
ARTIFACT_ID = 15515465886
RUN_ID = 46697227356
ZIP_BYTES = 9110136
ZIP_SHA256 = "ce6a59b493abf61151f553b9bb0a6568b9dbfa52b4c33843b8ce8e7df8f775c1"
COMPARISON_BYTES = 28570
COMPARISON_SHA256 = "f83953656848e7dcd18a2c4724635f24038a988f3e68d27ddb8594f3e515c876"
LABELS = (
    "baseline-transition-1", "candidate-transition-1", "candidate-transition-2",
    "baseline-transition-2", "baseline-transition-3", "candidate-transition-3"
)
MAX_RAW_BYTES = 4 * 1024 * 1024
MAX_SELECTED_BYTES = 24 * 1024 * 1024
MAX_CONSOLE_BYTES = 2 * 1024 * 1024
MAX_PAYLOAD_BYTES = MAX_CONSOLE_BYTES - 64 * 1024
OMITTABLE_ARRAYS = ("observed_chunk_latencies", "recent_completion_latency_ms", "recent_publication_latency_ms")

def sha(data):
    return hashlib.sha256(data).hexdigest()

def compact(value):
    return json.dumps(value, ensure_ascii=False, separators=(",", ":"), allow_nan=False)

def load_common():
    # Execute only this independently reviewed source, never archive contents.
    path = pathlib.Path(__file__).resolve().with_name(COMMON_NAME)
    raw = path.read_bytes()
    if sha(raw) != COMMON_SHA256:
        raise ValueError("The pinned local read-only utility differs")
    spec = importlib.util.spec_from_file_location("saved_startup_readonly_common", path)
    if spec is None or spec.loader is None:
        raise ValueError("Pinned read-only utility cannot be loaded")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module

def main():
    if len(sys.argv) != 2:
        raise SystemExit("Usage: read-saved-transition-profiles.py FRESH_OUTPUT_DIRECTORY")
    output = pathlib.Path(sys.argv[1]).resolve()
    output.mkdir(parents=True, exist_ok=False)
    selected = output / "selected"
    selected.mkdir()
    receipt = {
        "schema_version": 1, "evidence_read_complete": False,
        "artifact_id": ARTIFACT_ID, "workflow_run_id": RUN_ID,
        "archive_bytes": ZIP_BYTES, "archive_sha256": ZIP_SHA256,
        "comparison_bytes": COMPARISON_BYTES, "comparison_sha256": COMPARISON_SHA256,
        "selected_members": [], "issues": [], "relay_omissions": [],
        "original_validation_passed": None, "original_allowances_passed": None,
        "scope": "Read-only byte/hash recovery from one pinned completed comparison. No game, build, archived code or validation logic executes; the original failed startup allowance result is not reclassified.",
        "limits": "Three samples per role remain descriptive. Stage maxima cannot be assigned to the same frame without an actual association. Existing raw profiles do not emit the three new transition exact-witness counters."
    }
    events = []
    originals = []
    total_selected = 0
    try:
        common = load_common()
        token = os.environ.get("GH_TOKEN") or ""
        if not token:
            raise ValueError("GH_TOKEN is required for the pinned read-only artifact")
        deadline = time.monotonic() + 120
        endpoint = "https://api.github.com/repos/Hi62384/predator-isle/actions/artifacts/" + str(ARTIFACT_ID)
        metadata_raw = common.download(endpoint, 1024 * 1024, deadline, token)
        metadata = json.loads(metadata_raw, object_pairs_hook=common.object_no_duplicates)
        if metadata.get("id") != ARTIFACT_ID or metadata.get("expired") is not False or metadata.get("workflow_run", {}).get("id") != RUN_ID:
            raise ValueError("Artifact identity/availability differs")
        if metadata.get("size_in_bytes") != ZIP_BYTES:
            raise ValueError("Artifact metadata size differs")
        declared = metadata.get("digest")
        if declared is not None and declared != "sha256:" + ZIP_SHA256:
            raise ValueError("Artifact API digest differs")
        (output / "artifact-metadata.json").write_bytes(metadata_raw)
        archive_raw = common.download(endpoint + "/zip", ZIP_BYTES, deadline, token)
        if len(archive_raw) != ZIP_BYTES or sha(archive_raw) != ZIP_SHA256:
            raise ValueError("Exact archive byte/hash pin differs")
        with zipfile.ZipFile(io.BytesIO(archive_raw)) as archive:
            if len(archive.infolist()) > 10000:
                raise ValueError("Archive entry count exceeds bound")
            entries = {}
            for item in archive.infolist():
                name = item.filename
                parts = name.rstrip("/").split("/")
                if not name or name.startswith("/") or "\\" in name or any(p in ("", ".", "..") for p in parts):
                    raise ValueError("Unsafe archive member path")
                if stat.S_IFMT(item.external_attr >> 16) == stat.S_IFLNK or item.flag_bits & 1:
                    raise ValueError("Linked/encrypted archive member")
                if item.is_dir():
                    continue
                if name in entries:
                    raise ValueError("Duplicate archive member")
                entries[name] = item

            def unique(name):
                matches = [v for k, v in entries.items() if pathlib.PurePosixPath(k).name == name]
                if len(matches) != 1:
                    raise ValueError("Missing/ambiguous selected member: " + name)
                return matches[0]

            def read(item, maximum, expected):
                nonlocal total_selected
                if item.file_size > maximum or total_selected + item.file_size > MAX_SELECTED_BYTES:
                    raise ValueError("Selected raw byte bound exceeded")
                with archive.open(item) as source:
                    data = source.read(maximum + 1)
                if len(data) != item.file_size or len(data) > maximum or sha(data) != expected:
                    raise ValueError("Selected exact member identity differs: " + item.filename)
                name = pathlib.PurePosixPath(item.filename).name
                with (selected / name).open("xb") as target:
                    target.write(data)
                total_selected += len(data)
                receipt["selected_members"].append({
                    "member": item.filename, "bytes": len(data), "sha256": expected,
                    "saved_as": "selected/" + name, "complete": True
                })
                return data

            comparison_raw = read(unique("offline-comparison.json"), COMPARISON_BYTES, COMPARISON_SHA256)
            if len(comparison_raw) != COMPARISON_BYTES:
                raise ValueError("Pinned comparison byte count differs")
            comparison = json.loads(comparison_raw, object_pairs_hook=common.object_no_duplicates)
            if comparison.get("validation_passed") is not True or comparison.get("allowances_passed") is not False:
                raise ValueError("Saved validation-pass/allowance-fail provenance differs")
            runs = comparison.get("runs")
            if not isinstance(runs, list) or [r.get("label") for r in runs] != list(LABELS):
                raise ValueError("Saved six-run ordering differs")
            receipt["original_validation_passed"] = comparison["validation_passed"]
            receipt["original_allowances_passed"] = comparison["allowances_passed"]
            # Keep the complete original comparison; never recompute its gates.
            events.append(("ORIGINAL_COMPARISON", comparison_raw.decode("utf-8")))
            for run in runs:
                label = run["label"]
                if run.get("status") != "validated" or run.get("native_exit_code") != 0:
                    raise ValueError("Saved native outcome differs for " + label)
                name = label + ".raw-result.json"
                expected = run.get("artifact_sha256", {}).get(name)
                if not isinstance(expected, str) or re.fullmatch(r"[0-9a-f]{64}", expected) is None:
                    raise ValueError("Pinned comparison lacks exact raw SHA for " + label)
                item = unique(name)
                if pathlib.PurePosixPath(item.filename).parent.name != "captures":
                    raise ValueError("Raw result is outside the exact captures directory")
                data = read(item, MAX_RAW_BYTES, expected)
                value = json.loads(data, object_pairs_hook=common.object_no_duplicates)
                if not isinstance(value, dict) or value.get("label") != label:
                    raise ValueError("Raw result label differs")
                originals.append((label, data, value))
            receipt["selected_bytes"] = total_selected

        full_events = events + [(label, data.decode("utf-8")) for label, data, _ in originals]
        rendered = "\n".join("SAVED_TRANSITION_PROFILE_" + label + "\n" + text for label, text in full_events)
        receipt["full_console_bytes"] = len(rendered.encode("utf-8"))
        if receipt["full_console_bytes"] <= MAX_PAYLOAD_BYTES:
            receipt["relay_kind"] = "complete_originals"
        else:
            # Only these existing latency arrays may be represented by a
            # count/hash pointer. Every other field, including unknown fields
            # and the complete loading timeline, remains in the projection.
            projected = list(events)
            for label, data, value in originals:
                result = dict(value)
                for key in OMITTABLE_ARRAYS:
                    if key not in result or not isinstance(result[key], list):
                        continue
                    original_array = result.pop(key)
                    encoded_array = compact(original_array).encode("utf-8")
                    omission = {
                        "label": label, "json_path": "$." + key,
                        "array_count": len(original_array),
                        "canonical_json_bytes": len(encoded_array),
                        "canonical_json_sha256": sha(encoded_array),
                        "canonical_json_encoding": "Python json.dumps ensure_ascii=False, separators=(',', ':'), allow_nan=False; UTF-8",
                        "exact_raw_sha256": sha(data),
                        "exact_raw_file": "selected/" + label + ".raw-result.json"
                    }
                    result[key] = {"reader_omitted_latency_array": omission}
                    receipt["relay_omissions"].append(omission)
                projected.append((label, compact(result)))
            rendered = "\n".join("SAVED_TRANSITION_PROFILE_" + label + "\n" + text for label, text in projected)
            receipt["relay_kind"] = "known_latency_array_projection"
        receipt["console_bytes"] = len(rendered.encode("utf-8"))
        if receipt["console_bytes"] > MAX_PAYLOAD_BYTES:
            raise ValueError("Complete bounded projection exceeds2MiB; exact seven source files are preserved without a truncated relay")
        receipt["evidence_read_complete"] = True
        events = [("VERIFIED_PROFILE_RELAY", rendered)]
    except Exception as error:
        receipt["issues"].append({"exception": type(error).__name__, "reason": str(error)[:1024]})
        events = []
    encoded_receipt = json.dumps(receipt)
    if len(encoded_receipt.encode("utf-8")) > 60 * 1024:
        receipt["evidence_read_complete"] = False
        receipt["issues"].append({"reason": "Receipt exceeds the reserved console metadata bound; full receipt is preserved on disk."})
        encoded_receipt = json.dumps({"evidence_read_complete": False, "receipt_saved_as": "reader-receipt.json", "reason": "Receipt exceeds reserved console metadata bound."})
    if receipt["evidence_read_complete"]:
        marker = "saved_profiles_" + secrets.token_hex(12)
        print("::stop-commands::" + marker)
        try:
            print(events[0][1])
        finally:
            print("::" + marker + "::")
    with (output / "reader-receipt.json").open("x", encoding="utf-8") as target:
        json.dump(receipt, target, indent=2)
        target.write("\n")
    print("SAVED_TRANSITION_PROFILE_READER " + encoded_receipt)
    return 0 if receipt["evidence_read_complete"] else 2

if __name__ == "__main__":
    sys.exit(main())
