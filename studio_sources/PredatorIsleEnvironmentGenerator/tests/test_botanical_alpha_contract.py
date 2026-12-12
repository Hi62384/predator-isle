"""Check exported botanical cutout alpha and visible-color portability.
Run after the paired production GLB export fixtures exist. Fully transparent RGB
can be dilated by Godot's texture importer; the actual mask and visible pixels
must remain exact.
"""
import json,struct,io,hashlib
from pathlib import Path
from PIL import Image
root=Path(__file__).resolve().parents[1]
pairs=json.loads((root/'reports/independent_perf_visual_pairs.json').read_text())['pairs'];records=[]
for pair in pairs:
 prop=pair['prop_id']
 if prop not in ['plant_ferns','tree_pine']:continue
 path=Path(pair['after_glb']); data=path.read_bytes(); cursor=12; d=None;b=None
 while cursor<len(data):
  n,k=struct.unpack_from('<II',data,cursor);v=data[cursor+8:cursor+8+n];cursor+=8+n
  if k==0x4e4f534a:d=json.loads(v)
  if k==0x004e4942:b=v
 reference=root/'assets/hybrid_components/textures'/('fern_pinna.png' if prop=='plant_ferns' else 'needle_spray.png')
 original=Image.open(reference).convert('RGBA');masks=[]
 for m in d['materials']:
  if m.get('alphaMode')!='MASK':continue
  index=m['pbrMetallicRoughness']['baseColorTexture']['index'];src=d['textures'][index]['source'];view=d['bufferViews'][d['images'][src]['bufferView']];start=view.get('byteOffset',0)
  im=Image.open(io.BytesIO(b[start:start+view['byteLength']])).convert('RGBA')
  visible_errors=sum(1 for a,o in zip(im.get_flattened_data(),original.get_flattened_data()) if o[3]/255>=m.get('alphaCutoff',.5) and a[:3]!=o[:3])
  masks.append({'material':m.get('name'),'double_sided':m.get('doubleSided',False),'cutoff':m.get('alphaCutoff',.5),'alpha_pixels_exact':im.size==original.size and im.getchannel('A').tobytes()==original.getchannel('A').tobytes(),'visible_rgb_mismatches':visible_errors,'transparent_rgb_may_be_dilated_by_Godot_import':True})
 records.append({'prop_id':prop,'quality':pair['quality'],'masks':masks,'passed':bool(masks) and all(m['double_sided'] and m['alpha_pixels_exact'] and m['visible_rgb_mismatches']==0 for m in masks)})
r={'passed':all(x['passed']for x in records),'records':records,'scope':'Actual exported .9.5 GLBs preserve all original PNG alpha pixels, all visible RGB pixels at alpha cutout, and double-sided MASK materials. Godot import legitimately dilates fully transparent border RGB; not treated as silhouette/material regression.'}
(root/'reports/botanical_budget_alpha_contracts.json').write_text(json.dumps(r,indent=2)+'\n'); print(json.dumps(r));raise SystemExit(0 if r['passed'] else 1)
