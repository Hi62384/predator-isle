#!/usr/bin/env python3
"""Read selected text from one digest-pinned saved diagnostic ZIP; never execute archived content."""
import hashlib
import json
from pathlib import Path, PurePosixPath
import secrets
import sys
import zipfile

if len(sys.argv) != 3:
    raise SystemExit("usage: read_control.py ZIP FRESH_OUTPUT")
archive = Path(sys.argv[1])
destination = Path(sys.argv[2])
raw = archive.read_bytes()
expected = "eceb1b9c28beb9e152c01ed82812f022ef260502b58975ae9f27416c14161894"
if len(raw) != 12145 or hashlib.sha256(raw).hexdigest() != expected:
    raise SystemExit("Saved control ZIP identity mismatch")
if destination.exists():
    raise SystemExit("Output must be fresh")
destination.mkdir(parents=True)
required = [
    "control/evidence/capture.json",
    "control/evidence/launcher.out.txt",
    "control/evidence/launcher.err.txt",
    "control/evidence/launcher.process.json",
    "administrative/dotnet-info.txt",
    "administrative/helper.sha256",
    "administrative/dotnet-dump-version.txt",
    "administrative/gdb-version.txt",
]
selected = []
inventory = []
with zipfile.ZipFile(archive) as zipped:
    names = zipped.namelist()
    if len(names) != len(set(names)):
        raise SystemExit("Duplicate ZIP member")
    for item in zipped.infolist():
        name = PurePosixPath(item.filename)
        if name.is_absolute() or ".." in name.parts or "\\" in item.filename:
            raise SystemExit("Unsafe ZIP member")
        if item.is_dir():
            continue
        inventory.append({"path": item.filename, "bytes": item.file_size})
    for name in required:
        item = zipped.getinfo(name)
        if item.is_dir() or item.file_size > 131072:
            raise SystemExit("Selected text is missing or exceeds its bound")
        data = zipped.read(item)
        text = data.decode("utf-8")
        path = destination / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        selected.append({"path": name, "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest(), "text": text})
receipt = {
    "schema": 1, "source_run": 46688581519, "source_job": 142789351497,
    "source_commit": "da5258b87b0b285a46decd786e8f82a3faad5ba7",
    "artifact_id": 15511252325, "archive_bytes": len(raw), "archive_sha256": expected,
    "inventory": inventory, "selected": [{k: v for k, v in item.items() if k != "text"} for item in selected],
    "scope": "Read only; no program or game is executed. The failed original synthetic result is unchanged."
}
(destination / "read-receipt.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
lines = ["FINALIZER_SAVED_CONTROL " + json.dumps(item, ensure_ascii=True) for item in selected]
lines.append("FINALIZER_SAVED_CONTROL_RECEIPT " + json.dumps(receipt, ensure_ascii=True))
relay = "\n".join(lines) + "\n"
if len(relay.encode("utf-8")) > 262144:
    raise SystemExit("Complete selected relay exceeds 256 KiB; preserved text remains available")
(destination / "complete-relay.txt").write_text(relay, encoding="utf-8")
token = "saved_control_" + secrets.token_hex(16)
print("::stop-commands::" + token, flush=True)
try:
    print(relay, end="", flush=True)
finally:
    print("::" + token + "::", flush=True)
