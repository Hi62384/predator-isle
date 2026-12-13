#!/usr/bin/env python3
"""Compose unchanged pre-repair cases with independently rerun root/vine cases.
Never claims all663 were regenerated after the bounded log-only edit.
"""
import hashlib,json,re,time,shutil
from pathlib import Path
from run_repair_integration import fingerprint
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'reports/tree_repair_096';BASE=OUT/'pre_log_topology_repair';FRESH=ROOT/'reports/log_topology_repair096'
def read(p):return json.loads(p.read_text())
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
old=read(BASE/'postmerge_catalog_suite.json'); previous=read(BASE/'final_validation_summary.json'); now=fingerprint()
assert old['passed'] and not old['source_changed_during_run']
changed=sorted(k for k in old['source_before'].keys()|now.keys() if old['source_before'].get(k)!=now.get(k))
assert changed==['scripts/generators/RootVineGenerator.gd'],changed
original=FRESH/'RootVineGenerator.before.gd'
assert original.exists() and digest(original)==old['source_before'][changed[0]],'Need exact original source snapshot'
# Root/vine generation dispatch is unchanged. Include indirect infection hosts too.
defs={r['prop_id']:r for r in read(ROOT/'definitions/props.json')}
def affected(pid,seen=()):
 assert pid not in seen,'Cyclic host dependency'
 d=defs[pid];host=d.get('generation_parameters',{}).get('host_prop_id')
 return d.get('generator_family')=='root_vine' or bool(host and affected(host,seen+(pid,)))
records=[];groups=[];kept=0;rerun=0
for group in previous['groups']:
 name=group['group'];folder=OUT/name; manifest=read(folder/'manifest.json'); q=manifest['quality'];seed=manifest['seed']
 fresh_folder=FRESH/f'family_q{q}_s{seed}'
 wanted=[r for r in manifest['records'] if affected(r['prop_id'])]
 fresh={};top={}
 if wanted:
  fm=read(fresh_folder/'manifest.json');assert not fm['errors']
  fresh={r['prop_id']:r for r in fm['records']}
  top={r['prop_id']:r for r in read(fresh_folder/'topology/summary.json')['rows']}
  shutil.copy2(folder/'manifest.json',BASE/(name+'_manifest.json'))
 oldtop={r['prop_id']:r for r in read(folder/'topology/summary.json')['rows']}
 output=[]
 for row in manifest['records']:
  pid=row['prop_id'];is_affected=affected(pid)
  if is_affected:
   candidate=fresh[pid];t=top[pid]
   assert candidate['dna']==row['dna'],'Rerun DNA drift '+pid
   rerun+=1
  else:
   candidate=row;t=oldtop[pid];kept+=1
  p=Path(candidate['path'].replace('res://',str(ROOT)+'/'))
  assert p.is_file() and digest(p)==candidate['sha256'],'Missing/changed evidence '+str(p)
  budget=candidate.get('actual_metadata',{}).get('performance_budget',{})
  assert candidate['export']['ok'] and not any(budget.get(k,False) for k in ['triangles_over_target','surfaces_over_target'])
  assert not t['closed_inward_components'] and not t['directed_mismatch_surfaces'] and not t['zero_area_surfaces'],pid
  output.append(candidate)
  records.append({'group':name,'prop_id':pid,'seed':seed,'quality':q,'evidence':'affected_generator_rerun' if is_affected else 'unchanged_dispatch_and_dependencies_prior_export','glb_sha256':candidate['sha256'],'manifest':str((fresh_folder if is_affected else BASE)/('manifest.json' if is_affected else name+'_manifest.json'))})
 # Always preserve prior manifest for exact retained export provenance.
 if not wanted:shutil.copy2(folder/'manifest.json',BASE/(name+'_manifest.json'))
 manifest['records']=output;manifest['verification_provenance']='Composite bounded log topology repair; see log_repair_composite.json'
 (folder/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
 g=dict(group);g.update(passed=True,topology_exit_code=0,verification='composite retained dependency-identical cases plus strict affected-family rerun',rerun_records=len(wanted));groups.append(g)
assert kept+rerun==663 and rerun>0
receipt={'passed':True,'generator_version':'0.9.6','verified_utc':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()),'source_hashes':now,'changed_runtime_files':changed,'baseline_suite':'reports/tree_repair_096/pre_log_topology_repair/postmerge_catalog_suite.json','baseline_topology':'reports/tree_repair_096/pre_log_topology_repair/final_validation_summary.json','baseline_generator':str(original.relative_to(ROOT)),'unchanged_cases':kept,'rerun_cases':rerun,'total_cases':663,'scope':'Composite proof: previous frozen663-case generation/export suite, unchanged code/data dependencies for unaffected dispatch routes; newly generated exact-DNA root/vine records checked for budgets and strict GLB topology. Not a claim of a second complete663 generation run.','records':records}
(OUT/'log_repair_composite.json').write_text(json.dumps(receipt,indent=2)+'\n')
final=dict(previous);final.update(passed=True,groups=groups,failures=[],verification_mode='bounded_change_composite',source_hashes=now,composite_report='reports/tree_repair_096/log_repair_composite.json',scope=receipt['scope'])
(OUT/'final_validation_summary.json').write_text(json.dumps(final,indent=2)+'\n')
print(json.dumps({k:v for k,v in receipt.items() if k not in ['source_hashes','records']}))
