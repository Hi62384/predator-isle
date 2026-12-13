#!/usr/bin/env python3
"""Copy an isolated visual QA project; never replace a release or existing copy."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import time

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument("destination")
parser.add_argument("--note", required=True)
args = parser.parse_args()
destination = Path(args.destination).resolve()
destination.mkdir(parents=True, exist_ok=False)
files = []
for directory in ("scripts", "assets", "definitions", "scenes"):
    files.extend(p for p in (ROOT / directory).rglob("*")
                 if p.is_file() and "__pycache__" not in p.parts and p.suffix != ".pyc")
files.extend(ROOT / name for name in ("project.godot", "icon.svg", "README.md"))
hashes = lambda: {str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest() for p in files}
before = hashes()
for path in files:
    target = destination / path.relative_to(ROOT)
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(path, target)
config = destination / "project.godot"
text = config.read_text()
userdir = "PredatorIsle_QA_" + destination.name
text = text.replace("[application]", '[application]\nconfig/use_custom_user_dir=true\nconfig/custom_user_dir_name="' + userdir + '"')
text = re.sub(r'config/name="[^"]+"', 'config/name="Predator Isle QA ' + destination.name + '"', text)
config.write_text(text)
after = hashes()
changes = [k for k in before.keys() | after.keys() if before.get(k) != after.get(k)]
manifest = {"source_root": str(ROOT), "created_utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
            "source_files_sha256": before, "source_changed_during_copy": changes,
            "copy_consistent": not changes, "source_note": args.note,
            "candidate_files_sha256": {str(p.relative_to(destination)): hashlib.sha256(p.read_bytes()).hexdigest()
                                       for p in destination.rglob("*") if p.is_file()},
            "application_only_changes": ["Unique QA project name", "Unique QA user directory for clean caches"],
            "release": False, "visual_acceptance": False}
(destination / "QA_SNAPSHOT.json").write_text(json.dumps(manifest, indent=2) + "\n")
if changes:
    raise SystemExit("Source changed during copy; do not use candidate: " + str(changes))
print(destination / "project.godot")
print("Copied", len(files), "files with matching source hashes")
