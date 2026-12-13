#!/usr/bin/env python3
"""Strict structural/material range audit for the 27 canonical armor exports."""
import json, math, struct, hashlib
from pathlib import Path
R=Path(__file__).resolve().parents[1]
profiles=json.loads((R/'tools/armor_family_profiles.json').read_text())
failures=[];records=[]
for family,rows in profiles.items():
 for row in rows:
  path=R/'reports/revision/armor_tailoring_exports'/(row['id']+'.glb')
  if not path.exists():failures.append(f'{row["id"]}: missing GLB');continue
  raw=path.read_bytes()
  if raw[:4]!=b'glTF' or struct.unpack_from('<II',raw,4)!=(2,len(raw)):
   failures.append(f'{row["id"]}: invalid GLB header');continue
  length,kind=struct.unpack_from('<II',raw,12)
  if kind!=0x4e4f534a:failures.append(f'{row["id"]}: missing JSON chunk');continue
  gltf=json.loads(raw[20:20+length])
  if not gltf.get('meshes'):failures.append(f'{row["id"]}: no actual meshes')
  for index,mat in enumerate(gltf.get('materials',[])):
   pbr=mat.get('pbrMetallicRoughness',{})
   fields={'baseColorFactor':pbr.get('baseColorFactor',[1,1,1,1]),'metallicFactor':[pbr.get('metallicFactor',1)],'roughnessFactor':[pbr.get('roughnessFactor',1)],'emissiveFactor':mat.get('emissiveFactor',[0,0,0])}
   for name,values in fields.items():
    if not all(isinstance(x,(int,float)) and math.isfinite(x) and 0<=x<=1 for x in values):failures.append(f'{row["id"]}: material{index} invalid {name}: {values}')
  records.append({'family':family,'profile':row['id'],'bytes':len(raw),'sha256':hashlib.sha256(raw).hexdigest(),'meshes':len(gltf.get('meshes',[])),'materials':len(gltf.get('materials',[]))})
report={'export_count':len(records),'records':records,'failures':failures,'native_visual_review':'Separate; structural validation is not art approval'}
(R/'reports/revision/armor_tailoring_export_validation.json').write_text(json.dumps(report,indent=2)+'\n')
print(f'ARMOR EXPORT VALIDATION {len(records)} files; failures={failures}')
raise SystemExit(0 if len(records)==27 and not failures else 1)
