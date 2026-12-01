#!/usr/bin/env python3
# Execution transport only. The unchanged strict C# capture owns native exit,
# errors, freshness, source and limits; the separate C# binding owns explicitly
# instrumented diagnostic validation. There is no performance aggregation.
import datetime, hashlib, json, os, pathlib, signal, subprocess, sys

def sha(path):
    return hashlib.sha256(pathlib.Path(path).read_bytes()).hexdigest()

def utc():
    return datetime.datetime.now(datetime.timezone.utc).isoformat()

def save(path, data):
    path = pathlib.Path(path)
    temporary = pathlib.Path(str(path) + '.tmp')
    with temporary.open('x', encoding='utf-8') as target:
        target.write(json.dumps(data, indent=2) + '\n')
    temporary.replace(path)

def owned(argv, cwd, stdout_path, stderr_path, seconds, receipt_path, metadata=None):
    row = {'argv': argv, 'started_utc': utc(), 'completed_utc': None,
           'pid': None, 'exit_code': None, 'exception': None,
           'owned_process_joined': False, 'cleanup_errors': []}
    row.update(metadata or {})
    save(receipt_path, row)
    process = None
    try:
        with pathlib.Path(stdout_path).open('x') as stdout, pathlib.Path(stderr_path).open('x') as stderr:
            process = subprocess.Popen(argv, cwd=cwd, stdout=stdout, stderr=stderr, start_new_session=True)
            try:
                row['pid'] = process.pid
                save(receipt_path, row)
                row['exit_code'] = process.wait(timeout=seconds)
                row['owned_process_joined'] = True
            except subprocess.TimeoutExpired:
                row['exception'] = 'Owned transport process exceeded its separate ' + str(seconds) + '-second bound.'
            finally:
                if process.poll() is None:
                    try:
                        os.killpg(process.pid, signal.SIGTERM)
                    except ProcessLookupError:
                        pass
                    except Exception as error:
                        row['cleanup_errors'].append(type(error).__name__ + ': ' + str(error))
                    try:
                        row['exit_code'] = process.wait(timeout=5)
                        row['owned_process_joined'] = True
                    except subprocess.TimeoutExpired:
                        try:
                            os.killpg(process.pid, signal.SIGKILL)
                        except ProcessLookupError:
                            pass
                        except Exception as error:
                            row['cleanup_errors'].append(type(error).__name__ + ': ' + str(error))
                        try:
                            row['exit_code'] = process.wait(timeout=5)
                            row['owned_process_joined'] = True
                        except subprocess.TimeoutExpired:
                            row['cleanup_errors'].append('Owned process did not join after bounded group termination.')
                else:
                    row['exit_code'] = process.returncode
                    row['owned_process_joined'] = True
    except Exception as error:
        row['exception'] = type(error).__name__ + ': ' + str(error)
    row['completed_utc'] = utc()
    row['out_sha256'] = sha(stdout_path) if pathlib.Path(stdout_path).exists() else None
    row['err_sha256'] = sha(stderr_path) if pathlib.Path(stderr_path).exists() else None
    save(receipt_path, row)
    return row

def main():
    if len(sys.argv) != 3:
        raise SystemExit('Usage: run-pair.py FROZEN_PLAN EXPECTED_PLAN_SHA256')
    plan_path = pathlib.Path(sys.argv[1]).resolve()
    plan_hash = sys.argv[2]
    if sha(plan_path) != plan_hash:
        raise SystemExit('Frozen plan changed before transport launch.')
    plan = json.loads(plan_path.read_text(encoding='utf-8'))
    output = pathlib.Path(plan['output_directory'])
    output.mkdir(exist_ok=False)
    (output / 'launcher').mkdir()
    (output / 'validation').mkdir()
    (output / 'plan.json').write_bytes(plan_path.read_bytes())
    records = []
    started = utc()
    dotnet, validator = plan['dotnet_path'], plan['validator_path']
    cwd = plan['transport_working_directory']
    commands = plan['protocol']['commands']

    def validation(mode, label, phase):
        stem = output / 'validation' / (label + '.' + phase)
        argv = [dotnet, validator, mode, str(plan_path)]
        if mode == 'validate-one':
            argv.append(label)
        argv.append(str(stem) + '.json')
        record = owned(argv, cwd, str(stem) + '.out.log', str(stem) + '.err.log', 60, str(stem) + '.process.json')
        return record

    def sequence(stopped, reason):
        completed_labels = {row['label'] for row in records}
        save(output / 'sequence.json', {
            'schema_version': 1, 'plan_sha256': plan_hash, 'started_utc': started, 'updated_utc': utc(),
            'records': records, 'complete': len(records) == len(commands) and not stopped,
            'stopped_on_failure': stopped, 'stop_reason': reason,
            'not_started': [item['label'] for item in commands if item['label'] not in completed_labels],
            'scope': 'Execution transport only. Actual native ownership is recorded by unchanged ThroughputCapture; diagnostic source/observation validation remains in C#; no performance allowances are evaluated. No retries or substitute samples.'
        })

    def clean(record):
        return record['exit_code'] == 0 and record['exception'] is None and record['owned_process_joined'] and not record['cleanup_errors']

    for command in commands:
        label, argv = command['label'], command['argv']
        before = validation('preflight', label, 'before')
        if not clean(before):
            sequence(True, 'C# preflight failed before ' + label + '; no capture launched for this label.')
            print('Stopped before native capture: ' + label, flush=True)
            return 1
        outer_prefix = output / 'launcher' / label
        launcher = owned(argv, cwd, str(outer_prefix) + '.controller.out.log', str(outer_prefix) + '.controller.err.log', 240,
                         str(outer_prefix) + '.launcher.json',
                         {'schema_version': 1, 'label': label, 'plan_sha256': plan_hash, 'receipt_sha256': None})
        receipt_path = output / (label + '.receipt.json')
        if receipt_path.exists():
            launcher['receipt_sha256'] = sha(receipt_path)
        # The outer logs/receipt never occupy the native controller's label.* prefix.
        save(str(outer_prefix) + '.launcher.json', launcher)
        # Preserve these reports even after nonzero native/controller exit.
        after = validation('preflight', label, 'after')
        validation_record = validation('validate-one', label, 'validation')
        receipt = {}
        if receipt_path.exists():
            try:
                receipt = json.loads(receipt_path.read_text(encoding='utf-8'))
            except (OSError, ValueError):
                pass  # The C# validation report owns this rejection.
        record = {
            'label': label, 'outer_exit_code': launcher['exit_code'],
            'controller_passed': receipt.get('passed'), 'native_exit_code': receipt.get('native_exit_code'),
            'launcher_sha256': sha(str(outer_prefix) + '.launcher.json'),
            'before_preflight_exit': before['exit_code'], 'after_preflight_exit': after['exit_code'],
            'offline_validation_exit': validation_record['exit_code']
        }
        records.append(record)
        success = clean(launcher) and clean(after) and clean(validation_record)
        sequence(not success, None if success else 'First unclean capture, source guard, or C# validation: ' + label)
        print(json.dumps(record), flush=True)
        if not success:
            print('Stopped at first unclean outcome; remaining labels are not started.', flush=True)
            return 1
    print('Two diagnostic captures completed. Final C# validation preserves identities and diagnostic completeness; no performance acceptance.', flush=True)
    return 0

if __name__ == '__main__':
    sys.exit(main())
