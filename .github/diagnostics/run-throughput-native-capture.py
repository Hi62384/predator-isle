#!/usr/bin/env python3
"""One bounded original six-label throughput sequence; stop at first unclean capture.

Game inputs and benchmark assertions are validated by the separate C# utility.
The published native-exit helper supplies unchanged process ownership, memory
sampling, core suppression and cleanup. No builds/imports or performance gate
run here, and no old latest-report file is read, removed or rewritten.
"""
import argparse
import importlib.util
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import time


SHARED_SHA = "287295ae18228e005d284f13c25ca11bf326a4e866ac2f761a9ad9e07a5454cc"
COMMAND_SHA = "1c7f57d54f2a538d2e484d6dc4278604730ae7cddcdd196442b2e8643b1881e1"
MEMORY_LIMIT = 2048 * 1024 * 1024
LOG_LIMIT = 32 * 1024 * 1024
DEADLINE = 180
ORDER = ("baseline-1", "candidate-1", "candidate-2", "baseline-2", "baseline-3", "candidate-3")


def controller(shared, validator, command, arguments, output):
    """Only launch the pure C# verifier; Python does not reinterpret its checks."""
    argv = ["dotnet", str(validator), command]
    for name, value in arguments.items():
        argv.extend(["--" + name, str(value)])
    argv.extend(["--output", str(output)])
    process = subprocess.Popen(argv, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                               text=True, start_new_session=True)
    known = {}
    try:
        stdout, stderr = process.communicate(timeout=30)
    except BaseException:
        shared.stop_owned(process, known)
        raise
    finally:
        if process.poll() is None or shared.owned_processes(process.pid, known):
            shared.stop_owned(process, known)
    output.with_suffix(".controller.out.log").write_text(stdout, encoding="utf-8")
    output.with_suffix(".controller.err.log").write_text(stderr, encoding="utf-8")
    value = json.loads(output.read_text()) if output.exists() else {"passed": False, "error": "No fresh C# controller report"}
    return {"exit_code": process.returncode, "passed": process.returncode == 0 and value.get("passed") is True,
            "report": value}


