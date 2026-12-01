#!/usr/bin/env python3
"""Package installed Ubuntu24 tools. No application checkout, compiler or game."""
import argparse
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import platform
import re
import shutil
import subprocess
import sys
import tarfile

GLIBC_NAMES = {
    "libc.so.6", "libm.so.6", "libmvec.so.1", "libdl.so.2", "libpthread.so.0",
    "librt.so.1", "libresolv.so.2", "libanl.so.1", "libutil.so.1",
    "libBrokenLocale.so.1", "libthread_db.so.1", "ld-linux-x86-64.so.2",
    "libnss_files.so.2", "libnss_dns.so.2", "libnss_compat.so.2", "libnss_hesiod.so.2",
}
MAX_UNCOMPRESSED = 256 * 1024 * 1024
MAX_ARCHIVE = 64 * 1024 * 1024
PACKAGE_SPEC = re.compile(r"[a-z0-9][a-z0-9+.-]+(?::[a-z0-9][a-z0-9-]*)?")
OWNERSHIP_RESOLUTIONS = []


def run(*args):
    return subprocess.check_output(args, text=True, stderr=subprocess.STDOUT).strip()


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def is_glibc(name):
    return name in GLIBC_NAMES or name.startswith("ld-linux-")


def elf(path):
    with path.open("rb") as stream:
        return stream.read(4) == b"\x7fELF"


def dependencies(path):
    result = []
    for line in run("ldd", str(path)).splitlines():
        if "not found" in line:
            raise RuntimeError("Missing installed dependency: " + line.strip())
        match = re.match(r"\s*(\S+)\s+=>\s+(/\S+)\s+\(", line)
        if match:
            result.append((match[1], Path(match[2])))
        else:
            match = re.match(r"\s*(/\S+)\s+\(", line)
            if match:
                result.append((Path(match[1]).name, Path(match[1])))
    return result


def ownership_lines(text, queried_path):
    """Diversion notices describe redirection, not an installed file owner."""
    owners, diversions = [], []
    for line in text.splitlines():
        if line.startswith(("diversion by ", "local diversion ")):
            diversions.append(line)
            continue
        packages, separator, claimed_path = line.rpartition(": ")
        if not separator or claimed_path != queried_path:
            continue
        values = packages.split(", ")
        if not values or not all(PACKAGE_SPEC.fullmatch(value) for value in values):
            continue
        owners.extend(values)
    return list(dict.fromkeys(owners)), diversions


def resolve_owner(choices, search, installed):
    """Pure lookup orchestration, with deterministic regression fixtures."""
    queries = []
    for candidate in choices:
        code, output = search(candidate)
        names, diversions = ownership_lines(output, candidate) if code == 0 else ([], [])
        valid = list(dict.fromkeys(value for name in names if (value := installed(name)) is not None))
        queries.append({"path": candidate, "search_exit": code, "owner_records": names,
                        "installed_owners": valid, "diversion_notices": diversions})
        if len(valid) > 1:
            raise RuntimeError("Ambiguous installed file ownership: " + json.dumps(queries))
        if valid:
            return {"package": valid[0], "matched_path": candidate, "queries": queries}
    raise RuntimeError("No genuine installed package owns an exact source path: " + json.dumps(queries))


def installed_package(name):
    process = subprocess.run(["dpkg-query", "-W", "-f=${binary:Package}\t${db:Status-Abbrev}", name],
                             text=True, capture_output=True)
    if process.returncode != 0:
        return None
    fields = process.stdout.rstrip("\n").split("\t")
    if len(fields) != 2 or fields[1].strip() != "ii" or not PACKAGE_SPEC.fullmatch(fields[0]):
        return None
    actual = fields[0]
    if (":" in name and actual != name) or (":" not in name and actual.split(":")[0] != name):
        return None
    return actual


