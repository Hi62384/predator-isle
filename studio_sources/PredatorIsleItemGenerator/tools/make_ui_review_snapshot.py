#!/usr/bin/env python3
"""Freeze an actual UI checkpoint; --from-production requires exact promoted assets.
Run through run_guarded.py. Never run while this registered UI snapshot is open.
"""
from pathlib import Path
import argparse,shutil,json,hashlib,time,subprocess,sys
R=Path(__file__).resolve().parents[1];dest=R.parent/'item_ui_review_snapshot'
def sha(p):
 h=hashlib.sha256()
 with p.open('rb') as f:
  for block in iter(lambda:f.read(1048576),b''):h.update(block)
 return h.hexdigest()
p=argparse.ArgumentParser();p.add_argument('--from-production',action='store_true');a=p.parse_args()
source=R if a.from_production else R.parent/'item_revision_review_gallery'
if a.from_production:
 receipt=json.loads((R/'reports/revision/firearm_promotion_receipt.json').read_text())
 if receipt.get('approved') is not True or len(receipt.get('assets',[]))!=34:raise SystemExit('Exact34 promotion receipt required')
 for row in receipt['assets']:
  if sha(R/row['target'])!=row['sha256']:raise SystemExit('Promoted asset changed: '+row['id'])
 base_identity=sha(R/'reports/revision/firearm_promotion_receipt.json')
else:base_identity=sha(source/'snapshot_manifest.json')
if dest.exists():dest.rename(dest.with_name(dest.name+'_previous_'+str(int(time.time()))))
dest.mkdir()
for folder in ['scripts','definitions','scenes','assets']:
 shutil.copytree(source/folder,dest/folder,ignore=shutil.ignore_patterns('authoring','__pycache__','*.blend','*.blend1'))
if (source/'.godot/imported').exists():shutil.copytree(source/'.godot/imported',dest/'.godot/imported')
project=(R/'project.godot').read_text().replace('config/name="Predator Isle — Item Studio"','config/name="Predator Isle Item Studio — Final UI Checkpoint"')
(dest/'project.godot').write_text(project)
result=subprocess.run(['godot','--headless','--editor','--path',str(dest),'--import','--quit'],stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True)
print(result.stdout,flush=True)
if result.returncode or any(x in result.stdout for x in ['SCRIPT ERROR:','Parse Error:','ERROR:']):raise SystemExit(result.returncode or 2)
manifest={}
for folder in ['scripts','definitions','scenes','assets']:
 for f in (dest/folder).rglob('*'):
  if f.is_file():manifest[str(f.relative_to(dest))]=sha(f)
manifest['project.godot']=sha(dest/'project.godot')
(dest/'snapshot_manifest.json').write_text(json.dumps(manifest,indent=2,sort_keys=True))
report={'project':str(dest/'project.godot'),'from_production':a.from_production,'base_identity_sha256':base_identity,'manifest_sha256':sha(dest/'snapshot_manifest.json'),'main_scene':'res://scenes/Main.tscn','notes':'Exact current UI/runtime copy, serial imported. Native interactive acceptance remains separate.'}
(R/'reports/revision/ui_review_snapshot.json').write_text(json.dumps(report,indent=2)+'\n');print(json.dumps(report))
