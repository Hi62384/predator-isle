#!/usr/bin/env python3
"""Read one pinned saved startup artifact. Never execute or extract archive code."""
import hashlib
import json
import os
import pathlib
import secrets
import stat
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import zipfile

REPOSITORY = "Hi62384/predator-isle"
ARTIFACT_ID = 15514065120
RUN_ID = 46692418449
ZIP_BYTES = 4477809
ZIP_SHA256 = "8ca6ddc45a06e63bae71957d37526e2cdff23fa4d8aa8c94b687c66eb3de526f"
STDOUT_NAME = "01_terrain-rendered-motion.out.log"
STDOUT_BYTES = 29220
STDOUT_SHA256 = "cd69addcd888a06448141962ec9927e680aa1b60c52a5f0b547e1e1ea68212ab"
MAX_ENTRIES = 10000
MAX_SELECTED_BYTES = 2 * 1024 * 1024
MAX_CONSOLE_BYTES = 256 * 1024
OPTIONAL_METADATA = (
    "display-packages.txt", "xvfb.log", "engine.sha256", "godot-archive.sha256",
    "launcher-exits.txt", "runtimeconfig-availability.txt", "workflow.yml",
    "display-metadata.json", "cache-paths.txt", "shader-cache-paths.txt", "cache-metadata.json"
)

def digest(data):
    return hashlib.sha256(data).hexdigest()

def save_json(path, value):
    with path.open("x", encoding="utf-8") as target:
        json.dump(value, target, indent=2)
        target.write("\n")

def object_no_duplicates(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError("Duplicate JSON property")
        result[key] = value
    return result

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, request, file, code, message, headers, new_url):
        return None

def download(url, maximum, deadline, token):
    # Authentication is attached only to api.github.com, never a storage redirect.
    opener = urllib.request.build_opener(NoRedirect())
    for _ in range(5):
        parsed = urllib.parse.urlsplit(url)
        if parsed.scheme != "https" or not parsed.hostname or parsed.username or parsed.password:
            raise ValueError("Unsafe artifact URL")
        remaining = deadline - time.monotonic()
        if remaining <= 0:
            raise TimeoutError("Artifact read deadline exceeded")
        headers = {"User-Agent": "predator-isle-saved-startup-reader", "Accept": "application/vnd.github+json", "X-GitHub-Api-Version": "2022-11-28"}
        if parsed.hostname == "api.github.com":
            headers["Authorization"] = "Bearer " + token
        request = urllib.request.Request(url, headers=headers)
        try:
            response = opener.open(request, timeout=min(30, remaining))
        except urllib.error.HTTPError as error:
            if error.code in (301, 302, 303, 307, 308):
                location = error.headers.get("Location")
                error.close()
                if not location:
                    raise ValueError("Artifact redirect has no location")
                url = urllib.parse.urljoin(url, location)
                continue
            # Do not expose authenticated/signed request URLs in the report.
            code = error.code
            error.close()
            raise RuntimeError("Artifact HTTP status " + str(code)) from None
        with response:
            length = response.headers.get("Content-Length")
            if length is not None and int(length) > maximum:
                raise ValueError("Artifact response exceeds byte bound")
            parts = []
            size = 0
            while True:
                if time.monotonic() > deadline:
                    raise TimeoutError("Artifact read deadline exceeded")
                block = response.read(min(65536, maximum - size + 1))
                if not block:
                    break
                size += len(block)
                if size > maximum:
                    raise ValueError("Artifact response exceeds byte bound")
                parts.append(block)
            return b"".join(parts)
    raise ValueError("Too many artifact redirects")

