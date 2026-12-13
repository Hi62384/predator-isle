"""Create portable Windows-compatible GLB export archive, not a generated installer."""
from pathlib import Path
import json,hashlib,zipfile,shutil
R=Path(__file__).resolve().parents[1];out=R/'output';ids=(R/'roster.txt').read_text().split(',')
assert len(ids)==35 and len(set(ids))==35
manifest=json.loads((out/'Predator_Isle_Firearms_35_Realism_v1_manifest.json').read_text())
engine=json.loads((R/'qa/godot_probe/import_report.json').read_text());assert len(engine['assets'])==35 and not engine['failures']
by={x['asset'][:-4]:x for x in engine['assets']};native={x['id']:x for x in manifest['weapons']};checks=[]
for aid in ids:
 n=native['M1911_RealismStudy' if aid=='M1911' else aid];e=by[aid];expected=len(n['parts']);assert e['meshes']==expected,(aid,e['meshes'],expected);assert int(e['triangles'])==n['triangles'],(aid,e['triangles'],n['triangles'])
 b=n['bounds_m'];lo=[b['min'][0],b['min'][2],-b['max'][1]];hi=[b['max'][0],b['max'][2],-b['min'][1]]
 delta=max(abs(a-b) for a,b in zip(lo+hi,e['bounds_min']+e['bounds_max']));assert delta<1e-5,(aid,delta)
 src=out/'glb'/f'{aid}.glb';probe=R/'qa/godot_probe/assets'/src.name;sha=hashlib.sha256(src.read_bytes()).hexdigest();assert sha==hashlib.sha256(probe.read_bytes()).hexdigest()
 checks.append({'asset':aid,'sha256':sha,'meshes':e['meshes'],'triangles':e['triangles'],'bounds_max_delta_m':delta,'surfaces':e['surfaces'],'normal_mapped_surfaces':e['normal_mapped_surfaces'],'roughness_mapped_surfaces':e['roughness_mapped_surfaces']})
report={'godot_version':engine['godot'],'assets':checks,'failures':[],'scope':'Exact shipped GLBs imported and instantiated headlessly; base triangles, moving mesh counts, UV/normals, material references and metre bounds verified. No animation or gameplay smoke test.'}
(R/'qa/Final_Godot_35_Verification.json').write_text(json.dumps(report,indent=2))
qafiles=['Final_Godot_35_Verification.json','Predator_Isle_Firearms_35_Realism_v1_native_verification.json','handgun_lane_final_review.json','hunting_lane_visual_review.json','shotgun_visual_review.json','military_art_review.json']
archive=out/'Predator_Isle_Firearms_35_Godot_GLB.zip'
with zipfile.ZipFile(archive,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
 for aid in ids:z.write(out/'glb'/f'{aid}.glb','Predator_Isle_Firearms/glb/'+aid+'.glb')
 z.write(R/'README_PREDATOR_ISLE.txt','Predator_Isle_Firearms/README.txt')
 z.write(out/'Predator_Isle_Firearms_35_Realism_v1_manifest.json','Predator_Isle_Firearms/asset_manifest.json')
 for name in qafiles:z.write(R/'qa'/name,'Predator_Isle_Firearms/QA/'+name)
receipt={'files':{p.name:{'bytes':p.stat().st_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()} for p in [out/'Predator_Isle_Firearms_35_Realism_v1.blend',archive,out/'Predator_Isle_Realistic_Starter18.blend']},'weapons':35,'triangles':sum(int(c['triangles']) for c in checks),'meshes':sum(c['meshes'] for c in checks)}
(out/'Final_Delivery_Receipt.json').write_text(json.dumps(receipt,indent=2));print(json.dumps(receipt,indent=2))
