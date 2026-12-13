#!/usr/bin/env python3
"""Schema-3 guarded technical gates. Does not confer visual or release approval.
Run after freezing source; any source mutation during the suite invalidates its receipt.
"""
import argparse, hashlib, json, subprocess, sys, time
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
DEFAULT=[
 'FamilyFoundationTest','Schema3MalformedStateTest','LegacyInputValidationTest','Schema3DiscreteDomainsTest','Schema3MethodFilterTest','Schema3AllProfileEditorTest','Schema3EditorControlTest',
 'Schema3EditorIntegrationTest','ManufacturedFinishCompatibilityTest',
 'ProfileAssetIsolationTest','SelectedAssetIsolationTest','MaterialRoleContextTest','GeneratedMeshCacheTest',
 'PremadeMaterialIsolationTest','CustomSurfacePreservationTest',
 'MaterialTemplateCacheBudgetTest','ProductionAuthoredAgeTimingTest',
 'BuildingCollisionTest','FirearmRuntimeCullingTest','Schema3CatalogGenerationTest',
]
def digest():
 h=hashlib.sha256()
 for folder in ['scripts','definitions','scenes']:
  for p in sorted((ROOT/folder).rglob('*')):
   if p.is_file() and p.suffix in ('.gd','.json','.tscn','.gdshader'):
    h.update(str(p.relative_to(ROOT)).encode());h.update(p.read_bytes())
 for name in ['project.godot','export_presets.cfg']:
  p=ROOT/name
  h.update(name.encode());h.update(p.read_bytes())
 return h.hexdigest()
def main():
 ap=argparse.ArgumentParser(description=__doc__);ap.add_argument('--tests',nargs='+',default=DEFAULT);ap.add_argument('--output',default='reports/revision/schema3_suite');args=ap.parse_args()
 out=ROOT/args.output;out.mkdir(parents=True,exist_ok=True)
 before=digest();rows=[];started=time.time()
 for name in args.tests:
  if not name.replace('_','').isalnum() or not (ROOT/'tests'/f'{name}.gd').is_file():raise SystemExit('Unknown test: '+name)
  receipt=out/(name+'_receipt.json');log=out/(name+'.log')
  cmd=[sys.executable,'tools/run_guarded.py','--receipt',str(receipt),'--cancel-file',f'/tmp/item_schema3_{name}.cancel','--timeout','300','--',sys.executable,'tools/run_godot_test.py',f'res://tests/{name}.gd']
  with log.open('w') as f:r=subprocess.run(cmd,cwd=ROOT,stdout=f,stderr=subprocess.STDOUT)
  rows.append({'test':name,'exit_code':r.returncode,'receipt':str(receipt.relative_to(ROOT)),'log':str(log.relative_to(ROOT))})
  print(name,r.returncode,flush=True)
  if r.returncode:break
 after=digest();passed=len(rows)==len(args.tests) and all(r['exit_code']==0 for r in rows) and before==after
 report={'schema':3,'technical_passed':passed,'source_unchanged':before==after,'source_sha256_before':before,'source_sha256_after':after,'tests':rows,'elapsed_seconds':time.time()-started,'digest_scope':'scripts, definitions, scenes, project.godot and export_presets.cfg; assets separately verified', 'scope':'Technical source gates only. Not a Windows/native render/art approval or asset content hash.'}
 (out/'summary.json').write_text(json.dumps(report,indent=2));return 0 if passed else 1
if __name__=='__main__':sys.exit(main())
