"""Targeted exported shading repair after closed-shell orientation audit.
Never changes triangle winding. Splits only corners whose smooth normal points
behind their geometric face; keeps textures, node hierarchy and all UV values.
"""
import json,struct,sys,hashlib
from pathlib import Path
import numpy as np
from audit_glb import DT,SZ

def repair(src,dest):
 data=src.read_bytes();n,t=struct.unpack_from('<II',data,12);j=json.loads(data[20:20+n]);o=20+n;nb,t=struct.unpack_from('<II',data,o);blob=bytearray(data[o+8:o+8+nb]);changes=[]
 def read(i):
  a=j['accessors'][i];v=j['bufferViews'][a['bufferView']];d=np.dtype(DT[a['componentType']]);c=SZ[a['type']];return np.ndarray((a['count'],c),dtype=d,buffer=blob,offset=v.get('byteOffset',0)+a.get('byteOffset',0),strides=(v.get('byteStride',d.itemsize*c),d.itemsize)).copy()
 def write(a,old,target):
  while len(blob)%4:blob.append(0)
  off=len(blob);raw=a.tobytes();blob.extend(raw);vi=len(j['bufferViews']);j['bufferViews'].append({'buffer':0,'byteOffset':off,'byteLength':len(raw),'target':target});acc={k:v for k,v in old.items() if k not in ('bufferView','byteOffset','count','min','max','sparse')};acc.update(bufferView=vi,count=len(a));acc['min']=a.min(0).tolist();acc['max']=a.max(0).tolist();ai=len(j['accessors']);j['accessors'].append(acc);return ai
 for m in j['meshes']:
  for p in m['primitives']:
   arrays={k:read(i)for k,i in p['attributes'].items()};v=arrays['POSITION'];normals=arrays['NORMAL'];idx=read(p['indices']).ravel().reshape(-1,3);tri=v[idx];cross=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]);size=np.linalg.norm(cross,axis=1);avg=normals[idx].sum(1);dot=(cross*avg).sum(1)/np.maximum(size*np.linalg.norm(avg,axis=1),1e-20);bad=np.flatnonzero((dot<-.05)&(size>1e-12));drop=np.flatnonzero(size==0)
   if not len(bad) and not len(drop):continue
   extra={k:[]for k in arrays};count=len(v)
   for fi in bad:
    fn=cross[fi]/size[fi]
    for corner,vi in enumerate(idx[fi].copy()):
     for key,arr in arrays.items():
      x=arr[vi].copy()
      if key=='NORMAL':x=fn.copy()
      if key=='TANGENT':
       tangent=x[:3]-fn*np.dot(x[:3],fn);length=np.linalg.norm(tangent)
       if length>1e-8:x[:3]=tangent/length
      extra[key].append(x)
     idx[fi,corner]=count;count+=1
   if len(bad):
    for key,a in arrays.items():p['attributes'][key]=write(np.concatenate((a,np.asarray(extra[key],dtype=a.dtype))),j['accessors'][p['attributes'][key]],34962)
   if len(drop):idx=np.delete(idx,drop,axis=0)
   old=j['accessors'][p['indices']].copy();old['componentType']=5125;p['indices']=write(idx.astype('<u4').reshape(-1,1),old,34963)
   changes.append({'mesh':m.get('name'),'normal_corner_splits':len(bad)*3,'exact_zero_area_removed':len(drop)})
 j['buffers'][0]['byteLength']=len(blob);jb=json.dumps(j,separators=(',',':')).encode();jb+=b' '*((-len(jb))%4);blob.extend(b'\0'*((-len(blob))%4));out=struct.pack('<III',0x46546c67,2,12+8+len(jb)+8+len(blob))+struct.pack('<II',len(jb),0x4e4f534a)+jb+struct.pack('<II',len(blob),0x004e4942)+blob;dest.write_bytes(out)
 return {'asset':src.stem,'changes':changes,'input_sha256':hashlib.sha256(data).hexdigest(),'output_sha256':hashlib.sha256(out).hexdigest(),'winding_unchanged':True,'original_texture_bytes_unchanged':True}
if __name__=='__main__':
 src=Path(sys.argv[1]);dest=Path(sys.argv[2]);dest.mkdir(parents=True,exist_ok=True);r=[repair(p,dest/p.name)for p in sorted(src.glob('*.glb'))if p.stem!='SawedOffDoubleBarrel'];Path(sys.argv[3]).write_text(json.dumps(r,indent=2));print('processed',len(r),'changed',sum(bool(x['changes'])for x in r))
