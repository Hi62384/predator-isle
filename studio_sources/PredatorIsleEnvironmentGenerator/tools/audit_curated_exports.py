#!/usr/bin/env python3
"""Structural diagnostics of actual UI exports. No blanket visual pass inference."""
import argparse,json,subprocess,sys
from pathlib import Path
root=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--directory',default=str(root/'reports/curated_actual_ui_096'))
parser.add_argument('--strict',action='store_true',help='Fail on closed inward components, inconsistent directed edges or true zero-area faces; intentional open surfaces remain allowed')
args=parser.parse_args();directory=Path(args.directory).resolve();manifest=json.loads((directory/'manifest.json').read_text());out=directory/'topology';out.mkdir(exist_ok=True);rows=[]
for r in manifest['records']:
 path=root/r['path'].removeprefix('res://');report=out/(r['prop_id']+'.json')
 with (out/(r['prop_id']+'.log')).open('w') as log:subprocess.run([sys.executable,str(root/'tools/audit_glb_topology.py'),str(path),'--combine-nodes','--output',str(report)],stdout=log,stderr=subprocess.STDOUT,check=True)
 j=json.loads(report.read_text());surfaces=j['meshes'];closed_inward=[s['name'] for s in surfaces if not s['boundary_edges'] and not s['nonmanifold_edges'] and any(c['signed_volume_m3'] < -1e-10 for c in s['components'])];directed=[(s['name'],s['inconsistent_directed_edges']) for s in surfaces if s['inconsistent_directed_edges']];zero=[(s['name'],s['true_zero_area_faces']) for s in surfaces if s['true_zero_area_faces']]
 rows.append({'prop_id':r['prop_id'],'family':r['family'],'triangles':r['triangles'],'min_y':r['bounds_min'][1],'height':r['bounds_size'][1],'closed_inward_components':closed_inward,'directed_mismatch_surfaces':directed,'zero_area_surfaces':zero,'surface_closure':[{'name':s['name'],'boundary':s['boundary_edges'],'nonmanifold':s['nonmanifold_edges'],'components':len(s['components'])} for s in surfaces]})
 (out/'summary.json').write_text(json.dumps({'mode':'Diagnostics, not universal closed-manifold gate: leaves/membranes/webs legitimately open','rows':rows},indent=2))
 print(r['prop_id'],'inward',closed_inward,'directed',directed,'zero',zero,flush=True)
failed=[r['prop_id'] for r in rows if r['closed_inward_components'] or r['directed_mismatch_surfaces'] or r['zero_area_surfaces']]
if args.strict and failed:raise SystemExit('Strict structural contract failed: '+','.join(failed))
