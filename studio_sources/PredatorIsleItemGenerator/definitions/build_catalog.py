from pathlib import Path
import re,json
ROOT=Path(__file__).resolve().parents[1]
def slug(s):return re.sub('_+','_',re.sub('[^a-z0-9]+','_',s.lower())).strip('_')
def p(i,label,a,b,d,step=.01):return dict(id=i,label=label,min=a,max=b,default=d,step=step)
def att(i,label,default=False,category='strap'):return dict(id=i,label=label,default=default,category=category,max_size=.5,max_weight=2.0)
wood=['hardwood','softwood','bamboo','bone','horn','steel'];metal=['steel','iron','bronze','copper','titanium_alloy'];edge=['steel','iron','bronze','stone','flint','obsidian'];fabric=['heavy_fabric','cotton','leather','hide','wool','fungal_fiber']; mats={'body':['hardwood','steel'],'handle':wood,'head':edge,'fittings':['steel','bronze','woven_rope'],'fabric':fabric}
rows=[]
def add(name,cat,family='unassigned',method='procedural',id=None,params=None,materials=None,components=None,attachments=None,dimensions=None):
 id=id or slug(name)
 if any(x['id']==id for x in rows):
  old=next(x for x in rows if x['id']==id);old.setdefault('also_categories',[]).append(cat);return old
 bp=dict(id=id,name=name,category=cat,method=method,family=family,asset_path='',required_components=components or ['body'],optional_components=[],materials=materials or {'body':['hardwood','steel']},parameters=params or [],attachments=attachments or [],dimensions=dimensions or [.3,.5,.15],availability='not_implemented',description='Blueprint definition registered; geometry availability is validated at runtime.',crafting_capabilities=['assembly'],allowed_resource_quantities={'minimum':1,'maximum':100},supported_animations=[],stat_profile=family,structural_constraints=['Connected components','Compatible materials only','Positive dimensions'],export={'format_version':1,'glb':True,'units':'metres'})
 rows.append(bp);return bp
bladeparams=[p('length','Blade length',.08,1.1,.22),p('width','Blade width',.02,.16,.045,.005),p('thickness','Blade thickness',.002,.015,.005,.001),p('curvature','Blade curve',0,.35,.05)]
haftparams=[p('length','Handle length',.25,1.5,.72),p('width','Handle width',.018,.065,.035,.001),p('head_size','Head size',.08,.38,.20),p('curvature','Handle curve',-.12,.12,.035,.005)]
for name,family in [('Knife','blade'),('Dagger','blade'),('Machete','blade'),('Sword','blade'),('Axe','axe'),('Hatchet','axe'),('Club','staff'),('Mace','hammer'),('Hammer weapon','hammer'),('Spear','spear'),('Staff','staff'),('Improvised melee weapon','staff')]:
 b=add(name,'Melee weapons',family,params=bladeparams if family=='blade' else haftparams,materials={'handle':wood,'head':edge,'fittings':['steel','bronze','woven_rope']},components=['handle','head','connection'] if family!='staff' else ['body'],attachments=[att('grip_wrap','Grip wrap',True,'grip'),att('lanyard','Carrying loop'),att('sheath','Protective sheath',False,'container')]);b['availability']='available';b['crafting_capabilities']=['shaping','binding','assembly']
 for z in b['parameters']:pass
 # Deep-copy template data before subtype defaults.
 b['parameters']=json.loads(json.dumps(b['parameters']))
 defaults={'knife':{'length':.22},'dagger':{'length':.28,'width':.035},'machete':{'length':.48,'width':.065},'sword':{'length':.82,'width':.055},'hatchet':{'length':.38,'head_size':.15},'spear':{'length':1.5,'head_size':.22},'staff':{'length':1.5},'club':{'length':.7,'width':.05},'mace':{'length':.65,'head_size':.12},'hammer_weapon':{'length':.7,'head_size':.15}}
 for q in b['parameters']:q['default']=defaults.get(b['id'],{}).get(q['id'],q['default']);q['max']=max(q['max'],q['default'])
for name,family in [('Pickaxe','pickaxe'),('Mining hammer','hammer'),('Shovel','shovel'),('Hoe','shovel'),('Sickle','sickle'),('Scythe','sickle'),('Hand saw','blade'),('Chisel','blade'),('Woodworking plane','plane'),('Wrench','wrench'),('Pliers','pliers'),('Portable drill','device'),('Multi-tool','device'),('Harvesting basket','storage'),('Ore collection container','storage'),('Excavation brush','brush')]:
 b=add(name,'Harvesting & utility',family,'premade' if family in ['device','wrench','pliers','plane'] else 'procedural',params=haftparams,materials={'handle':wood,'head':metal,'fittings':['steel','bronze','woven_rope']},components=['handle','head','connection'],attachments=[att('grip_wrap','Grip wrap',True,'grip'),att('lanyard','Carrying loop')]);b['availability']='missing_asset' if b['method']=='premade' else 'not_implemented'
