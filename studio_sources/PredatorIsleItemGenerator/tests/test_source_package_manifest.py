#!/usr/bin/env python3
"""Small packaging fixture, never builds or certifies a Windows executable."""
import json,subprocess,sys,tempfile,zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
with tempfile.TemporaryDirectory(prefix='item_source_package_',dir='/tmp') as td:
 base=Path(td);project=base/'fixture';(project/'tools').mkdir(parents=True)
 (project/'tools/package_release.py').write_bytes((ROOT/'tools/package_release.py').read_bytes())
 for folder in ['build/Windows','build/private','reports','progress_previews','progress_previews_2103','.codex']:(project/folder).mkdir(parents=True,exist_ok=True)
 (project/'project.godot').write_text('config_version=5\n');(project/'reports/.gdignore').write_text('');(project/'reports/final.json').write_text('{"fixture":true}')
 (project/'RELEASE_FILE_MANIFEST.json').write_text('{"stale":true}')
 for file in ['progress_previews/old.png','progress_previews_2103/old.png','build/private/helper.py','.codex/private.txt']:(project/file).write_text('not source')
 (project/'build/Windows/PredatorIsleItemStudio.exe').write_bytes(b'MZ'+bytes(62))
 gate=base/'gate.json';gate.write_text(json.dumps({'package_authorized':True,'release_schema':3,'curated_artifacts':['reports/final.json']}));out=base/'out'
 result=subprocess.run([sys.executable,str(project/'tools/package_release.py'),'--gate',str(gate),'--output',str(out)],text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
 assert result.returncode==0,result.stdout
 with zipfile.ZipFile(out/'Predator_Isle_Item_Studio_Source.zip') as z:
  names=z.namelist();mpath='PredatorIsleItemGenerator/RELEASE_FILE_MANIFEST.json';assert names.count(mpath)==1
  manifest=json.loads(z.read(mpath));assert 'RELEASE_FILE_MANIFEST.json' not in manifest and 'project.godot' in manifest
  assert not any('/progress_previews' in p or '/build/' in p or '/.codex/' in p for p in names)
 print(json.dumps({'single_fresh_manifest':True,'historical_previews_excluded':True,'private_build_files_excluded':True,'native_windows_tested':False}))
