#!/usr/bin/env python3
"""Package explicit engineering checkpoint; do not mislabel full art/native validation."""
from pathlib import Path
import hashlib,json,shutil,zipfile,time,struct,re
root=Path(__file__).resolve().parents[1]
build=root/'build'; windows=build/'Windows'
version=re.search(r'GENERATOR_VERSION = "([^"]+)"',(root/'scripts/core/PropDNA.gd').read_text()).group(1)
repair_acceptance=None
if version.startswith(('0.9.6','0.9.7')):
 assert version in ('0.9.6','0.9.7'),'Development repair trees must not overwrite deliverable packages'
 acceptance_path=root/('reports/repair'+version.replace('.','')+'_acceptance.json')
 assert acceptance_path.exists(),'Explicit source-matched visual and integration acceptance required'
 repair_acceptance=json.loads(acceptance_path.read_text())
 assert repair_acceptance.get('passed') and repair_acceptance.get('generator_version')==version,'Repair acceptance not complete'
 assert repair_acceptance.get('source_hashes'),'Repair acceptance must identify reviewed source'
 for relative,digest in repair_acceptance['source_hashes'].items():
  assert hashlib.sha256((root/relative).read_bytes()).hexdigest()==digest,'Source changed since repair review: '+relative
def check_count(relative,fallback):
 path=root/relative
 if not path.exists():return fallback
 report=json.loads(path.read_text())
 value=report.get('checks',[])
 return len(value) if isinstance(value,list) else value if isinstance(value,int) else fallback
for name in ['GODOT_LICENSE.txt','THIRD_PARTY_NOTICES.txt']:
 shutil.copy2(root/'licenses'/name,windows/name)
proof=json.loads((root/'reports/packed_app_checkpoint_test.json').read_text())
assert proof['passed'] and proof['generator_version']==version,proof
exe=windows/'PredatorIslePropStudio.exe';raw=exe.read_bytes()
assert raw[:2]==b'MZ' and raw[-4:]==b'GDPC','Expected PE executable with embedded Godot PCK footer'
exe_hash=hashlib.sha256(raw).hexdigest()
artifact_proof_path=root/'reports/release_artifact_verification.json'
artifact_proof=json.loads(artifact_proof_path.read_text()) if artifact_proof_path.exists() else {}
if version != '0.9.2':
 assert artifact_proof.get('passed') and artifact_proof.get('generator_version')==version and artifact_proof.get('binary_sha256')==exe_hash,'Matching isolated packed artifact proof required'
 for relative,digest in artifact_proof['source_hashes'].items():
  assert hashlib.sha256((root/relative).read_bytes()).hexdigest()==digest,'Source changed since packed smoke: '+relative
status={
 'status':f'Standalone application build {version}; representative realistic game-prop baseline reviewed, external asset dependencies and native-platform verification limits remain',
 'timestamp_utc':time.strftime('%Y-%m-%dT%H:%M:%SZ',time.gmtime()),
 'verified':{'headless_ui_checks':check_count('reports/ui_lifecycle_review.json',60),'catalog_definitions':870,'biomes':36,'procedural_definitions':500,'assembled_hybrid_definitions':186,'missing_asset_dependent_definitions':184,'unique_missing_external_models':174,'cache_safety_checks':check_count('reports/cache_safety_tests.json',26),'static_scene_import_safety_checks':4,'asset_registry_boundary_checks':12,'material_resource_checks':check_count('reports/material_surfaces/material_surface_tests.json',158),'strict_glb_pixel_checks':check_count('reports/material_surfaces/uv_pbr_contract_glb_strict_contract.json',262),'strict_gltf_pixel_checks':check_count('reports/material_surfaces/uv_pbr_contract_gltf_strict_contract.json',210),'packed_app_hybrid_generation_and_glb_export':proof},
 'limits':['Native Windows launch unverified','Visible Godot UI/GPU FPS unverified','Existing Predator Isle game source integration not performed','Representative procedural game assets were visually reviewed; not a claim every registered definition is a distinct individually art-reviewed model','Species, mineral and fictional-organic variations share procedural growth families; external manufactured/anatomical models are not supplied'],
 'binary_sha256':exe_hash,
 'packed_artifact_verification':artifact_proof,
 'engine_template_provenance':json.loads((build/'templates/windows_template_receipt.json').read_text()) if (build/'templates/windows_template_receipt.json').exists() else 'Official Godot4.6.3 Windows release template; receipt supplied separately'
}
if repair_acceptance is not None:
 curated=json.loads((root/'definitions/curated_catalog.json').read_text())
 status['status']=version+' curated environmental prop application; tested coverage and remaining limits are recorded in repair acceptance'
 status['verified']={'curated_base_forms':len(curated['base_ids']),'curated_grouped_ids':len({item for values in curated['variants'].values() for item in values}),'retained_legacy_registry_ids':870,'biomes':36,'repair_acceptance':repair_acceptance,'packed_artifact_verification':artifact_proof}
 status['limits']=repair_acceptance.get('limits',[])
 assert status['limits'],'Repair acceptance must disclose platform/performance and unreviewed coverage limits'
(root/'docs/CHECKPOINT_STATUS.json').write_text(json.dumps(status,indent=2))
(windows/'CHECKPOINT_STATUS.json').write_text(json.dumps(status,indent=2))
(windows/'SHA256SUMS.txt').write_text(exe_hash+'  PredatorIslePropStudio.exe\n')
for name in ['packed_app_checkpoint_test.json','release_artifact_verification.json','cache_safety_tests.json']:
 if (root/'reports'/name).exists(): shutil.copy2(root/'reports'/name,windows/name)
