import json,sys,numpy as np
from pathlib import Path
p=Path(sys.argv[1]);d=json.loads(p.read_text());v=np.array(d['vertices']);tri=v[np.array(d['indices']).reshape(-1,3)];roots=np.array(d['roots']);rows=[]
# Generalized winding of the actual emitted closed wood, independent of graph.
for root in roots:
 x=tri-root;l=np.linalg.norm(x,axis=2);num=np.einsum('ij,ij->i',x[:,0],np.cross(x[:,1],x[:,2]));den=np.prod(l,axis=1)+np.einsum('ij,ij->i',x[:,0],x[:,1])*l[:,2]+np.einsum('ij,ij->i',x[:,1],x[:,2])*l[:,0]+np.einsum('ij,ij->i',x[:,2],x[:,0])*l[:,1];w=abs(np.arctan2(num,den).sum()/(2*np.pi));rows.append({'root':root.tolist(),'winding':float(w),'inside':bool(w>.5)})
out={'root_count':len(rows),'inside_count':sum(x['inside'] for x in rows),'outside_count':sum(not x['inside'] for x in rows),'outside':[x for x in rows if not x['inside']],'method':'generalized winding over actual emitted closed wood triangles, not requested graph'};p.with_name('willow_support_audit.json').write_text(json.dumps(out,indent=2));print(json.dumps({k:v for k,v in out.items() if k!='outside'}))
