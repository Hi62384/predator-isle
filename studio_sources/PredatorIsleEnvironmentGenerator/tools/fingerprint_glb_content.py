"""Exact geometry/material signature ignoring labels and metadata. Not shape equivalence."""
import json,struct,hashlib
from pathlib import Path
root=Path(__file__).resolve().parents[1];folder=root/'reports/curated_actual_ui_096';manifest=json.loads((folder/'manifest.json').read_text());groups={};records=[]
for row in manifest['records']:
 raw=(root/row['path'].removeprefix('res://')).read_bytes();size=struct.unpack_from('<I',raw,12)[0];j=json.loads(raw[20:20+size]);binstart=28+size;binary=raw[binstart:];h=hashlib.sha256()
 for mesh in j['meshes']:
  for prim in mesh['primitives']:
   for name,idx in sorted(list(prim['attributes'].items())+([('INDICES',prim['indices'])] if 'indices' in prim else [])):
    ac=j['accessors'][idx];view=j['bufferViews'][ac['bufferView']];start=view.get('byteOffset',0)+ac.get('byteOffset',0);h.update(name.encode());h.update(binary[start:view.get('byteOffset',0)+view['byteLength']])
 geometry=h.hexdigest()
 materials=[{k:v for k,v in m.items() if k not in ['name','extras']} for m in j.get('materials',[])];h.update(json.dumps(materials,sort_keys=True).encode())
 for im in j.get('images',[]):
  if 'bufferView' in im:
   view=j['bufferViews'][im['bufferView']];start=view.get('byteOffset',0);h.update(binary[start:start+view['byteLength']])
 combined=h.hexdigest();groups.setdefault(combined,[]).append(row['prop_id']);records.append({'prop_id':row['prop_id'],'geometry_hash':geometry,'geometry_material_hash':combined})
report={'note':'Exact signature excludes mesh/material names, root metadata. Different vertex ordering can hide equivalent shapes; matching hash is strong duplicate evidence, not visual review.','records':records,'exact_duplicate_groups':[v for v in groups.values() if len(v)>1]};(folder/'content_fingerprints.json').write_text(json.dumps(report,indent=2));print(report['exact_duplicate_groups'])
