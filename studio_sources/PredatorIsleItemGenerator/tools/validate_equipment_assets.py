import json,struct,math,pathlib,sys
import numpy as np
P=pathlib.Path(__file__).resolve().parents[1]
def accessor(doc,binary,index):
 a=doc['accessors'][index];view=doc['bufferViews'][a['bufferView']];types={5120:'i1',5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'};dim={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']];dtype=np.dtype(types[a['componentType']]);offset=view.get('byteOffset',0)+a.get('byteOffset',0);stride=view.get('byteStride',dim*dtype.itemsize)
 return np.ndarray((a['count'],dim),dtype=dtype,buffer=binary,offset=offset,strides=(stride,dtype.itemsize)).copy()
folder=sys.argv[1] if len(sys.argv)>1 else 'equipment'
rows=[]
for path in sorted((P/'assets'/folder).glob('*.glb')):
 raw=path.read_bytes();jlen=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+jlen]);off=20+jlen;blen=struct.unpack_from('<I',raw,off)[0];binary=raw[off+8:off+8+blen];errors=[];triangles=0;degenerate=0;wrong=0
 for mesh in doc.get('meshes',[]):
  for pr in mesh['primitives']:
   at=pr['attributes'];v=accessor(doc,binary,at['POSITION']);n=accessor(doc,binary,at['NORMAL']);uv=accessor(doc,binary,at['TEXCOORD_0']);idx=accessor(doc,binary,pr['indices']).reshape(-1).astype(np.int64) if 'indices' in pr else np.arange(len(v));faces=idx.reshape(-1,3);triangles+=len(faces)
   if not all(np.isfinite(a).all() for a in [v,n,uv]):errors.append('nonfinite vertex attribute')
   if np.max(np.abs(np.linalg.norm(n,axis=1)-1))>.02:errors.append('non-unit normal')
   cross=np.cross(v[faces[:,1]]-v[faces[:,0]],v[faces[:,2]]-v[faces[:,0]]);area=np.linalg.norm(cross,axis=1);degenerate+=int(np.sum(area<1e-11));dots=np.sum(cross*n[faces].mean(axis=1),axis=1);wrong+=int(np.sum(dots < -1e-10))
 if degenerate:errors.append(f'{degenerate} degenerate triangles')
 if wrong:errors.append(f'{wrong} reversed normal/winding triangles')
 rows.append({'id':path.stem,'triangles':triangles,'mesh_nodes':len(doc.get('meshes',[])),'materials':len(doc.get('materials',[])),'bytes':len(raw),'errors':errors})
(P/'reports'/f'{folder}_asset_validation.json').write_text(json.dumps(rows,indent=2));print(json.dumps(rows,indent=2))
raise SystemExit(1 if any(r['errors'] for r in rows) else 0)
