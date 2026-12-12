import json,struct,math
from pathlib import Path
P=Path(__file__).resolve().parents[1]
COMP={5126:('f',4),5125:('I',4),5123:('H',2),5121:('B',1)};NUM={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}
def readglb(path):
 b=path.read_bytes();assert b[:4]==b'glTF';jlen=struct.unpack_from('<I',b,12)[0];d=json.loads(b[20:20+jlen]);off=20+jlen;blob=b[off+8:];return d,blob

def acc(d,b,i):
 a=d['accessors'][i];v=d['bufferViews'][a['bufferView']];fmt,sz=COMP[a['componentType']];n=NUM[a['type']];off=v.get('byteOffset',0)+a.get('byteOffset',0);stride=v.get('byteStride',n*sz);return [struct.unpack_from('<'+fmt*n,b,off+k*stride) for k in range(a['count'])]
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
rows=[];errors=[]
for folder in ['fieldgear','consumables']:
 for path in sorted((P/'assets'/folder).glob('*.glb')):
  d,b=readglb(path);tris=0;verts=0;deg=0;badn=0;finite=True;uvmissing=0
  for m in d.get('meshes',[]):
   for p in m['primitives']:
    a=p['attributes'];v=acc(d,b,a['POSITION']);verts+=len(v);finite &= all(math.isfinite(t) for pt in v for t in pt)
    if 'NORMAL' not in a:badn+=len(v)
    else:
     n=acc(d,b,a['NORMAL']);badn+=sum(abs(sum(x*x for x in pt)-1)>.03 for pt in n)
    if 'TEXCOORD_0' not in a:uvmissing+=1
    ind=[x[0] for x in acc(d,b,p['indices'])] if 'indices' in p else list(range(len(v)));tris+=len(ind)//3
    for k in range(0,len(ind)-2,3):
     c=cross(sub(v[ind[k+1]],v[ind[k]]),sub(v[ind[k+2]],v[ind[k]]));deg+=sum(x*x for x in c)<1e-20
  row={'id':path.stem,'triangles':tris,'vertices':verts,'nonunit_normals':badn,'degenerate_triangles':deg,'uv_missing_surfaces':uvmissing,'finite':finite,'meshes':len(d.get('meshes',[])),'bytes':path.stat().st_size}
  rows.append(row)
  if badn or deg or uvmissing or not finite:errors.append(row)
report={'models':len(rows),'errors':errors,'records':rows};(P/'reports/fieldgear_geometry_audit.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2));raise SystemExit(bool(errors))
