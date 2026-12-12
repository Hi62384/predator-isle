#!/usr/bin/env python3
"""Prepare targeted case/verified staging manifests; does not copy assets or launch UI."""
from pathlib import Path
import argparse,json,hashlib,shutil
R=Path(__file__).resolve().parents[1]
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def main():
 ap=argparse.ArgumentParser();ap.add_argument('--compact-manifest',type=Path,required=True);ap.add_argument('--primary-manifest',type=Path);ap.add_argument('--activate',action='store_true');a=ap.parse_args()
 original=R/'tools/family_review_cases.json';backup=R/'reports/revision/family_review_cases_full63.json'
 if not backup.exists():shutil.copy2(original,backup)
 old=json.loads(backup.read_text());pages=[]
 def page(title,ids,profiles,**kw):pages.append(dict(title=title,ids=ids,profiles=profiles,**kw))
 page('Corrected compound riser — smooth arches / intentional hard faces',['compound_bow']*2,['hunting','compact'],focus='center')
 page('Repeating crossbows — nonfunctional exterior feed modules',['traditional_crossbow','compound_crossbow'],['repeating','repeating'])
 page('Rounded sewn envelope / photographic short-pile fleece',['bedroll']*2,['sleeping_bag','fur_bedroll'])
 page('Raft cut ends and hollow bamboo — current materials',['raft_watercraft']*2,['log_raft','bamboo_raft'])
 page('Thin textile torch bindings — unlit closeups',['torch']*2,['small','wall'],focus='head')
 page('Fishing grip and reel — connected exterior closeups',['fishing_rod']*2,['primitive','manufactured'],focus='grip')
 page('Corrected defensive optics / instrument readout',['powered_light','electronic_crystal_device'],['defensive','mineral_scanner'])
 page('Crystal identity / headlamp strap',['electronic_crystal_device','powered_light'],['portable_research','headlamp'])
 page('Genuine hybrid station components — sewing / armor',['crafting_station']*2,['sewing','armor'])
 page('Genuine hybrid station components — forge / anvil',['crafting_station']*2,['forge','anvil'])
 page('Hybrid processing / aligned construction grain',['crafting_station','building_module'],['processing','platform'])
 records=[]
 def add(ident,path,digest,receipt):
  p=R/path
  if not p.is_file() or sha(p)!=digest:raise SystemExit('Stale/missing frozen candidate: '+ident)
  target='assets/manufactured/'+ident+'.glb'
  if not (R/target).is_file():raise SystemExit('Unknown runtime target: '+target)
  records.append(dict(id=ident,source=path,sha256=digest,target=target,receipt=receipt))
 long='assets/manufactured/authoring/qa/longgun_current_candidate_handoff.json'
 for row in json.loads((R/long).read_text())['assets']:add(row['id'],row['candidate_glb'],row['glb_sha256'],long)
 hand='reports/revision/handmade_candidate_evidence.json'
 for row in json.loads((R/hand).read_text())['assets']:add(row['id'],row['glb']['path'],row['glb']['sha256'],hand)
 for manifest in [a.compact_manifest,a.primary_manifest]:
  if manifest is None:continue
  data=json.loads(manifest.read_text());rows=data.get('assets',data) if isinstance(data,dict) else data
  for row in rows:
   glb=row.get('glb',{});add(row['id'],row.get('candidate_glb',glb.get('path','')),row.get('glb_sha256',glb.get('sha256','')),str(manifest.resolve().relative_to(R)))
 if len(records) not in [24,34] or len({x['id'] for x in records})!=len(records):raise SystemExit('Expected24 or34 unique frozen candidates')
 by_filename={Path(x.get('asset_path','')).stem:x['id'] for x in json.loads((R/'definitions/blueprints.json').read_text()) if x.get('asset_path')}
 order=['PipePistol','ScrapRevolver','SingleShotSurvivalRifle','ScrapShotgun','Musket','Blunderbuss','Glock17','Glock19','M1911','BerettaM9','DesertEagle','FNFiveSeven','SmithWesson686','ColtPython','RugerSuperRedhawk','SnubNoseRevolver','DoubleBarrelShotgun','Remington870','Mossberg500','BenelliM4','BoltActionHuntingRifle','LeeEnfield','WinchesterLeverActionRifle','SingleShotBreakActionRifle','MP5','Uzi','MAC10','AKM','M16A4','FAL','G36','M14Rifle','DragunovSVD','AWMSniperRifle']
 available={x['id'] for x in records};ordered=[x for x in order if x in available]+sorted(available-set(order))
 for i in range(0,len(ordered),2):
  names=ordered[i:i+2];page('STAGED candidates — '+' / '.join(names),[by_filename[x] for x in names],['default']*len(names),labels=names)
 output=R/'reports/revision/targeted_review_cases.json';output.write_text(json.dumps(pages,indent=2)+'\n')
 plan={'scope':'Immutable review copy only; production assets untouched; no art approval implied','assets':records,'excluded_primary_pending':not bool(a.primary_manifest),'cases_sha256':sha(output)}
 (R/'reports/revision/targeted_candidate_staging.json').write_text(json.dumps(plan,indent=2)+'\n')
 if a.activate:shutil.copy2(output,original)
 print(json.dumps({'pages':len(pages),'candidates':len(records),'activated':a.activate}))
if __name__=='__main__':main()