def owner(path):
    # Attribute the actual copied binary first, then equivalent usr-merge
    # aliases. Never infer ownership from a diversion's package description.
    resolved = path.resolve(strict=True)
    choices = []
    for source in (resolved, path.absolute()):
        names = [str(source)]
        for old, new in (("/usr/lib/", "/lib/"), ("/usr/bin/", "/bin/"), ("/usr/sbin/", "/sbin/")):
            if str(source).startswith(old):
                names.append(new + str(source)[len(old):])
            elif str(source).startswith(new):
                names.append(old + str(source)[len(new):])
        for candidate in names:
            if candidate not in choices and Path(candidate).resolve(strict=False) == resolved:
                choices.append(candidate)

    def search(candidate):
        process = subprocess.run(["dpkg-query", "-S", "--", candidate], text=True, capture_output=True)
        return process.returncode, process.stdout

    result = resolve_owner(choices, search, installed_package)
    OWNERSHIP_RESOLUTIONS.append({"source": str(path), "resolved_source": str(resolved), **result})
    return result["package"]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    receipt = {"started_utc": datetime.now(timezone.utc).isoformat(), "passed": False,
               "package_ownership": OWNERSHIP_RESOLUTIONS,
               "scope": "Installed debugger packaging and Python self-test only; no application or inferior launched."}
    try:
        assert platform.machine() == "x86_64", "This private bundle targets Linux x86_64"
        release = Path("/etc/os-release").read_text()
        assert 'ID=ubuntu' in release and 'VERSION_ID="24.04"' in release
        assert sys.version_info[:2] == (3, 12), "Run the packager with /usr/bin/python3.12"
        tools = Path(__file__).resolve().parent
        stage = output / "staging" / "ubuntu24-gdb"
        stage.mkdir(parents=True, exist_ok=False)
        (stage / "bin").mkdir()
        (stage / "lib").mkdir()
        receipt.update({"host": release, "glibc": run("ldd", "--version"),
                        "gdb_configuration": run("/usr/bin/gdb", "--configuration"),
                        "gdb_version": run("/usr/bin/gdb", "--version"),
                        "patchelf_version": run("patchelf", "--version")})
        sources = []
        packages = {"gdb", "python3.12", "python3.12-minimal", "libpython3.12-stdlib", "libpython3.12-minimal"}

        def copy_file(source, destination):
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, destination)
            package = owner(source)
            packages.add(package)
            sources.append({"installed_path": str(source), "resolved_path": str(source.resolve()),
                            "package": package, "bundle_path": destination.relative_to(stage).as_posix(),
                            "installed_sha256": digest(source)})

        copy_file(Path("/usr/bin/gdb"), stage / "bin/gdb.real")
        copy_file(Path("/usr/bin/python3.12"), stage / "bin/python3.12")
        (stage / "bin/python").symlink_to("python3.12")
        # Preserve the native /usr prefix layout that GDB relocates. Exclude
        # only caches/tests, development config and unrelated GUI front ends.
        def ignore(_directory, names):
            return [name for name in names if name in {"__pycache__", "test", "tests", "idlelib", "tkinter", "turtledemo"}
                    or name.startswith("config-3.12-") or name.startswith("_tkinter")]
        shutil.copytree("/usr/lib/python3.12", stage / "lib/python3.12", ignore=ignore, symlinks=False)
        shutil.copytree("/usr/share/gdb", stage / "share/gdb", ignore=ignore, symlinks=False)
        if Path("/usr/share/source-highlight").is_dir():
            shutil.copytree("/usr/share/source-highlight", stage / "share/source-highlight", symlinks=False)
            data_file = next(path for path in Path("/usr/share/source-highlight").rglob("*") if path.is_file())
            packages.add(owner(data_file))
        native = [path for path in stage.rglob("*") if path.is_file() and not path.is_symlink() and elf(path)]
        pending = list(native)
        copied = {}
        excluded = {}
        while pending:
            item = pending.pop()
            for name, source in dependencies(item):
                if is_glibc(name):
                    excluded[name] = {"path": str(source), "sha256": digest(source)}
                    continue
                if "guile" in name:
                    raise RuntimeError("Unexpected Guile-enabled GDB requires a separately reviewed data relocation")
                if name in copied:
                    if copied[name] != source.resolve():
                        raise RuntimeError("Dependency SONAME resolved to different installed files: " + name)
                    continue
                destination = stage / "lib" / name
                copy_file(source, destination)
                copied[name] = source.resolve()
                native.append(destination)
                pending.append(destination)
        for path in native:
            relative = os.path.relpath(stage / "lib", path.parent)
            rpath = "$ORIGIN" if relative == "." else "$ORIGIN/" + relative
            run("patchelf", "--force-rpath", "--set-rpath", rpath, str(path))
            assert run("patchelf", "--print-rpath", str(path)) == rpath
            for name, source in dependencies(path):
                if not is_glibc(name) and not source.resolve().is_relative_to(stage):
                    raise RuntimeError("Patched dependency still resolves outside bundle: " + str(source))
        shutil.copy2(tools / "gdb", stage / "bin/gdb")
        (stage / "bin/gdb").chmod(0o755)
        shutil.copy2(tools / "selftest.py", stage / "share/gdb/private-bundle-selftest.py")
        package_rows = []
        for package in sorted(packages):
            package_rows.append(run("dpkg-query", "-W", "-f=${binary:Package}\t${Version}\t${Architecture}\t${source:Package}\t${source:Version}", package))
            copyright_file = Path("/usr/share/doc") / package.split(":")[0] / "copyright"
            if copyright_file.exists():
                destination = stage / "share/licenses" / (package.replace(":", "_") + ".copyright")
                destination.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(copyright_file, destination)
        receipt["package_versions"] = package_rows
        receipt["installed_binary_sources"] = sources
        receipt["excluded_host_glibc"] = excluded
        # Move before the self-test, including a space in the parent path, so
        # absolute build paths and incorrectly quoted launchers cannot pass.
        relocated = output / "relocated tools" / "ubuntu24-gdb"
        relocated.parent.mkdir()
        stage.rename(relocated)
        environment = dict(os.environ)
        for key in ("LD_LIBRARY_PATH", "PYTHONHOME", "PYTHONPATH"):
            environment[key] = "/nonexistent/original-inferior-" + key.lower()
        command = [str(relocated / "bin/gdb"), "--quiet", "--batch",
                   "--command=" + str(relocated / "share/gdb/private-bundle-selftest.py")]
        receipt["selftest"] = {"exit_code": None, "argv": command, "timed_out": False,
                               "inferior_started": False, "deadline_seconds": 45}
        with (output / "selftest.out.log").open("w") as stdout, (output / "selftest.err.log").open("w") as stderr:
            try:
                tested = subprocess.run(command, env=environment, stdout=stdout, stderr=stderr, timeout=45)
            except subprocess.TimeoutExpired:
                receipt["selftest"]["timed_out"] = True
                raise
        receipt["selftest"]["exit_code"] = tested.returncode
        text = (output / "selftest.out.log").read_text()
        errors = (output / "selftest.err.log").read_text()
        assert tested.returncode == 0 and not errors.strip(), "Relocated debugger self-test failed; inspect raw logs"
        assert '"passed": true' in text and "DEBUGGER_TOOLS_SELFTEST " in text
        provenance = dict(receipt)
        provenance.pop("passed")
        provenance["selftest_passed"] = True
        provenance["scope"] += " Final archive identity and overall status are in the external receipt.json."
        (relocated / "provenance.json").write_text(json.dumps(provenance, indent=2) + "\n")
        manifest = []
        for path in sorted(relocated.rglob("*")):
            if path.is_symlink():
                manifest.append({"path": path.relative_to(relocated).as_posix(), "symlink": os.readlink(path)})
            elif path.is_file():
                manifest.append({"path": path.relative_to(relocated).as_posix(), "bytes": path.stat().st_size,
                                 "sha256": digest(path), "mode": oct(path.stat().st_mode & 0o777)})
        receipt["uncompressed_file_bytes"] = sum(row.get("bytes", 0) for row in manifest)
        assert receipt["uncompressed_file_bytes"] <= MAX_UNCOMPRESSED, "Bundle exceeds 256MiB uncompressed cap"
        (relocated / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
        receipt["manifest_sha256"] = digest(relocated / "manifest.json")
        receipt["manifest_scope"] = "Every bundled file except manifest.json itself; provenance.json is included."
        temporary_archive = output / "ubuntu24-gdb-private.partial.tar.xz"
        with tarfile.open(temporary_archive, "w:xz", preset=6) as tar:
            tar.add(relocated, arcname="ubuntu24-gdb")
        assert temporary_archive.stat().st_size <= MAX_ARCHIVE, "Bundle exceeds 64MiB compressed cap"
        archive = output / "ubuntu24-gdb-private.tar.xz"
        temporary_archive.rename(archive)
        receipt["archive"] = {"name": archive.name, "bytes": archive.stat().st_size, "sha256": digest(archive)}
        receipt["passed"] = True
        print(json.dumps({"passed": True, "archive": receipt["archive"], "file_count": len(manifest)}))
        return 0
    except Exception as error:
        receipt["error"] = type(error).__name__ + ": " + str(error)
        print(receipt["error"], file=sys.stderr)
        return 1
    finally:
        receipt["completed_utc"] = datetime.now(timezone.utc).isoformat()
        (output / "receipt.json").write_text(json.dumps(receipt, indent=2) + "\n")


if __name__ == "__main__":
    sys.exit(main())
