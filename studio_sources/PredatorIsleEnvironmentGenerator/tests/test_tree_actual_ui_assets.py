"""Assert new foliage is present in ACTUAL production UI GLBs, not helper output.

Usage: python tests/test_tree_actual_ui_assets.py [oak_export.glb ...]
Default: the three seed-stage captures from CuratedUIProfileTests. No rendering.
"""
from pathlib import Path
import io,json,struct,sys
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parents[1]
textures=ROOT/'assets/hybrid_components/textures'
expected={name:np.asarray(Image.open(textures/(name+'_albedo.png')).convert('RGBA')) for name in ['oak_leaf','oak_spray','maple_leaf']}
paths=[Path(p) for p in sys.argv[1:]] or sorted((ROOT/'reports/tree_repair_096/ui_actual').glob('oak_ui_seed*.glb'))
checks=[];observations=[]
def check(name,ok,detail=None):checks.append({'name':name,'passed':bool(ok),'detail':detail})
check('actual UI exports exist',bool(paths))
for path in paths:
 b=path.read_bytes();n=struct.unpack_from('<I',b,12)[0];d=json.loads(b[20:20+n]);binary=b[28+n:]
 def accessor(index):
  a=d['accessors'][index];v=d['bufferViews'][a['bufferView']]
  dtype=np.dtype({5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1'}[a['componentType']]);size={'VEC2':2,'VEC3':3,'VEC4':4,'SCALAR':1}[a['type']]
  offset=v.get('byteOffset',0)+a.get('byteOffset',0);stride=v.get('byteStride',dtype.itemsize*size)
  return np.ndarray((a['count'],size),dtype=dtype,buffer=binary,offset=offset,strides=(stride,dtype.itemsize)).copy()
 def image(slot):
  r=d['images'][d['textures'][slot['index']]['source']];v=d['bufferViews'][r['bufferView']];off=v.get('byteOffset',0)
  return np.asarray(Image.open(io.BytesIO(binary[off:off+v['byteLength']])).convert('RGBA'))
 material_assets={}
 for mi,m in enumerate(d.get('materials',[])):
  check(path.name+' valid physical material baseColorFactor',all(0<=v<=1 for v in m.get('pbrMetallicRoughness',{}).get('baseColorFactor',[1,1,1,1])),m.get('pbrMetallicRoughness',{}).get('baseColorFactor'))
  slot=m.get('pbrMetallicRoughness',{}).get('baseColorTexture')
  if not slot:continue
  a=image(slot)
  for name,e in expected.items():
   if a.shape!=e.shape or not np.array_equal(a[:,:,3],e[:,:,3]):continue
   visible=e[:,:,3]>=115
   if np.array_equal(a[:,:,:3][visible],e[:,:,:3][visible]):material_assets[mi]=name
 matched=[]
 for mesh in d.get('meshes',[]):
  if not str(mesh.get('name','')).startswith('silhouette_foliage'):continue
  for p in mesh['primitives']:
   asset=material_assets.get(p.get('material'),'unknown')
   check(path.name+' actual foliage atlas recognized',asset!='unknown',{'mesh':mesh.get('name'),'asset':asset})
   if asset=='unknown':continue
   matched.append(asset)
   v=accessor(p['attributes']['POSITION']);uv=accessor(p['attributes']['TEXCOORD_0']);f=accessor(p['indices']).ravel().reshape(-1,3)
   parent=list(range(len(v)))
   def find(x):
    while parent[x]!=x:parent[x]=parent[parent[x]];x=parent[x]
    return x
   for tri in f:
    a=find(int(tri[0]))
    for ix in tri[1:]:parent[find(int(ix))]=a
   faces={}
   for tri in f:faces.setdefault(find(int(tri[0])),[]).append(tri)
   spans=[];departures=[];topology=[];uv_spans=[]
   for tris in faces.values():
    ff=np.asarray(tris);ids=np.unique(ff);points=v[ids];tri=v[ff];uv_spans.append(float(np.ptp(uv[ids],axis=0).max()))
    nn=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]);largest=int(np.argmax(np.linalg.norm(nn,axis=1)));normal=nn[largest]/np.linalg.norm(nn[largest])
    departure=np.max(np.abs((points-tri[largest,0])@normal));departures.append(float(departure))
    spans.append(float(np.max(np.linalg.norm(points[:,None]-points[None,:],axis=2))));topology.append(len(tris))
   allowed=4 if asset=='oak_spray' else 16
   check(path.name+' '+asset+' one atlas cell per actual card',max(uv_spans)<.501,{'maximum_uv_span':max(uv_spans)})
   check(path.name+' '+asset+' actual curved component topology',all(x==allowed for x in topology),sorted(set(topology)))
   # Dense terminal boughs contain dozens of ordinary-sized leaves; do not
   # apply the individual-blade diameter limit to the whole1mbranch card.
   check(path.name+' '+asset+' actual physical scale',max(spans)<(1.60 if asset=='oak_spray' else .23),{'maximum_diameter_m':max(spans)})
   check(path.name+' '+asset+' actual nonplanar camber',min(departures)>.00002,{'minimum_plane_departure_m':min(departures)})
   observations.append({'file':str(path),'mesh':mesh.get('name'),'asset':asset,'connected_cards_or_blades':len(faces),'component_triangle_counts':sorted(set(topology)),'diameter_range_m':[min(spans),max(spans)],'minimum_camber_m':min(departures)})
 check(path.name+' actual oak single blades AND terminal sprigs',{'oak_leaf','oak_spray'}.issubset(matched),sorted(set(matched)))
report={'passed':all(x['passed'] for x in checks),'scope':'Production GLB authored pixels, physical geometry scale and component topology. Not renderer appearance.','checks':checks,'observations':observations}
out=ROOT/'reports/tree_rebuild/actual_ui_foliage_contract.json';out.write_text(json.dumps(report,indent=2)+'\n')
print('ACTUAL_UI_FOLIAGE',len(checks),'checks',sum(not c['passed'] for c in checks),'failures')
for c in checks:
 if not c['passed']:print(c)
raise SystemExit(0 if report['passed'] else 1)
