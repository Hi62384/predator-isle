#!/usr/bin/env python3
"""Administrative import bookkeeping only; native adjudication stays in C#."""
import base64
import datetime
import hashlib
import json
import os
import pathlib
import re
import stat
import subprocess
import sys
import tempfile

BASE = "d222ebe6b6aa3db531c5f249e13c26a6a14044e6"
TREE = "9ea51d6ac1970c3a5589f7f3b8f7c2fe834fc325"
ROOTS = ("scripts/csharp", "tools/csharp")
UNTRACKED_ROOTS = ("scripts", "tools/csharp", "tools/csharp-runner", "config", "scenes", "shaders", "data/caves")
NEW_FIXTURES = ("tools/csharp/TerrainIslandsD222Reference.cs",
                "tools/csharp/TerrainIslandInvariantReferenceChecks.cs",
                "tools/csharp/TerrainIslandInvariantChecks.cs")
SHARED_OVERLAYS = NEW_FIXTURES + ("tools/csharp/MigrationChecks.cs", "tools/csharp-runner/Program.cs")
ROLE_MODES = {
    "baseline": ("terrain-island-invariants",),
    "candidate": ("terrain-island-invariants", "sampling", "terrain-worker-settings", "cave-streaming-repair"),
}
MODE_REPORTS = {mode: "data/csharp_check_" + mode + "_latest.json"
                for sequence in ROLE_MODES.values() for mode in sequence}
RUNNER_REPORT = "data/csharp_runner_latest.json"
MAXIMUM_UID_BYTES = 1024
SHA1 = re.compile(r"[0-9a-f]{40}\Z")
SHA256 = re.compile(r"[0-9a-f]{64}\Z")

def require(ok, message):
    if not ok:
        raise ValueError(message)

def unique_object(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "Duplicate JSON key: " + key)
        result[key] = value
    return result

def read_json(path):
    with pathlib.Path(path).open("rb") as stream:
        raw = stream.read(512 * 1024 + 1)
    require(len(raw) <= 512 * 1024, "Administrative JSON exceeds512KiB")
    return json.loads(raw.decode("utf-8"), object_pairs_hook=unique_object), hashlib.sha256(raw).hexdigest()

def save_new(path, value):
    with pathlib.Path(path).open("x", encoding="utf-8") as stream:
        json.dump(value, stream, indent=2, sort_keys=True)
        stream.write("\n")

def git(root, *args):
    return subprocess.run(["git", "-C", str(root), *args], check=True,
                          stdout=subprocess.PIPE, stderr=subprocess.PIPE).stdout

def relative_source(path):
    return isinstance(path, str) and path.endswith(".cs") and any(path.startswith(root + "/") for root in ROOTS)

def clean_relative(path):
    require(isinstance(path, str) and path and "\\" not in path and "\0" not in path, "Invalid relative input path")
    pieces = path.split("/")
    require(all(piece not in ("", ".", "..") for piece in pieces), "Unsafe relative input path: " + path)
    return path

def project_root(value):
    root = pathlib.Path(os.path.abspath(value))
    require(root.is_dir() and not root.is_symlink(), "Project root is absent or symbolic")
    return root

def checked_file(root, relative, absent_ok=False):
    path = root
    parts = clean_relative(relative).split("/")
    for index, part in enumerate(parts):
        path = path / part
        try:
            info = path.lstat()
        except FileNotFoundError:
            if absent_ok and index == len(parts) - 1:
                return None
            raise ValueError("Missing protected path: " + relative)
        require(not stat.S_ISLNK(info.st_mode), "Symbolic input: " + relative)
        require(stat.S_ISREG(info.st_mode) if index == len(parts) - 1 else stat.S_ISDIR(info.st_mode),
                "Non-regular input path: " + relative)
    return path

def file_bytes(root, relative, maximum=None):
    path = checked_file(root, relative)
    fd = os.open(path, os.O_RDONLY | getattr(os, "O_NOFOLLOW", 0))
    with os.fdopen(fd, "rb") as stream:
        require(stat.S_ISREG(os.fstat(stream.fileno()).st_mode), "Non-regular opened input: " + relative)
        raw = stream.read() if maximum is None else stream.read(maximum + 1)
        require(maximum is None or len(raw) <= maximum, "Generated UID exceeds administrative byte bound: " + relative)
        return raw

