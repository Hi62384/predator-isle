#!/usr/bin/env python3
"""Cross-material, cross-node CLOSED geology contract for actual exported GLBs.
Checks topology, each disconnected solid's signed volume, tangent-space UV
Jacobian, and face/shading-normal parity. This is not a GUI rendering test.
"""
import argparse, json, struct, hashlib
from pathlib import Path
from collections import defaultdict, Counter
import numpy as np


def audit(path, tolerance=1e-7):
 raw=Path(path).read_bytes();assert raw[:4]==b'glTF';size=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+size]);offset=20+size;length,kind=struct.unpack_from('<II',raw,offset);assert kind==0x004e4942;blob=raw[offset+8:offset+8+length]
 def accessor(index):
  a=doc['accessors'][index];v=doc['bufferViews'][a['bufferView']];dt=np.dtype({5120:'i1',5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'}[a['componentType']]);w={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']];return np.ndarray((a['count'],w),dtype=dt,buffer=blob,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',w*dt.itemsize),dt.itemsize)).copy()
 def matrix(n):
  if 'matrix' in n:return np.array(n['matrix']).reshape(4,4).T
  m=np.eye(4);m[:3,3]=n.get('translation',[0,0,0]);x,y,z,w=n.get('rotation',[0,0,0,1]);m[:3,:3]=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])@np.diag(n.get('scale',[1,1,1]));return m
 positions=[];normals=[];uvs=[];faces=[];primitive_names=[];mapped=[];base=0
 def visit(idx,parent):
  nonlocal base
  node=doc['nodes'][idx];transform=parent@matrix(node)
  if 'mesh' in node:
   mesh=doc['meshes'][node['mesh']]
   for p in mesh['primitives']:
    assert p.get('mode',4)==4;v=accessor(p['attributes']['POSITION']).astype(float);n=accessor(p['attributes']['NORMAL']).astype(float);uv=accessor(p['attributes']['TEXCOORD_0']).astype(float);f=accessor(p['indices']).astype(int).reshape(-1,3) if 'indices' in p else np.arange(len(v)).reshape(-1,3)
    positions.extend(v@transform[:3,:3].T+transform[:3,3]);normals.extend(n@np.linalg.inv(transform[:3,:3]));uvs.extend(uv);faces.extend(f+base);base+=len(v)
    mat=doc.get('materials',[{}])[p.get('material',0)];is_mapped='baseColorTexture' in mat.get('pbrMetallicRoughness',{});mapped.extend([is_mapped]*len(f));primitive_names.extend([node.get('name',mesh.get('name',''))]*len(f))
  for child in node.get('children',[]):visit(child,transform)
 for node in doc['scenes'][doc.get('scene',0)]['nodes']:visit(node,np.eye(4))
 xyz=np.asarray(positions);f=np.asarray(faces,dtype=int);uv=np.asarray(uvs);ns=np.asarray(normals);mapped=np.asarray(mapped)
 _,representatives,inverse=np.unique(np.round(xyz/tolerance).astype(np.int64),axis=0,return_index=True,return_inverse=True);wf=inverse[f];parent=list(range(len(representatives)));edges=Counter();dirs=Counter()
 def root(i):
  while parent[i]!=i:parent[i]=parent[parent[i]];i=parent[i]
  return i
 for face in wf:
  for a,b in zip(face,np.roll(face,-1)):
   a,b=int(a),int(b);key=(min(a,b),max(a,b));edges[key]+=1;dirs[key]+=1 if a<b else -1;ra,rb=root(a),root(b)
   if ra!=rb:parent[rb]=ra
 e1=xyz[f[:,1]]-xyz[f[:,0]];e2=xyz[f[:,2]]-xyz[f[:,0]];cross=np.cross(e1,e2);area2=np.linalg.norm(cross,axis=1);vol=np.einsum('ij,ij->i',xyz[f[:,0]],np.cross(xyz[f[:,1]],xyz[f[:,2]]))/6
 groups=defaultdict(lambda:{'triangles':0,'signed_volume_m3':0.0,'vertex_ids':set()})
 for face,volume in zip(wf,vol):g=groups[root(int(face[0]))];g['triangles']+=1;g['signed_volume_m3']+=float(volume);g['vertex_ids'].update(map(int,face))
 l1=np.linalg.norm(e1,axis=1);projection=np.einsum('ij,ij->i',e1,e2)/np.maximum(l1,1e-30);height=area2/np.maximum(l1,1e-30);u1=uv[f[:,1]]-uv[f[:,0]];u2=uv[f[:,2]]-uv[f[:,0]]
 jac=np.empty((len(f),2,2));jac[:,:,0]=u1/np.maximum(l1[:,None],1e-30);jac[:,:,1]=(u2-u1*(projection/np.maximum(l1,1e-30))[:,None])/np.maximum(height[:,None],1e-30);sv=np.linalg.svd(jac,compute_uv=False);density=sv[:,0]*sv[:,1];anisotropy=sv[:,0]/np.maximum(sv[:,1],1e-30)
 dots=np.einsum('ij,ij->i',cross,ns[f].sum(1))/np.maximum(area2*np.linalg.norm(ns[f].sum(1),axis=1),1e-30)
 for g in groups.values():
  points=xyz[representatives[list(g.pop('vertex_ids'))]];g['bounds']=[points.min(0).tolist(),points.max(0).tolist()];eigen=np.linalg.eigvalsh(np.cov(points.T));g['principal_extent_ratio']=float(np.sqrt(max(eigen)/max(min(eigen),1e-30)))
 components=sorted(groups.values(),key=lambda x:-x['triangles'])
 def distribution(values):return {str(q):float(np.quantile(values,q)) for q in [0,.01,.5,.99,1]} if len(values) else {}
 result={'path':str(path),'sha256':hashlib.sha256(raw).hexdigest(),'scope':'All material nodes combined in world coordinates; glTF counterclockwise outward orientation','weld_tolerance_m':tolerance,'triangles':len(f),'vertices':len(xyz),'welded_vertices':len(representatives),'boundary_edges':sum(v==1 for v in edges.values()),'nonmanifold_edges':sum(v>2 for v in edges.values()),'inconsistent_directed_edges':sum(v==2 and dirs[k]!=0 for k,v in edges.items()),'collapsed_after_weld':int(sum(len(set(face))<3 for face in wf)),'zero_area':int(sum(area2==0)),'opposed_normals':int(sum(dots<-.001)),'minimum_normal_face_dot':float(dots.min()),'signed_volume_m3':float(sum(vol)),'inward_components':sum(c['signed_volume_m3']<=0 for c in components),'components':components,'uv_metric_area_density':distribution(density),'uv_anisotropy':distribution(anisotropy),'mapped_uv_metric_area_density':distribution(density[mapped]),'mapped_uv_anisotropy':distribution(anisotropy[mapped]),'collapsed_uv_triangles':int(sum(density<1e-8)),'bounds':[xyz.min(0).tolist(),xyz.max(0).tolist()]}
 result['closed_outward_pass']=not any(result[k] for k in ['boundary_edges','nonmanifold_edges','inconsistent_directed_edges','collapsed_after_weld','zero_area','inward_components'])
 return result

if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('glbs',nargs='+');p.add_argument('--output',required=True);p.add_argument('--tolerance',type=float,default=1e-7);a=p.parse_args();records=[audit(x,a.tolerance) for x in a.glbs];Path(a.output).write_text(json.dumps({'records':records},indent=2));
 for r in records:print(Path(r['path']).name,'closed_outward',r['closed_outward_pass'],'boundary',r['boundary_edges'],'winding',r['inconsistent_directed_edges'],'inward_components',r['inward_components'],'UV99',r['uv_anisotropy'].get('0.99'))
