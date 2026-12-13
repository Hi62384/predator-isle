"""Distinguish true within-fold self intersections from separate attached folds.
Reuses calibrated BVH+narrow-phase; does not call crossing folds a boolean union.
"""
import sys,runpy,json,hashlib
from pathlib import Path
args=sys.argv[sys.argv.index('--')+1:];glb=Path(args[0]);out=Path(args[1]);tool=Path(__file__).with_name('audit_glb_self_intersection.py');allout=out.with_suffix('.all.json')
sys.argv=[str(tool),'--',str(glb),str(allout),'Neural folds'];g=runpy.run_path(str(tool),run_name='__main__')
triangles=g['triangles'];parent=list(range(len(g['vertices'])))
def find(x):
 while parent[x]!=x:parent[x]=parent[parent[x]];x=parent[x]
 return x
for face in triangles:
 for x in face[1:]:parent[find(x)]=find(face[0])
within=[];between=[]
for hit in g['hits']:
 a,b=hit['faces'];(within if find(triangles[a][0])==find(triangles[b][0]) else between).append(hit)
r={'glb':str(glb),'sha256':hashlib.sha256(glb.read_bytes()).hexdigest(),'within_closed_fold_intersections':len(within),'between_separate_fold_intersections':len(between),'within_hits':within,'between_hits':between,'calibrated_full_report':str(allout),'note':'Separate host-attached fold crossings remain reported, not claimed welded or intersection-free. Within-fold intersections are structural failures.'};out.write_text(json.dumps(r,indent=2));print('ORGANIC_FOLD_INTERSECTIONS',len(within),'within',len(between),'between')