handmade_assets={'pipe_pistol':'PipePistol','scrap_revolver':'ScrapRevolver','single_shot_survival_rifle':'SingleShotSurvivalRifle','scrap_shotgun':'ScrapShotgun','musket':'Musket','blunderbuss':'Blunderbuss'}
for name in ['Pipe Pistol','Scrap Revolver','Single-Shot Survival Rifle','Scrap Shotgun','Musket','Blunderbuss']:
 b=add(name,'Handmade firearms','handmade_firearm','hybrid',params=[p('exterior_length','Exterior housing length',.85,1.15,1,.01),p('grip_size','Grip size',.9,1.15,1,.01),p('stock_drop','Stock shape',-.015,.015,0,.001),p('housing_width','Housing width',.95,1.08,1,.01)],materials={'body':['steel','iron','bronze'],'furniture':['hardwood','softwood','polymer'],'wrap':['leather','woven_rope','heavy_fabric']},components=['body','furniture','trigger'],attachments=[att('grip_wrap','Grip wrapping',False,'grip'),att('carrying_sling','Carrying sling')]);b['asset_path']='res://assets/manufactured/'+handmade_assets[b['id']]+'.glb';b['availability']='available';b['description']='Fictional visual exterior customization only. Gameplay balance curves, not real-world construction or ballistics.';b['supported_animations']=['trigger','hammer','reload_visual'];b['parameters']=[q for q in b['parameters'] if q['id']!='stock_drop' or b['id'] not in ['pipe_pistol','scrap_revolver']]
firearms=[('Glock 17','Glock17'),('Glock 19','Glock19'),('M1911','M1911'),('Beretta M9','BerettaM9'),('Desert Eagle','DesertEagle'),('FN Five-seveN','FNFiveSeven'),('Smith & Wesson Model 686','SmithWesson686'),('Colt Python','ColtPython'),('Ruger Super Redhawk','RugerSuperRedhawk'),('Snub-Nose Revolver','SnubNoseRevolver'),('Double-Barrel Shotgun','DoubleBarrelShotgun'),('Sawed-Off Double Barrel','SawedOffDoubleBarrel'),('Remington 870','Remington870'),('Mossberg 500','Mossberg500'),('Benelli M4','BenelliM4'),('Bolt-Action Hunting Rifle','BoltActionHuntingRifle'),('Lee-Enfield','LeeEnfield'),('Winchester Lever-Action Rifle','WinchesterLeverActionRifle'),('Single-Shot Break-Action Rifle','SingleShotBreakActionRifle'),('M14','M14Rifle'),('Dragunov SVD','DragunovSVD'),('AWM Sniper Rifle','AWMSniperRifle'),('MP5','MP5'),('Uzi','Uzi'),('MAC-10','MAC10'),('AKM','AKM'),('M16A4','M16A4'),('FAL','FAL'),('G36','G36')]
for name,asset in firearms:
 b=add(name,'Manufactured firearms','manufactured_firearm','premade',materials={'finish':['steel','iron','stainless_steel']},components=['body'],dimensions=[.06,.25,.9]);b.update(asset_path=f'res://assets/manufactured/{asset}.glb',availability='missing_asset',description='Fixed complete premade visual game prop with separate moving parts; no unrestricted modular construction.',supported_animations=['separate_moving_parts'])
