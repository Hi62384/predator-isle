"""Preserve two fixed source assets byte-for-byte except enabling material culling.
No shape/material-detail change is claimed. Actual views determine any later art pass.
"""
from pathlib import Path
import json,struct,hashlib
R=Path(__file__).resolve().parents[2];out=R/'assets/manufactured/authoring/output/glb';out.mkdir(parents=True,exist_ok=True)
rows=[]
for name in ['Uzi','MAC10']:
 source=R/'assets/manufactured'/f'{name}.glb';raw=source.read_bytes();n,typ=struct.unpack_from('<II',raw,12);doc=json.loads(raw[20:20+n])
 for mat in doc.get('materials',[]):mat['doubleSided']=False
 data=json.dumps(doc,separators=(',',':')).encode();data+=b' '*((-len(data))%4)
 rest=raw[20+n:];result=struct.pack('<III',0x46546c67,2,20+len(data)+len(rest))+struct.pack('<II',len(data),typ)+data+rest
 dest=out/f'{name}.glb';dest.write_bytes(result)
 rows.append({'id':name,'source_sha256':hashlib.sha256(raw).hexdigest(),'candidate_sha256':hashlib.sha256(result).hexdigest(),'geometry_unchanged':True,'changes':['backface culling enabled'],'art_review':'pending actual close views'})
(R/'reports/revision/compact_fixed_candidate_manifest.json').write_text(json.dumps(rows,indent=2))
