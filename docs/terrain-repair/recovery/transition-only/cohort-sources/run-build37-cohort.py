import datetime, hashlib, json, os, pathlib, signal, subprocess, sys, time

root = pathlib.Path('/workspace/scratch/652c81619d58')
plan_path = root / 'verification/proposed-build37-cohort/plan.json'
plan_hash = 'bcc431667bc36f33cd63a1d08277bc1d6ca1e4df47b29acb1fa3678028dd8d55'
def sha(path):
    return hashlib.sha256(pathlib.Path(path).read_bytes()).hexdigest()
def utc():
    return datetime.datetime.now(datetime.timezone.utc).isoformat()
def save(path, data):
    temporary = pathlib.Path(str(path) + '.tmp')
    temporary.write_text(json.dumps(data, indent=2) + '\n')
    temporary.replace(path)
assert sha(plan_path) == plan_hash
plan = json.loads(plan_path.read_text())
assert sha(plan['engine_path']) == plan['engine_sha256']
assert sha(plan['controller_path']) == plan['controller_sha256']
for key, value in plan['required_environment'].items():
    assert os.environ.get(key) == value, key
for key in ['DOTNET_EnableEventPipe', 'DOTNET_EventPipeConfig', 'DOTNET_DiagnosticPorts', 'COMPlus_EnableEventPipe', 'CORECLR_ENABLE_PROFILING', 'COR_ENABLE_PROFILING']:
    assert not os.environ.get(key), 'Unexpected profiling environment: ' + key
for role, revision in plan['revisions'].items():
    project = pathlib.Path(revision['project'])
    assert sha(revision['expected_inputs_path']) == revision['expected_inputs_sha256']
    expected = json.loads(pathlib.Path(revision['expected_inputs_path']).read_text())['files']
    for relative, digest in expected.items():
        assert sha(project / relative) == digest, role + ': ' + relative
    assert sha(project / '.godot/mono/temp/bin/Debug/PredatorIsle.dll') == revision['assembly_sha256']
out = pathlib.Path(plan['output_directory'])
out.mkdir(exist_ok=False)
(out / 'plan.json').write_bytes(plan_path.read_bytes())
records = []
started = utc()
for command in plan['protocol']['commands']:
    label, argv = command['label'], command['argv']
    output_path = out / (label + '.controller.out.log')
    error_path = out / (label + '.controller.err.log')
    launcher = {'schema_version': 1, 'label': label, 'argv': argv, 'started_utc': utc(),
                'completed_utc': None, 'pid': None, 'exit_code': None, 'exception': None,
                'plan_sha256': plan_hash, 'receipt_sha256': None, 'out_sha256': None, 'err_sha256': None}
    save(out / (label + '.launcher.json'), launcher)
    try:
        with output_path.open('w') as stdout, error_path.open('w') as stderr:
            process = subprocess.Popen(argv, cwd=root / 'predator-isle', stdout=stdout, stderr=stderr, start_new_session=True)
            launcher['pid'] = process.pid
            save(out / (label + '.launcher.json'), launcher)
            try:
                launcher['exit_code'] = process.wait(timeout=240)
            except subprocess.TimeoutExpired:
                launcher['exception'] = 'Outer controller exceeded its separate 240-second bound.'
                os.killpg(process.pid, signal.SIGTERM)
                try:
                    launcher['exit_code'] = process.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    os.killpg(process.pid, signal.SIGKILL)
                    launcher['exit_code'] = process.wait(timeout=5)
    except Exception as error:
        launcher['exception'] = type(error).__name__ + ': ' + str(error)
    finally:
        launcher['completed_utc'] = utc()
        receipt_path = out / (label + '.receipt.json')
        if receipt_path.exists(): launcher['receipt_sha256'] = sha(receipt_path)
        if output_path.exists(): launcher['out_sha256'] = sha(output_path)
        if error_path.exists(): launcher['err_sha256'] = sha(error_path)
        save(out / (label + '.launcher.json'), launcher)
    receipt = json.loads(receipt_path.read_text()) if receipt_path.exists() else {}
    strict_success = launcher['exit_code'] == 0 and launcher['exception'] is None and receipt.get('passed') is True
    records.append({'label': label, 'outer_exit_code': launcher['exit_code'], 'controller_passed': receipt.get('passed'),
                    'native_exit_code': receipt.get('native_exit_code'), 'launcher_sha256': sha(out / (label + '.launcher.json'))})
    save(out / 'sequence.json', {'schema_version': 1, 'plan_sha256': plan_hash, 'started_utc': started, 'updated_utc': utc(),
                               'records': records, 'complete': len(records) == len(plan['protocol']['commands']),
                               'stopped_on_failure': not strict_success, 'scope': 'Execution transport only. Offline C# evidence validation and numerical aggregation are separate.'})
    print(json.dumps(records[-1]), flush=True)
    if not strict_success:
        print('Stopped at first strict capture failure; no retries or substitute runs.', flush=True)
        sys.exit(1)
print('Original six-process order completed; offline validation and numerical assessment pending.', flush=True)