def blob(raw):
    return hashlib.sha1(b"blob " + str(len(raw)).encode("ascii") + b"\0" + raw).hexdigest()

def game_paths(root):
    sources, sidecars = set(), set()
    for relative in ROOTS:
        directory = root / relative
        require(directory.is_dir() and not directory.is_symlink(), "Invalid game source directory: " + relative)
        for current, directories, files in os.walk(directory, followlinks=False):
            for name in directories:
                require(not (pathlib.Path(current) / name).is_symlink(), "Symbolic source directory")
            for name in files:
                if not (name.endswith(".cs") or name.endswith(".cs.uid")):
                    continue
                path = (pathlib.Path(current) / name).relative_to(root).as_posix()
                checked_file(root, path)
                (sources if name.endswith(".cs") else sidecars).add(path)
    return sources, sidecars

def load_policy(path):
    policy, digest = read_json(path)
    require(policy.get("schema_version") == 1 and policy.get("base_commit") == BASE and policy.get("base_tree") == TREE,
            "Allowlist source identity differs")
    require(policy.get("source_roots") == list(ROOTS), "Allowlist source roots differ")
    require((policy.get("base_source_count"), policy.get("base_missing_sidecar_count"),
             policy.get("expected_source_count"), policy.get("allowed_sidecar_count")) == (430, 82, 433, 85),
            "Allowlist cardinalities differ")
    rows = policy.get("allowed")
    require(isinstance(rows, list) and len(rows) == 85, "Allowlist is not the exact85-entry set")
    require([row["source"] for row in rows] == sorted({row["source"] for row in rows}), "Unsorted/duplicate allowed sources")
    for row in rows:
        source = clean_relative(row["source"])
        require(relative_source(source) and row["sidecar"] == source + ".uid" and SHA1.fullmatch(row["source_git_blob"]),
                "Invalid source/sidecar pair")
    return policy, digest

def tree_inputs(root, policy):
    require(git(root, "rev-parse", BASE + "^{tree}").decode().strip() == TREE, "Pinned base tree differs")
    result = {}
    for raw in git(root, "ls-tree", "-rz", "--full-tree", BASE, "--", *ROOTS).split(b"\0"):
        if not raw:
            continue
        header, path = raw.split(b"\t", 1)
        mode, kind, sha = header.decode("ascii").split(" ")
        name = path.decode("utf-8")
        if not (name.endswith(".cs") or name.endswith(".cs.uid")):
            continue
        clean_relative(name)
        require(mode == "100644" and kind == "blob" and SHA1.fullmatch(sha), "Unexpected pinned source kind: " + name)
        require(name not in result, "Duplicate pinned tree path")
        result[name] = sha
    return result

def derive(policy, tree, role):
    require(role in ("baseline", "candidate"), "Unknown role")
    sources = {path: sha for path, sha in tree.items() if relative_source(path)}
    tracked = {path: sha for path, sha in tree.items() if path.endswith(".cs.uid")}
    require(len(sources) == policy["base_source_count"], "Pinned source count differs")
    require(sum(path + ".uid" not in tracked for path in sources) == policy["base_missing_sidecar_count"],
            "Pinned missing-sidecar count differs")
    overlays = policy["common_game_overlays"] + (policy["candidate_runtime_overlays"] if role == "candidate" else [])
    for row in overlays:
        path = clean_relative(row["path"])
        require(relative_source(path) and sources.get(path) == row["base_blob"] and SHA1.fullmatch(row["overlay_blob"]),
                "Overlay source identity differs: " + path)
        sources[path] = row["overlay_blob"]
    require(len(sources) == policy["expected_source_count"], "Overlaid compile input count differs")
    expected = [{"source": path, "source_git_blob": sources[path], "sidecar": path + ".uid"}
                for path in sorted(sources) if path + ".uid" not in tracked]
    require(expected == policy["allowed"], "Predeclared UID set differs from the exact pinned source derivation")
    return sources, tracked

def protected_hashes(path):
    result = {}
    for line in pathlib.Path(path).read_text(encoding="utf-8").splitlines():
        match = re.fullmatch(r"([0-9a-f]{64})  (.+)", line)
        require(match is not None, "Invalid protected sha256sum row")
        name = clean_relative(match[2])
        require(name not in result, "Duplicate protected input: " + name)
        result[name] = match[1]
    return result

