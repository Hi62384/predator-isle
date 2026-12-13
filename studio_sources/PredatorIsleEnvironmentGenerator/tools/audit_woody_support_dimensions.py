"""Actual emitted shaft vertex distances and support heights, not a render gate."""
import argparse,ast,json
from pathlib import Path
import numpy as np
p=argparse.ArgumentParser();p.add_argument('payload');p.add_argument('--output',required=True);a=p.parse_args()
x=json.loads(Path(a.payload).read_text());v=np.asarray(x['vertices']);f=np.asarray(x['indices']).reshape(-1,3)
groups={}
for s in x['qa_spans']:
 if s.get('kind')!='span':continue
 pi=s['path_index'];g=groups.setdefault(pi,{'parent':s['path_parent'],'diameters':[],'vertices':[],'length':0.})
 pts=np.asarray(ast.literal_eval(str(s['points']).replace('(', '[').replace(')', ']')),float)
 # PackedVector3Array JSON becomes a sequence of parenthesized triples.
 verts=v[np.unique(f[s['start']:s['end']].flatten())]
 distances=np.full(len(verts),np.inf)
 for start,end in zip(pts,pts[1:]):
  d=end-start;t=np.clip((verts-start)@d/max(d@d,1e-20),0,1)
  distances=np.minimum(distances,np.linalg.norm(verts-(start+t[:,None]*d),axis=1))
 g['diameters'].extend(2*distances);g['vertices'].extend(verts.tolist());g['length']+=sum(np.linalg.norm(np.diff(pts,axis=0),axis=1))
primary=[];secondary=[]
for pi,g in groups.items():
 verts=np.asarray(g['vertices']);dia=np.asarray(g['diameters']);top=verts[:,1]>=np.percentile(verts[:,1],60)
 row={'path':pi,'parent':g['parent'],'shaft_centerline_length_m':g['length'],'emitted_y_min_max_m':[float(verts[:,1].min()),float(verts[:,1].max())],'emitted_diameter_p10_p50_p90_m':np.percentile(dia,[10,50,90]).tolist(),'upper_shaft_diameter_median_m':float(np.median(dia[top]))}
 if g['parent']==0:primary.append(row)
 elif g['parent'] in groups and groups[g['parent']]['parent']==0:secondary.append(row)
r={'payload':a.payload,'method':'Diameter proxy is twice actual emitted shaft vertex nearest-distance to associated centerline segments; excludes junction faces. Not native visual acceptance.','primary_boughs':primary,'secondary_laterals':secondary};Path(a.output).write_text(json.dumps(r,indent=2));print(json.dumps(r,indent=2))
