"""Rebuild canonical gameplay materials. Values are relative balancing, not engineering certification."""
import json,pathlib,copy
ROOT=pathlib.Path(__file__).resolve().parents[1]
OLD=json.loads((ROOT/'tools/material_legacy_seeds.json').read_text())
POOLS={
'metals':['copper','bronze','brass','iron','steel','spring_steel','tool_steel','stainless_steel','aluminum_alloy','titanium_alloy','tungsten','tungsten_carbide','lead','gold','nickel_superalloy'],
'wood_plants':['softwood','hardwood','dense_hardwood','flexible_wood','bamboo'],
'stone':['granite','basalt','sandstone','limestone','slate','quartzite','flint','obsidian'],
'biological_solids':['bone','horn','antler','chitin','hardened_alien_tissue'],
'cordage':['primitive_plant_cord','braided_natural_rope','sinew_cord','insect_silk_rope','synthetic_rope','steel_cable','alien_fiber_cord'],
'flexible':['leather','rawhide','cloth','canvas','wool_felt','fur','waterproof_fabric','aramid_fabric','natural_rubber','synthetic_rubber','foam','alien_membrane'],
'manufactured_solids':['hard_polymer','flexible_polymer','fiberglass_composite','carbon_fiber_composite','fired_clay','structural_ceramic','protective_ceramic','glass','tempered_glass'],
'special':['plant_fiber','resin','electronics','battery_modules','crystal_red','crystal_blue','crystal_green','crystal_yellow','crystal_purple','crystal_prismatic','alien_fibers','alien_biological_materials']}
ALIASES={'wood':'hardwood','metal':'steel','fabric':'canvas','textile':'cloth','cotton_like_textile':'cloth','synthetic_composite':'fiberglass_composite','rope':'braided_natural_rope','manufactured_polymer':'hard_polymer','wool_like_insulation':'wool_felt','hide':'rawhide','woven_rope':'braided_natural_rope','cotton':'cloth','heavy_fabric':'canvas','wool':'wool_felt','rubber':'natural_rubber','polymer':'hard_polymer','composite':'fiberglass_composite','rubberized_composite':'flexible_polymer','alien_tissue':'hardened_alien_tissue','ceramic':'structural_ceramic','stone':'granite','chert':'flint','aluminum':'aluminum_alloy','nickel_alloy':'nickel_superalloy','fungal_fiber':'alien_fibers','processed_crystal':'crystal_prismatic','crystal_composite':'crystal_prismatic','quartz':'quartzite'}
# Legacy quartz is migrated only for old constructed props; gathered quartz is a resource, not a public material.
SEEDS={v:k for k,v in ALIASES.items() if k in OLD}
SEEDS.update({'fur':'wool','dense_hardwood':'hardwood','flexible_wood':'softwood','brass':'bronze','spring_steel':'steel','tool_steel':'steel','tungsten':'stainless_steel','tungsten_carbide':'stone','lead':'iron','gold':'copper','sandstone':'limestone','slate':'basalt','quartzite':'granite','antler':'bone','primitive_plant_cord':'plant_fiber','sinew_cord':'woven_rope','insect_silk_rope':'woven_rope','synthetic_rope':'woven_rope','steel_cable':'steel','alien_fiber_cord':'fungal_fiber','waterproof_fabric':'heavy_fabric','aramid_fabric':'heavy_fabric','synthetic_rubber':'rubber','foam':'rubber','alien_membrane':'alien_tissue','carbon_fiber_composite':'composite','fired_clay':'ceramic','protective_ceramic':'ceramic','tempered_glass':'glass','electronics':'polymer','battery_modules':'aluminum','alien_biological_materials':'alien_tissue'})
# density kg/m3, then normalized hardness,toughness,strength,stiffness,flexibility,wear,heat,corrosion
METALS={
'copper':(8960,.25,.65,.32,.55,.60,.30,.50,.72),
'bronze':(8800,.48,.58,.52,.60,.30,.57,.54,.78),
'brass':(8500,.38,.52,.42,.53,.38,.42,.48,.67),
'iron':(7870,.40,.64,.52,.78,.25,.44,.65,.22),
'steel':(7850,.66,.78,.78,.80,.30,.72,.65,.30),
'spring_steel':(7850,.68,.85,.85,.80,.65,.74,.60,.28),
 'tool_steel':(7850,.88,.55,.82,.82,.12,.92,.75,.33),
'stainless_steel':(8000,.62,.74,.74,.78,.32,.67,.68,.92),
'aluminum_alloy':(2700,.40,.55,.55,.38,.35,.40,.32,.82),
 'titanium_alloy':(4430,.64,.72,.80,.55,.27,.60,.65,.96),
 'tungsten':(19300,.82,.22,.65,.98,.04,.88,.98,.83),
 'tungsten_carbide':(15600,.99,.12,.72,.99,.01,.99,.91,.88),
 'lead':(11340,.05,.24,.08,.08,.90,.08,.16,.75),
 'gold':(19300,.12,.44,.16,.35,.88,.16,.47,1.0),
 'nickel_superalloy':(8400,.68,.75,.83,.79,.22,.76,.95,.93)}
