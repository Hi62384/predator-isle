#!/usr/bin/env python3
"""Safely verify/extract the downloadable source ZIP and optionally test its runtime.
Run --import/--catalog inside tools/run_guarded.py. No host runtime is copied.
"""
import argparse,hashlib,json,os,re,shutil,stat,subprocess,tempfile,zipfile
from pathlib import Path,PurePosixPath
ROOT_NAME='PredatorIsleItemGenerator'
MANIFEST='RELEASE_FILE_MANIFEST.json'
FORBIDDEN={'.godot','.git','.codex','.agents','.aws','__pycache__','.cache','node_modules','build'}
PRIVATE={'library_helper','library_helpers','private_helpers','.private','host_upload','host_download'}
def sha(path):
 h=hashlib.sha256()
 with path.open('rb') as f:
  for data in iter(lambda:f.read(1024*1024),b''):h.update(data)
 return h.hexdigest()
def unique_object(pairs):
 result={}
 for key,value in pairs:
  if key in result:raise ValueError('Duplicate JSON key: '+key)
  result[key]=value
 return result
def clean_path(name):
 if not name or '\\' in name or ':' in name or '\0' in name:raise ValueError('Unsafe archive path: '+repr(name))
 parts=PurePosixPath(name).parts
 if name.startswith('/') or any(p in {'.','..',''} for p in name.rstrip('/').split('/')):raise ValueError('Unsafe archive path: '+name)
 if not parts or parts[0]!=ROOT_NAME:raise ValueError('Unexpected archive root: '+name)
 if any(p in FORBIDDEN or p.lower() in PRIVATE for p in parts[1:]):raise ValueError('Cache/private/build content in source: '+name)
 if any(p.endswith(('.pyc','.b64','.cancel','.tmp','.blend1')) for p in parts):raise ValueError('Intermediate/private transfer content in source: '+name)
 return parts

def extract_verified(archive,destination,max_bytes=10*1024**3):
 archive=archive.resolve();destination=destination.absolute()
 if destination.exists() or destination.is_symlink():raise ValueError('Destination must be a fresh nonexistent directory')
 destination.parent.mkdir(parents=True,exist_ok=True)
 if destination.parent.resolve()!=destination.parent:raise ValueError('Destination parent must not traverse symlinks')
 with zipfile.ZipFile(archive) as z:
  infos=z.infolist();seen=set();files={};total=0
  if len(infos)>100000:raise ValueError('Excessive archive entry count')
  for info in infos:
   parts=clean_path(info.filename);normal='/'.join(parts)
   if normal in seen:raise ValueError('Duplicate archive entry: '+normal)
   seen.add(normal)
   mode=info.external_attr>>16
   if stat.S_ISLNK(mode) or (stat.S_IFMT(mode) not in (0,stat.S_IFREG,stat.S_IFDIR)):raise ValueError('Nonregular/symlink ZIP entry: '+normal)
   if info.flag_bits&1:raise ValueError('Encrypted source entry unsupported')
   if info.is_dir():continue
   total+=info.file_size
   if total>max_bytes:raise ValueError('Uncompressed archive exceeds size limit')
   files[normal]=info
  mpath=ROOT_NAME+'/'+MANIFEST
  if mpath not in files:raise ValueError('Release manifest missing')
  if files[mpath].file_size>32*1024**2:raise ValueError('Release manifest too large')
  manifest=json.loads(z.read(files[mpath]),object_pairs_hook=unique_object)
  if not isinstance(manifest,dict):raise ValueError('Release manifest must be an object')
  expected={}
  for relative,meta in manifest.items():
   full=ROOT_NAME+'/'+relative;clean_path(full)
   if not isinstance(meta,dict) or type(meta.get('bytes')) is not int or meta['bytes']<0 or not re.fullmatch('[0-9a-f]{64}',str(meta.get('sha256',''))):raise ValueError('Invalid manifest record: '+relative)
   if relative==MANIFEST:raise ValueError('Manifest must not list itself')
   expected[full]=meta
  if set(expected)!=set(files)-{mpath}:raise ValueError('Manifest/ZIP file set mismatch')
  for required in ['project.godot','reports/.gdignore']:
   if ROOT_NAME+'/'+required not in files:raise ValueError('Required source file missing: '+required)
  # Detect file/directory collisions before writing anything.
  for name in files:
   if any('/'.join(PurePosixPath(name).parts[:n]) in files for n in range(1,len(PurePosixPath(name).parts))):raise ValueError('File/directory collision: '+name)
  stage=Path(tempfile.mkdtemp(prefix=destination.name+'.verify-',dir=destination.parent))
  try:
   for name,info in files.items():
    target=stage.joinpath(*PurePosixPath(name).parts);target.parent.mkdir(parents=True,exist_ok=True)
    h=hashlib.sha256();count=0
    with z.open(info) as source,target.open('xb') as out:
     for data in iter(lambda:source.read(1024*1024),b''):out.write(data);h.update(data);count+=len(data)
    if name!=mpath and (count!=expected[name]['bytes'] or h.hexdigest()!=expected[name]['sha256']):raise ValueError('Source file size/hash mismatch: '+name)
   if destination.exists():raise ValueError('Destination appeared during verification')
   stage.rename(destination)
  except BaseException:
   shutil.rmtree(stage);raise
 return {'manifest_verified':True,'clean_source_before_import':True,'source_fallback':False,'files':len(files),'uncompressed_bytes':total,'manifest_sha256':sha(destination/ROOT_NAME/MANIFEST),'project':str(destination/ROOT_NAME),'archive_sha256':sha(archive),'archive_bytes':archive.stat().st_size}

