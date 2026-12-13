"""Failing integrity gate for one visual firearm GLB. Never certifies realism."""
import json,sys,struct
from pathlib import Path
from audit_glb import audit
from audit_topology import run
p=Path(sys.argv[1]);a=audit(p);t=run(p);errors=[]
data=p.read_bytes();jsize=struct.unpack_from('<I',data,12)[0];doc=json.loads(data[20:20+jsize])
for material in doc.get('materials',[]):
 if material.get('doubleSided',False):errors.append('Culling disabled: '+material.get('name','unnamed'))
for q in a['mesh_primitives']:
 for key in ('opposing_vertex_normals','degenerate_triangles','nonfinite_vertices'):
  if q[key]:errors.append(f"{q['mesh']}: {key}={q[key]}")
for q in t['meshes']:
 for key in ('boundary_edges','nonmanifold_edges','same_direction_edges','negative_volume_shells'):
  if q[key]:errors.append(f"{q['mesh']}: {key}={q[key]}")
result={'asset':p.stem,'sha256':a['sha256'],'triangles':a['triangles'],'errors':errors,'integrity_pass':not errors,'visual_realism_approval':False};Path(sys.argv[2]).write_text(json.dumps(result,indent=2));print(json.dumps(result));sys.exit(1 if errors else 0)
