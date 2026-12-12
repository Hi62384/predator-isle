"""Diagnose planar profile caps inheriting beveled/smoothed corner normals."""
import struct,json,sys,hashlib,numpy as np
from pathlib import Path
from audit_glb import DT,SZ
p=Path(sys.argv[1]);b=p.read_bytes();n=struct.unpack_from('<I',b,12)[0];j=json.loads(b[20:20+n]);off=20+n;nb=struct.unpack_from('<I',b,off)[0];blob=b[off+8:off+8+nb]
def acc(i):
 a=j['accessors'][i];v=j['bufferViews'][a['bufferView']];dt=np.dtype(DT[a['componentType']]);c=SZ[a['type']];return np.ndarray((a['count'],c),dtype=dt,buffer=blob,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',dt.itemsize*c),dt.itemsize)).copy()
rows=[]
for mesh in j['meshes']:
 for prim in mesh['primitives']:
  vertices=acc(prim['attributes']['POSITION']);normals=acc(prim['attributes']['NORMAL']);ix=acc(prim['indices']).ravel().reshape(-1,3);tri=vertices[ix];cross=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]);area=np.linalg.norm(cross,axis=1);cross/=np.maximum(area[:,None],1e-20)
  cap=(np.ptp(tri[:,:,0],axis=1)<1e-9)&(area>1e-8);dots=(normals[ix]*cross[:,None,:]).sum(2)
  rows.append({'mesh':mesh['name'],'material':j['materials'][prim['material']]['name'],'planar_x_cap_triangles':int(cap.sum()),'cap_triangles_with_corner_deviation_over_8deg':int(((dots.min(1)<np.cos(np.deg2rad(8)))&cap).sum()),'minimum_cap_corner_cosine':float(dots[cap].min()) if cap.any() else None})
r={'asset':p.stem,'sha256':hashlib.sha256(b).hexdigest(),'diagnostic_only':True,'rows':rows};Path(sys.argv[2]).write_text(json.dumps(r,indent=2));print(json.dumps(r))
