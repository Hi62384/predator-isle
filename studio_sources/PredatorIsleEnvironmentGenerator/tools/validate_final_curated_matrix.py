#!/usr/bin/env python3
"""Frozen-source actual-UI matrix gate. Does not certify visual/native quality."""
import json,subprocess,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'reports/tree_repair_096'
plan=json.loads((OUT/'final_coverage_plan.json').read_text())
expected={f'all_grouped_q{q}':set(plan['all_ids']) for q in plan['qualities']}
expected.update({f'families_q{q}_s{s}':set(plan['representative_ids']) for q in plan['representative_qualities'] for s in plan['representative_seeds']})
expected.update({f'oak_stage_q{q}_s{s}':{'tree_oak'} for q in plan['qualities'] for s in plan.get('oak_stage_seeds',[])})
expected.update({f'target_{prop_id}_q{q}_s{s}':{prop_id} for prop_id,seeds in plan.get('targeted_seed_sets',{}).items() for q in plan['qualities'] for s in seeds})
rows=[];failures=[]
for name,ids in expected.items():
 folder=OUT/name;path=folder/'manifest.json'
 if not path.exists():failures.append(name+': missing manifest');continue
 manifest=json.loads(path.read_text());records=manifest['records'];found={r['prop_id'] for r in records}
 budget=[{'id':r['prop_id'],'triangles':r['triangles'],'surfaces':r.get('surfaces'),'budget':r.get('actual_metadata',{}).get('performance_budget',{})} for r in records if any(r.get('actual_metadata',{}).get('performance_budget',{}).get(k,False) for k in ['triangles_over_target','surfaces_over_target'])]
 bad_exports=[r['prop_id'] for r in records if not r.get('export',{}).get('ok',False)]
 with (folder/'strict_topology.log').open('w') as handle:
  audit=subprocess.run([sys.executable,str(ROOT/'tools/audit_curated_exports.py'),'--directory',str(folder),'--strict'],stdout=handle,stderr=subprocess.STDOUT,cwd=ROOT)
 passed=found==ids and len(records)==len(ids) and not manifest['errors'] and not budget and not bad_exports and audit.returncode==0
 row={'group':name,'passed':passed,'records':len(records),'expected_records':len(ids),'missing':sorted(ids-found),'unexpected':sorted(found-ids),'generation_errors':manifest['errors'],'export_errors':bad_exports,'planning_budget_excesses':budget,'topology_exit_code':audit.returncode}
 rows.append(row)
 if not passed:failures.append(name)
 report={'passed':not failures and len(rows)==len(expected),'groups':rows,'failures':failures,'expected_total_cases':sum(map(len,expected.values())),'scope':'Actual Main UI selection/GLB export, default-profile budget and winding/closed-volume/zero-area contracts. Open leaves and embedded component surfaces may legitimately remain open. Native visual and platform proof are separate.'}
 (OUT/'final_validation_summary.json').write_text(json.dumps(report,indent=2)+'\n')
 print(name,'PASS' if passed else 'FAIL','budgets',len(budget),'topology',audit.returncode,flush=True)
raise SystemExit(0 if not failures and len(rows)==len(expected) else 1)
