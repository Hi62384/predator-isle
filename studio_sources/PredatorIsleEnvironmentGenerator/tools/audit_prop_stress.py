#!/usr/bin/env python3
"""Execute bounded UI-parameter stress plan; run under run_guarded.py."""
import argparse,json,subprocess
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--project',required=True);p.add_argument('--plan',required=True);p.add_argument('--output',required=True);p.add_argument('--godot',default='godot');a=p.parse_args()
plan=json.loads(Path(a.plan).read_text());out=Path(a.output).resolve();out.parent.mkdir(parents=True,exist_ok=True)
result={'scope':plan['scope'],'plan':plan,'cases':[],'complete':False}
for case in plan['cases']:
 for mode,qualities in [('large',plan['qualities']),('small',[2])]:
  for quality in qualities:
   stem=f"{case['prop_id']}_{mode}_q{quality}"; report=out.parent/(out.stem+'_'+stem+'.json')
   cmd=[a.godot,'--headless','--path',str(Path(a.project).resolve()),'--script','res://tests/audit_prop_pipeline.gd','--','--quality',str(quality),'--seeds',str(plan['seed']),'--ids',case['prop_id'],'--no-warm','--report',str(report),'--params-json',json.dumps(case['params']),'--dna-json',json.dumps(plan[mode+'_dna'])]
   print('STRESS_CASE',stem,flush=True);process=subprocess.run(cmd)
   if report.is_file():
    measured=json.loads(report.read_text());result['cases'].append({'mode':mode,'quality':quality,'source_unchanged':measured.get('source_unchanged'),'report':str(report),'exit_code':process.returncode,'row':measured.get('definitions',[{}])[0]})
   else: result['cases'].append({'mode':mode,'quality':quality,'prop_id':case['prop_id'],'exit_code':process.returncode,'error':'no report'})
   out.write_text(json.dumps(result,indent=2)+'\n')
result['complete']=True;result['failed']=sum(r['exit_code']!=0 or r.get('row',{}).get('status')!='generated' for r in result['cases']);result['over_one_second']=sum(r.get('row',{}).get('fresh',{}).get('full_cpu_pipeline_ms',float('inf'))>1000 for r in result['cases']);out.write_text(json.dumps(result,indent=2)+'\n')
print('STRESS_COMPLETE',len(result['cases']),'failed',result['failed'],'over_one_second',result['over_one_second'],flush=True)
raise SystemExit(1 if result['failed'] else 0)
