#!/usr/bin/env python3
"""Prepare exact34 candidate promotion plan; apply only with a matching explicit review gate.
Never updates the original separate firearm Library pack or another project.
"""
from pathlib import Path
import json,hashlib,argparse,shutil,datetime
R=Path(__file__).resolve().parents[1]
def sha(p):
 h=hashlib.sha256()
 with p.open('rb') as f:
  for block in iter(lambda:f.read(1048576),b''):h.update(block)
 return h.hexdigest()
def main():
 p=argparse.ArgumentParser();p.add_argument('--gate',type=Path);p.add_argument('--apply',action='store_true');a=p.parse_args()
 records=[]
 sources=[('assets/manufactured/authoring/qa/longgun_current_candidate_handoff.json','longgun'),('reports/revision/handmade_candidate_evidence.json','handmade'),('reports/revision/compact_current_candidate_handoff.json','compact')]
 for receipt,kind in sources:
  for row in json.loads((R/receipt).read_text())['assets']:
   g=row.get('glb',{})
   path=row.get('candidate_glb',g.get('path',''));digest=row.get('glb_sha256',g.get('sha256',''))
   path=str(Path(path).resolve().relative_to(R)) if Path(path).is_absolute() else path
   records.append(dict(id=row['id'],source=path,sha256=digest,target='assets/manufactured/'+row['id']+'.glb',receipt=receipt))
 for x in json.loads((R/'reports/revision/primary10_frozen_asset_handoff.json').read_text())['assets']:
  g=x['files']['glb'];records.append(dict(id=x['asset'],source=str(Path(g['path']).resolve().relative_to(R)),sha256=g['sha256'],target='assets/manufactured/'+x['asset']+'.glb',receipt='reports/revision/primary10_frozen_asset_handoff.json'))
 override_path='assets/manufactured/authoring/qa/sling_support_candidate_handoff.json'
 overrides={x['id']:x for x in json.loads((R/override_path).read_text())['assets']}
 for row in records:
  if row['id'] in overrides:
   x=overrides[row['id']];row.update(source=x['candidate_glb'],sha256=x['glb_sha256'],receipt=override_path)
 if len(records)!=34 or len({r['id'] for r in records})!=34:raise SystemExit('Expected exactly34 unique candidates')
 for row in records:
  source=(R/row['source']).resolve();target=(R/row['target']).resolve()
  if not source.is_relative_to(R/'assets/manufactured/authoring/output/glb') or target.parent!=R/'assets/manufactured':raise SystemExit('Invalid source/target')
  if sha(source)!=row['sha256']:raise SystemExit('Candidate changed: '+row['id'])
  row['baseline_sha256']=sha(target)
 plan={'scope':'Item Studio copies only; no production promotion without matching reviewed hashes','assets':records,'approved':False}
 out=R/'reports/revision/firearm_promotion_plan.json';out.write_text(json.dumps(plan,indent=2)+'\n')
 if not a.apply:print('DRY_RUN verified34 candidates; production unchanged');return
 if not a.gate:raise SystemExit('--apply requires explicit review gate')
 gate=json.loads(a.gate.read_text());expected={r['id']:r['sha256'] for r in records}
 if gate.get('promotion_authorized') is not True or gate.get('reviewed_assets')!=expected:raise SystemExit('Review gate must authorize exact34 current hashes')
 backup=R.parent/'item_revision_checkpoints'/('prepromotion_'+datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%d_%H%M%S'));backup.mkdir(parents=True)
 for row in records:
  target=R/row['target'];shutil.copy2(target,backup/target.name)
 for row in records:
  target=R/row['target'];temp=target.with_suffix('.glb.pending');shutil.copy2(R/row['source'],temp);temp.replace(target)
  if sha(target)!=row['sha256']:raise SystemExit('Promotion verification failed: '+row['id'])
 plan.update(approved=True,backup=str(backup),gate=str(a.gate),scope='Exact reviewed candidates promoted into Item Studio runtime copies only; original separate pack unchanged')
 (R/'reports/revision/firearm_promotion_receipt.json').write_text(json.dumps(plan,indent=2)+'\n');print('PROMOTED34 exact reviewed candidates')
if __name__=='__main__':main()
