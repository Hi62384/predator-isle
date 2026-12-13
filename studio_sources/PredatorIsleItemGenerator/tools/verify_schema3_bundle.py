#!/usr/bin/env python3
"""Verify an embedded Windows PCK using Linux Godot in a source-free workspace.
Run inside run_guarded.py. This is NOT a native Windows execution test.
"""
import argparse, re, hashlib, json, shutil, struct, subprocess, tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
MAGIC=b'GDPC'
def sha(p):
 h=hashlib.sha256()
 with p.open('rb') as f:
  for chunk in iter(lambda:f.read(1024*1024),b''):h.update(chunk)
 return h.hexdigest()
def extract(exe,out):
 size=exe.stat().st_size
 if size<112:raise ValueError('Executable too small')
 with exe.open('rb') as f:
  if f.read(2)!=b'MZ':raise ValueError('Not a Windows PE executable')
  f.seek(size-12);footer=f.read(12)
  if footer[8:]!=MAGIC:raise ValueError('Missing embedded PCK footer; signed/trailing-data EXEs require separately verified handling')
  pack_size=struct.unpack('<Q',footer[:8])[0];offset=size-12-pack_size
  if offset<2 or pack_size<96:raise ValueError('Invalid embedded pack range')
  f.seek(offset);header=f.read(24)
  if header[:4]!=MAGIC:raise ValueError('PCK header not at declared start')
  version,major,minor,patch,flags=struct.unpack('<5I',header[4:])
  if version not in (2,3):raise ValueError('Unsupported PCK format')
  if (major,minor,patch)!=(4,6,3):raise ValueError('Unexpected engine version')
  if flags&1:raise ValueError('Encrypted PCK directory unsupported')
  if version==2 and not flags&2:raise ValueError('Absolute-offset v2 embedded pack is not safely extractable')
  f.seek(offset)
  with out.open('wb') as dest:
   remaining=pack_size
   while remaining:
    data=f.read(min(1024*1024,remaining))
    if not data:raise ValueError('Truncated embedded pack')
    dest.write(data);remaining-=len(data)
 return dict(offset=offset,bytes=pack_size,pack_format=version,engine=[major,minor,patch],flags=flags,sha256=sha(out))
def verify_pack_entries(pack, metadata_texts=None):
 """Validate unencrypted v2/v3 directory ranges and MD5 payload integrity."""
 entries={};total=pack.stat().st_size
 with pack.open('rb') as f:
  def read(n):
   data=f.read(n)
   if len(data)!=n:raise ValueError('Truncated PCK directory')
   return data
  if read(4)!=MAGIC:raise ValueError('Bad PCK magic')
  version,major,minor,patch,flags=struct.unpack('<5I',read(20));base=struct.unpack('<Q',read(8))[0]
  if flags&~2:raise ValueError('Encrypted/sparse PCK unsupported by integrity checker')
  if version==3:
   directory=struct.unpack('<Q',read(8))[0]
   if directory>=total:raise ValueError('PCK directory outside pack')
   f.seek(directory)
  elif version==2:f.seek(96)
  else:raise ValueError('Unsupported PCK directory version')
  count=struct.unpack('<I',read(4))[0]
  if count>100000:raise ValueError('Unreasonable PCK file count')
  rows=[]
  for _ in range(count):
   length=struct.unpack('<I',read(4))[0]
   if length>16384:raise ValueError('Unreasonable PCK path length')
   path=read(length).rstrip(b'\0').decode('utf-8');offset,size=struct.unpack('<QQ',read(16));expected=read(16);file_flags=struct.unpack('<I',read(4))[0]
   relative=path.removeprefix('res://')
   if relative in entries or relative.startswith('/') or '..' in Path(relative).parts:raise ValueError('Duplicate/unsafe PCK path')
   if file_flags:raise ValueError('Encrypted/removed/delta file unsupported')
   if base+offset+size>total:raise ValueError('Packed file exceeds pack')
   entries[relative]={};rows.append((relative,base+offset,size,expected))
  for path,offset,size,expected in rows:
   f.seek(offset);remaining=size;md5=hashlib.md5();sha256=hashlib.sha256();text_chunks=[]
   while remaining:
    data=read(min(1024*1024,remaining));md5.update(data);sha256.update(data);remaining-=len(data)
    if metadata_texts is not None and path.endswith(".import"):text_chunks.append(data)
   if md5.digest()!=expected:raise ValueError('Packed file MD5 mismatch: '+path)
   entries[path]={'bytes':size,'sha256':sha256.hexdigest()}
   if metadata_texts is not None and path.endswith('.import'):metadata_texts[path]=b''.join(text_chunks).decode('utf-8').rstrip('\0')
 return entries