armor=[('Cloth / fiber armor','cloth','cotton',.006),('Padded armor','padded','heavy_fabric',.018),('Leather armor','leather','leather',.008),('Bone / chitin armor','bone_chitin','chitin',.009),('Metal-plated armor','metal_plated','steel',.004),('Lightweight manufactured armor','light_manufactured','composite',.012),('Heavy manufactured armor','heavy_manufactured','composite',.018),('Cold-weather protective set','cold_weather','wool',.025),('Chemical / contamination protective set','chemical','rubber',.005),('Radiation protection set','radiation','heavy_fabric',.012),('Cave exploration set','cave','heavy_fabric',.009),('Diving set','diving','rubber',.006),('Crystal-field protection set','crystal_field','composite',.012),('Alien contamination protection set','alien_contamination','rubber',.006)]
for name,id,shell,thick in armor:
 bp=add(name,'Armor sets','armor','hybrid',id='armor_'+id,params=[p('body_height','Body height',1.55,2.05,1.78),p('body_width','Body width',.85,1.2,1),p('coverage','Coverage',.7,1,.95),p('thickness','Layer thickness',.003,.04,thick,.001)],materials={'underlayer':['cotton','heavy_fabric','wool'],'shell':list(dict.fromkeys([shell]+(['bone','chitin'] if id=='bone_chitin' else [shell]))),'trim':['leather','polymer','rubber']},components=['torso','arms','legs','hands','feet','head'],attachments=[att('belt_pouches','Matching belt pouches',False,'belt')],dimensions=[.7,1.78,.4]);bp['availability']='available';bp['description']='Complete coordinated wearable set: front/back/sides, limbs, hand/foot and head protection. Fits a shared humanoid reference.';bp['crafting_capabilities']=['tailoring','assembly']
 if id=='radiation':bp['description']+=' Exposure-specific game profile only; not universal radiation immunity.'
 if id=='crystal_field':bp['description']+=' Crystal effects are configurable and unspecified by default.'
for name in ['Buckler','Round shield','Rectangular shield','Heavy protective shield']:
 b=add(name,'Shields','shield',params=[p('length','Height',.25,1.2,.65),p('width','Width',.25,.9,.55),p('thickness','Thickness',.012,.06,.025,.001),p('curvature','Curvature',0,.18,.045)],materials={'body':['hardwood','steel','bronze','chitin'],'handle':['leather','hardwood'],'fittings':['steel','bronze']},components=['body','handle','retention'],attachments=[att('reinforcement','Rim reinforcement',True,'structural'),att('carrying_strap','Carrying strap')]);b['availability']='available'
for name in ['Small pouch','Tool belt','Satchel','Small backpack','Expedition backpack','Heavy cargo pack','Medical bag','Quiver','Weapon sheath','Holster','Waterskin','Canteen','Water carrier','Storage case','Resource basket','Ore container']:
 fam='vessel' if name in ['Waterskin','Canteen','Water carrier'] else 'storage';b=add(name,'Storage equipment',fam,'hybrid',params=[p('length','Height',.15,.85,.45),p('width','Width',.1,.6,.30),p('thickness','Depth',.06,.35,.18),p('capacity','Capacity class',.5,1.8,1,.1)],materials={'body':['heavy_fabric','leather','hide'],'fabric':fabric,'fittings':['steel','bronze'],'handle':['leather','woven_rope']},components=['body','straps','closure'],attachments=[att('extra_pouch','Additional pouch',False,'container'),att('bedroll_straps','Bedroll straps'),att('reinforcement','Frame reinforcement',False,'structural')]);b['availability']='not_implemented'
# Remaining explicit brief lists, routed to shared families where appropriate. No generic fake geometry.
sections={12:('Survival equipment',''),13:('Medical equipment','premade'),14:('Hunting, fishing & trapping',''),15:('Exploration & transportation',''),16:('Electronics & lighting','premade'),17:('Crystal technology','premade'),18:('Building components',''),19:('Crafting stations','hybrid'),20:('Consumables & ammunition','premade')}
text=(ROOT/'BRIEF.md').read_text()
family_map={
 'torch':'torch','cooking_pot':'vessel','frying_pan':'vessel','kettle':'vessel','cooking_stand':'rack','drying_rack':'rack','sleeping_mat':'bedroll','bedroll':'bedroll','tent':'shelter','tarp_shelter':'shelter','hammock':'shelter','water_collector':'vessel','waterskin':'vessel','canteen':'vessel','food_container':'storage','preservation_container':'storage',
 'bow':'bow','crossbow':'bow','slingshot':'bow','hand_sling':'rope','throwing_spear':'spear','fishing_rod':'staff','fishing_net':'rope','fishing_spear':'spear','harpoon':'spear','fish_trap':'storage','hunting_net':'rope','small_animal_cage_trap':'rack','snare':'rope','bait_container':'storage','tripwire_alarm':'device','defensive_barrier_trap':'building',
 'rope':'rope','rope_ladder':'ladder','portable_ladder':'ladder','cave_marker':'torch','raft':'boat','canoe':'boat','rowboat':'boat','small_sailboat':'boat','oar':'staff','paddle':'staff','handcart':'building','sled':'building','snowshoes':'building','portable_stretcher':'shelter','cable_assembly':'rope',
 'basic_workbench':'workbench','woodworking_bench':'workbench','stoneworking_station':'workbench','metalworking_bench':'workbench','sewing_station':'workbench','leatherworking_station':'workbench','armor_assembly_bench':'workbench','food_preservation_station':'rack','salvage_station':'workbench'}
