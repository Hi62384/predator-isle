#!/usr/bin/env python3
"""Summarize independent staged pipeline reports (stdlib only).
No normalized/average-PC estimates: all figures belong to recorded machine.
"""
import argparse, collections, json, math, statistics
from pathlib import Path
BUDGETS = {'tree':16000,'plant':4000,'root_vine':3000,'rock':3000,'ore':8000,'crystal':4000,'cave':8000,'fungus':5000,'insect':12000,'alien':16000,'debris':2000}
def stats(values):
    values = sorted(values)
    if not values: return None
    return {'count':len(values),'median':statistics.median(values),'p95_nearest_rank':values[math.ceil(len(values)*.95)-1],'max':values[-1]}
def summarize(path):
    data=json.loads(Path(path).read_text()); rows=data['definitions']; good=[r for r in rows if r['status']=='generated']; families=collections.defaultdict(list)
    for row in good: families[row['family']].append(row)
    out={'source':str(path),'complete':data.get('complete',False),'generator_version':data.get('generator_version'),'machine':data.get('machine'),'source_unchanged':data.get('source_unchanged'),'status_counts':dict(collections.Counter(r['status'] for r in rows)),'unique_generated_definitions':len({r['prop_id'] for r in good}),'unique_missing_definitions':len({r['prop_id'] for r in rows if r['status']=='missing_external_asset'}),'quality':data['quality'],'seeds':data['seeds'],'stages':{},'families':{},'budget_note':'Planning targets for one environmental prop variant, not universal engine limits. Large/hero exceptions require measured scene profiling. High targets are twice medium; low one third (minimum 500). CPU sums are not event-to-visible-frame latency.'}
    for mode in ['fresh','memory_cached','disk_cached']:
        fields=sorted(set().union(*(r.get(mode,{}).keys() for r in good))) if good else []
        out['stages'][mode]={k:stats([r[mode][k] for r in good if isinstance(r.get(mode,{}).get(k),(int,float))]) for k in fields if k.endswith('_ms') or k in ['triangles','vertices','surfaces']}
    for family, subset in sorted(families.items()):
        medium=BUDGETS.get(family,8000)
        budget=max(500,medium//3) if data['quality']==0 else medium*(2 if data['quality']==2 else 1)
        out['families'][family]={'cases':len(subset),'unique_definitions':len({r['prop_id'] for r in subset}),'fresh_pipeline_ms':stats([r['fresh']['full_cpu_pipeline_ms'] for r in subset]),'raw_generate_ms':stats([r['fresh']['generate_wrapper_ms'] for r in subset]),'main_thread_ms':stats([r['fresh']['synchronous_main_thread_ms'] for r in subset]),'triangles':stats([r['fresh']['triangles'] for r in subset]),'planning_triangle_budget':budget,'over_triangle_budget':sum(r['fresh']['triangles']>budget for r in subset),'slowest':[{k:r[k] for k in ['prop_id','seed']}|{'ms':r['fresh']['full_cpu_pipeline_ms'],'raw_ms':r['fresh']['generate_wrapper_ms'],'build_ms':r['fresh']['synchronous_main_thread_ms'],'triangles':r['fresh']['triangles']} for r in sorted(subset,key=lambda r:r['fresh']['full_cpu_pipeline_ms'],reverse=True)[:3]]}
    out['fresh_over_1000ms']=sum(r['fresh']['full_cpu_pipeline_ms']>1000 for r in good)
    out['fresh_over_500ms']=sum(r['fresh']['full_cpu_pipeline_ms']>500 for r in good)
    out['main_thread_over_16_7ms']=sum(r['fresh']['synchronous_main_thread_ms']>16.7 for r in good)
    out['max_payload_bytes']=max((r.get('payload_bytes_estimate',0) for r in good),default=0)
    out['max_mesh_buffer_bytes']=max((r['mesh_check'].get('mesh_buffer_bytes_estimate',0) for r in good),default=0)
    out['tiny_area_advisories']=[{'prop_id':r['prop_id'],'seed':r['seed'],'count':r['mesh_check'].get('tiny_area_triangles_advisory',0)} for r in good if r['mesh_check'].get('tiny_area_triangles_advisory',0)]
    out['mesh_warnings']=[{'prop_id':r['prop_id'],'seed':r['seed'],**r['mesh_check']} for r in good if r['mesh_check']['degenerate_triangles'] or r['mesh_check']['opposed_face_normals'] or r['mesh_check']['errors']]
    return out
if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('report');parser.add_argument('--output');a=parser.parse_args()
    data=summarize(a.report);text=json.dumps(data,indent=2)+'\n'
    if a.output: Path(a.output).write_text(text)
    else: print(text,end='')