def capture(shared, project, role, engine, gdb, commands, validator, output, label, before):
    directory = output / label
    directory.mkdir()
    log, engine_log = directory / "gdb-and-child.log", directory / "engine.log"
    arguments = [str(engine), "--headless", "--path", str(project), "--audio-driver", "Dummy",
                 "--max-fps", "60", "--log-file", str(engine_log),
                 "res://tools/csharp/terrain_throughput_check.tscn", "--", "benchmark-label=" + label]
    command = [str(gdb), "--nx", "--quiet", "--batch", "--return-child-result",
               "--command=" + str(commands), "--args", *arguments]
    record = {"label": label, "role": role, "started_utc": shared.utc(),
              "godot_argv": arguments, "debugger_argv": command,
              "deadline_seconds": DEADLINE, "memory_limit_bytes": MEMORY_LIMIT,
              "memory_limit_scope": "Diagnostic owned-process-tree bound, not an original throughput performance gate",
              "log_limit_bytes": LOG_LIMIT, "input_identity_file": str(before),
              "gdb_and_child_log": str(log), "engine_log": str(engine_log),
              "actual_inferior_exit_code": None, "actual_inferior_exit_signal": None,
              "gdb_exit_code": None, "incomplete_reason": "", "cleanup_complete": False,
              "timed_out": False, "memory_limit_exceeded": False, "clean": False}
    shared.save(directory / "capture.json", record)
    # Every inferior gets a fresh prelaunch check against the original target
    # identity, while the original two PE/PDB copies remain the cohort archive.
    preflight_path = directory / "before.json"
    try:
        preflight = controller(shared, validator, "snapshot", {
            "project": project, "engine": engine, "role": role, "expected": before}, preflight_path)
        record["preflight_identity_file"] = str(preflight_path)
        if not preflight["passed"]:
            raise RuntimeError("C# prelaunch identity rejected this process")
    except Exception as error:
        record["incomplete_reason"] = "No engine launched: " + type(error).__name__ + ": " + str(error)
        record["completed_utc"] = shared.utc()
        shared.save(directory / "capture.json", record)
        shared.save(directory / "receipt.json", record)
        return record
    process = None
    known = {}
    peak_tree = peak_godot = 0
    godot_pids = set()
    began = time.monotonic()
    try:
        with log.open("xb") as stream:
            process = subprocess.Popen(command, cwd=project, stdout=stream, stderr=subprocess.STDOUT,
                                       start_new_session=True, preexec_fn=shared.no_core)
            while process.poll() is None:
                tree_bytes, child_bytes, children = shared.sample_memory(process.pid, known, engine)
                peak_tree = max(peak_tree, tree_bytes)
                peak_godot = max(peak_godot, child_bytes)
                godot_pids.update(children)
                if time.monotonic() - began > DEADLINE:
                    record["timed_out"] = True
                    record["incomplete_reason"] = "Owned debugger/inferior exceeded the unchanged 180-second process ceiling"
                    break
                if tree_bytes > MEMORY_LIMIT:
                    record["memory_limit_exceeded"] = True
                    record["incomplete_reason"] = "Owned process tree exceeded the 2GiB diagnostic private-memory bound"
                    break
                if log.stat().st_size + (engine_log.stat().st_size if engine_log.exists() else 0) > LOG_LIMIT:
                    record["incomplete_reason"] = "Text capture exceeded 32MiB bound"
                    break
                time.sleep(0.5)
            if process.poll() is None or shared.owned_processes(process.pid, known):
                if not record["incomplete_reason"]:
                    record["incomplete_reason"] = "Debugger exited with owned descendants still present"
                shared.stop_owned(process, known)
            record["gdb_exit_code"] = process.wait()
            record["cleanup_complete"] = not shared.owned_processes(process.pid, known)
    except Exception as error:
        record["incomplete_reason"] = type(error).__name__ + ": " + str(error)
        if process is not None:
            try:
                shared.stop_owned(process, known)
                record["cleanup_complete"] = not shared.owned_processes(process.pid, known)
            except Exception as cleanup_error:
                record["cleanup_error"] = type(cleanup_error).__name__ + ": " + str(cleanup_error)
            finally:
                record["gdb_exit_code"] = process.poll()
    finally:
        total_text = (log.stat().st_size if log.exists() else 0) + (engine_log.stat().st_size if engine_log.exists() else 0)
        if total_text > LOG_LIMIT:
            record["incomplete_reason"] = record["incomplete_reason"] or "Final text capture exceeded 32MiB bound"
        elapsed = time.monotonic() - began
        if elapsed > DEADLINE:
            record["timed_out"] = True
            record["incomplete_reason"] = record["incomplete_reason"] or "Final process elapsed time exceeded180seconds"
        # Same native terminal-marker interpretation as the existing wrapper;
        # CoreCLR-handled signal snapshots are not invented child exit codes.
        text = log.read_text(errors="replace") if log.exists() else ""
        exits = re.findall(r"^NATIVE_DIAGNOSTIC_EXIT code=(-?\d+)$", text, re.MULTILINE)
        signals = re.findall(r"^NATIVE_DIAGNOSTIC_SIGNAL signal=(\d+)$", text, re.MULTILINE)
        if len(exits) == 1 and not signals:
            record["actual_inferior_exit_code"] = int(exits[0])
        elif len(signals) == 1 and not exits:
            record["actual_inferior_exit_signal"] = int(signals[0])
        else:
            record["incomplete_reason"] = record["incomplete_reason"] or "No unique terminal inferior outcome"
        if "NATIVE_DIAGNOSTIC_INCOMPLETE" in text:
            record["incomplete_reason"] = record["incomplete_reason"] or "Debugger snapshot limit or unexpected stop"
        record["signal_snapshot_count"] = len(re.findall(r"^NATIVE_SIGNAL_SNAPSHOT ", text, re.MULTILINE))
        record["completed_utc"] = shared.utc()
        record["wall_seconds"] = elapsed
        record["sampled_peak_tree_private_bytes"] = peak_tree
        record["sampled_peak_godot_private_bytes"] = peak_godot
        record["observed_godot_pids"] = sorted(godot_pids)
        record["private_memory_definition"] = "/proc/PID/status VmData, as .NET8 Linux Process.PrivateMemorySize64; 500ms samples"
        shared.save(directory / "capture.json", record)
        # Run afterguards even after a native crash. This is deliberately
        # stronger evidence collection than the failed original shell pipeline.
        try:
            checked = controller(shared, validator, "validate", {
                "project": project, "engine": engine, "role": role, "label": label,
                "before": preflight_path, "capture": directory / "capture.json"}, directory / "validation.json")
            record["csharp_validation_exit_code"] = checked["exit_code"]
            record["validation"] = checked["report"]
            record["clean"] = checked["passed"]
        except Exception as error:
            record["validation_error"] = type(error).__name__ + ": " + str(error)
            record["clean"] = False
        record["artifact_sha256"] = {p.name: shared.sha(p) for p in directory.iterdir()
                                     if p.is_file() and p.name != "receipt.json"}
        shared.save(directory / "receipt.json", record)
    return record


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--godot", type=Path, required=True)
    parser.add_argument("--commands", type=Path, required=True)
    parser.add_argument("--validator", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    projects = {"baseline": args.baseline.resolve(), "candidate": args.candidate.resolve()}
    engine, commands, validator, output = [p.resolve() for p in (args.godot, args.commands, args.validator, args.output)]
    helper = Path(__file__).with_name("run-native-exit-capture.py")
    import hashlib
    if hashlib.sha256(helper.read_bytes()).hexdigest() != SHARED_SHA:
        raise RuntimeError("Published native ownership helper changed")
    spec = importlib.util.spec_from_file_location("published_native_capture", helper)
    shared = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(shared)
    output.mkdir(parents=True, exist_ok=False)
    receipt = {"scope": "Bounded native throughput diagnosis only; no performance acceptance or timing aggregate",
               "original_run_id": 46629207338, "original_job_id": 142578952499,
               "original_failed_label": "baseline-3", "original_failed_exit_code": 139,
               "original_historical_pe_sha256": "3bebd66bc01e1d6ed41ea3404a0515fd924f639f73d54f62c32d039c426878fc",
               "original_candidate_pe_sha256": "ef7c892519b51edf5db1c528daa29ea77446877eb1e47549b0d7fa37b781ec48",
               "order": list(ORDER), "records": [], "started_utc": shared.utc(),
               "environment": {k: os.environ.get(k) for k in ("DOTNET_ROOT", "DOTNET_ROLL_FORWARD", "GODOT_BIN",
                    "PREDATOR_ISLE_TEST_MEMORY_MIB", "PREDATOR_ISLE_TEST_RENDER_METHOD", "DOTNET_EnableEventPipe", "CORECLR_ENABLE_PROFILING")}}
    try:
        if shared.sha(commands) != COMMAND_SHA:
            raise RuntimeError("Existing bounded GDB command file changed")
        receipt["controller_commit"] = shared.git(Path(__file__).parent, "rev-parse", "HEAD")
        receipt["orchestrator_sha256"] = shared.sha(Path(__file__))
        receipt["shared_native_helper_sha256"] = shared.sha(helper)
        receipt["gdb_commands_sha256"] = shared.sha(commands)
        receipt["csharp_validator_sha256"] = shared.sha(validator)
        gdb_path = shutil.which("gdb")
        if not gdb_path:
            raise RuntimeError("gdb is unavailable")
        gdb = Path(gdb_path).resolve()
        receipt["gdb_sha256"] = shared.sha(gdb)
        receipt["gdb_version"] = subprocess.check_output([str(gdb), "--version"], text=True).splitlines()[0]
        receipt["dotnet_info"] = subprocess.check_output(["dotnet", "--info"], cwd=projects["candidate"], text=True)
        shutil.copy2(commands, output / "capture.gdb")
        before = {}
        for role, project in projects.items():
            identity_dir = output / "inputs" / role
            identity_dir.mkdir(parents=True)
            before[role] = identity_dir / "identity.json"
            checked = controller(shared, validator, "snapshot", {"project": project, "engine": engine, "role": role}, before[role])
            if not checked["passed"]:
                raise RuntimeError("C# initial identity check failed for " + role)
            # One exact rebuilt PE/PDB per target, not one copy per process.
            for suffix in ("dll", "pdb"):
                shutil.copy2(project / (".godot/mono/temp/bin/Debug/PredatorIsle." + suffix), identity_dir / ("PredatorIsle." + suffix))
        for label in ORDER:
            role = label.split("-", 1)[0]
            record = capture(shared, projects[role], role, engine, gdb, commands, validator, output, label, before[role])
            receipt["records"].append(record)
            shared.save(output / "receipt.json", receipt)
            print(label, "clean diagnostic" if record["clean"] else "stopped: failure or incomplete capture", flush=True)
            if not record["clean"]:
                break
        receipt["all_captures_clean"] = len(receipt["records"]) == len(ORDER) and all(r["clean"] for r in receipt["records"])
        receipt["not_started"] = list(ORDER[len(receipt["records"]):])
        receipt["interpretation"] = "Debugger did not reproduce the preserved throughput failure" if receipt["all_captures_clean"] else \
            "Inspect the first unclean native outcome and stacks; no later game process was launched"
        return 0 if receipt["all_captures_clean"] else 1
    except Exception as error:
        receipt["setup_or_capture_error"] = type(error).__name__ + ": " + str(error)
        return 1
    finally:
        receipt["completed_utc"] = shared.utc()
        shared.save(output / "receipt.json", receipt)


if __name__ == "__main__":
    sys.exit(main())