for part,(cat,method) in sections.items():
 chunk=text.split(f'# PART {part} —',1)[1].split('# PART ',1)[0]
 if part==18:segment=chunk.split('Include:',1)[1].split('Use structural',1)[0]
 else:
  marker='Implement:' if 'Implement:' in chunk else 'Include:' if 'Include:' in chunk else 'Implement standardized definitions for:'
  segment=chunk.split(marker,1)[1]
  lines=[]
  for line in segment.splitlines():
   if line.startswith('- '):lines.append(line[2:])
   elif lines and line.strip():break
  segment='\n'.join('- '+x for x in lines)
 names=re.findall(r'^- (.+)$',segment,re.M)
 for name in names:
  id=slug(name);family=family_map.get(id,'building' if part==18 else 'device' if part in [13,16] else 'crystal_equipment' if part==17 else 'consumable' if part==20 else 'station' if part==19 else 'unassigned')
  mode=method or ('procedural' if family in ['torch','vessel','rack','bedroll','rope','ladder','staff','spear','building'] else 'hybrid' if family in ['storage','shelter','bow','boat','workbench'] else 'premade')
  bp=add(name,cat,family,mode,params=[p('length','Length',.2,3,1),p('width','Width',.1,2,.5),p('thickness','Depth / thickness',.02,.8,.1)] if mode!='premade' else [],materials={'body':['hardwood','steel','leather'],'fabric':fabric,'fittings':['steel','woven_rope']},components=['body','connections'] if mode!='premade' else ['body'],attachments=[])
  if mode=='premade':bp['asset_path']='res://assets/manufactured/'+id+'.glb';bp['availability']='missing_asset'
  if part==20:bp.update(stackable=True,max_stack=20,quantity=1)
  if part==19:bp['crafting_capabilities']=[id.replace('_station','').replace('_bench',''),'assembly']