def main():
    if len(sys.argv) != 2:
        raise SystemExit("Usage: read-saved-startup-evidence.py FRESH_OUTPUT_DIRECTORY")
    output = pathlib.Path(sys.argv[1]).resolve()
    output.mkdir(parents=True, exist_ok=False)
    selected = output / "selected"
    selected.mkdir()
    receipt = {
        "schema_version": 1, "evidence_read_complete": False,
        "repository": REPOSITORY, "artifact_id": ARTIFACT_ID, "workflow_run_id": RUN_ID,
        "expected_archive_bytes": ZIP_BYTES, "expected_archive_sha256": ZIP_SHA256,
        "selected_members": [], "metadata_presence": [], "issues": [],
        "original_game_passed": None, "expected_original_native_exit_code": 137,
        "scope": "Read-only recovery of one pinned saved artifact. Reader completeness is not native acceptance. No game, build, nested archive or archived code executes.",
        "limits": "Recorded display packages/header/environment paths do not split native/CLR/renderer memory, establish shader-cache warmness, or prove the loaded CLR patch. No new timing or memory measurement."
    }
    events = []
    total_selected = 0
    try:
        token = os.environ.get("GH_TOKEN") or ""
        if not token:
            raise ValueError("GH_TOKEN is required for this one read-only artifact")
        deadline = time.monotonic() + 120
        endpoint = "https://api.github.com/repos/" + REPOSITORY + "/actions/artifacts/" + str(ARTIFACT_ID)
        metadata_bytes = download(endpoint, 1024 * 1024, deadline, token)
        metadata = json.loads(metadata_bytes, object_pairs_hook=object_no_duplicates)
        if metadata.get("id") != ARTIFACT_ID or metadata.get("expired") is not False or metadata.get("workflow_run", {}).get("id") != RUN_ID:
            raise ValueError("Artifact metadata identity/availability differs")
        if metadata.get("size_in_bytes") != ZIP_BYTES:
            raise ValueError("Artifact metadata size differs")
        declared_digest = metadata.get("digest")
        if declared_digest is not None and declared_digest != "sha256:" + ZIP_SHA256:
            raise ValueError("Artifact API digest differs")
        (output / "artifact-metadata.json").write_bytes(metadata_bytes)
        raw_zip = download(endpoint + "/zip", ZIP_BYTES, deadline, token)
        if len(raw_zip) != ZIP_BYTES or digest(raw_zip) != ZIP_SHA256:
            raise ValueError("Downloaded archive does not match its exact byte/hash pin")
        receipt["actual_archive_bytes"] = len(raw_zip)
        receipt["actual_archive_sha256"] = digest(raw_zip)
        with tempfile.TemporaryDirectory(prefix="predator-saved-startup-") as temporary:
            archive_path = pathlib.Path(temporary) / "pinned.zip"
            archive_path.write_bytes(raw_zip)
            del raw_zip
            with zipfile.ZipFile(archive_path) as archive:
                infos = archive.infolist()
                if len(infos) > MAX_ENTRIES:
                    raise ValueError("Archive entry count exceeds bound")
                entries = {}
                for entry in infos:
                    name = entry.filename
                    parts = name.rstrip("/").split("/")
                    if not name or name.startswith("/") or "\\" in name or any(p in ("", ".", "..") for p in parts):
                        raise ValueError("Unsafe archive member path")
                    if stat.S_IFMT(entry.external_attr >> 16) == stat.S_IFLNK or entry.flag_bits & 1:
                        raise ValueError("Linked/encrypted archive member is outside the reader contract")
                    if entry.is_dir():
                        continue
                    if name in entries:
                        raise ValueError("Duplicate archive member path")
                    entries[name] = entry
                receipt["archive_file_count"] = len(entries)
                candidate_names = [
                    name for name in sorted(entries)
                    if any(word in pathlib.PurePosixPath(name).name.lower() for word in ("display", "cache", "driver", "xvfb"))
                ]
                receipt["recorded_display_cache_member_names"] = candidate_names[:64]
                receipt["recorded_display_cache_total_names"] = len(candidate_names)
                receipt["recorded_display_cache_omitted_names"] = max(0, len(candidate_names) - 64)
                receipt["recorded_display_cache_name_inventory_scope"] = "Names only, capped64; unknown members are not read or dumped."

                def unique_basename(name, required=False):
                    matches = [entry for path, entry in entries.items() if pathlib.PurePosixPath(path).name == name]
                    if len(matches) > 1 or (required and not matches):
                        raise ValueError("Missing/ambiguous selected member: " + name)
                    return matches[0] if matches else None

                def read(entry, limit):
                    nonlocal total_selected
                    if entry.file_size > limit or total_selected + entry.file_size > MAX_SELECTED_BYTES:
                        raise ValueError("Selected-member byte bound exceeded")
                    with archive.open(entry) as stream:
                        data = stream.read(limit + 1)
                    if len(data) != entry.file_size or len(data) > limit:
                        raise ValueError("Selected member is incomplete or oversized")
                    # Saving uses generated filenames, never archive-provided paths.
                    name = str(len(receipt["selected_members"]) + 1).zfill(2) + "_" + pathlib.PurePosixPath(entry.filename).name
                    destination = selected / name
                    with destination.open("xb") as target:
                        target.write(data)
                    total_selected += len(data)
                    receipt["selected_members"].append({
                        "member": entry.filename, "bytes": len(data), "sha256": digest(data),
                        "saved_as": "selected/" + name, "complete": True
                    })
                    return data

                stdout_entry = unique_basename(STDOUT_NAME, True)
                stdout = read(stdout_entry, STDOUT_BYTES)
                if len(stdout) != STDOUT_BYTES or digest(stdout) != STDOUT_SHA256:
                    raise ValueError("Selected native stdout differs from the reviewed exact bytes")
                events.append(("complete_native_stdout", stdout.decode("utf-8")))
                parent = stdout_entry.filename.rpartition("/")[0]
                receipt_name = (parent + "/" if parent else "") + "receipt.json"
                if receipt_name not in entries:
                    raise ValueError("The same-batch strict native receipt is missing")
                native_receipt = json.loads(read(entries[receipt_name], 1024 * 1024), object_pairs_hook=object_no_duplicates)
                records = [row for row in native_receipt.get("records", []) if row.get("mode") == "terrain-rendered-motion"]
                if len(records) != 1:
                    raise ValueError("The selected batch does not contain one unambiguous native mode")
                native = records[0]
                semantic_name = stdout_entry.filename[:-len(".out.log")] + ".semantic.json"
                saved_outcome = {
                    "batch_passed": native_receipt.get("passed"), "mode": native.get("mode"),
                    "passed": native.get("passed"), "exit_code": native.get("exit_code"),
                    "native_pid": native.get("native_pid"), "native_joined": native.get("native_joined"),
                    "pipes_drained": native.get("pipes_drained"), "inputs_unchanged": native.get("inputs_unchanged"),
                    "sampled_peak_private_bytes": native.get("sampled_peak_private_bytes"),
                    "memory_limit_mib": native_receipt.get("memory_limit_mib"),
                    "failure": native.get("failure"), "semantic_member_present": semantic_name in entries
                }
                receipt["original_native_outcome"] = saved_outcome
                receipt["original_game_passed"] = native.get("passed")
                if native_receipt.get("passed") is not False or native.get("passed") is not False or native.get("exit_code") != 137 or semantic_name in entries:
                    raise ValueError("Saved native failure137/no-semantic provenance differs from the reviewed artifact")
                events.append(("original_native_failure", json.dumps(saved_outcome)))
                for name in OPTIONAL_METADATA:
                    entry = unique_basename(name, required=name == "display-packages.txt")
                    receipt["metadata_presence"].append({"basename": name, "present": entry is not None})
                    if entry is None:
                        continue
                    text = read(entry, 64 * 1024).decode("utf-8")
                    if name == "workflow.yml":
                        # Preserve complete bytes; relay only recorded display/cache setup lines.
                        lines = [{"line": i + 1, "text": line} for i, line in enumerate(text.splitlines())
                                 if any(word in line.lower() for word in ("display", "cache", "xvfb", "mesa", "libgl", "lp_num_threads", "render_method", "resolution", "override.cfg"))]
                        events.append(("recorded_workflow_display_cache_lines", json.dumps(lines)))
                    else:
                        events.append((name, text))
        receipt["selected_bytes"] = total_selected
        receipt["evidence_read_complete"] = True
    except Exception as error:
        # Keep exception class and bounded reason, but not stack URLs or credentials.
        receipt["issues"].append({"exception": type(error).__name__, "reason": str(error)[:1024]})
    rendered = "\n".join("SAVED_STARTUP_" + name.upper().replace(".", "_") + "\n" + text for name, text in events)
    if len(rendered.encode("utf-8")) > MAX_CONSOLE_BYTES:
        receipt["evidence_read_complete"] = False
        receipt["issues"].append({"reason": "Complete selected console relay exceeds256KiB; exact original selected files remain preserved."})
    else:
        marker = "saved_startup_" + secrets.token_hex(12)
        print("::stop-commands::" + marker)
        try:
            print(rendered)
        finally:
            print("::" + marker + "::")
    save_json(output / "reader-receipt.json", receipt)
    print("SAVED_STARTUP_READER " + json.dumps(receipt))
    return 0 if receipt["evidence_read_complete"] else 2

if __name__ == "__main__":
    sys.exit(main())
