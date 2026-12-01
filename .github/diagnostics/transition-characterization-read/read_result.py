#!/usr/bin/env python3
"""Recover two complete fixed-pair scalar histories from one digest-pinned artifact; no archived code executes."""
import hashlib
import io
import json
import os
import pathlib
import re
import secrets
import stat
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import zipfile

REPOSITORY = "Hi62384/predator-isle"
ARTIFACT_ID = 15524554925
RUN_ID = 46720144337
JOB_ID = 142903012951
SOURCE_COMMIT = "26ae4d87fe9bba95c419a7d676793f660a478b8b"
ZIP_BYTES = 9524927
ZIP_SHA256 = "f9141a056177470cbb4c381aec83fe3c05c6208dd3901826e757c65e0ad08175"
MAX_ENTRIES = 10000
MAX_SELECTED_BYTES = 4 * 1024 * 1024
MAX_CONSOLE_BYTES = 8 * 1024 * 1024
REQUIRED = (
    ("captures/validation/baseline-characterization-1.validation.json.observations.json", 2 * 1024 * 1024),
    ("captures/validation/candidate-characterization-1.validation.json.observations.json", 2 * 1024 * 1024),
)
OPTIONAL = ()
EXPECTED = {
    REQUIRED[0][0]: (1476062, "b503d7729ae619916c309d6a069e74925260d61efd2c64c40c424bc89a588b16"),
    REQUIRED[1][0]: (1744367, "6a723048443719697164d1df68a49ced65b4d38c31b23bbe19f482dbdf0934d3"),
}
SENSITIVE = re.compile(r"(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{30,}|-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----|AKIA[A-Z0-9]{16})")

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
        headers = {"User-Agent": "predator-isle-saved-characterization-reader", "Accept": "application/vnd.github+json", "X-GitHub-Api-Version": "2022-11-28"}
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
        raise SystemExit("Usage: read_result.py FRESH_OUTPUT")
    output = pathlib.Path(sys.argv[1]).resolve()
    output.mkdir(parents=True, exist_ok=False)
    selected_dir = output / "selected"
    selected_dir.mkdir()
    receipt = {
        "schema_version": 1, "evidence_read_complete": False,
        "repository": REPOSITORY, "artifact_id": ARTIFACT_ID,
        "source_run": RUN_ID, "source_job": JOB_ID, "source_commit": SOURCE_COMMIT,
        "archive_bytes": ZIP_BYTES, "archive_sha256": ZIP_SHA256,
        "original_workflow_conclusion": "success",
        "selected_members": [], "optional_members": [], "issues": [],
        "scope": "Read-only exact recovery of two original scalar observation histories omitted by the first console relay. No game, build, archived program, acceptance logic, new native process, or substitute sample executes. The diagnostic success is not performance acceptance and leaves the original six-run startup failure unchanged.",
        "limits": "One pinned9524927-byte archive; at most4MiB selected UTF-8 text and8MiB complete encoded console output. Exactly two known original history paths, each at most2MiB and matched to the original relay byte/hash identities; no heap, core, raw crash JSON, nested archive or broad extraction."
    }
    events = []
    total_selected = 0
    try:
        token = os.environ.get("GH_TOKEN") or ""
        if not token:
            raise ValueError("Read-only artifact token is required")
        deadline = time.monotonic() + 120
        run_url = "https://api.github.com/repos/" + REPOSITORY + "/actions/runs/" + str(RUN_ID)
        run_bytes = download(run_url, 1024 * 1024, deadline, token)
        run = json.loads(run_bytes, object_pairs_hook=object_no_duplicates)
        if run.get("id") != RUN_ID or run.get("head_sha") != SOURCE_COMMIT or run.get("status") != "completed" or run.get("conclusion") != "success":
            raise ValueError("Original completed diagnostic workflow identity differs")
        (output / "original-run.json").write_bytes(run_bytes)
        endpoint = "https://api.github.com/repos/" + REPOSITORY + "/actions/artifacts/" + str(ARTIFACT_ID)
        metadata_bytes = download(endpoint, 1024 * 1024, deadline, token)
        metadata = json.loads(metadata_bytes, object_pairs_hook=object_no_duplicates)
        if metadata.get("id") != ARTIFACT_ID or metadata.get("expired") is not False or metadata.get("workflow_run", {}).get("id") != RUN_ID:
            raise ValueError("Artifact metadata identity differs")
        if metadata.get("workflow_run", {}).get("head_sha") != SOURCE_COMMIT or metadata.get("size_in_bytes") != ZIP_BYTES:
            raise ValueError("Artifact source or byte count differs")
        if metadata.get("digest") is not None and metadata["digest"] != "sha256:" + ZIP_SHA256:
            raise ValueError("Artifact metadata digest differs")
        (output / "artifact-metadata.json").write_bytes(metadata_bytes)
        raw = download(endpoint + "/zip", ZIP_BYTES, deadline, token)
        if len(raw) != ZIP_BYTES or digest(raw) != ZIP_SHA256:
            raise ValueError("Complete archive byte/hash identity differs")
        with zipfile.ZipFile(io.BytesIO(raw)) as archive:
            items = archive.infolist()
            if len(items) > MAX_ENTRIES:
                raise ValueError("Archive member count exceeds bound")
            entries = {}
            for item in items:
                name = item.filename.rstrip("/") if item.is_dir() else item.filename
                parts = name.split("/")
                if not name or name.startswith("/") or "\\" in name or any(p in ("", ".", "..") for p in parts):
                    raise ValueError("Unsafe member name")
                if stat.S_IFMT(item.external_attr >> 16) == stat.S_IFLNK or item.flag_bits & 1:
                    raise ValueError("Linked or encrypted member")
                if name in entries:
                    raise ValueError("Duplicate member")
                entries[name] = item
            receipt["archive_member_count"] = len(items)
            receipt["inventory"] = [{"path": name, "bytes": item.file_size} for name, item in sorted(entries.items()) if not item.is_dir()]
            def read(name, bound):
                nonlocal total_selected
                item = entries.get(name)
                if item is None or item.is_dir():
                    raise ValueError("Required selected text is missing: " + name)
                if item.file_size > bound or total_selected + item.file_size > MAX_SELECTED_BYTES:
                    raise ValueError("Selected text exceeds its byte bound")
                with archive.open(item) as stream:
                    data = stream.read(bound + 1)
                if len(data) != item.file_size or len(data) > bound:
                    raise ValueError("Incomplete or oversized selected text")
                value = data.decode("utf-8")
                if SENSITIVE.search(value):
                    raise ValueError("Selected text has a credential pattern; no content is emitted")
                expected_bytes, expected_sha256 = EXPECTED[name]
                if len(data) != expected_bytes or digest(data) != expected_sha256:
                    raise ValueError("Original history differs from the already verified relay identity")
                safe_name = str(len(events) + 1).zfill(2) + "_" + pathlib.PurePosixPath(name).name
                (selected_dir / safe_name).write_bytes(data)
                total_selected += len(data)
                entry = {"path": name, "bytes": len(data), "sha256": digest(data), "saved_as": "selected/" + safe_name, "complete": True}
                receipt["selected_members"].append(entry)
                events.append(dict(entry, text=value))
            for name, bound in REQUIRED:
                read(name, bound)
            for name, bound in OPTIONAL:
                present = name in entries
                receipt["optional_members"].append({"path": name, "present": present})
                if present:
                    read(name, bound)
        receipt["selected_bytes"] = total_selected
        receipt["evidence_read_complete"] = True
    except Exception as error:
        receipt["issues"].append({"exception": type(error).__name__, "reason": str(error)[:1024]})
    relay = "\n".join("CHARACTERIZATION_SAVED_HISTORY " + json.dumps(event, ensure_ascii=True) for event in events) + "\n"
    marker = "saved_characterization_" + secrets.token_hex(16)
    opening = "::stop-commands::" + marker + "\n"
    closing = "::" + marker + "::\n"
    receipt["selected_console_bytes"] = len(relay.encode("utf-8"))
    receipt["complete_console_bytes"] = 0
    for unused in range(4):
        receipt_line = "CHARACTERIZATION_SAVED_RECEIPT " + json.dumps(receipt, ensure_ascii=True) + "\n"
        receipt["complete_console_bytes"] = len((opening + relay + receipt_line + closing).encode("utf-8"))
    receipt_line = "CHARACTERIZATION_SAVED_RECEIPT " + json.dumps(receipt, ensure_ascii=True) + "\n"
    if len((opening + relay + receipt_line + closing).encode("utf-8")) > MAX_CONSOLE_BYTES:
        receipt["evidence_read_complete"] = False
        receipt["issues"].append({"reason": "Complete selected relay and receipt exceed8MiB; exact files and full receipt remain preserved."})
        save_json(output / "read-receipt.json", receipt)
        brief = {"evidence_read_complete": False, "artifact_id": ARTIFACT_ID, "source_run": RUN_ID,
                 "original_workflow_conclusion": "success", "full_receipt": "read-receipt.json",
                 "full_receipt_sha256": digest((output / "read-receipt.json").read_bytes()),
                 "issues": receipt["issues"], "full_console_omitted": True}
        print("CHARACTERIZATION_SAVED_RECEIPT " + json.dumps(brief, ensure_ascii=True), flush=True)
    else:
        save_json(output / "read-receipt.json", receipt)
        print(opening + relay + receipt_line + closing, end="", flush=True)
    return 0 if receipt["evidence_read_complete"] else 2

if __name__ == "__main__":
    sys.exit(main())
