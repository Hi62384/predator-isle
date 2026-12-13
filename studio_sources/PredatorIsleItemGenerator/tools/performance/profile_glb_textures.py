"""Read-only exact embedded texture byte inventory; no image resampling."""
from pathlib import Path
import json,struct,hashlib,io
from PIL import Image
R=Path(__file__).resolve().parents[2]
rows=[];hashes={}
for name in ['M1911','Remington870','Glock17']:
 p=R/'assets/manufactured'/f'{name}.glb';blob=p.read_bytes();jl=struct.unpack_from('<I',blob,12)[0];d=json.loads(blob[20:20+jl]);binary=memoryview(blob)[28+jl:];images=[]
 for i,image in enumerate(d.get('images',[])):
  view=d['bufferViews'][image['bufferView']];data=binary[view.get('byteOffset',0):view.get('byteOffset',0)+view['byteLength']];sha=hashlib.sha256(data).hexdigest()
  with Image.open(io.BytesIO(data)) as im:size=im.size;mode=im.mode
  entry={'image_index':i,'name':image.get('name',''),'width':size[0],'height':size[1],'mode':mode,'encoded_bytes':len(data),'rgba8_base_bytes':size[0]*size[1]*4,'sha256':sha};images.append(entry);hashes.setdefault(sha,[]).append(name+':'+str(i))
 rows.append({'asset':name,'glb_bytes':p.stat().st_size,'images':images,'rgba8_total_base_bytes':sum(x['rgba8_base_bytes'] for x in images)})
report={'assets':rows,'byte_identical_shared_images':[dict(sha256=k,uses=v) for k,v in hashes.items() if len(v)>1],'no_resolution_changes':True}
(R/'reports/revision/performance/texture_inventory.json').write_text(json.dumps(report,indent=2));print(json.dumps({'models':len(rows),'image_counts':[len(r['images']) for r in rows],'rgba8_base_bytes':[r['rgba8_total_base_bytes'] for r in rows],'shared_groups':len(report['byte_identical_shared_images'])}))
