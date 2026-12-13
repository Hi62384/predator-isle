"""Bake rest position into body UV atlas; preserve glTF UV top-left image convention."""
from pathlib import Path
import json,struct,numpy as np
from PIL import Image
P=Path(__file__).resolve().parents[2]
b=(P/'assets/anatomy/human.glb').read_bytes(); jl=struct.unpack_from('<I',b,12)[0]; g=json.loads(b[20:20+jl]); base=28+jl
D={5126:np.dtype('<f4'),5125:np.dtype('<u4'),5123:np.dtype('<u2'),5121:np.dtype('u1')}
def ar(i):
 a=g['accessors'][i];v=g['bufferViews'][a['bufferView']];w={'VEC2':2,'VEC3':3,'VEC4':4,'SCALAR':1}[a['type']]; dt=D[a['componentType']]
 return np.ndarray((a['count'],w),dtype=dt,buffer=b,offset=base+v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',dt.itemsize*w),dt.itemsize)).copy()
m=next(m for m in g['meshes'] if m['name']=='Body');p=m['primitives'][0]; pos=ar(p['attributes']['POSITION']);uv=ar(p['attributes']['TEXCOORD_0'])*511;tri=ar(p['indices']).reshape(-1,3)
out=np.zeros((512,512,3),np.float32);valid=np.zeros((512,512),bool)
for idx in tri:
 t=uv[idx];v=pos[idx];lo=np.maximum(np.floor(t.min(0)).astype(int),0);hi=np.minimum(np.ceil(t.max(0)).astype(int),511)
 if np.any(hi<lo):continue
 yy,xx=np.mgrid[lo[1]:hi[1]+1,lo[0]:hi[0]+1];q=np.stack([xx,yy],-1);a=t[1]-t[0];c=t[2]-t[0];d=a[0]*c[1]-a[1]*c[0]
 if abs(d)<1e-9:continue
 r=q-t[0];u=(r[...,0]*c[1]-r[...,1]*c[0])/d;w=(a[0]*r[...,1]-a[1]*r[...,0])/d;mask=(u>=-.002)&(w>=-.002)&(u+w<=1.002);pp=v[0]+u[...,None]*(v[1]-v[0])+w[...,None]*(v[2]-v[0]);region=out[lo[1]:hi[1]+1,lo[0]:hi[0]+1];region[mask]=pp[mask];valid[lo[1]:hi[1]+1,lo[0]:hi[0]+1]|=mask
# nearest-pad atlas seams without inventing surface samples in occupied pixels
from scipy.ndimage import distance_transform_edt
_,inds=distance_transform_edt(~valid,return_indices=True);out[~valid]=out[tuple(inds[:,~valid])]
(P/'assets/appearance/position_atlas.bin').write_bytes(out.astype('<f4').tobytes())
out=(out+np.array([1.1,0,.4]))/np.array([2.2,2,.8]);Image.fromarray((np.clip(out,0,1)*255).astype('uint8')).save(P/'assets/appearance/position_atlas.png')
print('atlas coverage',valid.mean(),'bounds',pos.min(0),pos.max(0))
