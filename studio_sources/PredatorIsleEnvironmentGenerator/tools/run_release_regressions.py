#!/usr/bin/env python3
"""Version-labelled production API/export regression suite; invoke through run_guarded.py."""
import hashlib,json,os,subprocess,sys,tempfile,time,re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'reports'; OUT.mkdir(exist_ok=True); started=time.monotonic()
VERSION=re.search(r'GENERATOR_VERSION = "([^"]+)"',(ROOT/'scripts/core/PropDNA.gd').read_text()).group(1)
LABEL='regression'+VERSION.replace('.','').replace('-','_')
def hashes():
 return {str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for name in ['scripts','assets','definitions','scenes'] for p in sorted((ROOT/name).rglob('*')) if p.is_file()}
before=hashes(); records=[]
scripts=['RuntimeDependencyTests.gd','PerformanceTimingTests.gd','CoreTests.gd','CacheSafetyTests.gd','test_integration.gd','MaterialSurfaceTests.gd','AssetRegistryBoundaryTests.gd','test_asset_import_safety.gd','test_texture_portability.gd','LargeNormalExportTests.gd','test_ui_lifecycle.gd','UIBenchmarkTests.gd']
commands=[(name,['godot','--headless','--path',str(ROOT),'--script','res://tests/'+name]) for name in scripts]
commands += [('material_glb',[sys.executable,'tests/test_material_glb_contract.py']),('material_gltf',[sys.executable,'tests/test_material_glb_contract.py','reports/material_surfaces/uv_pbr_contract.gltf']),('large_normal_pixels',[sys.executable,'tests/test_large_normal_exports.py'])]
for name,command in commands:
 env=os.environ.copy(); prefix=Path(tempfile.mkdtemp(prefix='prop_'+LABEL+'_'+name.replace('.','_')+'_',dir='/tmp'))
 for key in ['HOME','XDG_DATA_HOME','XDG_CONFIG_HOME','XDG_CACHE_HOME']:
  path=prefix/key;path.mkdir();env[key]=str(path)
 log=OUT/(LABEL+'_'+name.replace('.','_')+'.log'); t=time.monotonic()
 try:
  with log.open('w') as f: result=subprocess.run(command,cwd=ROOT,env=env,stdout=f,stderr=subprocess.STDOUT,timeout=150)
  content=log.read_text(errors='replace')
  passed=result.returncode==0 and 'SCRIPT ERROR:' not in content and 'ERROR:' not in content
  record={'name':name,'passed':passed,'exit_code':result.returncode,'seconds':time.monotonic()-t,'log':str(log)}
 except subprocess.TimeoutExpired: record={'name':name,'passed':False,'reason':'timeout','log':str(log)}
 records.append(record); print(json.dumps(record),flush=True)
 if not record['passed']: break
report={'generator_version':VERSION,'passed':all(r['passed'] for r in records) and len(records)==len(commands),'records':records,'source_hashes_before':before,'source_hashes_after':hashes(),'elapsed_seconds':time.monotonic()-started}
report['production_source_unchanged']=report['source_hashes_before']==report['source_hashes_after']; report['passed'] &= report['production_source_unchanged']
(OUT/(LABEL+'_suite.json')).write_text(json.dumps(report,indent=2))
sys.exit(0 if report['passed'] else 1)
