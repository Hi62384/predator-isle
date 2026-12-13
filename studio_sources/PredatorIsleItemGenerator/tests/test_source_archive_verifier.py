#!/usr/bin/env python3
import hashlib,importlib.util,json,stat,tempfile,zipfile,subprocess,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('archive',ROOT/'tools/verify_source_archive.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
BASE='PredatorIsleItemGenerator/'
def make(path,extra=None,tamper=False,manifest_override=None,duplicate=False):
 files={'project.godot':b'config_version=5\n','reports/.gdignore':b''}
 manifest={p:{'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest()} for p,data in files.items()}
 with zipfile.ZipFile(path,'w') as z:
  for p,data in files.items():z.writestr(BASE+p,data+(b'changed' if tamper and p=='project.godot' else b''))
  z.writestr(BASE+'RELEASE_FILE_MANIFEST.json',json.dumps(manifest if manifest_override is None else manifest_override))
  if extra:
   for name,data in extra:z.writestr(name,data)
  if duplicate:z.writestr(BASE+'project.godot',files['project.godot'])
with tempfile.TemporaryDirectory(prefix='item_archive_fixture_',dir='/tmp') as td:
 d=Path(td);z=d/'source.zip';make(z);r=m.extract_verified(z,d/'positive');assert r['files']==3 and (d/'positive'/BASE/'reports/.gdignore').is_file()
 rejected=0
 cases=[{'tamper':True},{'extra':[('/absolute.txt',b'bad')]},{'extra':[(BASE+'../escape.txt',b'bad')]},{'extra':[(BASE+'.godot/cache',b'bad')]},{'extra':[(BASE+'private_helpers/upload.py',b'bad')]},{'extra':[(BASE+'unmanifested.txt',b'bad')]},{'duplicate':True},{'manifest_override':{}},{'extra':[(BASE+'C:/escape',b'bad')]}]
 symlink=zipfile.ZipInfo(BASE+'link');symlink.create_system=3;symlink.external_attr=(stat.S_IFLNK|0o777)<<16;cases.append({'extra':[(symlink,b'/tmp') ]})
 for i,case in enumerate(cases):
  make(z,**case)
  try:m.extract_verified(z,d/f'negative{i}')
  except ValueError:rejected+=1
  else:raise AssertionError('Unsafe fixture accepted: '+str(i))
  assert not (d/f'negative{i}').exists()
 make(z)
 try:m.extract_verified(z,d/'positive')
 except ValueError:rejected+=1
 else:raise AssertionError('Existing destination accepted')
 if '--import' in sys.argv:
  command=[sys.executable,str(ROOT/'tools/verify_source_archive.py'),'--archive',str(z),'--destination',str(d/'imported'),'--receipt',str(d/'import_receipt.json'),'--import']
  run=subprocess.run(command,text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
  assert run.returncode==0,run.stdout
  imported=json.loads((d/'import_receipt.json').read_text());assert imported['import']['passed'] and imported['manifest_verified']
 print(json.dumps({'valid_fixture':True,'rejections':rejected,'tampered_source_not_published':True,'tiny_fixture_import_tested':'--import' in sys.argv,'final_source_runtime_tested':False}))
