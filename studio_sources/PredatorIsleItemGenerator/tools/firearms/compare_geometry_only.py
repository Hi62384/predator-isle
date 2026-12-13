"""Assert a material-only candidate keeps geometry, UVs and animation hierarchy intact."""
import sys,json,struct,hashlib
from pathlib import Path
import numpy as np
from audit_glb import DT,SZ

def digest(path):
 b=Path(path).read_bytes();n=struct.unpack_from('<I',b,12)[0];j=json.loads(b[20:20+n]);off=20+n;nb=struct.unpack_from('<I',b,off)[0];blob=b[off+8:off+8+nb]
 def acc(i):
  a=j['accessors'][i];v=j['bufferViews'][a['bufferView']];dt=np.dtype(DT[a['componentType']]);c=SZ[a['type']];stride=v.get('byteStride',dt.itemsize*c);start=v.get('byteOffset',0)+a.get('byteOffset',0)
  return np.ndarray((a['count'],c),dtype=dt,buffer=blob,offset=start,strides=(stride,dt.itemsize)).copy()
 h=hashlib.sha256()
 for m in j.get('meshes',[]):
  h.update(m.get('name','').encode())
  for p in m['primitives']:
   for k,i in sorted(p['attributes'].items()):h.update(k.encode());h.update(acc(i).tobytes())
   if 'indices'in p:h.update(acc(p['indices']).tobytes())
 nodes=[{k:n[k] for k in ('name','mesh','children','matrix','rotation','translation','scale') if k in n} for n in j.get('nodes',[])]
 h.update(json.dumps(nodes,sort_keys=True).encode());return h.hexdigest()
a,b,out=sys.argv[1:];da,db=digest(a),digest(b);r={'baseline':a,'candidate':b,'baseline_geometry_uv_hierarchy_sha256':da,'candidate_geometry_uv_hierarchy_sha256':db,'unchanged':da==db};Path(out).write_text(json.dumps(r,indent=2));print(json.dumps(r));sys.exit(0 if da==db else 1)
