#!/usr/bin/env python3
"""Install the supplied Character Lab v0.81 into Predator Isle without replacing gameplay."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import shutil
import tempfile
import zipfile

SOURCE_SHA256 = "8a8734150333f848adfbd77c49e0182dc7b04f56e2afabd5463c8e99c461d158"
PREFIX = "CharacterCreatorRebuild/"
NAMESPACE = "character_lab"
SCENE = "scenes/labs/character_lab.tscn"
MANIFEST = NAMESPACE + "/integration_manifest.json"
TEXT_SUFFIXES = {".gd", ".gdshader", ".gdshaderinc", ".tscn", ".import"}
UPSTREAM_DOCS = {"README.md": "UPSTREAM_README.md", "CODEX_HANDOFF.md": "UPSTREAM_HANDOFF.md", "RELEASE_VERIFICATION.json": "UPSTREAM_RELEASE_VERIFICATION.json"}


def digest(path):
    h = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def relocate(data, name):
    if PurePosixPath(name).suffix not in TEXT_SUFFIXES:
        return data
    text = data.decode("utf-8")
    if name.endswith(".import"):
        match = re.search(r'^source_file="(res://[^"\n]+)"$', text, re.M)
        if not match:
            raise ValueError("Missing import source: " + name)
        old = match.group(1)
        new = "res://" + NAMESPACE + "/" + old[6:]
        text = text.replace(hashlib.md5(old.encode()).hexdigest(), hashlib.md5(new.encode()).hexdigest())
    text = re.sub(r"res://(?=(?:assets|scripts|docs)/)", "res://" + NAMESPACE + "/", text)
    text = text.replace("user://", "user://character_lab_")
    # These global names have no external references in the supplied runtime;
    # diagnostic scripts use explicit local preloads instead.
    text = re.sub(r"(?m)^(class_name\s+)(\w+)", r"\1PredatorLab\2", text)
    return text.encode("utf-8")


def install(source, repo):
    if not (repo / "project.godot").is_file() or 'config/name="Predator Isle"' not in (repo / "project.godot").read_text(encoding="utf-8"):
        raise ValueError("Destination must be the Predator Isle Godot project root")
    if (repo / NAMESPACE).exists() or (repo / SCENE).exists():
        raise FileExistsError("Character Lab destination already exists; refusing to overwrite")
    if digest(source) != SOURCE_SHA256:
        raise ValueError("Wrong or altered source archive; expected Character Lab v0.81 supplied ZIP")
    with tempfile.TemporaryDirectory(prefix=".character-lab-", dir=repo) as temp:
        stage = Path(temp)
        hashes = {}
        with zipfile.ZipFile(source) as archive:
            for entry in archive.infolist():
                if entry.is_dir() or not entry.filename.startswith(PREFIX):
                    continue
                name = entry.filename[len(PREFIX):]
                parts = PurePosixPath(name).parts
                if not parts or name.startswith("/") or "\\" in name or any(p in ("..", ".") or ":" in p for p in parts):
                    raise ValueError("Unsafe archive path: " + name)
                if name == "main.tscn":
                    target = SCENE
                elif name in UPSTREAM_DOCS:
                    target = NAMESPACE + "/" + UPSTREAM_DOCS[name]
                elif parts[0] in ("assets", "scripts"):
                    target = NAMESPACE + "/" + name
                else:
                    continue
                if target in hashes:
                    raise ValueError("Duplicate archive entry: " + target)
                data = relocate(archive.read(entry), name)
                path = stage / target
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(data)
                hashes[target] = hashlib.sha256(data).hexdigest()
        if SCENE not in hashes or NAMESPACE + "/scripts/studio.gd" not in hashes:
            raise ValueError("Missing lab entry point")
        # A diagnostic script writes into this folder; retain it without importing historical evidence.
        (stage / NAMESPACE / "docs").mkdir(exist_ok=True)
        (stage / NAMESPACE / "docs/.gdignore").write_text("", encoding="utf-8")
        hashes[NAMESPACE + "/docs/.gdignore"] = hashlib.sha256(b"").hexdigest()
        (stage / MANIFEST).write_text(json.dumps({"source_sha256": SOURCE_SHA256, "files": hashes}, indent=2, sort_keys=True) + "\n", encoding="utf-8")
        (repo / SCENE).parent.mkdir(parents=True, exist_ok=True)
        # Exclusive creation prevents replacing an existing scene; rollback namespace on error.
        (stage / NAMESPACE).rename(repo / NAMESPACE)
        try:
            with (repo / SCENE).open("xb") as stream:
                stream.write((stage / SCENE).read_bytes())
        except Exception:
            shutil.rmtree(repo / NAMESPACE)
            raise
    verify(repo)


def verify(repo):
    manifest = json.loads((repo / MANIFEST).read_text(encoding="utf-8"))
    if manifest["source_sha256"] != SOURCE_SHA256 or SCENE not in manifest["files"]:
        raise ValueError("Invalid integration manifest")
    errors = []
    for name, expected in manifest["files"].items():
        path = repo / name
        if not path.is_file() or digest(path) != expected:
            errors.append(name)
    if errors:
        raise ValueError("Missing or changed installed files: " + ", ".join(errors[:20]))
    print("Verified", len(manifest["files"]), "Character Lab files; entry scene:", SCENE)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", nargs="?", type=Path, help="Original supplied source ZIP")
    parser.add_argument("--repo", type=Path, default=Path.cwd())
    parser.add_argument("--verify", action="store_true")
    args = parser.parse_args()
    if args.verify:
        verify(args.repo.resolve())
    elif args.source:
        install(args.source.resolve(), args.repo.resolve())
    else:
        parser.error("source ZIP is required unless --verify is used")


if __name__ == "__main__":
    main()
