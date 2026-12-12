#!/usr/bin/env python3
"""Verify a delivered source ZIP using a fresh extraction and fresh Godot import.

Invoke through run_guarded.py. This is not native Windows execution or art review.
"""
import argparse, hashlib, json, os, re, subprocess, tempfile, time, zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def main():
    parser=argparse.ArgumentParser();parser.add_argument('--archive',required=True);parser.add_argument('--expect-version',required=True);parser.add_argument('--output',required=True);args=parser.parse_args()
    archive=Path(args.archive).resolve();out=Path(args.output).resolve();out.mkdir(parents=True,exist_ok=True)
    work=Path(tempfile.mkdtemp(prefix='source_archive_',dir='/tmp'))
    with zipfile.ZipFile(archive) as z:
        assert z.testzip() is None,'ZIP CRC failure'
        for name in z.namelist():
            target=(work/name).resolve();assert target.is_relative_to(work),'Unsafe ZIP path'
        z.extractall(work)
    project=work/'PredatorIsleEnvironmentGenerator'
    manifest=json.loads((project/'SOURCE_MANIFEST_SHA256.json').read_text())
    for name,digest in manifest.items():
        assert hashlib.sha256((project/name).read_bytes()).hexdigest()==digest,'Source manifest mismatch: '+name
    assert not (project/'.godot').exists(),'Archive must not depend on cached imports'
    env=os.environ.copy()
    for key in ['HOME','XDG_DATA_HOME','XDG_CONFIG_HOME','XDG_CACHE_HOME']:
        folder=work/key;folder.mkdir();env[key]=str(folder)
    steps=[]
    commands=[('fresh_import',['godot','--headless','--path',str(project),'--editor','--import','--quit']),('runtime_dependencies',['godot','--headless','--path',str(project),'--script','res://tests/RuntimeDependencyTests.gd'])]
    for prop in ['tree_willow','tree_coconut_palm','plant_prickly_pear_cactus','ore_copper','fungus_mushroom_clusters']:
        commands.append((prop,['godot','--headless','--path',str(project),'--','--prop',prop,'--seed','785122','--quality','1','--self-test',str(out/(prop+'.json'))]))
    for name,command in commands:
        log=out/(name+'.log');start=time.monotonic()
        with log.open('w') as f:run=subprocess.run(command,cwd=work,env=env,stdout=f,stderr=subprocess.STDOUT)
        text=log.read_text(errors='replace');passed=run.returncode==0 and 'SCRIPT ERROR:' not in text and 'ERROR:' not in text
        if name not in ['fresh_import','runtime_dependencies'] and passed:
            report=json.loads((out/(name+'.json')).read_text());passed=report['passed'] and report['generator_version']==args.expect_version and report['prop_id']==name
        steps.append({'name':name,'passed':passed,'exit_code':run.returncode,'elapsed_seconds':time.monotonic()-start,'log':str(log)})
        print(name,'PASS' if passed else 'FAIL',flush=True)
        if not passed:break
    receipt={'passed':len(steps)==len(commands) and all(s['passed'] for s in steps),'generator_version':args.expect_version,'archive':str(archive),'archive_sha256':hashlib.sha256(archive.read_bytes()).hexdigest(),'manifest_files':len(manifest),'fresh_project':str(project),'steps':steps,'scope':'Actual source ZIP extracted without .godot cache, fresh import and production self-tests. Native Windows and visual acceptance separate.'}
    (out/'verification.json').write_text(json.dumps(receipt,indent=2)+'\n');return 0 if receipt['passed'] else 1
if __name__=='__main__':raise SystemExit(main())
