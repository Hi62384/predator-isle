from pathlib import Path
import json
ROOT=Path(__file__).resolve().parents[1]
M=json.loads((ROOT/'definitions/materials.json').read_text())
cloth=['cloth','canvas','wool_felt','waterproof_fabric','aramid_fabric']
flex=['leather','rawhide','cloth','canvas','natural_rubber','synthetic_rubber']
rigid=[k for k,v in M.items() if v.get('structural_selectable') and v.get('pool') not in ['flexible','cordage']]
# Only actual structural-solid pools, not electronic modules or textiles.
rigid=[k for k in rigid if k in ['copper','bronze','brass','iron','steel','spring_steel','tool_steel','stainless_steel','aluminum_alloy','titanium_alloy','tungsten','tungsten_carbide','nickel_superalloy','softwood','hardwood','dense_hardwood','flexible_wood','bamboo','granite','basalt','sandstone','limestone','slate','quartzite','flint','obsidian','bone','horn','antler','chitin','hardened_alien_tissue','hard_polymer','fiberglass_composite','carbon_fiber_composite','fired_clay','structural_ceramic','protective_ceramic','glass','tempered_glass']]
def c(i,label,pool,default,backend=None,required=True,enabled=True,source=None):
 d=dict(id=i,label=label,materials=pool,default_material=default,required=required,enabled_default=enabled,backend_material=backend or i)
 if source:d['material_source']=source
 return d
