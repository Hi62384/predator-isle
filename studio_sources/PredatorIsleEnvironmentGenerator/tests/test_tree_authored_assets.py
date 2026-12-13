"""Source-only authored foliage, packed companion and atlas attachment contract."""
from pathlib import Path
import hashlib,json,re
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parents[1]
ASSETS=ROOT/'assets/hybrid_components'
manifest=json.loads((ASSETS/'textures/tree_materials_manifest.json').read_text())
code=(ROOT/'scripts/geometry/BotanicalGeometry.gd').read_text()
checks=[]
def check(label,result,detail=None):checks.append({'name':label,'passed':bool(result),'detail':detail})
for component,asset in [('leaf_oak','oak_leaf'),('leaf_maple','maple_leaf'),('leaf_oak_spray','oak_spray'),('leaf_maple_spray','maple_spray'),('leaf_birch_spray','birch_spray'),('leaf_beech_spray','beech_spray'),('leaf_willow_spray','willow_spray'),('leaf_acacia_spray','acacia_spray'),('leaf_mangrove_spray','mangrove_spray')]:
 path=ASSETS/(component+'.obj');text=path.read_text();digest=hashlib.sha256(path.read_bytes()).hexdigest()
 check(component+' byte-identical packed TXT companion',path.read_bytes()==Path(str(path)+'.txt').read_bytes())
 check(component+' compactor hash is actual authored source',f'"{component}":"{digest}"' in code)
 check(component+' manifest hash is actual authored source',manifest['assets'][asset]['mesh_sha256']==digest)
 v=np.array([[float(x) for x in line.split()[1:]] for line in text.splitlines() if line.startswith('v ')])
 uv=np.array([[float(x) for x in line.split()[1:]] for line in text.splitlines() if line.startswith('vt ')])
 f=np.array([[int(x.split('/')[0])-1 for x in line.split()[1:]] for line in text.splitlines() if line.startswith('f ')])
 check(component+' bounded curved template',len(f)==(8 if component.endswith('_spray') else 16))
 check(component+' normalized metre scaling',np.isclose(v[:,1].min(),0) and np.isclose(v[:,1].max(),1))
 check(component+' genuinely nonplanar surface',np.linalg.svd(v-v.mean(axis=0))[1][-1]>.01)
 check(component+' nondegenerate triangles',np.all(np.linalg.norm(np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]),axis=1)>1e-6))
 alpha=np.asarray(Image.open(ASSETS/'textures'/f'{asset}_albedo.png'))[:,:,3]
 # Base center vertex samples the actual petiole, not the transparent atlas gutter.
 for tile in range(4):
  x=(tile%2)*256+128;y=(tile//2)*256+247
  check(component+f' tile {tile} visible connected petiole at origin',alpha[y,x]>115,int(alpha[y,x]))
 check(component+' bottom UV hits opaque petiole endpoint',np.allclose(uv[v[:,1]==0,1],1-247.5/512,atol=1e-7))
for name,asset in manifest['assets'].items():
 maps=asset.get('maps',{}) or {'albedo':asset}
 for kind,record in maps.items():
  path=ASSETS/'textures'/record['file']
  check(name+' '+kind+' manifest pixel hash',hashlib.sha256(path.read_bytes()).hexdigest()==record['sha256'])
  with Image.open(path) as image:check(name+' '+kind+' reusable 512 texture',image.size==(512,512))
  metadata=Path(str(path)+'.import')
  check(name+' '+kind+' mipmaps explicit',metadata.exists() and 'mipmaps/generate=true' in metadata.read_text())
for kind in ('albedo','normal','roughness'):
 pixels=np.asarray(Image.open(ASSETS/'textures'/f'oak_bark_{kind}.png')).astype(float)/255
 wrap_u=np.abs(pixels[:,0]-pixels[:,-1]).mean(); neighbor_u=np.abs(pixels[:,1:]-pixels[:,:-1]).mean()
 wrap_v=np.abs(pixels[0]-pixels[-1]).mean(); neighbor_v=np.abs(pixels[1:]-pixels[:-1]).mean()
 check('bark '+kind+' no amplified wrap seam',wrap_u<=neighbor_u*1.2+.002 and wrap_v<=neighbor_v*1.2+.002,dict(wrap_u=wrap_u,wrap_v=wrap_v,neighbor_u=neighbor_u,neighbor_v=neighbor_v))
check('custom asset assignments retain optimization bypass','if path == original and FileAccess.file_exists(source_path) and FileAccess.get_sha256(source_path) == hashes[id] else {}' in code)
result={'passed':all(c['passed'] for c in checks),'checks':checks,'scope':'Source geometry/atlas metadata contract. Actual runtime compaction and rendered appearance are separate.'}
(ROOT/'reports/tree_rebuild/authored_asset_contract.json').write_text(json.dumps(result,indent=2)+'\n')
print('TREE_AUTHORED_ASSETS',len(checks),'checks',sum(not c['passed'] for c in checks),'failures')
for c in checks:
 if not c['passed']:print(c)
raise SystemExit(0 if result['passed'] else 1)