# Exact controls consumed by implemented shared generators; do not expose inert sliders.
for b in rows:
 id=b['id'];f=b['family']
 if f in ['axe','hammer','pickaxe','shovel','sickle'] or id=='excavation_brush':
  b['parameters']=[p('length','Handle length',.25,1.6,.38 if id=='hatchet' else .72 if id in ['axe','hammer_weapon','mace'] else 1.05),p('thickness','Handle diameter',.018,.055,.031,.001),p('head_size','Working head size',.08,.42,.15 if id=='hatchet' else .22),p('curvature','Handle curve',-.08,.08,.025,.005)]
  b['attachments']=[att('grip_wrap','Grip wrap',False,'grip'),att('lanyard','Carrying loop')]
  b['materials']={'handle':wood,'head':['steel','iron','bronze','stone','flint','obsidian'] if f=='axe' else ['steel','iron','bronze','titanium_alloy'],'fittings':['woven_rope','leather','steel']}
  if id=='excavation_brush':b['materials']['head']=['plant_fiber','fungal_fiber'];b['parameters'][0]['default']=.25;b['parameters'][2]['default']=.08
 if f=='blade':
  b['parameters']=[q for q in b['parameters'] if q['id']!='curvature']
  if id in ['chisel','hand_saw']:b['parameters']=[p('length','Working blade length',.08,.65,.18 if id=='chisel' else .4),p('width','Working blade width',.018,.14,.03 if id=='chisel' else .1),p('thickness','Blade thickness',.002,.012,.005,.001)]
  b['attachments']=[att('grip_wrap','Grip wrap',False,'grip'),att('lanyard','Carrying loop')]
 if f in ['staff','spear','torch'] or id in ['arrows','crossbow_bolts','cave_marker']:
  b['parameters']=[p('length','Shaft length',.3,2.2,1.65 if id in ['spear','staff','fishing_spear','harpoon','oar','paddle'] else .65),p('thickness','Shaft diameter',.018,.05,.028,.001),p('curvature','Shaft curve',-.08,.08,.012,.002)]
  b['materials']={'handle':wood,'head':['steel','bone','flint','obsidian'],'fittings':['woven_rope','leather'],'fabric':['heavy_fabric','plant_fiber']}
  b['attachments']=[att('grip_wrap','Grip wrap',False,'grip'),att('lanyard','Carrying loop')]
  if id in ['oar','paddle']:b['parameters'].append(p('width','Blade width',.12,.28,.19));b['materials']['head']=['hardwood','softwood','bamboo']
  if id in ['club','improvised_melee_weapon']:b['materials']['body']=wood
  if id in ['arrows','crossbow_bolts']:b['method']='procedural';b['asset_path']='';b['parameters']=[q for q in b['parameters'] if q['id']!='thickness'];b['parameters'][0]['default']=.65 if id=='arrows' else .4
 if f=='shield':
  b['parameters']=[q for q in b['parameters'] if q['id']!='curvature'];b['attachments']=[];b['materials']={'body':['hardwood','steel','bronze','chitin'],'head':['steel','bronze'],'fittings':['leather','woven_rope']}
  if id=='buckler':
   for q in b['parameters']:
    if q['id'] in ['length','width']:q['default']=.30
 if f=='vessel' or id in ['food_container','preservation_container']:
  b['parameters']=[p('length','Body height',.08,.45,.19),p('width','Body width',.1,.45,.25),p('thickness','Wall thickness',.002,.012,.004,.001)]
  b['materials']={'body':['steel','iron','copper','ceramic'],'fittings':['steel','bronze','polymer'],'handle':['hardwood','leather']};b['attachments']=[]
  if id in ['canteen','water_carrier']:b['parameters']=[q for q in b['parameters'] if q['id']!='thickness'];b['parameters'][0]['default']=.25;b['materials']['body']=['stainless_steel','aluminum','polymer'];b['method']='procedural'
  if id=='frying_pan':b['parameters']=[q for q in b['parameters'] if q['id']!='length']
 if f in ['building','workbench']:
  b['parameters']=[p('length','Height',.25,3,.88 if f=='workbench' else 1.4),p('width','Width',.25,3,1.2),p('depth','Depth',.2,2,.65)];b['materials']={'body':['hardwood','softwood','steel'],'fittings':['steel','bronze']}
  if id in ['floor','foundation','roof','bridge_module','dock_module','crop_bed']:b['parameters']=[q for q in b['parameters'] if q['id']!='length']
  if id in ['post','pillar']:b['parameters']=[q for q in b['parameters'] if q['id']!='depth']
 if f in ['rack','ladder']:
  b['parameters']=[p('length','Height',.5,2.5,1.6),p('width','Width',.25,1.2,.5)];b['materials']={'body':['woven_rope'] if id=='rope_ladder' else ['hardwood','bamboo','steel']}
 if id=='rope':b['parameters']=[p('thickness','Rope diameter',.006,.025,.012,.001)];b['materials']={'body':['woven_rope','plant_fiber','fungal_fiber']}
 if id=='sling_projectiles':b['parameters']=[];b['method']='procedural';b['asset_path']='';b['materials']={'body':['stone','flint','basalt']}

