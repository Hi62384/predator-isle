#!/usr/bin/env python3
"""Bounded component compatibility and blueprint-specific construction controls."""
from pathlib import Path
import json
ROOT=Path(__file__).resolve().parents[1]
def apply(rows):
 core=ROOT/"definitions/core_catalog.json"
 keep=set(json.loads(core.read_text())["retained"]) if core.exists() else None
 rows=[b for b in rows if (b["id"] in keep if keep else b["id"] not in ["hatchet","mining_hammer","sawed_off_double_barrel"])]
 for b in rows:
  mid=b['id'];m=b.get('materials',{})
  if mid=='hammer_weapon':b['name']='Hammer';b['category']='Harvesting & utility'
  b['visual_review']='revision_pending'
  b['seed_behavior']='finish' if b.get('method')=='premade' or b.get('family')=='handmade_firearm' else 'shape'
  b['visual_review_scope']='Revised appearance requires current multi-angle review; old technical availability is not quality approval.'
  for key,values in m.items():
   extra=[]
   if key=='handle' and 'hardwood' in values:extra=['polymer','composite','rubberized_composite','aluminum','stainless_steel']
   elif key=='head' and 'steel' in values:extra=['stainless_steel']+(['granite','basalt','chert'] if 'stone' in values else [])
   elif key=='fittings':
    if 'woven_rope' in values:extra+=['plant_fiber']
    if 'leather' in values:extra+=['hide','heavy_fabric']
    if 'steel' in values:extra+=['stainless_steel','bronze']
   elif key in ['fabric','straps','padding'] and 'heavy_fabric' in values:extra=['cotton','wool','leather']
   elif key=='body' and 'hardwood' in values and b.get('family')=='staff':extra=['composite','aluminum','stainless_steel']
   elif key=='body' and b.get('family') in ['storage','vessel']:
    if 'heavy_fabric' in values:extra=['cotton','leather','hide']
    elif 'steel' in values:extra=['stainless_steel','aluminum','copper','bronze']
   elif key=='finish' and 'steel' in values:extra=['titanium_alloy','aluminum']
   for v in extra:
    if v not in values:values.append(v)
  if mid in ['hand_saw'] and 'handle' in m:m['handle']=[x for x in m['handle'] if x not in ['bamboo','bone','horn']]
  if mid in ['scythe','shovel','hoe','pickaxe','staff','oar','paddle'] and 'handle' in m:m['handle']=[x for x in m['handle'] if x not in ['bone','horn']]
  if mid=='improvised_melee_weapon':m['body']=['hardwood','softwood','steel','iron','aluminum']
  removed={'arrows':{'grip_wrap','lanyard'},'crossbow_bolts':{'grip_wrap','lanyard'}}.get(mid,set())
  if mid in ['small_pouch','medical_pouch','bait_container','first_aid_kit','tool_belt']:removed.add('bedroll_straps')
  b['attachments']=[a for a in b['attachments'] if a['id'] not in removed]
  if any(a['id']=='grip_wrap' for a in b['attachments']):m['wrap']=['woven_rope','leather','rubber','heavy_fabric','hide','plant_fiber']
  if mid in ['hammer_weapon','mining_hammer','sickle']:b['parameters']=[p for p in b['parameters'] if p['id']!='curvature']
  if mid in ['axe','hatchet','club','improvised_melee_weapon','pickaxe','shovel','hoe','chisel','staff','spear','fishing_spear','throwing_spear','oar','paddle']:
   for p in b['parameters']:
    if p['id']=='curvature':p.update(min=-.025,max=.035,default=min(.035,max(-.025,p['default'])))
  limits={'knife':(.08,.35),'machete':(.25,.75),'axe':(.45,1.05),'hatchet':(.25,.65),'club':(.35,1.15),'improvised_melee_weapon':(.35,1.1)}
  if mid in limits:
   for p in b['parameters']:
    if p['id']=='length':p.update(min=limits[mid][0],max=limits[mid][1])
  unique={
   'axe':[('beard_depth','Beard depth',.65,1.35,1,.05),('edge_sweep','Cutting-edge sweep',0,1.6,1,.1)],
   'hatchet':[('poll_length','Poll proportion',.7,1.3,1,.05),('edge_sweep','Cutting-edge sweep',0,1.6,1,.1)],
   'club':[('crown_width','Striking crown width',.8,1.3,1,.05),('crown_position','Crown position',.72,.90,.83,.01),('grip_length','Grip proportion',.20,.38,.28,.01)],
   'improvised_melee_weapon':[('salvage_width','Salvaged body width',.7,1.4,1,.05),('grip_length','Grip proportion',.20,.38,.28,.01)]
  }.get(mid,[])
  existing={p['id']:p for p in b['parameters']}
  for key,label,lo,hi,default,step in unique:existing[key]={'id':key,'label':label,'min':lo,'max':hi,'default':default,'step':step}
  if mid=='chisel':existing.pop('width',None)
  if mid in ['knife','machete'] and 'curvature' in existing:
   lo,hi=(-.015,.025) if mid=='knife' else (-.025,.06)
   existing['curvature'].update(min=lo,max=hi,default=min(hi,max(lo,existing['curvature']['default'])))
  parameter_file=ROOT/'definitions/component_parameters_v2.json'
  if parameter_file.exists():
   for spec in json.loads(parameter_file.read_text()).get(mid,[]):existing[spec['id']]=spec
  if mid=='sickle':existing['length'].update(min=.12,max=.22,default=.15)
  if mid=='chisel':existing['length'].update(min=.065,max=.18,default=.11)
  if mid in ['knife','machete']:
   for key,value in zip(['length','width','curvature'],[.16,.032,.005] if mid=='knife' else [.42,.06,.015]):existing[key]['default']=value
  if mid=='hammer_weapon':
   for key,lo,hi,default in [('length',.25,.5,.34),('thickness',.022,.04,.028),('head_size',.09,.20,.13)]:existing[key].update(min=lo,max=hi,default=default)
  if mid=='bow':m['grip']=['leather','rubber','heavy_fabric','hide']
  if mid=='crossbow':m.update(body=['hardwood','composite','polymer'],limbs=['hardwood','composite','steel'],grip=['leather','rubber','heavy_fabric'],fittings=['steel','bronze','stainless_steel'],string=['woven_rope','plant_fiber'])
  if b.get('family')=='armor':
   m['trim']=['rubber','heavy_fabric'] if mid in ['armor_chemical','armor_diving','armor_alien_contamination'] else ['leather','heavy_fabric','rubber']
   b['seed_behavior']='finish_fold'
   b['component_labels']={'trim':'Flexible trim','underlayer':'Collar / underlayer fabric'}
  if mid=='storage_case':m.update(body=['polymer','hardwood','steel','aluminum','composite'],handle=['steel','aluminum','polymer'])
  if mid=='harvesting_basket':m.update(body=['plant_fiber','bamboo','woven_rope'],handle=['hardwood','bamboo'],fittings=['plant_fiber','woven_rope','leather'])
  if mid=='ore_collection_container':m.update(body=['hardwood','steel','iron','stainless_steel'],handle=['hardwood','steel','iron'],fittings=['steel','iron'])
  if mid in ['harvesting_basket','ore_collection_container']:
   dims=(.24,.42,.30) if mid=='harvesting_basket' else (.34,.38,.29)
   for key,val in zip(['length','width','depth'],dims):existing[key]['default']=val
  b['parameters']=list(existing.values())
 return rows
if __name__=='__main__':
 p=ROOT/'definitions/blueprints.json';rows=apply(json.loads(p.read_text()));p.write_text(json.dumps(rows,indent=2)+'\n');print('Applied component revision',len(rows))