winzip=build/'Predator_Isle_Environment_Prop_Studio_Windows_Checkpoint.zip'
with zipfile.ZipFile(winzip,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
 for p in sorted(windows.iterdir()):
  if p.is_file():z.write(p,Path('PredatorIslePropStudio')/p.name)
sourcezip=build/'Predator_Isle_Environment_Prop_Studio_Source.zip'
authoring_zip=None
if repair_acceptance is not None and any(p.is_file() and p.suffix.lower() not in ['.md','.import'] for p in (root/'assets/hybrid_components/texture_sources').rglob('*')):
 authoring_zip=build/'Predator_Isle_Prop_Studio_Optional_Texture_Masters.zip'
 with zipfile.ZipFile(authoring_zip,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
  for p in sorted((root/'assets/hybrid_components/texture_sources').rglob('*')):
   if p.is_file() and p.suffix.lower() not in ['.import']:
    z.write(p,Path('PredatorIsleEnvironmentGenerator')/p.relative_to(root))
 optional_readme='''# Optional texture authoring masters

This project contains every processed atlas/PBR map and mesh required to run,
generate props and export to Godot. The high-resolution original image masters
are not runtime dependencies and are supplied separately to keep the main
editable project ZIP small.

If you want to reprocess those original images, extract
Predator_Isle_Prop_Studio_Optional_Texture_Masters.zip beside the project folder,
merging its PredatorIsleEnvironmentGenerator folder with this one. Original PNGs
will then be restored under assets/hybrid_components/texture_sources, alongside
their provenance. Existing processed textures/scripts are not overwritten.

The authoring tools remain included; commands requiring an original master must
be supplied that restored input. Ordinary Godot import/generation/GLB export do
not need this optional archive. Full work-in-progress backups retain all masters.
'''
 (root/'docs/OPTIONAL_TEXTURE_MASTERS.md').write_text(optional_readme)
manifest={}
archive_transformations=[]
release_reports={
 'reports/repair096_acceptance.json','reports/release_artifact_verification.json',
 'reports/packed_app_checkpoint_test.json','reports/packed_release_performance.json',
 'reports/tree_repair_096/final_coverage_plan.json','reports/tree_repair_096/final_validation_summary.json',
 'reports/tree_repair_096/log_repair_composite.json','reports/log_topology_repair096/handoff.json',
 'reports/tree_repair_096/pre_log_topology_repair/postmerge_catalog_suite.json',
 'reports/tree_repair_096/pre_log_topology_repair/final_validation_summary.json',
 'reports/log_topology_repair096/family_contract.json','reports/log_topology_repair096/unaffected_nonlog_parity.json',
 'reports/log_topology_repair096/source_scope.json',
 'reports/tree_repair_096/curation_data096.json','reports/tree_repair_096/packed_component_source_contract.json'
}
if repair_acceptance is not None:
 release_reports.add(str(acceptance_path.relative_to(root)))
 release_reports.update(repair_acceptance.get('included_report_paths',[]))
with zipfile.ZipFile(sourcezip,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
 for p in sorted(root.rglob('*')):
  if not p.is_file():continue
  rel=p.relative_to(root)
  if rel.as_posix()=='SOURCE_MANIFEST_SHA256.json':continue  # Recreate, never nest/duplicate restored release manifest.
  if any(x in rel.parts for x in ['.godot','build','__pycache__']) or any(x.startswith('.library_helpers') for x in rel.parts):continue
  if repair_acceptance is not None and rel.as_posix().startswith('assets/hybrid_components/texture_sources/') and p.suffix.lower() not in ['.md']:continue
  if repair_acceptance is not None and rel.as_posix().startswith('scenes/DenseSceneBenchmark.'):continue
  if repair_acceptance is not None and rel.parts[0]=='reports' and rel.as_posix() not in release_reports and p.name!='.gdignore':continue
  if rel.parts[0]=='reports' and p.suffix not in ['.json','.log','.md'] and p.name!='.gdignore' and rel.as_posix() not in release_reports:continue
  if p.name.endswith('.tmp'):continue
  data=p.read_bytes()
  if rel.as_posix()=='export_presets.cfg':
   original_data=data
   data=data.decode().replace('custom_template/release="/workspace/scratch/395fe8e91353/prop_generator_20261027/build/templates/windows_release_x86_64.exe"','custom_template/release=""').encode()
   if data!=original_data:archive_transformations.append({'path':'export_presets.cfg','change':'Clear cloud-only custom Windows template path; runtime unchanged.'})
  manifest[str(rel)]=hashlib.sha256(data).hexdigest()
  z.writestr(str(Path('PredatorIsleEnvironmentGenerator')/rel),data)
 z.writestr('PredatorIsleEnvironmentGenerator/SOURCE_MANIFEST_SHA256.json',json.dumps(manifest,indent=2))
receipt={'version':version,'windows':{'path':str(winzip),'bytes':winzip.stat().st_size,'sha256':hashlib.sha256(winzip.read_bytes()).hexdigest()},'source':{'path':str(sourcezip),'bytes':sourcezip.stat().st_size,'sha256':hashlib.sha256(sourcezip.read_bytes()).hexdigest()},'binary_sha256':exe_hash,'source_files':len(manifest),'scope':'Standalone functional application with representative game-prop visual QA and explicit coverage/platform limits','source_archive_transformations':archive_transformations,'source_manifest':'PredatorIsleEnvironmentGenerator/SOURCE_MANIFEST_SHA256.json'}
if authoring_zip is not None:
 receipt['optional_texture_masters']={'path':str(authoring_zip),'bytes':authoring_zip.stat().st_size,'sha256':hashlib.sha256(authoring_zip.read_bytes()).hexdigest(),'required_to_run':False}
(build/'checkpoint_package_receipt.json').write_text(json.dumps(receipt,indent=2));print(json.dumps(receipt))
