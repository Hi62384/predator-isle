#!/usr/bin/env python3
"""Serialize bounded jobs. Only signal the process group this runner created.

Receipts are atomic and emitted after group cleanup and lock release, including
lock-wait cancellation and launch failure. Never unlink the shared lock.
"""
import argparse
import fcntl
import json
import os
from pathlib import Path
import signal
import subprocess
import time
import shutil


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--receipt', required=True)
    parser.add_argument('--cancel-file', required=True)
    parser.add_argument('--timeout', type=float, default=900)
    parser.add_argument('cmd', nargs=argparse.REMAINDER)
    args = parser.parse_args()
    command = args.cmd[1:] if args.cmd and args.cmd[0] == '--' else args.cmd
    if not command:
        parser.error('A command is required after --')
    receipt_path = Path(args.receipt).resolve()
    cancel_path = Path(args.cancel_file).resolve()
    if receipt_path == cancel_path:
        parser.error('Receipt and cancel paths must differ')
    requested = {'signal': None}
    def on_signal(number, _frame):
        requested['signal'] = number
    signal.signal(signal.SIGTERM, on_signal)
    signal.signal(signal.SIGINT, on_signal)
    record = dict(command=command, exit_code=None, reason='not_started', peak_rss=0,
                  elapsed_seconds=0.0, cleanup_complete=True,
                  terminal_receipt_stage='after_release')
    lock = None
    acquired = False
    process = None
    started = time.monotonic()
    job_started = None

    def group_members():
        if process is None:
            return []
        members = []
        for entry in Path('/proc').iterdir():
            if not entry.name.isdigit():
                continue
            try:
                # Comm may contain spaces or parentheses. Fields after final )
                # begin with state, ppid, pgrp. Ignore reaped/zombie processes.
                fields = (entry / 'stat').read_text().rsplit(')', 1)[1].split()
                if fields[0] != 'Z' and int(fields[2]) == process.pid:
                    members.append(int(entry.name))
            except (OSError, ValueError, IndexError):
                continue
        return members

    def resident_bytes(pid):
        try:
            return int(Path(f'/proc/{pid}/statm').read_text().split()[1]) * os.sysconf('SC_PAGE_SIZE')
        except (OSError, ValueError, IndexError):
            return 0

    def available_memory():
        for line in Path('/proc/meminfo').read_text().splitlines():
            if line.startswith('MemAvailable:'):
                return int(line.split()[1]) * 1024
        return 0

    def signal_group(sig):
        if process is not None:
            try:
                os.killpg(process.pid, sig)
            except ProcessLookupError:
                pass

    try:
        lock = open('/workspace/shared/animal_heavy_render.lock', 'a+')
        # Allow already-waiting representative corrections to acquire between batch jobs.
        if '_batch' in receipt_path.name: time.sleep(0.7)
        while not acquired:
            if cancel_path.exists() or requested['signal'] is not None:
                record['reason'] = 'cancelled_waiting'
                break
            if time.monotonic() - started > 900:
                record['reason'] = 'lock_timeout'
                break
            try:
                fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
                acquired = True
            except BlockingIOError:
                time.sleep(0.25)
        if acquired:
            env = os.environ.copy()
            env.update(OMP_NUM_THREADS='2', OPENBLAS_NUM_THREADS='2', MKL_NUM_THREADS='2')
            for key in ['XDG_DATA_HOME', 'XDG_CONFIG_HOME', 'XDG_CACHE_HOME']:
                path = Path('/tmp/alien_generator_runtime') / key
                path.mkdir(parents=True, exist_ok=True)
                env[key] = str(path)
            # Child inherits the restricted affinity. Avoid a preexec_fn in a
            # possibly threaded caller. This guard is a dedicated process.
            if hasattr(os, 'sched_getaffinity'):
                os.sched_setaffinity(0, sorted(os.sched_getaffinity(0))[:2])
            process = subprocess.Popen(command, env=env, start_new_session=True)
            record['pid'] = process.pid
            job_started = time.monotonic()
            record['reason'] = 'completed'
            while process.poll() is None:
                rss = 0
                for member in group_members():
                    rss += resident_bytes(member)
                record['peak_rss'] = max(record['peak_rss'], rss)
                if cancel_path.exists() or requested['signal'] is not None:
                    record['reason'] = 'cancelled'
                elif rss > 950 * 1024 ** 2:
                    record['reason'] = 'rss_limit'
                elif time.monotonic() - job_started > args.timeout:
                    record['reason'] = 'timeout'
                elif available_memory() < 1024 ** 3:
                    record['reason'] = 'memory_floor'
                elif shutil.disk_usage(os.getcwd()).free < 250 * 1024 ** 2:
                    record['reason'] = 'disk_floor'
                if record['reason'] != 'completed':
                    break
                time.sleep(0.25)
    except Exception as error:
        record['reason'] = 'runner_error'
        record['error'] = f'{type(error).__name__}: {error}'
    finally:
        if process is not None:
            signal_group(signal.SIGTERM)
            deadline = time.monotonic() + 5.0
            while group_members() and time.monotonic() < deadline:
                time.sleep(0.05)
            if group_members():
                signal_group(signal.SIGKILL)
            try:
                process.wait(timeout=5.0)
            except subprocess.TimeoutExpired:
                record['reason'] = 'cleanup_timeout'
            deadline = time.monotonic() + 5.0
            while group_members() and time.monotonic() < deadline:
                time.sleep(0.05)
            record['cleanup_complete'] = not group_members()
            record['exit_code'] = process.returncode
            if not record['cleanup_complete']:
                record['reason'] = 'cleanup_incomplete'
        record['elapsed_seconds'] = time.monotonic() - (job_started or started)
        record['total_elapsed_seconds'] = time.monotonic() - started
        if lock is not None:
            if acquired:
                fcntl.flock(lock, fcntl.LOCK_UN)
            lock.close()
        receipt_path.parent.mkdir(parents=True, exist_ok=True)
        temporary = receipt_path.with_name(receipt_path.name + f'.{os.getpid()}.tmp')
        temporary.write_text(json.dumps(record, indent=2) + '\n')
        os.replace(temporary, receipt_path)
    return record['exit_code'] if record['reason'] == 'completed' and record['exit_code'] is not None else 93


if __name__ == '__main__':
    raise SystemExit(main())
