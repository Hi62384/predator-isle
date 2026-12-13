#!/usr/bin/env python3
"""Export same-DNA before/after audit pairs; run under run_guarded.py.
Does not render or alter the production generator. Consumes pairs manifest.
"""
import argparse, collections, hashlib, json, subprocess
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--project',required=True);p.add_argument('--manifest',required=True);p.add_argument('--side',choices=['before','after'],required=True);p.add_argument('--godot',default='godot');p.add_argument('--skip-verified-before',action='store_true');a=p.parse_args()
manifest=Path(a.manifest).resolve();data=json.loads(manifest.read_text());groups=collections.defaultdict(list)
for row in data['pairs']:
    before=Path(row['before_glb'])
    if a.skip_verified_before and a.side=='before' and row.get('before_sha256') and before.is_file() and hashlib.sha256(before.read_bytes()).hexdigest()==row['before_sha256']: continue
    groups[(row['quality'],row['seed'],str(Path(row[a.side+'_glb']).parent))].append(row)
for (quality,seed,export_dir),rows in groups.items():
    Path(export_dir).mkdir(parents=True,exist_ok=True)
    group_digest=hashlib.sha256(','.join(r['prop_id'] for r in rows).encode()).hexdigest()[:8]
    report=manifest.parent/f'independent_perf_visual_{a.side}_q{quality}_s{seed}_{group_digest}.json'
    cmd=[a.godot,'--headless','--path',str(Path(a.project).resolve()),'--script','res://tests/audit_prop_pipeline.gd','--','--quality',str(quality),'--seeds',str(seed),'--ids',','.join(r['prop_id'] for r in rows),'--no-warm','--report',str(report),'--export-dir',export_dir]
    print('EXPORT_GROUP',a.side,quality,seed,len(rows),flush=True)
    subprocess.run(cmd,check=True)
    measured=json.loads(report.read_text());assert measured['source_unchanged'], 'Production source changed during export'
    by_id={r['prop_id']:r for r in measured['definitions']}
    for row in rows:
        result=by_id[row['prop_id']];out=Path(row[a.side+'_glb'])
        assert result['status']=='generated' and result.get('visual_export',{}).get('ok') and out.is_file(), result
        row[a.side+'_triangles']=result['fresh']['triangles']
        row[a.side+'_vertices']=result['fresh']['vertices']
        row[a.side+'_surfaces']=result['fresh']['surfaces']
        row[a.side+'_sha256']=hashlib.sha256(out.read_bytes()).hexdigest()
        row[a.side+'_generator_version']=measured['generator_version']
        row[a.side+'_source_report']=str(report)
        row[a.side+'_mesh_check']=result['mesh_check']
    manifest.write_text(json.dumps(data,indent=2)+'\n')
print('EXPORT_PAIRS_COMPLETE',a.side,len(data['pairs']),flush=True)
