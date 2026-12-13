#!/usr/bin/env python3
"""Join frozen baseline/final audit evidence without claiming GPU/average-PC speed."""
import argparse,collections,hashlib,json,math,statistics
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--reports',default='reports');p.add_argument('--prefix',default='independent_perf_audit_candidate095');p.add_argument('--output',default='reports/independent_perf_audit_comparison.json');a=p.parse_args();root=Path(a.reports)
def read(name):return json.loads((root/name).read_text())
def good(report):return {(r['prop_id'],int(r['seed'])):r for r in report['definitions'] if r['status']=='generated'}
def stats(v):
 v=sorted(v)
 return {'count':len(v),'median':statistics.median(v),'p95_nearest_rank':v[math.ceil(len(v)*.95)-1],'max':max(v)} if v else None
baseline=read('independent_perf_audit_baseline094_medium.json');final=read(a.prefix+'_medium.json');before=good(baseline);after=good(final);joined=sorted(before.keys()&after.keys());all_quality={q:good(read(a.prefix+'_'+label+'.json')) for q,label in [(0,'low'),(1,'medium'),(2,'high_all')]}
lod=[]
for id,seed in sorted(all_quality[0]):
 if (id,seed) not in all_quality[1] or (id,seed) not in all_quality[2]:continue
 tri=[all_quality[q][id,seed]['fresh']['triangles'] for q in range(3)]
 if not tri[0]<=tri[1]<=tri[2]:lod.append({'prop_id':id,'seed':seed,'triangles':tri})
comparison={'scope':'Same-DNA independent fresh CPU pipeline comparison on recorded two-logical-CPU cloud affinity; no GPU/average-PC guarantee. All output-mesh correctness checks excluded from timers.','matched_medium_cases':len(joined),'before_only':sorted(set(before)-set(after)),'after_only':sorted(set(after)-set(before)),'quality_default_coverage':{},'families':{},'LOD_nonmonotonic':lod,'source_reports_complete_and_unchanged':all(read(a.prefix+'_'+label+'.json').get('complete') and read(a.prefix+'_'+label+'.json').get('source_unchanged') for label in ['low','medium','high_all','high_outliers'])}
for q,rows in all_quality.items():
 vals=list(rows.values());comparison['quality_default_coverage'][str(q)]={'cases':len(vals),'unique_available_definitions':len({r['prop_id'] for r in vals}),'fresh_ms':stats([r['fresh']['full_cpu_pipeline_ms'] for r in vals]),'triangles':stats([r['fresh']['triangles'] for r in vals]),'main_thread_ms':stats([r['fresh']['synchronous_main_thread_ms'] for r in vals]),'over_one_second':sum(r['fresh']['full_cpu_pipeline_ms']>1000 for r in vals),'main_thread_over_16_7ms':sum(r['fresh']['synchronous_main_thread_ms']>16.7 for r in vals)}
for label,rows in [('before',before),('after',after)]:
 comparison[label+'_medium']={'fresh_ms':stats([rows[k]['fresh']['full_cpu_pipeline_ms'] for k in joined]),'main_thread_ms':stats([rows[k]['fresh']['synchronous_main_thread_ms'] for k in joined]),'triangles':stats([rows[k]['fresh']['triangles'] for k in joined]),'surface_max':max(rows[k]['fresh']['surfaces'] for k in joined),'over_one_second':sum(rows[k]['fresh']['full_cpu_pipeline_ms']>1000 for k in joined)}
for family in sorted({r['family'] for r in after.values()}):
 ks=[k for k in joined if after[k]['family']==family]
 comparison['families'][family]={'cases':len(ks),'before_triangles':stats([before[k]['fresh']['triangles'] for k in ks]),'after_triangles':stats([after[k]['fresh']['triangles'] for k in ks]),'median_triangle_reduction_percent':statistics.median([100*(1-after[k]['fresh']['triangles']/before[k]['fresh']['triangles']) for k in ks]),'before_fresh_ms':stats([before[k]['fresh']['full_cpu_pipeline_ms'] for k in ks]),'after_fresh_ms':stats([after[k]['fresh']['full_cpu_pipeline_ms'] for k in ks])}
comparison['medium_triangle_increases']=[{'prop_id':k[0],'seed':k[1],'before':before[k]['fresh']['triangles'],'after':after[k]['fresh']['triangles']} for k in joined if after[k]['fresh']['triangles']>before[k]['fresh']['triangles']]
comparison['final_mesh_warnings']=[];comparison['final_tiny_area_advisories']=[]
for label in ['low','medium','high_all','high_outliers']:
 for row in read(a.prefix+'_'+label+'.json')['definitions']:
  if row['status']!='generated':continue
  check=row['mesh_check']
  if check['errors'] or check['degenerate_triangles'] or check['opposed_face_normals']:comparison['final_mesh_warnings'].append({'set':label,'prop_id':row['prop_id'],'seed':row['seed'],**check})
  if check.get('tiny_area_triangles_advisory'):comparison['final_tiny_area_advisories'].append({'set':label,'prop_id':row['prop_id'],'seed':row['seed'],'tiny_area_triangles_advisory':check['tiny_area_triangles_advisory']})
freeze=read('independent_perf_audit_candidate095_frozen_sources.json');project=Path(freeze['project']);comparison['production_hash_mismatches']=[file for file,digest in freeze['sha256'].items() if not(project/file).is_file() or hashlib.sha256((project/file).read_bytes()).hexdigest()!=digest]
Path(a.output).write_text(json.dumps(comparison,indent=2)+'\n');print(json.dumps({k:v for k,v in comparison.items() if k in ['matched_medium_cases','before_medium','after_medium','LOD_nonmonotonic','source_reports_complete_and_unchanged','production_hash_mismatches']},indent=2))
