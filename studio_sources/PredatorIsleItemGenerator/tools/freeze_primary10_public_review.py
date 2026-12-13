#!/usr/bin/env python3
"""Freeze exact10 candidates through immutable public pipeline. Run under shared guard."""
from pathlib import Path
import hashlib,json,shutil,subprocess,sys,datetime
R=Path(__file__).resolve().parents[1];S=R.parent/'item_revision_review_gallery';D=R.parent/'item_revolver_reference_review'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def run(command):
 p=subprocess.run(command,cwd=R,text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT);print(p.stdout,flush=True)
 if p.returncode or any(x in p.stdout for x in ['SCRIPT ERROR:','Parse Error:','ERROR: Failed to load','ERROR: Failed to create']):raise RuntimeError('Command failed: '+str(command))
base=json.loads((S/'snapshot_manifest.json').read_text());base_manifest_sha=sha(S/'snapshot_manifest.json')
for name,digest in base.items():
 if sha(S/name)!=digest:raise RuntimeError('Immutable base changed: '+name)
handoff=R/'reports/revision/primary10_frozen_asset_handoff.json';data=json.loads(handoff.read_text());rows={x['asset']:x for x in data['assets']}
order=['SmithWesson686','ColtPython','RugerSuperRedhawk','SnubNoseRevolver','Glock17','Glock19','M1911','BerettaM9','DesertEagle','FNFiveSeven']
assert set(rows)==set(order)
for name in order:
 g=rows[name]['files']['glb'];p=Path(g['path']).resolve()
 if not p.is_relative_to(R/'assets/manufactured/authoring/output/glb') or sha(p)!=g['sha256']:raise RuntimeError('Stale candidate: '+name)
backup=R.parent/'item_revision_checkpoints'/('primary10_previous_'+datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%SZ'))
if D.exists():shutil.move(str(D),str(backup))
D.mkdir()
for folder in ['scripts','definitions','scenes','assets']:
 shutil.copytree(S/folder,D/folder,ignore=shutil.ignore_patterns('authoring','__pycache__'))
for name in ['Gallery.gd','Main.tscn','project.godot','SnapshotValidation.gd']:shutil.copy2(S/name,D/name)
if (S/'.godot/imported').exists():shutil.copytree(S/'.godot/imported',D/'.godot/imported')
if (S/'.godot/uid_cache.bin').exists():shutil.copy2(S/'.godot/uid_cache.bin',D/'.godot/uid_cache.bin')
# Check the public code bytes before selecting the new target cases.
for name,digest in base.items():
 if name.split('/')[0] in ['scripts','definitions','scenes'] and sha(D/name)!=digest:raise RuntimeError('Copied public source differs: '+name)
project=(D/'project.godot').read_text().replace('Predator Isle Universal Runtime Review','Item Studio Final10 Public Runtime Review')
assert 'import/use_multiple_threads=false' in project
(D/'project.godot').write_text(project)
by_filename={Path(x.get('asset_path','')).stem:x['id'] for x in json.loads((D/'definitions/blueprints.json').read_text()) if x.get('asset_path')}
cases=[]
for i in range(0,10,2):
 names=order[i:i+2];cases.append(dict(title='Final candidates / public default pipeline — '+' / '.join(names),ids=[by_filename[x] for x in names],profiles=['default','default'],labels=names,shared_scale=(names==['Glock17','Glock19'])))
(D/'review_cases.json').write_text(json.dumps(cases,indent=2)+'\n')
run([sys.executable,str(R/'tools/run_godot_test.py'),'res://SnapshotValidation.gd','--project',str(D)])
shutil.copy2(D/'snapshot_validation.json',D/'base_validation.json')
for name in order:
 g=rows[name]['files']['glb'];target=D/'assets/manufactured'/f'{name}.glb';shutil.copy2(g['path'],target)
 assert sha(target)==g['sha256']
(D/'candidate_staging.json').write_text(json.dumps({'source_manifest':str(handoff),'handoff_sha256':sha(handoff),'assets':[dict(id=n,target='assets/manufactured/'+n+'.glb',sha256=rows[n]['files']['glb']['sha256']) for n in order]},indent=2)+'\n')
run(['godot','--headless','--editor','--path',str(D),'--import','--quit'])
run([sys.executable,str(R/'tools/run_godot_test.py'),'res://SnapshotValidation.gd','--project',str(D)])
validation=json.loads((D/'snapshot_validation.json').read_text());assert not validation['errors'] and validation['case_count']==10
for name in order:assert sha(D/'assets/manufactured'/f'{name}.glb')==rows[name]['files']['glb']['sha256']
manifest={}
for folder in ['scripts','definitions','scenes','assets']:
 for p in (D/folder).rglob('*'):
  if p.is_file():manifest[str(p.relative_to(D))]=sha(p)
for name in ['Gallery.gd','Main.tscn','project.godot','SnapshotValidation.gd','review_cases.json','candidate_staging.json','base_validation.json','snapshot_validation.json']:manifest[name]=sha(D/name)
(D/'snapshot_manifest.json').write_text(json.dumps(manifest,sort_keys=True,indent=2)+'\n')
source={k:v for k,v in manifest.items() if k.split('/')[0] in ['scripts','definitions','scenes'] and Path(k).suffix in ['.gd','.json','.tscn','.gdshader']}
report={'project':str(D/'project.godot'),'base_project_read_only':str(S),'base_manifest_sha256':base_manifest_sha,'manifest_sha256':sha(D/'snapshot_manifest.json'),'source_sha256':hashlib.sha256(json.dumps(source,sort_keys=True).encode()).hexdigest(),'source_matches_immutable23':True,'pages':5,'cases':10,'source_case_errors':json.loads((D/'base_validation.json').read_text())['errors'],'copied_candidate_errors':validation['errors'],'candidate_staging_sha256':sha(D/'candidate_staging.json'),'candidate_hashes':{n:rows[n]['files']['glb']['sha256'] for n in order},'production_promoted':False,'native_review':'pending','old_fixture_backup':str(backup),'import_setting':'editor/import/use_multiple_threads=false'}
(R/'reports/revision/primary10_public_snapshot.json').write_text(json.dumps(report,indent=2)+'\n');print('PRIMARY10_PUBLIC_FROZEN',json.dumps(report),flush=True)
