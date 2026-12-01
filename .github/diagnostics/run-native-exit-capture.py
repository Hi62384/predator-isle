#!/usr/bin/env python3
"""One exact-source flight capture, then turn only after a complete clean flight.

This is an isolated diagnosis of already-recorded CI exit139 failures. It never
replaces an original gate result, builds/imports, forces GC, or disposes game
resources. GDB and inferior outcomes are recorded separately.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import resource
import shutil
import signal
import subprocess
import sys
import time
from datetime import datetime, timezone


EXPECTED_HEAD = "02a05351d30a07bbcb7a902ec0674329dc23cffe"
MEMORY_LIMIT = 2048 * 1024 * 1024
DEADLINE = 300
LOG_LIMIT = 32 * 1024 * 1024
MODES = {
    "terrain-flight": ["frame-pacing", "frame-pacing-fixture", "warm", "audit-ground",
                       "flight-evidence-label=terrain-flight"],
    "terrain-turn-settle": ["frame-pacing", "frame-pacing-fixture", "warm", "audit-ground",
                            "long-flight", "turn", "settle", "flight-evidence-label=terrain-turn-settle"],
}


def utc():
    return datetime.now(timezone.utc).isoformat()


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def save(path, value):
    temporary = path.with_suffix(path.suffix + ".tmp")
    temporary.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")
    temporary.replace(path)


def git(project, *args):
    return subprocess.check_output(["git", "-C", str(project), *args], text=True).strip()


def inputs(project, engine):
    pe = project / ".godot/mono/temp/bin/Debug/PredatorIsle.dll"
    pdb = pe.with_suffix(".pdb")
    head = git(project, "rev-parse", "HEAD")
    if head != EXPECTED_HEAD:
        raise RuntimeError("The diagnostic target must be the exact recorded CI10 commit")
    dirty = git(project, "status", "--porcelain", "--untracked-files=no")
    if dirty:
        raise RuntimeError("Tracked target inputs are modified: " + dirty)
    if not pe.is_file():
        raise RuntimeError("Build the exact target before capture; no assembly exists")
    sources = [p for folder in ("scripts/csharp", "tools/csharp") for p in (project / folder).rglob("*.cs")]
    if any(p.stat().st_mtime_ns > pe.stat().st_mtime_ns for p in sources):
        raise RuntimeError("Compiled target is older than its C# sources")
    if (project / "override.cfg").exists():
        raise RuntimeError("Unexpected runtime override.cfg")
    return {
        "head": head, "tree": git(project, "rev-parse", "HEAD^{tree}"),
        "assembly_sha256": sha(pe), "pdb_sha256": sha(pdb) if pdb.exists() else None,
        "engine_sha256": sha(engine), "project_sha256": sha(project / "project.godot"),
        "tracked_target_dirty": False, "csharp_source_count": len(sources),
    }


def proc_table():
    result = {}
    for entry in Path("/proc").iterdir():
        if not entry.name.isdigit():
            continue
        try:
            # /proc/PID/stat's comm can contain spaces and parentheses.
            fields = (entry / "stat").read_text().rsplit(")", 1)[1].split()
            result[int(entry.name)] = (int(fields[1]), int(fields[19]))
        except (FileNotFoundError, ProcessLookupError):
            pass
    return result


def owned_processes(root_pid, known):
    table = proc_table()
    if root_pid in table:
        known.setdefault(root_pid, table[root_pid][1])
    live = {pid for pid, birth in known.items() if pid in table and table[pid][1] == birth}
    while True:
        found = {pid for pid, (parent, _) in table.items() if parent in live} - live
        if not found:
            break
        for pid in found:
            known[pid] = table[pid][1]
        live.update(found)
    return live


def sample_memory(root_pid, known, engine):
    tree_bytes = 0
    godot_bytes = 0
    godot_pids = []
    for pid in owned_processes(root_pid, known):
        try:
            status = (Path("/proc") / str(pid) / "status").read_text()
            # Exact .NET8 Linux Process.PrivateMemorySize64 source is VmData.
            # Apply the same 2GiB bound to the entire owned tree as well as
            # recording the actual Godot inferior independently.
            match = re.search(r"^VmData:\s+(\d+)\s+kB$", status, re.MULTILINE)
            if not match and not re.search(r"^State:\s+[ZX]", status, re.MULTILINE):
                raise RuntimeError("Missing private-memory counter for live owned PID " + str(pid))
            amount = int(match.group(1)) * 1024 if match else 0
            tree_bytes += amount
            if (Path("/proc") / str(pid) / "exe").resolve(strict=True) == engine:
                godot_bytes += amount
                godot_pids.append(pid)
        except (FileNotFoundError, ProcessLookupError):
            pass
    return tree_bytes, godot_bytes, godot_pids


def stop_owned(process, known):
    # GDB may put the inferior in a different process group. Identify owned
    # descendants by PID plus starttime; never signal an unrelated/reused PID.
    for sig in (signal.SIGTERM, signal.SIGKILL):
        live = owned_processes(process.pid, known)
        for pid in sorted(live, key=lambda value: value == process.pid):
            try:
                # A pidfd binds the signal to this process even if the numeric
                # PID is reused between the identity check and signalling.
                descriptor = os.pidfd_open(pid)
                try:
                    current = proc_table().get(pid)
                    if current is not None and current[1] == known[pid]:
                        signal.pidfd_send_signal(descriptor, sig)
                finally:
                    os.close(descriptor)
            except ProcessLookupError:
                pass
        if sig == signal.SIGTERM:
            until = time.monotonic() + 5
            while time.monotonic() < until and owned_processes(process.pid, known):
                time.sleep(0.1)
    process.wait(timeout=10)


def no_core():
    # The diagnostic publishes bounded textual stacks, never a heap/core dump.
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))


def capture(project, engine, gdb, commands, output, mode, before):
    directory = output / mode
    directory.mkdir()
    log = directory / "gdb-and-child.log"
    engine_log = directory / "engine.log"
    report = project / "data" / ("csharp_check_" + mode + "_latest.json")
    original = report.read_bytes() if report.exists() else None
    original_stat = report.stat() if report.exists() else None
    if original is not None:
        (directory / "original-latest.json").write_bytes(original)
    arguments = [str(engine), "--path", str(project), "--log-file", str(engine_log),
                 "--audio-driver", "Dummy", "--headless", "--max-fps", "60",
                 "res://tools/csharp/terrain_flight_observed.tscn", "--", *MODES[mode]]
    command = [str(gdb), "--nx", "--quiet", "--batch", "--return-child-result",
               "--command=" + str(commands), "--args", *arguments]
    record = {"mode": mode, "started_utc": utc(), "godot_argv": arguments,
              "debugger_argv": command, "deadline_seconds": DEADLINE,
              "memory_limit_bytes": MEMORY_LIMIT, "log_limit_bytes": LOG_LIMIT,
              "input_identity": before, "actual_inferior_exit_code": None,
              "actual_inferior_exit_signal": None, "gdb_exit_code": None,
              "timed_out": False, "memory_limit_exceeded": False,
              "incomplete_reason": "", "clean": False, "runtime_error_lines": [],
              "semantic_passed": False, "semantic_identity_matches": False,
              "inputs_unchanged": False, "report_restored": False, "engine_log_present": False}
    save(directory / "receipt.json", record)
    process = None
    known = {}
    peak_tree = peak_godot = 0
    godot_pids = set()
    began = time.monotonic()
    try:
        report.unlink(missing_ok=True)
        with log.open("wb") as stream:
            process = subprocess.Popen(command, cwd=project, stdout=stream, stderr=subprocess.STDOUT,
                                       start_new_session=True, preexec_fn=no_core)
            while process.poll() is None:
                tree_bytes, child_bytes, children = sample_memory(process.pid, known, engine)
                peak_tree = max(peak_tree, tree_bytes)
                peak_godot = max(peak_godot, child_bytes)
                godot_pids.update(children)
                if time.monotonic() - began > DEADLINE:
                    record["timed_out"] = True
                    record["incomplete_reason"] = "Owned debugger/inferior exceeded original 300-second mode deadline"
                    break
                if tree_bytes > MEMORY_LIMIT:
                    record["memory_limit_exceeded"] = True
                    record["incomplete_reason"] = "Owned process tree exceeded original 2GiB private-memory bound"
                    break
                if log.stat().st_size + (engine_log.stat().st_size if engine_log.exists() else 0) > LOG_LIMIT:
                    record["incomplete_reason"] = "Text capture exceeded 32MiB bound"
                    break
                time.sleep(0.5)
            if process.poll() is None or owned_processes(process.pid, known):
                if not record["incomplete_reason"]:
                    record["incomplete_reason"] = "Debugger exited with owned descendants still present"
                stop_owned(process, known)
            record["gdb_exit_code"] = process.wait()
    except Exception as error:
        record["incomplete_reason"] = type(error).__name__ + ": " + str(error)
        if process is not None:
            try:
                stop_owned(process, known)
            except Exception as cleanup_error:
                record["cleanup_error"] = type(cleanup_error).__name__ + ": " + str(cleanup_error)
            finally:
                record["gdb_exit_code"] = process.poll()
    finally:
        try:
            text = log.read_text(errors="replace") if log.exists() else ""
            child_exit = re.findall(r"^NATIVE_DIAGNOSTIC_EXIT code=(-?\d+)$", text, re.MULTILINE)
            child_signal = re.findall(r"^NATIVE_DIAGNOSTIC_SIGNAL signal=(\d+)$", text, re.MULTILINE)
            if len(child_exit) == 1 and not child_signal:
                record["actual_inferior_exit_code"] = int(child_exit[0])
            elif len(child_signal) == 1 and not child_exit:
                record["actual_inferior_exit_signal"] = int(child_signal[0])
            else:
                record["incomplete_reason"] = record["incomplete_reason"] or "No unique terminal inferior outcome"
            if "NATIVE_DIAGNOSTIC_INCOMPLETE" in text:
                record["incomplete_reason"] = record["incomplete_reason"] or "Debugger reported snapshot limit or unexpected stop"
            record["signal_snapshot_count"] = len(re.findall(r"^NATIVE_SIGNAL_SNAPSHOT ", text, re.MULTILINE))
            record["engine_log_present"] = engine_log.exists() and engine_log.stat().st_size > 0
            for source in (log, engine_log):
                if not source.exists():
                    continue
                for number, line in enumerate(source.read_text(errors="replace").splitlines(), 1):
                    if any(word in line for word in ("ERROR:", "SCRIPT ERROR", "Assertion failed", "Parse Error", "Unhandled exception",
                                                    "FATAL", "Disposable not registered", "resources still in use at exit",
                                                    "RID allocations", "RID allocation", "leaked at exit", "ObjectDB instances leaked")):
                        record["runtime_error_lines"].append({"file": source.name, "line": number, "text": line})
            if report.exists():
                archived = directory / "semantic.json"
                shutil.copy2(report, archived)
                try:
                    semantic = json.loads(archived.read_text())
                    record["semantic_passed"] = semantic.get("passed") is True
                    record["semantic_checks"] = semantic.get("checks")
                    record["semantic_assembly_identity"] = semantic.get("assembly_identity")
                    record["semantic_identity_matches"] = semantic.get("mode") == mode and \
                        semantic.get("assembly_sha256") == before["assembly_sha256"]
                except (ValueError, KeyError, AttributeError) as error:
                    record["semantic_error"] = str(error)
            else:
                record["semantic_error"] = "No fresh semantic result was produced"
        except Exception as error:
            record["capture_readback_error"] = type(error).__name__ + ": " + str(error)
            record["incomplete_reason"] = record["incomplete_reason"] or "Capture readback failed"
        finally:
            try:
                if original is None:
                    report.unlink(missing_ok=True)
                    record["report_restored"] = not report.exists()
                else:
                    report.write_bytes(original)
                    os.chmod(report, original_stat.st_mode)
                    os.utime(report, ns=(original_stat.st_atime_ns, original_stat.st_mtime_ns))
                    record["report_restored"] = report.read_bytes() == original and \
                        report.stat().st_mode == original_stat.st_mode and \
                        report.stat().st_mtime_ns == original_stat.st_mtime_ns
            except Exception as error:
                record["restoration_error"] = type(error).__name__ + ": " + str(error)
                record["incomplete_reason"] = record["incomplete_reason"] or "Original latest report restoration failed"
        record["completed_utc"] = utc()
        record["wall_seconds"] = time.monotonic() - began
        record["sampled_peak_tree_private_bytes"] = peak_tree
        record["sampled_peak_godot_private_bytes"] = peak_godot
        record["observed_godot_pids"] = sorted(godot_pids)
        record["private_memory_definition"] = "/proc/PID/status VmData, as .NET8 Linux Process.PrivateMemorySize64; 500ms samples"
        try:
            record["input_identity_after"] = inputs(project, engine)
            record["inputs_unchanged"] = record["input_identity_after"] == before
            record["artifact_sha256"] = {p.name: sha(p) for p in directory.iterdir()
                                         if p.is_file() and p.name != "receipt.json"}
        except Exception as error:
            record["postflight_identity_error"] = type(error).__name__ + ": " + str(error)
            record["incomplete_reason"] = record["incomplete_reason"] or "Postflight identity verification failed"
        record["clean"] = record["actual_inferior_exit_code"] == 0 and \
            record["actual_inferior_exit_signal"] is None and record["gdb_exit_code"] == 0 and \
            not record["incomplete_reason"] and not record["runtime_error_lines"] and \
            record.get("semantic_passed", False) and record.get("semantic_identity_matches", False) and \
            record["inputs_unchanged"] and record["report_restored"] and record["engine_log_present"] and bool(godot_pids)
        save(directory / "receipt.json", record)
    return record


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", type=Path, required=True)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--commands", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    project, engine, commands, output = [p.resolve() for p in (args.project, args.godot, args.commands, args.output)]
    output.mkdir(parents=True, exist_ok=False)
    receipt = {"scope": "Isolated diagnostic of preserved CI10 native exit139; never substitutes original acceptance result",
               "original_run_id": 46613437145, "original_job_id": 142524237981,
               "target_commit": EXPECTED_HEAD, "records": [], "started_utc": utc(),
               "original_failure_pe_sha256": "674914b03ee6988fda95bd78148159fc33e46180fb2b51b765f15618006b1535",
               "environment": {k: os.environ.get(k) for k in ("DOTNET_ROOT", "DOTNET_ROLL_FORWARD", "GODOT_BIN",
                    "PREDATOR_ISLE_TEST_MEMORY_MIB", "PREDATOR_ISLE_TEST_RENDER_METHOD")}}
    try:
        receipt["diagnostic_script_sha256"] = sha(Path(__file__))
        receipt["gdb_commands_sha256"] = sha(commands)
        receipt["controller_commit"] = git(Path(__file__).parent, "rev-parse", "HEAD")
        gdb_path = shutil.which("gdb")
        if not gdb_path:
            raise RuntimeError("gdb is unavailable")
        gdb = Path(gdb_path).resolve()
        receipt["gdb_sha256"] = sha(gdb)
        receipt["gdb_version"] = subprocess.check_output([str(gdb), "--version"], text=True).splitlines()[0]
        receipt["dotnet_info"] = subprocess.check_output(["dotnet", "--info"], cwd=project, text=True)
        before = inputs(project, engine)
        receipt["input_identity"] = before
        shutil.copy2(commands, output / "capture.gdb")
        for mode in MODES:
            record = capture(project, engine, gdb, commands, output, mode, before)
            receipt["records"].append(record)
            save(output / "receipt.json", receipt)
            print(mode, "clean diagnostic" if record["clean"] else "failure or incomplete capture", flush=True)
            if not record["clean"]:
                break
        receipt["all_captures_clean"] = len(receipt["records"]) == 2 and all(r["clean"] for r in receipt["records"])
        receipt["interpretation"] = "Debugger did not reproduce preserved failures" if receipt["all_captures_clean"] else \
            "Inspect actual inferior signal/exit and stacks; debugger return code is a separate outcome"
        return 0 if receipt["all_captures_clean"] else 1
    except Exception as error:
        receipt["setup_or_capture_error"] = type(error).__name__ + ": " + str(error)
        return 1
    finally:
        receipt["completed_utc"] = utc()
        save(output / "receipt.json", receipt)


if __name__ == "__main__":
    sys.exit(main())
