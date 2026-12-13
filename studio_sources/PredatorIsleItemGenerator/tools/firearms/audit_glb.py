"""Read-only glTF mesh/normal/UV inventory; not an art-quality certification."""
import json,struct,hashlib,sys
from pathlib import Path
import numpy as np
DT={5120:'i1',5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'}
SZ={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def audit(path):
 b=path.read_bytes();n,t=struct.unpack_from('<II',b,12);j=json.loads(b[20:20+n]);offset=20+n;nb,t=struct.unpack_from('<II',b,offset);blob=b[offset+8:offset+8+nb]
 def acc(i):
  a=j['accessors'][i];v=j['bufferViews'][a['bufferView']];dtype=np.dtype(DT[a['componentType']]);c=SZ[a['type']];stride=v.get('byteStride',dtype.itemsize*c);off=v.get('byteOffset',0)+a.get('byteOffset',0)
  return np.ndarray((a['count'],c),dtype=dtype,buffer=blob,offset=off,strides=(stride,dtype.itemsize)).copy()
 rows=[]
 for mesh in j.get('meshes',[]):
  for pi,p in enumerate(mesh['primitives']):
   v=acc(p['attributes']['POSITION']);ix=acc(p['indices']).ravel().reshape(-1,3) if 'indices'in p else np.arange(len(v)).reshape(-1,3);tri=v[ix];cross=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]);area=np.linalg.norm(cross,axis=1);valid=area>1e-12
   normals=acc(p['attributes']['NORMAL']);avg=normals[ix].sum(axis=1);dot=(cross*avg).sum(axis=1)/(np.maximum(area*np.linalg.norm(avg,axis=1),1e-20));opp=int(np.count_nonzero((dot<-.05)&valid))
   rows.append({'mesh':mesh.get('name'),'primitive':pi,'triangles':len(ix),'degenerate_triangles':int((~valid).sum()),'opposing_vertex_normals':opp,'nonfinite_vertices':int((~np.isfinite(v)).sum()),'material':j.get('materials',[])[p.get('material',0)].get('name'),'bounds_min':v.min(0).tolist(),'bounds_max':v.max(0).tolist()})
 return {'asset':path.stem,'sha256':hashlib.sha256(b).hexdigest(),'triangles':sum(x['triangles'] for x in rows),'mesh_primitives':rows,'nodes':[{'name':n.get('name'),'extras':n.get('extras',{})}for n in j.get('nodes',[])],'visual_review':'pending; numeric validity does not establish realistic shapes or contacts'}
if __name__=='__main__':
 root=Path(sys.argv[1]);dest=Path(sys.argv[2]);paths=sorted(root.glob('*.glb'));paths=[p for p in paths if p.stem!='SawedOffDoubleBarrel'];result=[audit(p)for p in paths];dest.write_text(json.dumps(result,indent=2));print('assets',len(result),'opposed',sum(p['opposing_vertex_normals']for r in result for p in r['mesh_primitives']),'degenerate',sum(p['degenerate_triangles']for r in result for p in r['mesh_primitives']))
