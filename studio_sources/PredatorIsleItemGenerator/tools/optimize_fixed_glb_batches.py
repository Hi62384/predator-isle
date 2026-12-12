#!/usr/bin/env python3
"""Lossless-material static GLB batching with float32 geometry parity receipts.

Original logical nodes remain for component provenance. Crystal/transparent/moving
geometry stays separately addressable. No authored .blend source is changed.
"""
from pathlib import Path
import json, struct, copy, hashlib, argparse, os
import numpy as np
ROOT=Path(__file__).resolve().parents[1]
FOLDERS=['equipment','stations','utility','fieldgear','consumables','crystal']
DTYPE={5120:'i1',5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'}
WIDTH={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def sha(b):return hashlib.sha256(b).hexdigest()
def read_glb(path):
 b=path.read_bytes(); assert b[:4]==b'glTF' and struct.unpack_from('<I',b,4)[0]==2
 d=None;data=b'';offset=12
 while offset<len(b):
  length,kind=struct.unpack_from('<II',b,offset);part=b[offset+8:offset+8+length];offset+=8+length
  if kind==0x4e4f534a:d=json.loads(part)
  elif kind==0x004e4942:data=part
 assert d is not None
 return d,data,b

def array(d,b,index):
 a=d['accessors'][index];assert 'sparse' not in a
 v=d['bufferViews'][a['bufferView']];assert v.get('buffer',0)==0
 t=np.dtype(DTYPE[a['componentType']]);n=WIDTH[a['type']]
 off=v.get('byteOffset',0)+a.get('byteOffset',0); stride=v.get('byteStride',t.itemsize*n)
 return np.ndarray((a['count'],n),dtype=t,buffer=b,offset=off,strides=(stride,t.itemsize)).copy()

def local(n):
 if 'matrix' in n:return np.array(n['matrix'],dtype=np.float64).reshape((4,4),order='F')
 m=np.eye(4); x,y,z,w=n.get('rotation',[0,0,0,1]);
 r=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
 m[:3,:3]=r@np.diag(n.get('scale',[1,1,1]));m[:3,3]=n.get('translation',[0,0,0]);return m

def traversal(d):
 result=[]
 def visit(i,parent,protected):
  n=d['nodes'][i];world=parent@local(n);extras=n.get('extras',{})
  protect=protected or bool(extras.get('moving',False)) or 'pivot' in n.get('name','').lower()
  result.append((i,world,protect))
  for c in n.get('children',[]):visit(c,world,protect)
 for i in d['scenes'][d.get('scene',0)]['nodes']:visit(i,np.eye(4),False)
 return result

class Writer:
 def __init__(self,doc):self.d=doc;self.data=bytearray();self.d['accessors']=[];self.d['bufferViews']=[]
 def view(self,data,target=None):
  while len(self.data)%4:self.data.append(0)
  v={'buffer':0,'byteOffset':len(self.data),'byteLength':len(data)}
  if target:v['target']=target
  self.d['bufferViews'].append(v);self.data.extend(data);return len(self.d['bufferViews'])-1
 def accessor(self,data,component,kind,target=None,template=None):
  a=copy.deepcopy(template or {});a.pop('sparse',None);a.pop('byteOffset',None)
  raw=np.asarray(data,dtype=DTYPE[component]);a.update(bufferView=self.view(raw.tobytes(),target),componentType=component,count=len(raw),type=kind)
  if 'min' in a or 'max' in a or (target==34962 and kind=='VEC3'):
   a['min']=raw.min(axis=0).tolist();a['max']=raw.max(axis=0).tolist()
  self.d['accessors'].append(a);return len(self.d['accessors'])-1
 def finish(self,path):
  while len(self.data)%4:self.data.append(0)
  self.d['buffers']=[{'byteLength':len(self.data)}]
  j=json.dumps(self.d,separators=(',',':'),ensure_ascii=False).encode()
  while len(j)%4:j+=b' '
  blob=struct.pack('<III',0x46546c67,2,12+8+len(j)+8+len(self.data))+struct.pack('<II',len(j),0x4e4f534a)+j+struct.pack('<II',len(self.data),0x004e4942)+self.data
  path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(blob)

def image_bytes(d,b):
 out=[]
 for im in d.get('images',[]):
  assert 'bufferView' in im, 'External image unsupported'
  v=d['bufferViews'][im['bufferView']];out.append(b[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']])
 return out

def optimize(path,out):
 d,b,original=read_glb(path)
 assert not d.get('animations') and not d.get('skins') and len(d['scenes'])==1
 assert not any('skin' in n or 'weights' in n for n in d['nodes'])
 assert all(not m.get('weights') and all(p.get('mode',4)==4 and not p.get('targets') for p in m['primitives']) for m in d['meshes'])
 before_images=image_bytes(d,b); new=copy.deepcopy(d);new['meshes']=[]
 writer=Writer(new); groups={};keep=set();batch_nodes=[];source_list=[];before_surfaces=0;before_tri=0;before_bounds=[]
 def preserve_node(i,n):
  keep.add(i)
 for i,world,protected in traversal(d):
  n=d['nodes'][i]
  if 'mesh' not in n:continue
  mesh=d['meshes'][n['mesh']]
  before_surfaces+=len(mesh['primitives'])
  for p in mesh['primitives']:
   assert set(p)<= {'attributes','indices','material','mode'}, 'Unsupported primitive metadata'
   bp=array(d,b,p['attributes']['POSITION']).astype(float)@world[:3,:3].T+world[:3,3]
   before_bounds.append(bp)
  before_tri+=sum(len(array(d,b,p['indices']))//3 for p in mesh['primitives'])
  special=str(n.get('extras',{}).get('component_id','')).lower()=='crystal_module' or 'crystalmodule' in n.get('name','').lower()
  transparent=any(d.get('materials',[])[p['material']].get('alphaMode','OPAQUE')!='OPAQUE' for p in mesh['primitives'] if 'material' in p)
  if protected or special or transparent:
   preserve_node(i,n);continue
  batch_nodes.append(i)
  source_list.append({'node_index':i,'name':n.get('name',''),'mesh_name':mesh.get('name',''),'extras':n.get('extras',{}),'world_transform':world.reshape(-1,order='F').tolist()})
  normal_matrix=np.linalg.inv(world[:3,:3]).T
  for primitive_index,p in enumerate(mesh['primitives']):
   attrs={k:array(d,b,a) for k,a in p['attributes'].items()}
   assert set(attrs)<=set(['POSITION','NORMAL','TEXCOORD_0','TEXCOORD_1','TANGENT','COLOR_0'])
   pos=attrs['POSITION'].astype(np.float64);attrs['POSITION']=pos@world[:3,:3].T+world[:3,3]
   if 'NORMAL' in attrs:
    normals=attrs['NORMAL'].astype(np.float64)@normal_matrix.T;normals/=np.maximum(np.linalg.norm(normals,axis=1,keepdims=True),1e-30);attrs['NORMAL']=normals
   if 'TANGENT' in attrs:
    tangent=attrs['TANGENT'].astype(np.float64);tangent[:,:3]=tangent[:,:3]@world[:3,:3].T;tangent[:,:3]/=np.maximum(np.linalg.norm(tangent[:,:3],axis=1,keepdims=True),1e-30)
    if np.linalg.det(world[:3,:3])<0:tangent[:,3]*=-1
    attrs['TANGENT']=tangent
   indices=array(d,b,p['indices']).astype(np.uint32).reshape(-1)
   if np.linalg.det(world[:3,:3])<0:indices=indices.reshape(-1,3)[:,[0,2,1]].reshape(-1)
   layout=tuple((k,d['accessors'][p['attributes'][k]]['componentType'],d['accessors'][p['attributes'][k]]['type'],bool(d['accessors'][p['attributes'][k]].get('normalized',False))) for k in sorted(attrs))
   key=(p.get('material',-1),layout)
   groups.setdefault(key,[]).append({'node':i,'primitive':primitive_index,'attrs':attrs,'indices':indices})
 # Preserve separately addressable meshes, compact original accessor streams.
 accessor_map={};mesh_map={};preserved_checks=[]
 def copy_accessor(aid):
  if aid not in accessor_map:
   a=d['accessors'][aid];arr=array(d,b,aid);v=d['bufferViews'][a['bufferView']]
   accessor_map[aid]=writer.accessor(arr,a['componentType'],a['type'],v.get('target'),a)
   preserved_checks.append((aid,accessor_map[aid]))
  return accessor_map[aid]
 for i in sorted(keep):
  old=d['nodes'][i]['mesh']
  if old not in mesh_map:
   copied=copy.deepcopy(d['meshes'][old])
   for p in copied['primitives']:
    p['indices']=copy_accessor(p['indices']);p['attributes']={k:copy_accessor(v) for k,v in p['attributes'].items()}
   mesh_map[old]=len(new['meshes']);new['meshes'].append(copied)
  new['nodes'][i]['mesh']=mesh_map[old]
 for i in batch_nodes:
  new['nodes'][i].pop('mesh',None)
  new['nodes'][i].setdefault('extras',{})['batched_static_component']=True
 # One static mesh, one primitive per original material/layout.
 primitives=[];group_checks=[]
 for (material,layout),parts in groups.items():
  combined={key:np.concatenate([part['attrs'][key] for part in parts],axis=0) for key,_,_,_ in layout}
  index_parts=[];offset=0
  for part in parts:index_parts.append(part['indices']+offset);offset+=len(part['attrs']['POSITION'])
  indices=np.concatenate(index_parts).astype(np.uint32)
  attrs={}
  for key,component,kind,normalized in layout:
   template={'normalized':True} if normalized else {}
   attrs[key]=writer.accessor(combined[key],component,kind,34962,template)
  prim={'attributes':attrs,'indices':writer.accessor(indices.reshape(-1,1),5125,'SCALAR',34963)}
  if material>=0:prim['material']=material
  primitives.append(prim);group_checks.append({'expected':combined,'indices':indices,'primitive':prim,'sources':[(p['node'],p['primitive']) for p in parts]})
 if primitives:
  mid=len(new['meshes']);new['meshes'].append({'name':'StaticBodyBatched','primitives':primitives,'extras':{'source_components':source_list,'batching':'static_material_groups_v1'}})
  nid=len(new['nodes']);new['nodes'].append({'name':'StaticBodyBatched','mesh':mid,'extras':{'component_id':'static_body','moving':False,'source_component_names':[x['name'] for x in source_list]}})
  new['scenes'][0]['nodes'].append(nid)
 for index,im in enumerate(new.get('images',[])):im['bufferView']=writer.view(before_images[index])
 new.setdefault('extras',{})['static_batch_optimization']={'version':1,'preserved_logical_nodes':True,'preserved_crystal_moving_transparent_nodes':len(keep),'source_sha256':sha(original)}
 writer.finish(out)
 after,after_bin,after_bytes=read_glb(out)
 # Exact material/image identity and transformed geometry parity by construction map.
 assert after.get('materials')==d.get('materials')
 assert after.get('textures')==d.get('textures') and after.get('samplers')==d.get('samplers')
 assert before_images==image_bytes(after,after_bin)
 max_delta={};degenerate=0;bad_winding=0;after_tri=0;bounds=[]
 for entry in group_checks:
  p=entry['primitive']
  assert np.array_equal(array(after,after_bin,p['indices']).reshape(-1),entry['indices'])
  for key,expected in entry['expected'].items():
   actual=array(after,after_bin,p['attributes'][key]);delta=float(np.max(np.abs(actual.astype(float)-expected))) if actual.size else 0
   max_delta[key]=max(max_delta.get(key,0),delta)
   assert delta <= (2e-6 if key=='POSITION' else 2e-7), (str(path),key,delta)
  after_tri+=len(entry['indices'])//3
 for old,newid in preserved_checks:
  assert np.array_equal(array(d,b,old),array(after,after_bin,newid)), 'Preserved accessor changed'
 for i,world,protected in traversal(after):
  node=after['nodes'][i]
  if 'mesh' not in node:continue
  for p in after['meshes'][node['mesh']]['primitives']:
   pos=array(after,after_bin,p['attributes']['POSITION']).astype(float)@world[:3,:3].T+world[:3,3]
   ids=array(after,after_bin,p['indices']).reshape(-1,3);tri=pos[ids]
   cross=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]);area=np.linalg.norm(cross,axis=1)
   degenerate+=int(np.count_nonzero(area<1e-14));bounds.append(pos)
   assert np.isfinite(pos).all()
   if 'NORMAL' in p['attributes']:
    norm=array(after,after_bin,p['attributes']['NORMAL']).astype(float)@np.linalg.inv(world[:3,:3]);norm/=np.maximum(np.linalg.norm(norm,axis=1,keepdims=True),1e-30)
    mean=norm[ids].mean(axis=1);dot=np.sum(cross*mean,axis=1)
    # glTF uses counter-clockwise front face. Tiny hard-edge interpolation noise excluded.
    bad_winding+=int(np.count_nonzero(dot < -np.maximum(area,1e-30)*1e-4))
   if i in keep:after_tri+=len(ids)
 old_bounds=np.array([np.concatenate(before_bounds).min(axis=0),np.concatenate(before_bounds).max(axis=0)])
 new_bounds=np.array([np.concatenate(bounds).min(axis=0),np.concatenate(bounds).max(axis=0)])
 bounds_delta=float(np.max(np.abs(old_bounds-new_bounds)))
 assert bounds_delta<=2e-6, ('bounds',bounds_delta)
 assert after_tri==before_tri
 assert degenerate==0,(str(path),'degenerate',degenerate)
 assert bad_winding==0,(str(path),'winding',bad_winding)
 for i in keep:assert {k:v for k,v in new['nodes'][i].items() if k!='mesh'}=={k:v for k,v in d['nodes'][i].items() if k!='mesh'}
 after_surfaces=sum(len(after['meshes'][n['mesh']]['primitives']) for n in after['nodes'] if 'mesh' in n)
 assert after_surfaces<=before_surfaces
 return {'path':str(path.relative_to(ROOT)),'source_sha256':sha(original),'optimized_sha256':sha(after_bytes),'triangles':before_tri,'bounds_before':old_bounds.tolist(),'bounds_after':new_bounds.tolist(),'bounds_max_delta':bounds_delta,'material_assignment_parity':True,'before_mesh_nodes':sum('mesh' in n for n in d['nodes']),'after_mesh_nodes':sum('mesh' in n for n in after['nodes']),'before_surfaces':before_surfaces,'after_surfaces':after_surfaces,'preserved_special_mesh_nodes':len(keep),'original_logical_nodes_retained':len(d['nodes']),'images_unchanged':len(before_images),'materials_unchanged':len(d.get('materials',[])),'preserved_accessors_bitwise':len(preserved_checks),'max_attribute_delta':max_delta,'degenerate_triangles':degenerate,'winding_errors':bad_winding,'source_bytes':len(original),'optimized_bytes':len(after_bytes),'source_component_names':[x['name'] for x in source_list]}

def main():
 parser=argparse.ArgumentParser();parser.add_argument('--apply',action='store_true');parser.add_argument('--new-source-revision',action='store_true');parser.add_argument('--only',nargs='*');parser.add_argument('--exclude',nargs='*',default=[]);args=parser.parse_args()
 records=[];errors=[];draft=ROOT/'build/private/static_batch_candidates';backup=ROOT/'build/private/static_batch_originals'
 files=[p for folder in FOLDERS for p in sorted((ROOT/'assets'/folder).glob('*.glb'))]
 if args.only:files=[p for p in files if p.stem in args.only]
 files=[p for p in files if p.stem not in args.exclude]
 for path in files:
  relative=path.relative_to(ROOT);out=draft/relative
  try:
   record=optimize(path,out)
   if args.apply:
    assert sha(path.read_bytes())==record['source_sha256'],'Source changed during validation'
    saved=backup/relative;saved.parent.mkdir(parents=True,exist_ok=True)
    if saved.exists() and saved.read_bytes()!=path.read_bytes():
     assert args.new_source_revision,'Backup differs; require explicit --new-source-revision'
     source_doc,_,_=read_glb(path)
     assert 'static_batch_optimization' not in source_doc.get('extras',{}),'Cannot treat optimized file as new authored source'
     archive=saved.with_name(saved.stem+'.'+sha(saved.read_bytes())[:16]+'.glb')
     if archive.exists():assert archive.read_bytes()==saved.read_bytes()
     else:archive.write_bytes(saved.read_bytes())
     saved.write_bytes(path.read_bytes())
    else:saved.write_bytes(path.read_bytes())
    source_doc,_,_=read_glb(path)
    sidecar=ROOT/'reports/static_batch_source_hierarchy'/(path.stem+'.json')
    sidecar.parent.mkdir(parents=True,exist_ok=True)
    sidecar.write_text(json.dumps({'source_sha256':record['source_sha256'],'scene':source_doc.get('scene',0),'scenes':source_doc['scenes'],'nodes':source_doc['nodes'],'mesh_names':[m.get('name','') for m in source_doc['meshes']]},indent=2)+'\n')
    os.replace(out,path);record['applied']=True
   records.append(record);print('PASS',path.stem,record['before_surfaces'],'->',record['after_surfaces'],flush=True)
  except Exception as exc:errors.append({'path':str(relative),'error':repr(exc)});print('ERROR',path.stem,repr(exc),flush=True)
 if args.apply:
  previous_path=ROOT/'reports/static_batch_optimization.json'
  if previous_path.exists():
   previous=json.loads(previous_path.read_text())
   current_paths={x['path'] for x in records}
   records=[x for x in previous.get('assets',[]) if x['path'] not in current_paths]+records
 report={'applied':args.apply,'assets':records,'errors':errors,'mesh_nodes_before':sum(x['before_mesh_nodes'] for x in records),'mesh_nodes_after':sum(x['after_mesh_nodes'] for x in records),'surfaces_before':sum(x['before_surfaces'] for x in records),'surfaces_after':sum(x['after_surfaces'] for x in records),'note':'Surface submission estimates, not measured GPU draw calls or FPS. Float32 transform baking tolerance bounded per accessor; materials and image bytes exact.'}
 report_path=ROOT/'reports'/('static_batch_optimization.json' if args.apply else 'static_batch_dryrun.json');report_path.write_text(json.dumps(report,indent=2)+'\n')
 print('TOTAL',len(records),'assets',len(errors),'errors',flush=True)
 raise SystemExit(1 if errors else 0)
if __name__=='__main__':main()