def run_strict(command,log,cwd):
 diagnostics=[]
 with log.open('w') as out:
  process=subprocess.Popen(command,cwd=cwd,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,bufsize=1)
  for line in process.stdout:
   out.write(line);out.flush()
   if any(token in line for token in ['SCRIPT ERROR:','Parse Error:','ERROR:']):diagnostics.append(line.rstrip())
  code=process.wait()
 return {'command':command,'exit_code':code,'diagnostics':diagnostics,'passed':code==0 and not diagnostics,'log':str(log)}

def main():
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('--archive',type=Path,required=True);p.add_argument('--destination',type=Path,required=True);p.add_argument('--receipt',type=Path,required=True);p.add_argument('--import',dest='do_import',action='store_true');p.add_argument('--catalog',action='store_true');p.add_argument('--godot',default='godot');p.add_argument('--max-bytes',type=int,default=10*1024**3);a=p.parse_args()
 receipt=a.receipt.resolve();destination=a.destination.absolute()
 if receipt.is_relative_to(destination):raise SystemExit('Receipt must be outside extracted source')
 receipt.parent.mkdir(parents=True,exist_ok=True);report={'passed':False,'native_windows_tested':False,'import_requested':a.do_import or a.catalog,'catalog_requested':a.catalog}
 try:
  report.update(extract_verified(a.archive,destination,a.max_bytes));project=Path(report['project'])
  if a.do_import or a.catalog:
   version=subprocess.check_output([a.godot,'--version'],text=True).strip();report['engine_version']=version
   if not version.startswith('4.6.3.stable.'):raise ValueError('Exact Godot4.6.3 stable required')
   report['import']=run_strict([a.godot,'--headless','--editor','--path',str(project),'--import','--quit'],receipt.with_suffix('.import.log'),project)
   if not report['import']['passed']:raise ValueError('Extracted project import failed')
  if a.catalog:
   test=project/'tests/Schema3CatalogGenerationTest.gd'
   if not test.is_file():raise ValueError('Catalog test missing from extracted source')
   (project/'reports/revision').mkdir(parents=True,exist_ok=True)
   report['catalog']=run_strict([a.godot,'--headless','--path',str(project),'--script','res://tests/Schema3CatalogGenerationTest.gd'],receipt.with_suffix('.catalog.log'),project)
   if not report['catalog']['passed']:raise ValueError('Extracted project catalog generation failed')
   results=json.loads((project/'reports/revision/schema3_catalog_generation.json').read_text());rows=results['records']
   report['runtime_counts']={'definitions':results['definitions'],'profiles':len(rows),'ready':sum(r['status']=='ready' for r in rows),'unavailable':sum(r['status']!='ready' for r in rows)}
   if results.get('errors') or report['runtime_counts']!={'definitions':80,'profiles':220,'ready':206,'unavailable':14}:raise ValueError('Unexpected extracted-runtime census or errors')
  report['passed']=True
 except Exception as error:report['error']=str(error)
 receipt.write_text(json.dumps(report,indent=2)+'\n');print(json.dumps(report,indent=2));return 0 if report['passed'] else 1
if __name__=='__main__':raise SystemExit(main())
