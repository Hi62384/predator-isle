#!/usr/bin/env python3
"""Bounded 0.9.7 actual-UI coverage; use run_guarded.py after visual source freeze.
No prior 0.9.6 evidence is overwritten or represented as freshly executed.
"""
import argparse,hashlib,json,os,subprocess,sys,tempfile,time
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'reports/visual_repair097'
def fingerprint():
 return {str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for directory in ['scripts','assets','definitions','scenes'] for p in sorted((ROOT/directory).rglob('*')) if p.is_file() and '.godot' not in p.parts}|{n:hashlib.sha256((ROOT/n).read_bytes()).hexdigest() for n in ['project.godot','export_presets.cfg']}
def coverage():
 catalog=json.loads((ROOT/'definitions/curated_catalog.json').read_text());definitions={d['prop_id']:d for d in json.loads((ROOT/'definitions/props.json').read_text())}
 ids=list(dict.fromkeys(i for b in catalog['base_ids'] for i in catalog['variants'].get(b,[b])))
 affected=[i for i in ids if definitions[i]['generator_family'] in ['tree','rock','ore','crystal','cave'] or 'prickly' in i]
 targeted=[i for i in affected if i.startswith(('ore_sulfur','ore_titanium')) or i=='rock_basalt']
 groups={f'basalt_host_regression_q{q}_s{seed}':{'ids':targeted,'quality':q,'seed':seed} for q in range(3) for seed in [731,785122,24681]}
 groups.update({f'affected_remainder_q{q}':{'ids':[i for i in affected if i not in targeted],'quality':q,'seed':731} for q in range(3)})
 untouched=[i for i in ids if i not in affected]
 groups['untouched_routes_q1']={'ids':untouched,'quality':1,'seed':731}
 for q in range(3):
  for seed in [5,0,6,785122]:groups[f'oak_q{q}_s{seed}']={'ids':['tree_oak','tree_hollow_tree','tree_moss_covered_tree','tree_fungal_infested_tree'],'quality':q,'seed':seed}
 # Resolve catalog labels, rather than assuming hidden registry aliases are visible.
 for group in groups.values():group['ids']=[i for i in group['ids'] if i in ids]
 representatives={}
 for i in affected:representatives.setdefault(definitions[i]['generator_family'],i)
 for q in range(3):
  groups[f'affected_feedback_q{q}']={'ids':list(dict.fromkeys(list(representatives.values())+[i for i in affected if 'prickly' in i])),'quality':q,'seed':785122}
 return {'scope':'Fresh actual Main UI generation and GLB topology/budget checks. Affected tree/rock/ore/crystal/cave families and Opuntia cover shared dependencies. Untouched routes get global Medium smoke; exact baseline output equivalence is separate. No native visual or Windows acceptance implied.','groups':groups,'retained_ids':ids,'affected_ids':affected,'untouched_ids':untouched,'total_cases':sum(len(g['ids']) for g in groups.values())}
def main():
 ap=argparse.ArgumentParser();ap.add_argument('--plan-only',action='store_true');ap.add_argument('--godot',default='/usr/local/bin/godot');a=ap.parse_args();OUT.mkdir(parents=True,exist_ok=True)
 plan=coverage();(OUT/'coverage_plan.json').write_text(json.dumps(plan,indent=2)+'\n')
 if a.plan_only:print(json.dumps({k:len(plan[k]) for k in ['retained_ids','affected_ids','untouched_ids']}),plan['total_cases']);return 0
 before=fingerprint();runtime=Path(tempfile.mkdtemp(prefix='prop097_matrix_'));env=os.environ.copy()
 for key in ['HOME','XDG_DATA_HOME','XDG_CONFIG_HOME','XDG_CACHE_HOME']:(runtime/key).mkdir();env[key]=str(runtime/key)
 report={'passed':False,'source_hashes':before,'started_utc':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()),'scope':plan['scope'],'groups':[]}
 for name,g in plan['groups'].items():
  folder=OUT/name;folder.mkdir(exist_ok=True);cmd=[a.godot,'--headless','--path',str(ROOT),'--script','res://tests/CuratedActualUIExports.gd','--','--ids',','.join(g['ids']),'--quality',str(g['quality']),'--seed',str(g['seed']),'--output',str(folder)]
  with (folder/'generation.log').open('w') as log:r=subprocess.run(cmd,cwd=ROOT,env=env,stdout=log,stderr=subprocess.STDOUT,timeout=300)
  text=(folder/'generation.log').read_text();m=json.loads((folder/'manifest.json').read_text()) if (folder/'manifest.json').exists() else {'errors':['missing manifest'],'records':[]};records=m['records']
  failures=list(m['errors']);found=[r['prop_id'] for r in records]
  if set(found)!=set(g['ids']) or len(found)!=len(g['ids']):failures.append('ID coverage mismatch')
  if r.returncode or 'ERROR:' in text:failures.append('generation process error')
  for item in records:
   budget=item.get('actual_metadata',{}).get('performance_budget',{})
   if not item.get('export',{}).get('ok') or any(budget.get(k,False) for k in ['triangles_over_target','surfaces_over_target']):failures.append(item['prop_id']+': export/budget')
  with (folder/'topology.log').open('w') as log:audit=subprocess.run([sys.executable,str(ROOT/'tools/audit_curated_exports.py'),'--directory',str(folder),'--strict'],cwd=ROOT,stdout=log,stderr=subprocess.STDOUT,timeout=300)
  if audit.returncode:failures.append('strict topology')
  report['groups'].append({'name':name,'passed':not failures,'records':len(records),'failures':failures});(OUT/'validation.json').write_text(json.dumps(report,indent=2)+'\n');print(name,'PASS' if not failures else 'FAIL',flush=True)
  if failures:break
 after=fingerprint();report['source_changed_during_run']=[k for k in before.keys()|after.keys() if before.get(k)!=after.get(k)];report['passed']=len(report['groups'])==len(plan['groups']) and all(g['passed'] for g in report['groups']) and not report['source_changed_during_run'];report['total_cases']=sum(g['records'] for g in report['groups']);(OUT/'validation.json').write_text(json.dumps(report,indent=2)+'\n');return 0 if report['passed'] else 1
if __name__=='__main__':raise SystemExit(main())
