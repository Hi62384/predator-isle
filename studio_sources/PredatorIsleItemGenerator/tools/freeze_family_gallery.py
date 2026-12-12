"""Validate, copy and import a coherent review snapshot. Run through run_guarded.py."""
from pathlib import Path
import subprocess,sys,json,hashlib,argparse,shutil
R=Path(__file__).resolve().parents[1];D=R.parent/'item_revision_review_gallery'
ap=argparse.ArgumentParser();ap.add_argument('--staging-manifest',type=Path);args=ap.parse_args()
staging=None
if args.staging_manifest:
 staging=json.loads(args.staging_manifest.read_text())
 if staging.get('cases_sha256')!=hashlib.sha256((R/'tools/family_review_cases.json').read_bytes()).hexdigest():raise RuntimeError('Staging cases are stale')
 for row in staging['assets']:
  source=(R/row['source']).resolve();target=(D/row['target']).resolve()
  if not source.is_relative_to(R/'assets/manufactured/authoring/output/glb') or not target.is_relative_to(D/'assets/manufactured') or target.suffix!='.glb':raise RuntimeError('Unsafe candidate staging path')
  if hashlib.sha256(source.read_bytes()).hexdigest()!=row['sha256']:raise RuntimeError('Stale candidate '+row['id'])
for command in [[sys.executable,str(R/'tools/run_godot_test.py'),'res://tests/FamilyGalleryValidation.gd'],[sys.executable,str(R/'tools/make_review_gallery.py'),'--families','--destination',str(D)]]:
 result=subprocess.run(command,cwd=R)
 if result.returncode:sys.exit(result.returncode)
# Candidates replace only copied runtime assets, never production or source inputs.
if staging:
 for row in staging['assets']:
  shutil.copy2(R/row['source'],D/row['target'])
  if hashlib.sha256((D/row['target']).read_bytes()).hexdigest()!=row['sha256']:raise RuntimeError('Copied candidate mismatch')
 (D/'candidate_staging.json').write_text(json.dumps(staging,indent=2)+'\n')
p=subprocess.run(['godot','--headless','--editor','--path',str(D),'--import','--quit'],cwd=R,text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
print(p.stdout,flush=True)
if p.returncode or any(x in p.stdout for x in ['SCRIPT ERROR:','Parse Error:','ERROR: Failed to load','ERROR: Failed to create']):sys.exit(p.returncode or 2)
# Validate the actual copied runtime as well as the source preflight. Edits in a
# separate ownership domain during copy cannot silently invalidate the snapshot.
validator=(R/'tests/FamilyGalleryValidation.gd').read_text().replace('res://tools/FamilyGallery.gd','res://Gallery.gd').replace('res://tools/family_review_cases.json','res://review_cases.json').replace('res://reports/revision/family_gallery_validation.json','res://snapshot_validation.json')
(D/'SnapshotValidation.gd').write_text(validator)
result=subprocess.run([sys.executable,str(R/'tools/run_godot_test.py'),'res://SnapshotValidation.gd','--project',str(D)],cwd=R)
if result.returncode:sys.exit(result.returncode)
validation=json.loads((D/'snapshot_validation.json').read_text())
if validation.get('errors'):raise RuntimeError('Copied snapshot case validation failed')
manifest_path=D/'snapshot_manifest.json';manifest=json.loads(manifest_path.read_text())
manifest['SnapshotValidation.gd']='';manifest['snapshot_validation.json']=''
if staging:manifest['candidate_staging.json']=''
# Godot's GLB importer may materialize embedded textures; include every resulting runtime asset.
for folder in ['scripts','definitions','scenes','assets']:
 for file in (D/folder).rglob('*'):
  if file.is_file() and 'authoring' not in file.relative_to(D).parts:manifest[str(file.relative_to(D))]=''
for path in manifest:
 f=D/path
 if not f.is_file():raise RuntimeError('Snapshot file missing: '+path)
 h=hashlib.sha256()
 with f.open('rb') as stream:
  for chunk in iter(lambda:stream.read(1048576),b''):h.update(chunk)
 manifest[path]=h.hexdigest()
manifest_path.write_text(json.dumps(manifest,indent=2,sort_keys=True))
validation=json.loads((D/'snapshot_validation.json').read_text())
report={'project':str(D/'project.godot'),'manifest_sha256':hashlib.sha256(manifest_path.read_bytes()).hexdigest(),'pages':validation['page_count'],'cases':validation['case_count'],'case_sha256':validation['cases_sha256'],'technical_errors':validation['errors'],'visual_approval':False,'staged_candidate_ids':[] if staging is None else [x['id'] for x in staging['assets']],'notes':'Actual current code/materials, exact copied-byte manifest after import. No art approval implied.'}
(R/'reports/revision/family_gallery_v2_snapshot.json').write_text(json.dumps(report,indent=2)+'\n')
print('FROZEN_SNAPSHOT',json.dumps(report),flush=True)
