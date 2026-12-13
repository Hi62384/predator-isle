#!/usr/bin/env python3
"""Independent GLB topology diagnostic. Combines material seams per mesh.
Open foliage expected; glTF closed outward surfaces need positive signed volume.
"""
import argparse,json,struct,hashlib
from pathlib import Path
from collections import Counter,defaultdict
import numpy as np
p=argparse.ArgumentParser();p.add_argument('glb');p.add_argument('--output',required=True);p.add_argument('--combine-nodes',action='store_true');p.add_argument('--weld-tolerance',type=float,default=1e-7);a=p.parse_args();raw=Path(a.glb).read_bytes();assert raw[:4]==b'glTF';size=struct.unpack_from('<I',raw,12)[0];j=json.loads(raw[20:20+size]);off=20+size;bs,bt=struct.unpack_from('<II',raw,off);assert bt==0x004e4942;blob=raw[off+8:off+8+bs]
dtypes={5120:'i1',5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'};widths={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def accessor(idx):
 ac=j['accessors'][idx];v=j['bufferViews'][ac['bufferView']];dt=np.dtype(dtypes[ac['componentType']]);w=widths[ac['type']];start=v.get('byteOffset',0)+ac.get('byteOffset',0);stride=v.get('byteStride',w*dt.itemsize);return np.ndarray((ac['count'],w),dtype=dt,buffer=blob,offset=start,strides=(stride,dt.itemsize)).copy()
def audit(mesh):
 positions=[];faces=[];base=0;materials=[]
 for transform,prim in mesh.get('_world_primitives',[(np.eye(4),x) for x in mesh['primitives']]):
  assert prim.get('mode',4)==4
  xyz=accessor(prim['attributes']['POSITION']).astype(float);xyz=(np.c_[xyz,np.ones(len(xyz))]@transform.T)[:,:3];ind=accessor(prim['indices']).astype(np.int64).reshape(-1,3) if 'indices' in prim else np.arange(len(xyz)).reshape(-1,3);positions.extend(xyz);faces.extend(ind+base);base+=len(xyz);materials.append(j.get('materials',[{}])[prim.get('material',0)].get('name'))
 xyz=np.array(positions);f=np.array(faces,dtype=int);keys=np.round(xyz/a.weld_tolerance).astype(np.int64);_,representatives,inverse=np.unique(keys,axis=0,return_index=True,return_inverse=True);v=xyz[representatives];wf=inverse[f];edge_counts=Counter();edge_dirs=Counter();parent=list(range(len(v)))
 def find(i):
  while parent[i]!=i:parent[i]=parent[parent[i]];i=parent[i]
  return i
 def union(i,k):
  x,y=find(i),find(k)
  if x!=y:parent[y]=x
 for face in wf:
  for x,y in zip(face,np.roll(face,-1)):
   x,y=int(x),int(y);key=(min(x,y),max(x,y));edge_counts[key]+=1;edge_dirs[key]+=1 if x<y else -1;union(x,y)
 cross=np.cross(xyz[f[:,1]]-xyz[f[:,0]],xyz[f[:,2]]-xyz[f[:,0]]);areas=np.linalg.norm(cross,axis=1)*.5;vol=np.einsum('ij,ij->i',xyz[f[:,0]],np.cross(xyz[f[:,1]],xyz[f[:,2]]))/6;groups=defaultdict(lambda:{'faces':0,'signed_volume_m3':0.0})
 for face,volume in zip(wf,vol):g=groups[find(int(face[0]))];g['faces']+=1;g['signed_volume_m3']+=float(volume)
 return {'name':mesh.get('name'),'materials':materials,'vertices':len(xyz),'welded_vertices':len(v),'triangles':len(f),'boundary_edges':sum(n==1 for n in edge_counts.values()),'nonmanifold_edges':sum(n>2 for n in edge_counts.values()),'inconsistent_directed_edges':sum(n==2 and edge_dirs[e]!=0 for e,n in edge_counts.items()),'collapsed_faces_after_weld':sum(len(set(map(int,face)))<3 for face in wf),'true_zero_area_faces':int(sum(areas<1e-18)),'minimum_area_m2':float(min(areas)),'signed_volume_m3':float(sum(vol)),'components':sorted(groups.values(),key=lambda x:-x['faces'])}
combined=[]
def local_matrix(node):
 if 'matrix' in node:return np.array(node['matrix']).reshape(4,4,order='F')
 x,y,z,w=node.get('rotation',[0,0,0,1]);m=np.eye(4);m[:3,:3]=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])@np.diag(node.get('scale',[1,1,1]));m[:3,3]=node.get('translation',[0,0,0]);return m
def visit(index,parent):
 node=j['nodes'][index];m=parent@local_matrix(node)
 if 'mesh' in node:
  for prim in j['meshes'][node['mesh']]['primitives']:combined.append((m,prim))
 for child in node.get('children',[]):visit(child,m)
if a.combine_nodes:
 for index in j.get('scenes',[{}])[j.get('scene',0)].get('nodes',[]):visit(index,np.eye(4))
result_meshes=[audit(m) for m in j['meshes']]
if combined:result_meshes.append(audit({'name':'COMBINED_ALL_NODES_WORLD_SPACE','primitives':[],'_world_primitives':combined}))
r={'glb':a.glb,'sha256':hashlib.sha256(raw).hexdigest(),'weld_tolerance_m':a.weld_tolerance,'orientation':'glTF counterclockwise; outward closed components should have positive signed volume','note':'Each mesh combines material primitives; open leaf boundaries expected. Mesh-local coordinates; node transforms not applied.','meshes':result_meshes};Path(a.output).write_text(json.dumps(r,indent=2));print(json.dumps(r,indent=2))
