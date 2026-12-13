"""Audit actual exported production bottle; GLB uses CCW outward winding."""
import json,math
from pathlib import Path
P=Path(__file__).resolve().parents[1]
exec((P/'tools/audit_fieldgear_glb.py').read_text().split('rows=[];errors=[]')[0])
d,b=readglb(P/'assets/fieldgear/insect_repellent_container.glb');rows=[];fail=[]
for m in d['meshes']:
 edges={};bad=0;volume=0;triangles=0
 for p in m['primitives']:
  v=acc(d,b,p['attributes']['POSITION']);ns=acc(d,b,p['attributes']['NORMAL']);ind=[q[0] for q in acc(d,b,p['indices'])]
  key=lambda i:tuple(round(x,7) for x in v[i])
  for k in range(0,len(ind),3):
   ids=ind[k:k+3];a,c,e=[v[i] for i in ids];normal=cross(sub(c,a),sub(e,a));n=[sum(ns[i][j] for i in ids) for j in range(3)];nl=math.sqrt(sum(x*x for x in normal));nn=math.sqrt(sum(x*x for x in n));bad+=nl<1e-12 or (nn>0 and sum(x*y for x,y in zip(normal,n))/(nl*nn)<-.01)
   volume+=sum(x*y for x,y in zip(a,cross(c,e)))/6;triangles+=1
   for i,j in zip(ids,ids[1:]+ids[:1]):
    x,y=key(i),key(j);edge=tuple(sorted((x,y)));entry=edges.setdefault(edge,[0,0]);entry[0]+=1;entry[1]+=1 if x<y else -1
 defects=sum(v!=[2,0] for v in edges.values());row={'mesh':m['name'],'triangles':triangles,'bad_orientation_or_degenerate':bad,'directed_edge_defects':defects,'signed_volume':volume};rows.append(row)
 if bad or defects or volume<=0:fail.append(row)
report={'asset':'insect_repellent_container','meshes':len(rows),'triangles':sum(r['triangles'] for r in rows),'failures':fail,'records':rows,'visual_approval':'pending native gate'}
(P/'reports/revision/repellent_topology.json').write_text(json.dumps(report,indent=2));print(json.dumps({'meshes':len(rows),'triangles':report['triangles'],'failures':fail}));raise SystemExit(bool(fail))