def protected_input(root, path, expected, protected):
    raw = file_bytes(root, path)
    require(blob(raw) == expected, "Pinned source/tracked UID bytes changed: " + path)
    digest = hashlib.sha256(raw).hexdigest()
    if protected is not None:
        require(protected.get(path) == digest, "Input is not protected by the original source manifest: " + path)
    return digest

def inspect(root, role, policy, protected=None, compile_path=None):
    sources, tracked = derive(policy, tree_inputs(root, policy), role)
    actual_sources, actual_uids = game_paths(root)
    require(actual_sources == set(sources), "Actual game C# inventory differs from pinned sources")
    if compile_path is not None:
        require(pathlib.Path(compile_path).read_text().splitlines() == sorted(sources),
                "Existing compile inventory differs from pinned source set")
    allowed = {row["sidecar"] for row in policy["allowed"]}
    require(actual_uids <= set(tracked) | allowed, "Unexpected game C# UID outside the exact set")
    require(set(tracked) <= actual_uids, "Tracked C# UID disappeared")
    source_hashes = {}
    for path, expected in {**sources, **tracked}.items():
        digest = protected_input(root, path, expected, protected)
        if path in sources:
            source_hashes[path] = digest
    return source_hashes, actual_uids, tracked

def observe_sidecars(root, policy, source_hashes, require_absent=False):
    rows = []
    for entry in policy["allowed"]:
        path = checked_file(root, entry["sidecar"], absent_ok=True)
        require(not require_absent or path is None, "Eligible UID was already present before import: " + entry["sidecar"])
        raw = None if path is None else file_bytes(root, entry["sidecar"], MAXIMUM_UID_BYTES)
        rows.append({**entry, "source_sha256": source_hashes[entry["source"]], "present": raw is not None,
                     "bytes": None if raw is None else len(raw), "sha256": None if raw is None else hashlib.sha256(raw).hexdigest(),
                     "base64": None if raw is None else base64.b64encode(raw).decode("ascii")})
    return rows

def untracked_inputs(root, role, policy):
    paths = {raw.decode("utf-8") for raw in git(root, "ls-files", "-z", "--others", "--exclude-standard",
                                            "--", *UNTRACKED_ROOTS).split(b"\0") if raw}
    allowed = {row["sidecar"] for row in policy["allowed"]}
    if role == "baseline":
        allowed.update(NEW_FIXTURES)
    require(paths <= allowed, "Unexpected untracked runtime input after import: " + repr(sorted(paths - allowed)))
    return sorted(paths)

def state_matches(state, role, digest, phase):
    require(state.get("schema_version") == 1 and state.get("phase") == phase and state.get("role") == role and
            state.get("allowlist_sha256") == digest, "Sidecar state provenance differs")

def snapshot_matches(snapshot, rows, source_hashes):
    require(isinstance(snapshot.get("files"), dict), "Native input snapshot has no files map")
    files = snapshot["files"]
    require(all(isinstance(path, str) and isinstance(digest, str) and SHA256.fullmatch(digest)
                for path, digest in files.items()), "Native input snapshot has invalid file hashes")
    require(snapshot.get("compiled_source_count") == len(source_hashes), "Native snapshot compile count differs")
    for path, digest in source_hashes.items():
        require(files.get(path) == digest, "Native snapshot omits/changes protected C# source: " + path)
    for row in rows:
        require(files.get(row["source"]) == row["source_sha256"], "Native snapshot omits/changes eligible source")
        if row["present"]:
            require(files.get(row["sidecar"]) == row["sha256"], "Native snapshot omits/changes generated UID")
        else:
            require(row["sidecar"] not in files, "Native snapshot does not preserve absent UID state")

def emit(path, phase, role, digest, rows, **extra):
    value = {"schema_version": 1, "phase": phase, "role": role, "captured_utc": datetime.datetime.now(datetime.timezone.utc).isoformat(),
             "allowlist_sha256": digest, "allowed_count": len(rows), "present_count": sum(row["present"] for row in rows),
             "absent_count": sum(not row["present"] for row in rows), "sidecars": rows,
             "scope": "Administrative exact source/import-file bookkeeping only. No native runtime or migration outcome is adjudicated here.",
             **extra}
    save_new(path, value)
    print("ISLAND_UID_GUARD " + json.dumps({key: value[key] for key in ("phase", "role", "allowed_count", "present_count", "absent_count")}, sort_keys=True))
    return value

