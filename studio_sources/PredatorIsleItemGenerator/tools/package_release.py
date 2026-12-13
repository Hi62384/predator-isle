#!/usr/bin/env python3
"""Package a reviewed source snapshot and a separately built Windows executable.
Does not certify visual quality or Windows execution. Requires an explicit review gate.
"""
import argparse, hashlib, json, zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--gate',type=Path,required=True);p.add_argument('--output',type=Path,required=True);p.add_argument('--split-authoring',action='store_true',help='Put optional editable firearm scenes in a separate companion ZIP');p.add_argument('--source-only',action='store_true',help='Restage source without changing an already verified Windows ZIP');a=p.parse_args()
gate=json.loads(a.gate.read_text())
if not gate.get('package_authorized'):raise SystemExit('Review gate has not authorized packaging')
if type(gate.get('release_schema')) is not int or gate['release_schema'] != 3:raise SystemExit('Current source requires explicit release_schema 3; historical or missing gates are rejected')
exe=ROOT/'build/Windows/PredatorIsleItemStudio.exe'
if not exe.is_file():raise SystemExit('Missing Windows PE executable')
with exe.open('rb') as stream:
 if stream.read(2)!=b'MZ':raise SystemExit('Missing Windows PE executable')
a.output.mkdir(parents=True,exist_ok=True)
excluded={'.git','.godot','__pycache__','build','.cache','.codex','.agents','.aws','.private','private_helpers'}
curated_reports=set(""".gdignore ARMOR_IMPLEMENTATION.md FINAL_BUNDLE_PARITY.json FINAL_RELEASE_VERIFICATION.json final_native_validation_notes.md final_native_main_export.png final_native_probe.png v4_crystal_side_native.png v5_storage25_native.png v5_material70_native.png v3_page18.png v3_page19.png v3_page4.png v3_page40.png axe_checkpoint_native.png knife_revised_native.png crystal_seated_revision_render.png equipment_optical_revision_render.png preserved_food_refined_actual.png climbing_footwear_refined_actual.png dive_mask_refined_actual.png breathing_equipment_refined_actual.png herbal_poultice_item_refined_actual.png final_release_checks_receipt.json final_source_import_receipt.json windows_final_export_receipt.json windows_final_bundle_receipt.json integration_test.json control_mutation_audit.json export_test.json ui_workflow_test.json premade_lifetime_test.json building_collision_test.json stat_sanity_audit.json static_batch_optimization.json static_batch_parity.json static_batch_godot_load.json geometry_handoff.json geometry_parameter_audit.json equipment_contact_audit.json pocket_shell_audit.json hollow_equipment_audit.json stone_blade_audit.json utility_contacts.json utility_control_audit.json utility_test.json utility_test2.json armor_geometry_audit.json armor_extremes.json armor_contacts.json armor_determinism.json armor_batch_equivalence.json armor_drawcalls.json armor_pose_probe.json crystal_asset_validation.json crystal_seat_contact_validation.json equipment_asset_validation.json equipment_mesh_audit.json fieldgear_geometry_audit.json fieldgear_connection_audit.json food_repair_connection_audit.json wearable_contact_handoff.json wearable_revision_manifest.json wearable_revision_source_note.md station_asset_audit.json flexible_control_audit.json""".split())
curated_independent=set("""FINAL_RESOURCE_AUDIT.md actual_viewer_resource_probe.json core_audit.json scene_export.json texture_duplication.json texture_deduplication_recommendation.md fresh_scene_load.json duplicates.json render_cost.json all_firearm_fresh_import_guard.json all_firearm_fresh_load_guard.json""".split())
# Schema3 releases curate current evidence explicitly. Old failed/WIP previews
# remain in the working tree, never silently packaged as delivered examples.
release_schema=gate['release_schema']
curated_paths=set(gate.get('curated_artifacts',[]))
curated_authoring=set(gate.get('curated_authoring_artifacts',[]))
if release_schema>=3:
 if not curated_paths:raise SystemExit('Schema3 packaging requires an explicit current-evidence manifest')
 for relative in curated_paths|curated_authoring:
  candidate=(ROOT/relative).resolve()
  if not candidate.is_relative_to(ROOT.resolve()) or not candidate.is_file():raise SystemExit('Invalid/missing curated artifact: '+relative)
files=[]
reconstructible_omitted=[]
for f in sorted(ROOT.rglob('*')):
 if not f.is_file() or any(x in excluded for x in f.relative_to(ROOT).parts):continue
 if f.suffix in {'.pyc','.blend1','.cancel','.tmp','.b64'}:continue
 if f.name.startswith('armor_batch_debug'):continue
 relative=f.relative_to(ROOT).as_posix()
 # Recovery manifests and previously delivered preview copies are not source inputs.
 if relative=='RELEASE_FILE_MANIFEST.json':continue
 if relative.split('/')[0] in {'progress_previews','progress_previews_2103'} and relative not in curated_paths:continue
 if release_schema>=3 and relative.startswith('assets/manufactured/authoring/'):
  parts=f.relative_to(ROOT/'assets/manufactured/authoring').parts
  if parts[0] in {'output','qa','previews','baseline_previews','revised_export_previews'} and relative not in curated_authoring:continue
 if release_schema>=3 and relative.startswith('reports/'):
  if relative not in curated_paths and relative!='reports/.gdignore':continue

 if f.parent==ROOT/'assets/manufactured' and (f.suffix=='.png' or f.name.endswith('.png.import')):
  reconstructible_omitted.append(str(f.relative_to(ROOT)));continue
 if release_schema<3 and f.relative_to(ROOT).parts[0]=='reports':
  parts=f.relative_to(ROOT).parts
  if len(parts)==2:
   if f.name not in curated_reports and not (f.name.startswith('release_') and (f.suffix=='.log' or f.name.endswith('_log_check.json'))):continue
  elif len(parts)==3 and parts[1]=='independent':
   if f.name not in curated_independent:continue
  else:continue
 if 'reports' in f.relative_to(ROOT).parts and any(x in {'exports','building_collisions','static_batch_source_hierarchy'} for x in f.relative_to(ROOT).parts):continue
 if f.name.endswith('.log') and f.stat().st_size>2_000_000:continue
 files.append(f)
