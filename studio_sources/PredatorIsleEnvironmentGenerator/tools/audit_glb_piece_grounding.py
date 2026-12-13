#!/usr/bin/env python3
"""Independent per-connected-piece transformed GLB grounding proof."""
import sys,runpy,io,contextlib,json
from pathlib import Path
import numpy as np
source=sys.argv[1];output=sys.argv[2]
sys.argv=['audit_glb_topology.py',source,'--combine-nodes','--output',output+'.topology.json']
with contextlib.redirect_stdout(io.StringIO()):env=runpy.run_path(str(Path(__file__).with_name('audit_glb_topology.py')))
vertices=[];faces=[];offset=0
for transform,prim in env['combined']:
 xyz=env['accessor'](prim['attributes']['POSITION']).astype(float);xyz=(np.c_[xyz,np.ones(len(xyz))]@transform.T)[:,:3]
 f=env['accessor'](prim['indices']).reshape(-1,3).astype(int)
 vertices.extend(xyz);faces.extend(f+offset);offset+=len(xyz)
xyz=np.array(vertices);keys=np.round(xyz/1e-7).astype(np.int64);_,reps,inverse=np.unique(keys,axis=0,return_index=True,return_inverse=True);v=xyz[reps];faces=inverse[np.array(faces)];parent=list(range(len(v)))
def find(i):
 while parent[i]!=i:parent[i]=parent[parent[i]];i=parent[i]
 return i
for face in faces:
 for a,b in zip(face,np.roll(face,-1)):parent[find(int(a))]=find(int(b))
groups={}
for i,vertex in enumerate(v):groups.setdefault(find(i),[]).append(vertex)
rows=[{'minimum_y':float(np.min(a,axis=0)[1]),'maximum_y':float(np.max(a,axis=0)[1]),'vertices':len(a)} for a in groups.values()]
report={'source':source,'pieces':rows,'piece_count':len(rows),'all_pieces_grounded':all(abs(r['minimum_y'])<1e-6 for r in rows),'method':'World-transformed GLB positions, welded1e-7m, connected triangle components; not whole-cluster bounds'}
Path(output).write_text(json.dumps(report,indent=2)+'\n');print(json.dumps(report,indent=2));raise SystemExit(0 if report['all_pieces_grounded'] else 1)