def before(args):
    project, role, allowed, compiled, manifest, output = args
    root = project_root(project)
    policy, digest = load_policy(allowed)
    hashes, _, _ = inspect(root, role, policy, protected_hashes(manifest), compiled)
    rows = observe_sidecars(root, policy, hashes, require_absent=True)
    emit(output, "before-import", role, digest, rows, protected_manifest_sha256=hashlib.sha256(pathlib.Path(manifest).read_bytes()).hexdigest())

def after(args):
    project, role, allowed, prior, compiled, manifest, output, generated = args
    root = project_root(project)
    policy, digest = load_policy(allowed)
    pre, pre_hash = read_json(prior)
    state_matches(pre, role, digest, "before-import")
    require(pre.get("protected_manifest_sha256") == hashlib.sha256(pathlib.Path(manifest).read_bytes()).hexdigest(),
            "Protected pre-import source manifest changed")
    hashes, _, _ = inspect(root, role, policy, protected_hashes(manifest), compiled)
    rows = observe_sidecars(root, policy, hashes)
    expected_pre = [{**row, "present": False, "bytes": None, "sha256": None, "base64": None} for row in rows]
    require(pre.get("sidecars") == expected_pre, "Source or absent-sidecar state changed since pre-import snapshot")
    untracked = untracked_inputs(root, role, policy)
    with pathlib.Path(generated).open("x", encoding="utf-8") as stream:
        for row in rows:
            if row["present"]:
                stream.write(row["sha256"] + "  " + row["sidecar"] + "\n")
    emit(output, "after-import", role, digest, rows, before_state_sha256=pre_hash, untracked_inputs=untracked,
         generated_sha256_manifest_sha256=hashlib.sha256(pathlib.Path(generated).read_bytes()).hexdigest())

def current_state(project, role, allowed, prior):
    root = project_root(project)
    policy, digest = load_policy(allowed)
    post, post_hash = read_json(prior)
    state_matches(post, role, digest, "after-import")
    hashes, _, _ = inspect(root, role, policy)
    rows = observe_sidecars(root, policy, hashes)
    require(post.get("sidecars") == rows, "Generated UID bytes, presence or protected source changed after import")
    untracked_inputs(root, role, policy)
    return digest, post_hash, hashes, rows

def state(args):
    project, role, allowed, prior, output = args
    digest, post_hash, _, rows = current_state(project, role, allowed, prior)
    emit(output, "verified-current-state", role, digest, rows, after_import_state_sha256=post_hash,
         protection="Exact current source/import-file state, including absent eligible UIDs; no native process or outcome is adjudicated.")

def bind(args):
    project, role, allowed, prior, before_path, after_path, output = args
    digest, post_hash, hashes, rows = current_state(project, role, allowed, prior)
    before, before_hash = read_json(before_path)
    after, after_hash = read_json(after_path)
    snapshot_matches(before, rows, hashes)
    snapshot_matches(after, rows, hashes)
    require(before["files"] == after["files"], "Native before/after guarded file inventories differ")
    emit(output, "bound-native-snapshots", role, digest, rows, after_import_state_sha256=post_hash,
         native_before_snapshot_sha256=before_hash, native_after_snapshot_sha256=after_hash,
         guarded_file_count=len(before["files"]), compiled_source_count=len(hashes),
         protection="The unchanged C# runner owns actual native-exit, join/drain, memory, deadline, semantic and error acceptance. This administrative check only binds exact source/UID bytes and presence/absence to its actual before/after file snapshots.")

def allowed_tracked_changes(role, modes):
    require(role in ROLE_MODES, "Unknown tracked-input role")
    require(isinstance(modes, list) and modes == list(ROLE_MODES[role][:len(modes)]),
            "Attempted modes are not the exact declared role prefix")
    reports = {MODE_REPORTS[mode] for mode in modes}
    if modes:
        reports.add(RUNNER_REPORT)
    allowed = reports | (set(SHARED_OVERLAYS) if role == "baseline" else set())
    return allowed, reports

def validate_tracked_changes(role, modes, changed, staged):
    allowed, reports = allowed_tracked_changes(role, modes)
    require(not staged, "Unexpected staged/index change: " + repr(sorted(staged)))
    require(set(changed) <= allowed, "Unexpected tracked modification: " + repr(sorted(set(changed) - allowed)))
    return sorted(allowed), sorted(reports)