# Native CUA captures are preserved byte-for-byte; correct only archive filenames
# and textual references when a capture's container is JPEG, not PNG.
image_aliases={f.name:f.stem+'.jpg' for f in files if f.suffix=='.png' and f.open('rb').read(3)==b'\xff\xd8\xff'}
def packaged_name(f):
 rel=f.relative_to(ROOT)
 return str(rel.with_name(image_aliases.get(f.name,f.name)))
def packaged_bytes(f):
 data=f.read_bytes()
 if f.suffix in {'.md','.json','.txt'}:
  content=data.decode('utf-8')
  for old,new in image_aliases.items():content=content.replace(old,new)
  data=content.encode('utf-8')
 return data
authoring_files=[]
if a.split_authoring:
 authoring_files=[f for f in files if f.relative_to(ROOT).as_posix().startswith('assets/manufactured/authoring/output/individual/')]
 files=[f for f in files if f not in authoring_files]
manifest={}
source=a.output/'Predator_Isle_Item_Studio_Source.zip'
with zipfile.ZipFile(source,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
 for f in files:
  name=packaged_name(f);data=packaged_bytes(f)
  manifest[name]={'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest()}
  z.writestr('PredatorIsleItemGenerator/'+name,data)
 z.writestr('PredatorIsleItemGenerator/RELEASE_FILE_MANIFEST.json',json.dumps(manifest,indent=2))
companion=None
if a.split_authoring:
 companion=a.output/'Predator_Isle_Item_Studio_BlenderAuthoring.zip'
 authoring_manifest={}
 with zipfile.ZipFile(companion,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
  for f in authoring_files:
   name=packaged_name(f);data=packaged_bytes(f)
   authoring_manifest[name]={'bytes':len(data),'sha256':hashlib.sha256(data).hexdigest()}
   z.writestr('PredatorIsleItemGenerator/'+name,data)
  z.writestr('PredatorIsleItemGenerator/AUTHORING_FILE_MANIFEST.json',json.dumps(authoring_manifest,indent=2))
  z.writestr('PredatorIsleItemGenerator/AUTHORING_COMPANION_README.txt','Optional exact editable Blender scenes for Item Studio0.3.\nExtract this ZIP beside the core source ZIP so both merge into the same PredatorIsleItemGenerator folder. Do not extract into a second nested project folder. The core project already runs and exports all available assets without this companion. The companion restores assets/manufactured/authoring/output/individual/*.blend and their manifests. Authoring scripts, original maps and provenance remain in the core assets/manufactured/authoring tree. Read REVISION_README.md for exact-source reconstruction limits. AUTHORING_FILE_MANIFEST.json validates only these additional files and never replaces the core RELEASE_FILE_MANIFEST.json. No mesh, material or texture bytes were altered by splitting the package.\n')
standalone=a.output/'PredatorIsleItemStudio_Windows.zip'
if not a.source_only:
 with zipfile.ZipFile(standalone,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
  z.write(exe,exe.name)
  for doc in ['README.md','docs/UI_GUIDE.md','RELEASE_REPORT.md','QUICKSTART.txt']:
   if (ROOT/doc).is_file():z.writestr(doc,packaged_bytes(ROOT/doc))
  for f in sorted(ROOT.glob('assets/**/*')):
   if not f.is_file():continue
   relative=f.relative_to(ROOT).as_posix()
   # License/source attribution is intentionally JSON in this project. Do not
   # silently omit it merely because other documentation is Markdown/text.
   if f.suffix in {'.txt','.md'} or (f.suffix=='.json' and 'provenance' in relative.lower()):
    z.write(f,relative)
  z.writestr('MATERIAL_LICENSES.txt','Material provenance and license index\n\nOriginal game-art geometry and procedural maps are described in bundled asset READMEs. Photographic wood, leather, short fleece and stone surfaces use CC0 materials credited in assets/materials/photographic/provenance.json, assets/materials/photographic/provenance/curly_teddy_natural.json and assets/materials/STONE_SOURCE_PROVENANCE.json. These records include provider, license URL and source hashes. Other original provenance is in assets/materials/PROVENANCE.json and assets/armor/fittings/PROVENANCE.json. Shape-reference photographs are not redistributed.\n')
elif not standalone.is_file():
 raise SystemExit('--source-only requires an existing verified Windows ZIP')
receipt={'capture_filename_corrections':image_aliases,'source_files':len(files),'optional_authoring_files':len(authoring_files),'split_authoring':a.split_authoring,'reconstructible_firearm_import_files_omitted':len(reconstructible_omitted),'native_windows_tested':False,'review_gate':gate,'artifacts':{}}
for f in [source,standalone,exe]+([companion] if companion else []):
 digest=hashlib.sha256()
 with f.open('rb') as stream:
  for chunk in iter(lambda:stream.read(1024*1024),b''):digest.update(chunk)
 receipt['artifacts'][str(f)]={'bytes':f.stat().st_size,'sha256':digest.hexdigest()}
(a.output/'package_receipt.json').write_text(json.dumps(receipt,indent=2)+'\n')
print(json.dumps(receipt['artifacts'],indent=2))