# Parameters for shared assembled soft goods and transport. Every exposed control
# has a geometric consumer; specialized fixed-size props intentionally have none.
hybrid_text=(ROOT/'scripts/equipment/HybridEquipment.gd').read_text() if (ROOT/'scripts/equipment/HybridEquipment.gd').exists() else ''
hybrid_ids=json.loads(re.search(r'const SUPPORTED=(\[.*?\])',hybrid_text).group(1)) if hybrid_text else []
for b in rows:
 id=b['id']
 if id in hybrid_ids:
  b['method']='hybrid';b['asset_path']='';b['availability']='available'
  b['materials']={'body':['heavy_fabric','leather','hide'],'fittings':['leather','woven_rope','polymer'],'fabric':['heavy_fabric','cotton'],'handle':['hardwood','bamboo']}
  b['attachments']=[]
  if id in ['small_pouch','tool_belt','satchel','small_backpack','expedition_backpack','heavy_cargo_pack','medical_bag','quiver','weapon_sheath','waterskin','storage_case','resource_basket','ore_container','harvesting_basket','ore_collection_container','medical_pouch','first_aid_kit','bait_container']:
   b['parameters']=[p('length','Body height',.15,.8,.48),p('width','Body width',.1,.65,.34),p('depth','Body depth',.05,.32,.18)]
   b['attachments']=[att('extra_pouch','Additional pouch',False,'container'),att('bedroll_straps','Attached bedroll',False,'strap')]
   if id in ['small_pouch','medical_pouch','bait_container']:
    for q,high,default in zip(b['parameters'],[.24,.2,.1],[.2,.17,.08]):q['max']=high;q['default']=default
   if id in ['quiver','weapon_sheath']:
    for q,low,high,default in zip(b['parameters'],[.34,.07,.035],[.8,.12,.075],[.52,.1,.065]):q.update(min=low,max=high,default=default)
   if id in ['resource_basket','harvesting_basket','ore_collection_container','ore_container']:b['materials']['body']=['plant_fiber','woven_rope','bamboo']
   if id=='waterskin':b['materials']['body']=['leather','hide']
  elif id in ['tent','tarp_shelter','hammock','bedroll','sleeping_mat','portable_stretcher']:
   b['parameters']=[p('length','Length',1.5,3,2.0),p('width','Width',.7,2,1.2)]
   if id in ['tent','tarp_shelter']:b['parameters'].append(p('height','Ridge height',.7,1.8,1.1))
   b['materials']['body']=['heavy_fabric','cotton','hide'];b['materials']['fittings']=['woven_rope','hardwood']
  elif id in ['bow','fishing_rod']:
   b['parameters']=[p('length','Length',.8,2.2,1.5)];b['materials']['body']=['hardwood','bamboo','composite'];b['materials']['fittings']=['woven_rope','plant_fiber']
  elif id in ['raft','canoe','rowboat','small_sailboat','handcart','sled']:
   b['parameters']=[p('length','Length',1.2,4.5,2.8),p('width','Width',.6,1.8,.9)];b['materials']['body']=['hardwood','softwood'];b['materials']['fittings']=['hardwood','woven_rope']
  elif id in ['fishing_net','hunting_net','fish_trap','small_animal_cage_trap','defensive_barrier_trap']:
   b['parameters']=[p('width','Width',.3,2,.8),p('length','Height',.4,2,1.1)];b['materials']['body']=['woven_rope','plant_fiber'] if id in ['fishing_net','hunting_net'] else ['hardwood','bamboo'];b['materials']['fittings']=['woven_rope','plant_fiber']
  else:
   b['parameters']=[]
   if id in ['bandage','wound_dressing']:b['materials']['body']=['cotton','heavy_fabric'];b['materials']['fittings']=['cotton']
   if id in ['splint','snowshoes','slingshot']:b['materials']['body']=['hardwood','bamboo'];b['materials']['fittings']=['rubber'] if id=='slingshot' else ['woven_rope','leather']
   if id=='hand_sling':b['materials']['body']=['leather','hide'];b['materials']['fittings']=['woven_rope','plant_fiber']
# Geometric curvature and tip dimensions are supported now.
for b in rows:
 if b['family']=='blade':b['parameters'].append(p('curvature','Blade curvature',-.12,.18,.025,.005))
 if b['id'] in ['spear','throwing_spear','fishing_spear','harpoon']:
  b['parameters'].extend([p('head_size','Point width',.02,.065,.033,.001),p('point_length','Point length',.1,.3,.2)])

# Fixed manufactured weapons use broad illustrative game mass classes, never
# solid decorative mesh volume as if every enclosed surface were dense metal.
pistols={'glock_17','glock_19','m1911','beretta_m9','desert_eagle','fn_five_seven'}
revolvers={'smith_wesson_model_686','colt_python','ruger_super_redhawk','snub_nose_revolver'}
shotguns={'double_barrel_shotgun','sawed_off_double_barrel','remington_870','mossberg_500','benelli_m4'}
smgs={'mp5','uzi','mac_10'}
for b in rows:
 if b['family']=='manufactured_firearm':
  id=b['id'];mass=0.8 if id in pistols else 1.2 if id in revolvers else 3.4 if id in shotguns else 2.8 if id in smgs else 4.0
  if id in ['desert_eagle','ruger_super_redhawk']:mass=1.7
  if id=='snub_nose_revolver':mass=.65
  if id in ['awm_sniper_rifle','dragunov_svd']:mass=5.0
  b['stat_profile']={'family':'manufactured_firearm','nominal_game_mass_kg':mass,'mass_source':'illustrative_class_balancing','mass_note':'Broad fictional game balancing class, not exact manufacturer specifications. Cosmetic finish does not change structural mass.'}
# Persist explicit independent JSON records so downstream changes do not require source edits.
(ROOT/'definitions/blueprints.json').write_text(json.dumps(rows,indent=2))
print('blueprints',len(rows),'categories',len(set(x['category'] for x in rows)))

# Reconcile any authored equipment packs produced alongside the catalog.
import subprocess, sys
subprocess.run([sys.executable,str(ROOT/"tools/sync_asset_catalog.py")],check=True)
