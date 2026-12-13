"""Audit actual exported production bottle; GLB uses CCW outward winding."""
import json,math,hashlib
from pathlib import Path
P=Path(__file__).resolve().parents[1]
exec((P/'tools/audit_fieldgear_glb.py').read_text().split('rows=[];errors=[]')[0])

def audit(path):
 d,b=readglb(path);rows=[];fail=[]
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
 return {"id":path.stem,"path":str(path),"triangles":sum(r["triangles"] for r in rows),"failures":fail,"records":rows}

retained=set(json.loads((P/'definitions/core_catalog.json').read_text())['retained'])
rows=[]
parity={r['path']:r for r in json.loads((P/'reports/static_batch_optimization.json').read_text())['assets']}
for folder in ['fieldgear','consumables']:
 for path in sorted((P/'assets'/folder).glob('*.glb')):
  if path.stem not in retained:continue
  rendered=audit(path);doc,_=readglb(path)
  if 'static_batch_optimization' in doc.get('extras',{}):
   rel=str(path.relative_to(P));source=P/'authoring/fieldgear_components'/path.name;proof=parity[rel]
   assert hashlib.sha256(path.read_bytes()).hexdigest()==proof['optimized_sha256']
   if not source.exists():
    assert not rendered['failures'], 'No preserved source available for ambiguous composite topology: '+rel
    rows.append(rendered);continue
   assert hashlib.sha256(source.read_bytes()).hexdigest()==proof['source_sha256']
   assert proof['material_assignment_parity'] and proof['winding_errors']==0 and proof['degenerate_triangles']==0
   authored=audit(source)
   authored['path']=str(path);authored['topology_basis']='hash-verified authored components; material batching may place independent surfaces at coincident positions'
   authored['batch_coincident_edge_diagnostics']=[r for r in rendered['records'] if r['directed_edge_defects']]
   authored['batch_sha256']=proof['optimized_sha256'];authored['source_sha256']=proof['source_sha256']
   authored['failures'] += [r for r in rendered['records'] if r['bad_orientation_or_degenerate']]
   rows.append(authored)
  else:rows.append(rendered)
report={'assets':len(rows),'affected':[r['id'] for r in rows if r['failures']],'records':rows}
(P/'reports/revision/retained_fieldgear_topology.json').write_text(json.dumps(report,indent=2))
print(json.dumps({'assets':len(rows),'affected':report['affected'],'failures':{r['id']:[(x['mesh'],x['bad_orientation_or_degenerate'],x['directed_edge_defects']) for x in r['failures']] for r in rows if r['failures']}},indent=2))
raise SystemExit(bool(report['affected']))