COLORS={'copper':(.94,.57,.35),'bronze':(.69,.48,.25),'brass':(.86,.70,.32),'iron':(.82,.82,.80),'steel':(.82,.85,.86),'spring_steel':(.56,.62,.68),'tool_steel':(.68,.72,.76),'stainless_steel':(.91,.94,.96),'aluminum_alloy':(.96,.97,.98),'titanium_alloy':(.68,.71,.73),'tungsten':(.56,.58,.60),'tungsten_carbide':(.36,.38,.39),'lead':(.48,.49,.53),'gold':(1,.77,.29),'nickel_superalloy':(.75,.73,.68)}
ROUGH={'copper':.30,'bronze':.43,'brass':.26,'iron':.58,'steel':.39,'spring_steel':.44,'tool_steel':.29,'stainless_steel':.40,'aluminum_alloy':.34,'titanium_alloy':.48,'tungsten':.30,'tungsten_carbide':.48,'lead':.70,'gold':.22,'nickel_superalloy':.38}
# Distinct nonmetal gameplay profiles: strength,toughness,stiffness,flexibility,wear,heat.
PROFILES={'fur':(.30,.52,.03,.95,.28,.30),
'primitive_plant_cord':(.30,.45,.04,.95,.25,.16),'braided_natural_rope':(.52,.64,.06,.91,.47,.20),
'sinew_cord':(.62,.72,.08,.86,.51,.20),'insect_silk_rope':(.75,.78,.03,.97,.52,.16),
'synthetic_rope':(.80,.83,.05,.94,.72,.22),'alien_fiber_cord':(.70,.65,.10,.88,.67,.44),
'leather':(.55,.74,.12,.83,.65,.25),'rawhide':(.65,.60,.25,.65,.53,.22),
'cloth':(.26,.40,.03,.97,.25,.22),'canvas':(.50,.65,.10,.86,.58,.26),
'wool_felt':(.18,.40,.03,.95,.24,.35),'waterproof_fabric':(.48,.58,.05,.94,.45,.20),
'aramid_fabric':(.88,.84,.12,.86,.81,.78),'natural_rubber':(.30,.74,.02,.99,.58,.18),
'synthetic_rubber':(.42,.80,.03,.97,.73,.30),'foam':(.06,.22,.02,.98,.12,.12),
'alien_membrane':(.62,.73,.04,.95,.57,.42),'hard_polymer':(.54,.65,.40,.25,.50,.24),
'flexible_polymer':(.35,.75,.05,.93,.62,.22),'fiberglass_composite':(.74,.58,.72,.15,.66,.40),
'carbon_fiber_composite':(.88,.42,.92,.06,.74,.46),'fired_clay':(.25,.10,.76,.01,.44,.70),
'structural_ceramic':(.55,.14,.90,.01,.86,.88),'protective_ceramic':(.78,.18,.95,.01,.95,.91),
'glass':(.32,.08,.82,.01,.72,.38),'tempered_glass':(.53,.22,.84,.01,.74,.48),
'bone':(.46,.48,.56,.12,.42,.32),'horn':(.50,.72,.44,.30,.50,.30),
'antler':(.57,.68,.58,.16,.54,.32),'chitin':(.58,.50,.62,.14,.64,.37),
'hardened_alien_tissue':(.72,.59,.68,.15,.68,.48)}
DENSITY={'fur':180,'dense_hardwood':1050,'flexible_wood':620,'sandstone':2300,'slate':2750,'quartzite':2650,'antler':1750,'primitive_plant_cord':800,'braided_natural_rope':950,'sinew_cord':1250,'insect_silk_rope':1300,'synthetic_rope':1150,'steel_cable':6000,'alien_fiber_cord':1100,'cloth':280,'canvas':520,'wool_felt':190,'waterproof_fabric':450,'aramid_fabric':500,'natural_rubber':930,'synthetic_rubber':1100,'foam':65,'alien_membrane':1050,'hard_polymer':1150,'flexible_polymer':1050,'fiberglass_composite':1850,'carbon_fiber_composite':1550,'fired_clay':1900,'structural_ceramic':2500,'protective_ceramic':3200,'tempered_glass':2500,'electronics':1800,'battery_modules':2300}
NAMES={'fur':'Fur / pelt','aluminum_alloy':'Aluminum alloy','nickel_superalloy':'Nickel superalloy','wool_felt':'Wool / felt','resin':'Resin / adhesive','crystal_prismatic':'Rainbow / Prismatic Crystal',**{f'crystal_{c}':f'{c.title()} Erythra crystal' for c in ['red','blue','green','yellow','purple']}}
DATA={}
for pool,ids in POOLS.items():
 for key in ids:
  d=copy.deepcopy(OLD.get(key,OLD.get(SEEDS.get(key,''),OLD['polymer'])))
  d.update(id=key,name=NAMES.get(key,key.replace('_',' ').capitalize()),pool=pool,public=True,structural_selectable=pool!='special' or key in ['plant_fiber','resin','alien_fibers','alien_biological_materials'],properties_note='Indicative bulk density and normalized gameplay properties, not engineering or protective-equipment certification. Alien properties are configurable fictional balancing values.')
  d['density']=d['density_kg_m3']=DENSITY.get(key,d['density'])
  d['stiffness']=round(1-float(d.get('flexibility',.2)),3)
  if key in METALS:
   vals=METALS[key]
   for field,val in zip(['density','hardness','toughness','strength','stiffness','flexibility','wear_resistance','heat_resistance','corrosion_resistance'],vals):d[field]=val
   d.update(density_kg_m3=d['density'],color=COLORS[key],metallic=.9 if key=='tungsten_carbide' else 1,surface='satin' if key in ['iron','steel','spring_steel','tool_steel'] else 'stainless',roughness=ROUGH[key],processing_requirements=['specialist_processing'] if key in ['tungsten','tungsten_carbide','titanium_alloy','nickel_superalloy'] else ['metal_shaping','finishing'])
  elif pool=='cordage':d.update(flexibility=.94,stiffness=.05,hardness=.1,strength=.55,toughness=.70,surface='rope',processing_requirements=['twisting_or_braiding'])
  elif pool=='stone':d.update(hardness=.78,toughness=.14,flexibility=.01,stiffness=.9,wear_resistance=.72,processing_requirements=['carving_or_knapping'])
  elif pool=='flexible':d.update(flexibility=.90,stiffness=.08,processing_requirements=['cutting','joining'])
  if key in PROFILES:
   for field,val in zip(['strength','toughness','stiffness','flexibility','wear_resistance','heat_resistance'],PROFILES[key]):d[field]=val
  if key=='fur':d.update(color=[.42,.31,.22],roughness=.96,metallic=0,normal_scale=.12,insulation=.94,water_resistance=.28,processing_requirements=['hide_preparation','sewing'])
  if key=='dense_hardwood':d.update(hardness=.72,stiffness=.73,flexibility=.12,toughness=.63)
  if key=='flexible_wood':d.update(hardness=.43,stiffness=.46,flexibility=.65,toughness=.80)
  if key in ['glass','tempered_glass','fired_clay','structural_ceramic','protective_ceramic']:d.update(flexibility=.01,stiffness=.88,toughness=.12 if key!='tempered_glass' else .22)
  if key=='sandstone':d.update(hardness=.42,strength=.24,wear_resistance=.28,color=[.85,.72,.53])
  if key=='slate':d.update(color=[.36,.39,.43],toughness=.10)
  if key=='obsidian':d.update(color=[.10,.09,.12],roughness=.19,surface='polymer',hardness=.75,toughness=.06)
  if key=='steel_cable':d.update(color=[.65,.68,.7],metallic=1,strength=.88,heat_resistance=.70,corrosion_resistance=.30)
  cordage_styles={'sinew_cord': ([0.62, 0.45, 0.29], 0.82, 0.24), 'insect_silk_rope': ([0.86, 0.88, 0.8], 0.45, 0.1), 'synthetic_rope': ([0.38, 0.46, 0.43], 0.69, 0.35), 'steel_cable': ([0.58, 0.61, 0.65], 0.43, 0.1), 'alien_fiber_cord': ([0.48, 0.52, 0.36], 0.75, 0.3)}
  if key in cordage_styles:
   color,rough,normal=cordage_styles[key];d.update(color=color,roughness=rough,normal_scale=normal)
  if key=='aramid_fabric':d.update(color=[.77,.65,.34],strength=.88,heat_resistance=.78)
  if key=='carbon_fiber_composite':d.update(color=[.16,.17,.19],stiffness=.92,flexibility=.06,strength=.88,toughness=.42,roughness=.34)
  if key=='foam':d.update(color=[.29,.3,.31],hardness=.03,strength=.06,stiffness=.02,flexibility=.98)
  if key=='fired_clay':d.update(color=[.56,.39,.29],roughness=.88,normal_scale=.24)
  if key=='gold':d['drawbacks']=['Very dense','Soft edges deform','Low wear resistance; rarity is not performance']
  if key in ['tungsten','tungsten_carbide']:d['drawbacks']=['Very dense','Brittle under impact','Difficult processing']
  d['processing_quality_requirement']=.85 if 'specialist_processing' in d['processing_requirements'] else .35 if pool in ['metals','manufactured_solids'] else .15
  d['appearance']={'surface':d['surface'],'color':d['color'],'roughness':d['roughness'],'metallic':d['metallic']}
  d['geometry_class']='cordage' if pool=='cordage' else 'flexible' if pool=='flexible' or key=='flexible_polymer' else 'nonstructural' if not d['structural_selectable'] else 'rigid'
  if key=='plant_fiber':d['geometry_class']='cordage'
  DATA[key]=d
for filename,data in [('materials.json',DATA),('material_aliases.json',ALIASES),('material_pools.json',POOLS)]:
 (ROOT/'definitions'/filename).write_text(json.dumps(data,indent=2)+'\n')
print(f'{len(DATA)} canonical materials; {len(POOLS["metals"])} metals; {len(ALIASES)} migration aliases')