def tracked(args):
    project, role, attempts_path, output = args
    root = project_root(project)
    attempts = pathlib.Path(os.path.abspath(attempts_path))
    raw = file_bytes(attempts.parent, attempts.name, 1024)
    modes = raw.decode("utf-8").splitlines()
    # Compare the complete tracked worktree, including immutable images/assets.
    # The separate source/import and compiled guards still pin every overlay.
    changed = [clean_relative(value.decode("utf-8")) for value in
               git(root, "diff", "--no-renames", "--name-only", "-z", "HEAD", "--").split(b"\0") if value]
    staged = [clean_relative(value.decode("utf-8")) for value in
              git(root, "diff", "--cached", "--no-renames", "--name-only", "-z", "HEAD", "--").split(b"\0") if value]
    allowed, reports = validate_tracked_changes(role, modes, changed, staged)
    for name in changed:
        checked_file(root, name, absent_ok=name in reports)
    save_new(output, {"schema_version": 1, "phase": "tracked-change-boundary", "role": role,
                      "attempted_modes": modes, "attempted_modes_sha256": hashlib.sha256(raw).hexdigest(),
                      "changed_tracked_paths": sorted(changed), "staged_paths": sorted(staged),
                      "allowed_tracked_paths": allowed, "allowed_generated_reports": reports,
                      "scope": "Administrative full tracked-file boundary only. A mode is recorded immediately before its launcher attempt; this is not proof that Godot started or passed. The unchanged strict C# receipt remains authoritative."})
    print("ISLAND_TRACKED_GUARD " + json.dumps({"role": role, "attempted_modes": modes,
          "changed_tracked_count": len(changed)}, sort_keys=True))

