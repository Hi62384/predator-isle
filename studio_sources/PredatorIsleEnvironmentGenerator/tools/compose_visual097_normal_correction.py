#!/usr/bin/env python3
"""Preserve532-case geometry proof across a strictly bounded normal-map correction.
Never rewrites the historical matrix fingerprint or relabels it as a fresh rerun.
"""
import hashlib,json
from pathlib import Path
from run_visual097_validation import ROOT,fingerprint
OUT=ROOT/'reports/visual_repair097'
def load(p):return json.loads(p.read_text())
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
matrix=load(OUT/'validation.json');assert matrix['passed'] and matrix['total_cases']==532
old=matrix['source_hashes'];current=fingerprint()
allowed={'assets/geology_surfaces/PROVENANCE.json','assets/geology_surfaces/rock_boulder_cracked_normal.png','assets/geology_surfaces/rock_boulder_cracked_normal.png.import','scripts/generators/RockGenerator.gd'}
delta={k for k in old.keys()|current.keys() if old.get(k)!=current.get(k)};assert delta==allowed,sorted(delta)
old_script=OUT/'pre_normal_correction/RockGenerator.gd.txt';new_script=ROOT/'scripts/generators/RockGenerator.gd';assert sha(old_script)==old['scripts/generators/RockGenerator.gd']
old_line='material.normal_texture_path = "res://assets/geology_surfaces/source/" + source_name + "_nor_gl_1k.jpg"'
new_line='material.normal_texture_path = "res://assets/geology_surfaces/rock_boulder_cracked_normal.png" if source_name == "rock_boulder_cracked" else "res://assets/geology_surfaces/source/cliff_side_nor_gl_1k.jpg"'
assert old_script.read_text().count(old_line)==1 and new_script.read_text()==old_script.read_text().replace(old_line,new_line),'Change exceeds exactly one material texture-path expression'
normal=load(ROOT/'reports/geology_realism097/normal_map_repair.json');assert normal['passed'] and normal['changed_rg_pixels']==6 and normal['total_pixels']==1048576 and all(normal['checks'].values())
assert normal['runtime_sha256']==current['assets/geology_surfaces/rock_boulder_cracked_normal.png']
assert normal['source_sha256']==old['assets/geology_surfaces/source/rock_boulder_cracked_nor_gl_1k.jpg']
parity=load(ROOT/'build/repair097_parity/verification.json');assert parity['passed'] and parity['tested_count']==177 and parity['existing_binary_reused'];assert parity['source_hashes']==current
previous=load(OUT/'pre_normal_correction/source_probe.json');fresh=load(ROOT/'build/repair097_parity/source/probe.json');assert not fresh['errors'] and len(previous['rows'])==len(fresh['rows'])==177
assert previous['raw_obj_sources']==fresh['raw_obj_sources'] and previous['compact_templates']==fresh['compact_templates']
geometry=[]
for a,b in zip(previous['rows'],fresh['rows']):
 assert a['prop_id']==b['prop_id'] and a['dna']==b['dna']
 for key in ['geometry_sha256','triangles','surfaces','bounds_min','bounds_size']:assert a['source'][key]==b['source'][key],(a['prop_id'],key)
 assert len(a['source']['materials'])==len(b['source']['materials'])
 for am,bm in zip(a['source']['materials'],b['source']['materials']):assert {k:v for k,v in am.items() if k!='normal_pixels'}=={k:v for k,v in bm.items() if k!='normal_pixels'},a['prop_id']
 geometry.append({'id':a['prop_id'],'geometry_sha256':b['source']['geometry_sha256'],'triangles':b['source']['triangles']})
report={'passed':True,'generator_version':'0.9.7','source_hashes':current,'historical_matrix_receipt':'reports/visual_repair097/validation.json','historical_matrix_sha256':sha(OUT/'validation.json'),'preserved_geometry_cases':532,'fresh_exact_source_exe_glb_cases':177,'fresh_pre_post_geometry_equivalence_cases':len(geometry),'approved_runtime_delta':sorted(delta),'exact_code_diff':'One material.normal_texture_path assignment only; geometry/UV/LOD/color/roughness code byte-identical.','normal_correction':normal,'geometry_equivalence':geometry,'strict_contract_waived':False,'scope':'The532-case geometry/budget matrix remains the original pre-normal-correction run, not a rerun. Exact one-line material-path delta + unchanged other runtime files proves geometry logic unchanged at every LOD;177new source/PCK/GLB cases additionally match pre-correction geometry/bounds/surfaces and all non-normal material fields. New actualGLB normal checks and final exact-binary parity certify corrected pixels.'}
(OUT/'normal_correction_composite.json').write_text(json.dumps(report,indent=2)+'\n');print('NORMAL_CORRECTION_COMPOSITE_PASS',len(geometry))