def verify_import_remaps(metadata_texts, entries, root):
 """Export strips editor deps/params and selects platform remaps; targets stay exact."""
 records=[]
 for path,text in metadata_texts.items():
  source=root/path
  if not source.is_file():raise ValueError('Import metadata absent from source: '+path)
  def remap(raw):
   section=re.search(r'(?ms)^\[remap\]\s*\n(.*?)(?=^\[|\Z)',raw.rstrip('\0'))
   if not section:raise ValueError('Missing remap section: '+path)
   pairs=re.findall(r'(?ms)^([A-Za-z0-9_./]+)=(.*?)(?=^[A-Za-z0-9_./]+=|\Z)',section.group(1))
   result={}
   for key,value in pairs:
    if key in result:raise ValueError('Duplicate remap key: '+path)
    result[key]=value.strip()
   return result
  original=remap(source.read_text());packed=remap(text);targets=[]
  for key,value in packed.items():
   if key not in original or original[key]!=value:raise ValueError('Changed exported remap: '+path+' '+key)
   if key=='path' or key.startswith('path.'):
    target=json.loads(value)
    if not isinstance(target,str) or not target.startswith('res://'):raise ValueError('Invalid remap target: '+path)
    target=target[6:]
    if target not in entries:raise ValueError('Missing packed remap target: '+target)
    if not (root/target).is_file() or sha(root/target)!=entries[target]['sha256']:raise ValueError('Remap payload mismatch: '+target)
    targets.append(target)
  if not targets:raise ValueError('Exported import has no runtime target: '+path)
  records.append({'path':path,'targets':targets})
 return records
def main():
 p=argparse.ArgumentParser(description=__doc__);group=p.add_mutually_exclusive_group(required=True);group.add_argument('--exe',type=Path);group.add_argument('--source-baseline',action='store_true');p.add_argument('--output',type=Path,required=True);p.add_argument('--godot',default='godot');p.add_argument('--baseline',type=Path);p.add_argument('--full-catalog',action='store_true');a=p.parse_args()
 a.output=a.output.resolve();a.output.mkdir(parents=True,exist_ok=True)
 # No runtime files are copied. Registry/scripts/models must resolve from PCK.
 with tempfile.TemporaryDirectory(prefix='item_bundle_isolated_',dir='/tmp') as td:
  d=Path(td);pack=d/'runtime.pck';pack_info=extract(a.exe.resolve(),pack) if a.exe else None
  if a.exe:
   metadata_texts={};entries=verify_pack_entries(pack,metadata_texts)
   (a.output/'pack_entries.json').write_text(json.dumps(entries,indent=2)+'\n')
   pack_info['verified_file_count']=len(entries)
   remaps=verify_import_remaps(metadata_texts,entries,ROOT)
   (a.output/'import_remap_parity.json').write_text(json.dumps({'passed':True,'records':remaps,'scope':'All exported remap keys match source; every target exists and payload SHA256 matches source.'},indent=2)+'\n')
   comparable={path:meta for path,meta in entries.items() if (path.startswith('.godot/imported/') or path.startswith('assets/')) and not path.endswith('.import') and (ROOT/path).is_file()}
   mismatches=[path for path,meta in comparable.items() if sha(ROOT/path)!=meta['sha256']]
   (a.output/'source_resource_parity.json').write_text(json.dumps({'compared_files':len(comparable),'mismatches':mismatches,'note':'Exact current imported payloads and raw asset files when present in source workspace; compiled scripts are validated by behavior, not source-text hash.'},indent=2)+'\n')
   if mismatches:raise ValueError('Packed resources differ from current source/import bytes: '+str(mismatches[:12]))
  (d/'project.godot').write_text('config_version=5\n[application]\nconfig/name="Isolated bundle verification"\n[rendering]\nrenderer/rendering_method="gl_compatibility"\n')
  shutil.copyfile(ROOT/'tests/Schema3BundleHarness.gd',d/'Harness.gd')
  expected={str(f.relative_to(ROOT)):sha(f) for f in sorted((ROOT/'definitions').glob('*.json'))}
  manifest={'pack':str(pack),'report':str(a.output/'runtime.json'),'exports':str(a.output/'exports'),'expected_definitions':expected,'full_catalog':a.full_catalog,'source_baseline':a.source_baseline}
  (d/'manifest.json').write_text(json.dumps(manifest));(a.output/'exports').mkdir(exist_ok=True)
  cmd=[a.godot,'--headless','--path',str(ROOT if a.source_baseline else d),'--script',str(d/'Harness.gd'),'--',str(d/'manifest.json')]
  r=subprocess.run(cmd,text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
  (a.output/'engine.log').write_text(r.stdout)
  errors=[line for line in r.stdout.splitlines() if 'SCRIPT ERROR:' in line or 'ERROR:' in line or 'Parse Error:' in line]
  result=json.loads((a.output/'runtime.json').read_text()) if (a.output/'runtime.json').is_file() else {'errors':['Runtime report missing']}
  parity=None
  if a.baseline:
   base=json.loads(a.baseline.read_text());parity=base.get('records')==result.get('records')
  passed=r.returncode==0 and not errors and not result.get('errors') and parity is not False
  report={'passed':passed,'native_windows_tested':False,'source_fallback':False,'source_baseline':a.source_baseline,'exe_sha256':sha(a.exe) if a.exe else None,'exe_bytes':a.exe.stat().st_size if a.exe else None,'pack':pack_info,'engine_returncode':r.returncode,'engine_diagnostics':errors,'geometry_record_parity':parity,'scope':'Source baseline only; no packed-runtime acceptance.' if a.source_baseline else 'Linux Godot reads exact extracted Windows PCK in isolated project. Not Windows launch/driver acceptance.'}
  (a.output/'verification.json').write_text(json.dumps(report,indent=2)+'\n');print(json.dumps(report,indent=2));return 0 if passed else 1
if __name__=='__main__':raise SystemExit(main())
