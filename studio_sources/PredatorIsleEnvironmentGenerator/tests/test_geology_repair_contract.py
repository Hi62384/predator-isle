#!/usr/bin/env python3
"""Actual post-export solid/UV/material regression, not face-normal tautology.
Run GeologyRepairProbe.gd first against the final imported source/maps.
"""
from pathlib import Path
import sys, json, struct, hashlib, io
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'tools'))
from audit_geology_surface import audit
records=json.loads((ROOT/'reports/geology_repair096/probe.json').read_text())
source_hashes=json.loads((ROOT/'reports/geology_repair096/source_hashes.json').read_text())
failures=[];reports=[]
for name,expected in source_hashes.items():
 if hashlib.sha256((ROOT/name).read_bytes()).hexdigest()!=expected:failures.append('stale source evidence: '+name)
for record in records:
 path=ROOT/record['path'].removeprefix('res://');r=audit(path,record.get("audit_tolerance",1e-7));reports.append(r)
 for key in ['boundary_edges','nonmanifold_edges','inconsistent_directed_edges','collapsed_after_weld','zero_area','inward_components','opposed_normals']:
  if r[key]:failures.append(path.name+': '+key+'='+str(r[key]))
 if r['collapsed_uv_triangles']:failures.append(path.name+': collapsed UVs')
 if r['mapped_uv_anisotropy'].get('1',1)>4.0:failures.append(path.name+': extreme mapped UV anisotropy '+str(r['mapped_uv_anisotropy']['1']))
 if record['prop_id'] in ['rock_gravel_clusters','rock_rock_piles'] and abs(r['bounds'][0][1])>1e-6:failures.append(path.name+': pile must touch its attachment plane')
 if record['prop_id']=='crystal_salt_crystals' and max(c['principal_extent_ratio'] for c in r['components'])>1.3:failures.append(path.name+': halite must retain cubic cleavage, not flat wafers')
 if record['full_pipeline_ms']>=1000:failures.append(path.name+': >1s fresh pipeline')
 raw=path.read_bytes();size=struct.unpack_from('<I',raw,12)[0];doc=json.loads(raw[20:20+size]);blob=raw[28+size:]
 if record['prop_id']=='ore_copper':
  for material in doc['materials']:
   if any(material.get('emissiveFactor',[0,0,0])):failures.append('ordinary copper must not emit')
   factor=material.get('pbrMetallicRoughness',{}).get('baseColorFactor',[1,1,1,1])
   if factor[1]>max(factor[0],factor[2])*2.0:failures.append('copper saturated fluorescent-green base')
 if record['prop_id']=='crystal_crystal_clusters':
  for material in doc['materials'][:2]:
   if material.get('doubleSided',False):failures.append('crystal exterior must use backface culling')
   if material.get('pbrMetallicRoughness',{}).get('metallicFactor',1)!=0:failures.append('crystal dielectric metallic=0')
   if any(material.get('emissiveFactor',[0,0,0])):failures.append('ordinary crystal must not emit')
   if 'normalTexture' in material:failures.append('planar crystal facets must not use noisy normal map')
   pbr=material.get('pbrMetallicRoughness',{})
   if 'baseColorTexture' not in pbr:failures.append('crystal missing authored clouding map')
   else:
    tex=doc['textures'][pbr['baseColorTexture']['index']];im=doc['images'][tex['source']];view=doc['bufferViews'][im['bufferView']]
    pixels=np.asarray(Image.open(io.BytesIO(blob[view.get('byteOffset',0):view.get('byteOffset',0)+view['byteLength']])).convert('RGB'))
    source=np.asarray(Image.open(ROOT/'assets/mineral_surfaces/quartz_albedo.png').convert('RGB'))
    if not np.array_equal(pixels,source):failures.append('crystal export embeds stale/different pixels')
   if 'metallicRoughnessTexture' not in pbr:failures.append('crystal missing authored growth roughness')
 if record['prop_id']=='rock_granite':
  mat=doc['materials'][0];tex=doc['textures'][mat['pbrMetallicRoughness']['baseColorTexture']['index']];im=doc['images'][tex['source']];view=doc['bufferViews'][im['bufferView']];embedded=Image.open(io.BytesIO(blob[view.get('byteOffset',0):view.get('byteOffset',0)+view['byteLength']])).convert('RGB');source=Image.open(ROOT/'assets/material_surfaces/granite_albedo.png').convert('RGB')
  if not np.array_equal(np.asarray(embedded),np.asarray(source)):failures.append('granite export embeds stale/different pixels')
report={'source_sha256':source_hashes,'fixtures':len(records),'failed':len(failures),'failures':failures,'records':reports,'timing_scope':'Uncached geometry plus payload validation/scene assembly; material/resource caches may be warm; excludes export, disk-cache writes, GPU and UI.', 'limits':'Headless Godot-generated and actual GLB evidence; no native graphical/window screenshot claim. Alpha-blended crystals are portable approximations, not physical refractive volume transmission.'}
(ROOT/'reports/geology_repair096/contract.json').write_text(json.dumps(report,indent=2))
print('GEOLOGY CLOSED SURFACE CONTRACT:',len(records),'exported fixtures;',len(failures),'failures')
for failure in failures:print('FAIL:',failure)
sys.exit(bool(failures))
