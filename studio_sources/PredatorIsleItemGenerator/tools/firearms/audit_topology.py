"""Weld-by-position closed shell checks on actual exported glTF triangles."""
import json,struct,sys
from collections import defaultdict,Counter
from pathlib import Path
import numpy as np
from audit_glb import DT,SZ

def run(path):
 b=path.read_bytes();n,t=struct.unpack_from('<II',b,12);j=json.loads(b[20:20+n]);o=20+n;nb,t=struct.unpack_from('<II',b,o);blob=b[o+8:o+8+nb]
 def acc(i):
  a=j['accessors'][i];v=j['bufferViews'][a['bufferView']];d=np.dtype(DT[a['componentType']]);c=SZ[a['type']];return np.ndarray((a['count'],c),dtype=d,buffer=blob,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',d.itemsize*c),d.itemsize)).copy()
 rows=[]
 for mesh in j['meshes']:
  vertices=[];faces=[];index={}
  for p in mesh['primitives']:
   vs=acc(p['attributes']['POSITION']);ix=acc(p['indices']).ravel().reshape(-1,3);remap=[]
   for v in vs:
    key=tuple(np.rint(v/1e-7).astype(int));k=index.get(key)
    if k is None:k=len(vertices);index[key]=k;vertices.append(v)
    remap.append(k)
   faces.extend(np.asarray(remap)[ix].tolist())
  vs=np.asarray(vertices,dtype=float);fs=np.asarray(faces);valid=np.array([len(set(f))==3 for f in fs]);fs=fs[valid];edges=defaultdict(list)
  for fi,f in enumerate(fs):
   for a,b in zip(f,np.roll(f,-1)):edges[tuple(sorted((int(a),int(b))))].append((fi,int(a)<int(b)))
  boundary=sum(len(v)==1 for v in edges.values());nonman=sum(len(v)>2 for v in edges.values());directed=sum(len(v)==2 and v[0][1]==v[1][1] for v in edges.values())
  parent=list(range(len(fs)))
  def find(a):
   while parent[a]!=a:parent[a]=parent[parent[a]];a=parent[a]
   return a
  for e in edges.values():
   for f,_ in e[1:]:parent[find(f)]=find(e[0][0])
  comps=defaultdict(list)
  for i in range(len(fs)):comps[find(i)].append(i)
  shells=[]
  for ids in comps.values():
   tt=vs[fs[ids]];vol=np.einsum('ij,ij->i',tt[:,0],np.cross(tt[:,1],tt[:,2])).sum()/6
   shells.append({'triangles':len(ids),'signed_volume':float(vol),'bounds_min':tt.reshape(-1,3).min(0).tolist(),'bounds_max':tt.reshape(-1,3).max(0).tolist()})
  rows.append({'mesh':mesh.get('name'),'boundary_edges':boundary,'nonmanifold_edges':nonman,'same_direction_edges':directed,'collapsed_faces':int((~valid).sum()),'negative_volume_shells':sum(s['signed_volume']<-1e-12 for s in shells),'shells':shells})
 return {'asset':path.stem,'meshes':rows}
if __name__=='__main__':
 root=Path(sys.argv[1]);out=Path(sys.argv[2]);r=[run(p)for p in sorted(root.glob('*.glb')) if p.stem!='SawedOffDoubleBarrel'];out.write_text(json.dumps(r,indent=2));print('assets',len(r));
 for a in r:
  bad=[(m['mesh'],m['boundary_edges'],m['nonmanifold_edges'],m['same_direction_edges'],m['negative_volume_shells'])for m in a['meshes']if any(m[x]for x in ('boundary_edges','nonmanifold_edges','same_direction_edges','negative_volume_shells'))]
  if bad:print(a['asset'],bad)