def par(i,label,mi,ma,default,step,unit):return dict(id=i,label=label,min=mi,max=ma,default=default,step=step,unit=unit)
base=[par('body_height','Body height',1.55,2.05,1.78,.01,'m'),par('body_width','Body width',.85,1.2,1,.01,'ratio'),par('fit','Garment ease',.9,1.15,1,.01,'ratio'),par('coverage','Designed coverage',.7,1,.95,.01,'ratio'),par('padding_thickness','Padding / shell bulk',.003,.04,.012,.001,'m'),dict(id='pose',label='Inspection pose',options=[0,1,2],default=0)]
mapping={
'armor_cloth_padded':[('light_cloth','armor_cloth','cloth'),('quilted','armor_padded','canvas'),('heavy_padded','armor_padded','canvas'),('insulated','armor_cold_weather','wool_felt')],
'armor_leather':[(x,'armor_leather','leather') for x in ['hunter','reinforced','layered','long_coat']],
'armor_bone_chitin':[(x,'armor_bone_chitin','bone' if x=='bone' else 'chitin') for x in ['bone','insect_shell','mixed_scavenger','alien_shell']],
'armor_rigid_plated':[(x,'armor_metal_plated',{'wood':'hardwood','stone':'granite','titanium':'titanium_alloy','heavy_segmented':'steel'}.get(x,x)) for x in ['wood','stone','bronze','iron','steel','titanium','heavy_segmented']],
'armor_technical_protection':[('tactical','armor_light_manufactured','carbon_fiber_composite'),('heavy','armor_heavy_manufactured','carbon_fiber_composite'),('cave','armor_cave','canvas'),('cold_weather','armor_cold_weather','wool_felt'),('diving','armor_diving','synthetic_rubber'),('chemical_biological','armor_chemical','synthetic_rubber'),('radiation','armor_radiation','aramid_fabric'),('alien_contamination','armor_alien_contamination','synthetic_rubber')]}
out={}
for family,entries in mapping.items():
 profiles=[]
 for profile,backend,material in entries:
  is_rigid=family in ['armor_rigid_plated','armor_bone_chitin'];sealed=profile in ['diving','chemical_biological','alien_contamination'];padded=profile in ['quilted','heavy_padded','insulated','cold_weather']
  shell=rigid if family=='armor_rigid_plated' else (['bone','horn','antler','chitin','hardened_alien_tissue'] if family=='armor_bone_chitin' else (['leather','rawhide','chitin','bone'] if family=='armor_leather' else (cloth+['leather'] if family=='armor_cloth_padded' else (['protective_ceramic','carbon_fiber_composite','fiberglass_composite','steel'] if profile in ['tactical','heavy'] else ['cloth','canvas','wool_felt','waterproof_fabric','aramid_fabric','leather','natural_rubber','synthetic_rubber']))))
  head_pool=['hard_polymer','carbon_fiber_composite','fiberglass_composite','steel'] if profile in ['tactical','heavy','cave'] else (['leather','rawhide'] if family=='armor_leather' else shell)
  head_default='hard_polymer' if profile in ['tactical','heavy','cave'] else material
  comps=[c('underlayer','Collar / underlayer',cloth+['leather'],'cloth'),c('shell','Garment / protective panels',shell,material),c('gloves','Gloves',flex,'leather'),c('boots','Boot uppers',['leather','cloth','natural_rubber','synthetic_rubber'],'synthetic_rubber' if sealed else 'leather'),c('head','Head covering',head_pool,head_default),c('trim','Flexible bindings / edging',flex,'synthetic_rubber' if sealed else 'leather'),c('padding','Padding lining',['wool_felt','cloth','foam'],'wool_felt',required=False,enabled=padded or is_rigid)]
  params=json.loads(json.dumps(base))
  if family=='armor_cloth_padded' or profile in ['cold_weather']:
   comps += [c('quilting','Sewn quilting',['cloth','canvas','aramid_fabric'],'cloth',required=False,enabled=padded),c('insulation','Extra insulation',['wool_felt','cloth','foam'],'wool_felt',backend='padding',required=False,enabled=profile in ['insulated','cold_weather'],source='padding')]
   params += [par('garment_length','Garment hem length',.9,1.25,1,.01,'ratio'),par('quilt_spacing','Quilt spacing',.035,.16,.078,.005,'m'),dict(id='quilt_pattern',label='Quilt pattern',options=['box','diamond'],default='box')]
  if backend in ['armor_cloth','armor_padded','armor_cold_weather','armor_leather','armor_chemical','armor_radiation','armor_diving','armor_alien_contamination']:
   comps.append(c('hood','Hood instead of close cap',head_pool,head_default,backend='head',required=False,enabled=profile!='hunter',source='head'))
  comps.append(c('reinforced_joints','Reinforced joint panels',flex,'leather',required=False,enabled=False))
  if family=='armor_leather':
   comps += [c('hardened_panels','Hardened torso panels',shell,material,backend='shell',required=False,enabled=profile!='hunter',source='shell'),c('shoulder_guards','Shoulder guards',shell,material,backend='shell',required=False,enabled=profile in ['reinforced','layered'],source='shell')]
  if is_rigid:
   comps += [c('neck_guard','Neck guard',shell,material,required=False,enabled=False),c('extra_shoulder_plates','Extra shoulder plates',shell,material,backend='shell',required=False,enabled=False,source='shell')]
   params.append(par('plate_count','Torso plate courses',2,8,6 if profile=='heavy_segmented' else 4,1,'count'))
  if sealed:comps.append(c('respiratory_interface','Respiratory interface',['synthetic_rubber'],'synthetic_rubber',required=False,enabled=True))
  if profile=='diving':comps.append(c('buoyancy_modules','Buoyancy housings',['synthetic_rubber'],'synthetic_rubber',required=False,enabled=True))
  attachments=[dict(id='pouches',label='Removable belt pouches',socket_id='belt',available=True,backend_attachment='belt_pouches')]
  missing=['belt','cloak'] if family=='armor_cloth_padded' else (['belt','sheath','cloak'] if family=='armor_leather' else (['belt','cloak','light'] if family=='armor_bone_chitin' else (['removable_plates','lights'] if family=='armor_rigid_plated' else ['respirator','headlamp','battery','radio','detector','crystal_module'])))
  attachments += [dict(id=x,label=x.replace('_',' ').title(),socket_id=x,available=False,reason='Independent removable mounting/asset variant not implemented; no placeholder.') for x in missing]
  profiles.append(dict(id=profile,name=profile.replace('_',' ').title(),backend_id=backend,available=True,geometry_available=True,visually_verified=False,parameters=params,components=comps,attachments=attachments,seed_behavior='finish_and_folds',description='Complete matching six-piece outfit. Articulated inspection pivots, not a skinned animation rig. Hazard protection is configurable gameplay data, not certification.'))
 out[family]=profiles
(ROOT/'tools/armor_family_profiles.json').write_text(json.dumps(out,indent=2)+'\n')
print({k:len(v) for k,v in out.items()})
