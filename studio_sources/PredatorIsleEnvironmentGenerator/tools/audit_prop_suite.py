#!/usr/bin/env python3
"""Independent final CPU pipeline suite. Run under tools/run_guarded.py.
One bounded subprocess at a time, isolated app data, durable per-case .jsonl,
source-matched --resume checkpoints; never contacts/launches a user's computer.
"""
import argparse,json,os,subprocess,sys
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--project',required=True);p.add_argument('--output-dir',required=True);p.add_argument('--prefix',default='independent_perf_audit_candidate095');p.add_argument('--phase',choices=['catalog','async','stress','exports'],default='catalog');p.add_argument('--manifest');p.add_argument('--plan');p.add_argument('--godot',default='godot');p.add_argument('--start-at',choices=['medium','low','high_all','high_outliers'],default='medium');a=p.parse_args()
project=Path(a.project).resolve();out=Path(a.output_dir).resolve();out.mkdir(parents=True,exist_ok=True)
env=os.environ.copy();runtime=Path('/tmp')/(a.prefix+'_runtime')
for key in ['HOME','XDG_DATA_HOME','XDG_CONFIG_HOME','XDG_CACHE_HOME']:
 target=runtime/key;target.mkdir(parents=True,exist_ok=True);env[key]=str(target)
status={'phase':a.phase,'project':str(project),'isolated_runtime':str(runtime),'commands':[],'complete':False}
receipt=out/(a.prefix+'_'+a.phase+'_suite.json')
def run(cmd,label):
 print('SUITE_STAGE',label,flush=True)
 proc=subprocess.run(cmd,env=env)
 status['commands'].append({'label':label,'command':cmd,'exit_code':proc.returncode});receipt.write_text(json.dumps(status,indent=2)+'\n')
 if proc.returncode: print('SUITE_STAGE_FAILED',label,proc.returncode,flush=True);sys.exit(proc.returncode)
def pipeline(label,q,seeds,ids=None,warm=False):
 report=out/(a.prefix+'_'+label+'.json')
 cmd=[a.godot,'--headless','--path',str(project),'--script','res://tests/audit_prop_pipeline.gd','--','--quality',str(q),'--seeds',seeds,'--report',str(report),'--resume']
 if ids:cmd+=['--ids',','.join(ids)]
 if not warm:cmd+=['--no-warm']
 run(cmd,label)
 run([sys.executable,str(Path(__file__).with_name('audit_prop_report.py')),str(report),'--output',str(out/(a.prefix+'_'+label+'_summary.json'))],label+'_summary')
if a.phase=='catalog':
 if a.start_at=='medium': pipeline('medium',1,'24681,785122,963173',warm=True)
 if a.start_at in ['medium','low']: pipeline('low',0,'24681')
 if a.start_at in ['medium','low','high_all']: pipeline('high_all',2,'24681')
 pipeline('high_outliers',2,'24681,785122,963173',['tree_oak','tree_giant_rainforest_tree','plant_ferns','plant_flowering_bush','rock_pumice_pieces','ore_titanium__placer','ore_titanium__gravel','ore_placer_mineral_collections','ore_mineral_bearing_gravel_collections','ore_gold__gravel','ore_tin__placer','cave_cave_popcorn_deposits','fungus_coral_like_fungi','insect_cocoon_clusters','insect_egg_clusters','alien_sponge_like_organic_tissue','alien_holey_organic_overgrowth','alien_alien_biomass_masses','infected_trees'])
elif a.phase=='async':
 run([a.godot,'--headless','--path',str(project),'--script','res://tests/audit_prop_async.gd','--','--report',str(out/(a.prefix+'_async.json'))],'actual_jobs')
elif a.phase=='stress':
 assert a.plan,'--plan required';run([sys.executable,str(Path(__file__).with_name('audit_prop_stress.py')),'--project',str(project),'--plan',str(Path(a.plan).resolve()),'--output',str(out/(a.prefix+'_stress.json'))],'UI_maximum_and_small_scale')
elif a.phase=='exports':
 assert a.manifest,'--manifest required';run([sys.executable,str(Path(__file__).with_name('audit_prop_exports.py')),'--project',str(project),'--manifest',str(Path(a.manifest).resolve()),'--side','after'],'paired_exports')
status['complete']=True;receipt.write_text(json.dumps(status,indent=2)+'\n');print('SUITE_COMPLETE',a.phase,flush=True)