def checks(output):
    count = 0
    def check(ok, label):
        nonlocal count
        count += 1
        require(ok, "Pure guard control failed: " + label)
    def rejected(action, label):
        try:
            action()
        except (ValueError, OSError, KeyError, TypeError):
            check(True, label)
            return
        check(False, label)
    check(blob(b"hello\n") == "ce013625030ba8dba906f756967f9e9ca394464a", "Git blob framing")
    rejected(lambda: unique_object([("a", 1), ("a", 2)]), "duplicate JSON")
    for bad in ("", "/tmp/x", "../x", "x/../y", "x//y", "x\\y", "x\0y"):
        rejected(lambda value=bad: clean_relative(value), "unsafe path " + repr(bad))
    with tempfile.TemporaryDirectory(prefix="island-uid-guard-") as temporary:
        root = pathlib.Path(temporary)
        (root / "scripts/csharp").mkdir(parents=True)
        (root / "tools/csharp").mkdir(parents=True)
        source = "scripts/csharp/A.cs"
        (root / source).write_bytes(b"class A {}\n")
        raw = (root / source).read_bytes()
        sha = blob(raw)
        row = {"source": source, "source_git_blob": sha, "sidecar": source + ".uid"}
        policy = {"allowed": [row]}
        hashes = {source: hashlib.sha256(raw).hexdigest()}
        check(protected_input(root, source, sha, hashes) == hashes[source], "exact protected source bytes")
        rejected(lambda: protected_input(root, source, sha, {}), "source absent from protected manifest")
        rejected(lambda: protected_input(root, source, "f"*40, hashes), "wrong pinned source blob")
        rejected(lambda: protected_input(root, source, sha, {source: "f"*64}), "source manifest hash changed")
        missing = observe_sidecars(root, policy, hashes, True)
        check(missing[0]["present"] is False and missing[0]["sha256"] is None and missing[0]["base64"] is None, "absence is explicit")
        uid = root / row["sidecar"]
        uid.write_bytes(b"uid://first\n")
        rejected(lambda: observe_sidecars(root, policy, hashes, True), "pre-existing UID")
        present = observe_sidecars(root, policy, hashes)
        check(present[0]["present"] and present[0]["bytes"] == 12 and
              base64.b64decode(present[0]["base64"], validate=True) == b"uid://first\n", "actual generated bytes recover exactly")
        uid.write_bytes(b"x" * MAXIMUM_UID_BYTES)
        bounded = observe_sidecars(root, policy, hashes)
        check(bounded[0]["bytes"] == MAXIMUM_UID_BYTES and
              base64.b64decode(bounded[0]["base64"], validate=True) == b"x" * MAXIMUM_UID_BYTES, "exact UID byte bound")
        uid.write_bytes(b"x" * (MAXIMUM_UID_BYTES + 1))
        rejected(lambda: observe_sidecars(root, policy, hashes), "oversized UID is not partially accepted")
        uid.write_bytes(b"uid://first\n")
        def native_snapshot(files, count=1):
            return {"files": files, "compiled_source_count": count}
        snapshot_matches(native_snapshot({source: hashes[source]}), missing, hashes)
        check(True, "native snapshot preserves absence")
        rejected(lambda: snapshot_matches(native_snapshot({source: hashes[source], row["sidecar"]: "a"*64}), missing, hashes),
                 "late UID cannot satisfy absent snapshot")
        pin = native_snapshot({source: hashes[source], row["sidecar"]: present[0]["sha256"]})
        snapshot_matches(pin, present, hashes)
        check(True, "native snapshot preserves actual bytes")
        rejected(lambda: snapshot_matches(native_snapshot(pin["files"], 2), present, hashes), "wrong native compile count")
        rejected(lambda: snapshot_matches(native_snapshot({source: hashes[source]}), present, hashes), "generated UID missing from snapshot")
        rejected(lambda: snapshot_matches(native_snapshot({source: hashes[source], row["sidecar"]: "f"*64}), present, hashes),
                 "modified generated UID")
        rejected(lambda: snapshot_matches(native_snapshot({row["sidecar"]: present[0]["sha256"]}), present, hashes),
                 "source absent from native snapshot")
        rejected(lambda: snapshot_matches({}, present, hashes), "native files map missing")
        rejected(lambda: snapshot_matches(native_snapshot({source: "invalid"}), missing, hashes), "invalid native digest")
        other = "tools/csharp/Other.cs"
        rejected(lambda: snapshot_matches(native_snapshot(pin["files"], 2), present,
                                          {**hashes, other: "b"*64}), "noneligible protected source omitted")
        full = {**pin["files"], other: "b"*64}
        snapshot_matches(native_snapshot(full, 2), present, {**hashes, other: "b"*64})
        check(True, "all protected game sources bind, including ineligible existing sources")
        uid.unlink()
        uid.symlink_to(root / source)
        rejected(lambda: observe_sidecars(root, policy, hashes), "symbolic UID")
        rejected(lambda: game_paths(root), "symbolic UID in inventory")
        uid.unlink()
        uid.symlink_to(root / "missing")
        rejected(lambda: observe_sidecars(root, policy, hashes), "dangling symbolic UID")
        uid.unlink()
        uid.mkdir()
        rejected(lambda: observe_sidecars(root, policy, hashes), "directory sidecar")
        uid.rmdir()
        source_path = root / source
        source_path.unlink()
        source_path.symlink_to(root / "missing")
        rejected(lambda: file_bytes(root, source), "symbolic C# source")
        source_path.unlink()
        source_path.write_bytes(raw)
        link = root / "scripts/csharp/link"
        link.symlink_to(root / "tools/csharp", target_is_directory=True)
        rejected(lambda: game_paths(root), "symbolic source directory")
        link.unlink()
        tree = {source: sha}
        prototype = {"base_source_count": 1, "base_missing_sidecar_count": 1, "expected_source_count": 1,
                     "common_game_overlays": [], "candidate_runtime_overlays": [], "allowed": [row]}
        derived, tracked = derive(prototype, tree, "baseline")
        check(derived == tree and not tracked, "eligibility from exact source tree")
        changed = {**prototype, "allowed": []}
        rejected(lambda: derive(changed, tree, "baseline"), "omitted eligible source")
        changed = {**prototype, "allowed": [row, {**row, "sidecar": "tools/csharp/Unexpected.cs.uid"}]}
        rejected(lambda: derive(changed, tree, "baseline"), "arbitrary UID cannot be allowed")
        changed = {**prototype, "base_missing_sidecar_count": 0}
        rejected(lambda: derive(changed, {**tree, row["sidecar"]: "a"*40}, "baseline"), "tracked sidecar cannot become eligible")
        changed = {**prototype, "common_game_overlays": [{"path": source, "base_blob": "f"*40, "overlay_blob": sha}]}
        rejected(lambda: derive(changed, tree, "baseline"), "wrong overlay base")
        rejected(lambda: derive(prototype, tree, "other"), "unknown role")
        state = {"schema_version": 1, "phase": "before-import", "role": "baseline", "allowlist_sha256": "a"*64}
        state_matches(state, "baseline", "a"*64, "before-import")
        check(True, "state provenance")
        for key, value in (("role", "candidate"), ("phase", "after-import"), ("allowlist_sha256", "b"*64)):
            rejected(lambda key=key, value=value: state_matches({**state, key: value}, "baseline", "a"*64, "before-import"),
                     "changed state " + key)
        manifest = root / "protected.sha256"
        manifest.write_text(hashes[source] + "  " + source + "\n", encoding="utf-8")
        check(protected_hashes(manifest) == hashes, "existing source sha256 manifest")
        manifest.write_text((hashes[source] + "  " + source + "\n") * 2, encoding="utf-8")
        rejected(lambda: protected_hashes(manifest), "duplicate protected source")
    none, reports = validate_tracked_changes("baseline", [], ["tools/csharp/MigrationChecks.cs"], [])
    check("tools/csharp/MigrationChecks.cs" in none and not reports, "baseline exact fixture overlay before native")
    check(validate_tracked_changes("candidate", [], [], []) == ([], []), "candidate clean tracked boundary")
    rejected(lambda: validate_tracked_changes("candidate", [], ["tools/csharp/MigrationChecks.cs"], []),
             "candidate cannot modify its committed fixture")
    rejected(lambda: validate_tracked_changes("baseline", [], [RUNNER_REPORT], []),
             "runner report cannot change before a launcher attempt")
    first = ["terrain-island-invariants"]
    permitted, reports = validate_tracked_changes("candidate", first, [MODE_REPORTS[first[0]], RUNNER_REPORT], [])
    check(reports == sorted([MODE_REPORTS[first[0]], RUNNER_REPORT]), "only attempted mode report and runner receipt allowed")
    rejected(lambda: validate_tracked_changes("candidate", first, [MODE_REPORTS["sampling"]], []),
             "unattempted mode report rejected")
    rejected(lambda: validate_tracked_changes("candidate", first, ["textures/immutable.png"], []),
             "immutable tracked asset modification rejected")
    rejected(lambda: validate_tracked_changes("baseline", first, ["scripts/csharp/terrain/TerrainIslands.cs"], []),
             "baseline runtime modification rejected")
    rejected(lambda: validate_tracked_changes("candidate", first, [], [RUNNER_REPORT]),
             "staged generated report rejected")
    for role, modes in (("other", []), ("baseline", ["sampling"]),
                        ("candidate", ["terrain-island-invariants", "terrain-island-invariants"]),
                        ("candidate", ["terrain-island-invariants", "terrain-worker-settings"])):
        rejected(lambda role=role, modes=modes: allowed_tracked_changes(role, modes),
                 "unknown/reordered/repeated attempted mode")
    final_allowed, final_reports = allowed_tracked_changes("candidate", list(ROLE_MODES["candidate"]))
    check(len(final_reports) == 5 and final_allowed == final_reports, "full declared candidate report set only")
    save_new(output, {"passed": True, "checks": count, "scope": "Pure administrative parsing, eligibility, tracked-file boundary and temporary-file ownership controls; no Godot, game build or native acceptance."})
    print("ISLAND_UID_GUARD_CHECKS " + str(count))
    return 0

def main():
    args = sys.argv[1:]
    try:
        if len(args) == 2 and args[0] == "checks":
            return checks(args[1])
        if len(args) == 7 and args[0] == "before":
            before(args[1:])
        elif len(args) == 9 and args[0] == "after":
            after(args[1:])
        elif len(args) == 6 and args[0] == "state":
            state(args[1:])
        elif len(args) == 8 and args[0] == "bind":
            bind(args[1:])
        elif len(args) == 5 and args[0] == "tracked":
            tracked(args[1:])
        else:
            raise ValueError("Use checks OUTPUT, before PROJECT ROLE ALLOWLIST COMPILE SOURCES OUT, after PROJECT ROLE ALLOWLIST BEFORE COMPILE SOURCES OUT HASHES, state PROJECT ROLE ALLOWLIST AFTER OUT, bind PROJECT ROLE ALLOWLIST AFTER NATIVE_BEFORE NATIVE_AFTER OUT, or tracked PROJECT ROLE ATTEMPTS OUT")
        return 0
    except Exception as error:
        print("ISLAND_UID_GUARD_ERROR " + type(error).__name__ + ": " + str(error), file=sys.stderr)
        return 1

if __name__ == "__main__":
    sys.exit(main())
