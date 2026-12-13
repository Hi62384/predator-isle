"""Schema3 public family/profile catalog; existing assets are private backends."""
from pathlib import Path
import json,copy
R=Path(__file__).resolve().parents[1]
back={x['id']:x for x in json.loads((R/'definitions/profile_backends.json').read_text())}
alias=json.loads((R/'definitions/material_aliases.json').read_text()) if (R/'definitions/material_aliases.json').exists() else {}
if 'aliases' in alias:alias=alias['aliases']
def canonical(x):return alias.get(x,x)
# profile:private backend; missing authored modules remain explicitly unavailable.
rows=[
('blade_weapon','Blade Weapon','Hard surface','knife:knife dagger:dagger machete:machete shortsword:sword longsword:sword curved_sword:sword greatsword:sword'),
('axe','Axe','Hard surface','hatchet:hatchet felling:axe splitting:axe broad:axe bearded:axe battle:axe double_bit:axe'),
('pickaxe','Pickaxe','Hard surface','short_mining_pick:pickaxe long_pickaxe:pickaxe double_pick:pickaxe pick_chisel:pickaxe'),
('hammer_club','Hammer / Club','Hard surface','club:club mallet:hammer_weapon utility_hammer:hammer_weapon warhammer:hammer_weapon mace:mace'),
('spear_staff','Spear / Staff','Hard surface','staff:staff short_spear:spear long_spear:spear broad_headed:spear polearm:spear'),
('digging_tool','Digging Tool','Hard surface','digging_stick:staff hoe:hoe shovel:shovel scoop:shovel spade:shovel'),
('traditional_bow','Traditional Bow','Archery','primitive:bow longbow:bow flatbow:bow asymmetric:bow reflex:bow recurve:bow'),
('compound_bow','Compound Bow','Archery','compact:missing_compound_bow hunting:missing_compound_bow long:missing_compound_bow'),
('traditional_crossbow','Traditional Crossbow','Archery','primitive:crossbow historical:crossbow compact:crossbow heavy:crossbow repeating:missing_repeating_crossbow'),
('compound_crossbow','Compound Crossbow','Archery','compact:missing_compound_crossbow hunting:missing_compound_crossbow heavy:missing_compound_crossbow repeating:missing_compound_crossbow'),
('arrow_bolt','Arrow / Bolt','Archery','arrow:arrows bolt:crossbow_bolts'),
('shield','Shield','Hard surface','buckler:round_shield round:round_shield oval:round_shield kite:kite_shield heater:kite_shield rectangular:tower_shield tower:tower_shield'),
('armor_cloth_padded','Cloth / Padded Armor','Armor','light_cloth:armor_cloth quilted:armor_padded heavy_padded:armor_padded insulated:armor_cold_weather'),
('armor_leather','Leather Armor','Armor','hunter:armor_leather reinforced:armor_leather layered:armor_leather long_coat:armor_leather'),
('armor_bone_chitin','Bone / Chitin Armor','Armor','bone:armor_bone_chitin insect_shell:armor_bone_chitin mixed_scavenger:armor_bone_chitin alien_shell:armor_bone_chitin'),
('armor_rigid_plated','Rigid Plated Armor','Armor','wood:armor_metal_plated stone:armor_metal_plated bronze:armor_metal_plated iron:armor_metal_plated steel:armor_metal_plated titanium:armor_metal_plated heavy_segmented:armor_metal_plated'),
('armor_technical_protection','Technical Protection Armor','Armor','tactical:armor_light_manufactured heavy:armor_heavy_manufactured cave:armor_cave cold_weather:armor_cold_weather diving:armor_diving chemical_biological:armor_chemical radiation:armor_radiation alien_contamination:armor_alien_contamination'),
('rope_cordage','Rope / Cordage','Survival','string:rope_coil twine:rope_coil primitive:rope_coil braided:rope_coil sinew:rope_coil insect_silk:rope_coil synthetic:rope_coil cable:rope_coil'),
('backpack_bag','Backpack / Bag','Survival','pouch:small_pouch satchel:satchel small_backpack:small_backpack expedition:expedition_backpack framed_cargo:heavy_cargo_pack'),
('storage_container','Storage Container','Survival','basket:harvesting_basket box:storage_case crate:storage_chest chest:storage_chest barrel:ore_collection_container equipment_case:storage_case'),
('water_container','Water Container','Survival','waterskin:waterskin bottle:water_filter_bottle canteen:canteen flask:canteen jug:water_collector large_carrier:water_collector'),
('shelter','Shelter','Survival','lean_to:tarp tarp:tarp a_frame:tent ridge:tent dome:missing_dome_tent field_tent:tent'),
('bedroll','Bedroll','Survival','sleeping_mat:sleeping_mat fur_bedroll:bedroll padded_bedroll:bedroll sleeping_bag:bedroll'),
('torch','Torch','Survival','small:torch large:torch wall:torch'),
('powered_light','Powered Light','Survival','flashlight:flashlight headlamp:headlamp lantern:lantern floodlight:portable_floodlight defensive:high_intensity_defensive_lamp'),
('cooking_vessel','Cooking Vessel','Survival','bowl:cup_or_bowl pot:cooking_pot pan:frying_pan kettle:kettle large_vessel:cooking_pot'),
('fishing_rod','Fishing Rod','Survival','primitive:fishing_rod short:fishing_rod long:fishing_rod manufactured:fishing_rod'),
('trap','Trap','Survival','fish:fish_trap cage:missing_cage_trap net:fishing_net alarm:tripwire_alarm'),
('raft_watercraft','Raft / Primitive Watercraft','Survival','log_raft:raft bamboo_raft:raft platform_raft:raft outrigger:raft primitive_boat:canoe'),
('building_module','Building Module','Construction','foundation:wooden_foundation wall:wooden_wall floor:wooden_floor roof:wooden_roof ramp:ramp stairs:stairs fence:fence door:door gate:gate platform:wooden_floor bridge:bridge_section'),
('crafting_station','Crafting / Processing Station','Construction','workbench:basic_workbench woodworking:woodworking_bench sewing:sewing_station armor:armor_assembly_station forge:forge_station anvil:anvil_station processing:resource_processing_station'),
('electronic_crystal_device','Electronic / Crystal Device','Technology','radio:radio motion_alarm:motion_alarm mineral_scanner:field_research_scanner crystal_detector:crystal_detector crystal_beacon:crystal_beacon portable_research:portable_crystal_research_apparatus')]
assert len(rows)==32
# Registration is intentionally broader than verified construction. Only real existing distinct backend routes start available.
existing_default={'blade_weapon':'knife','axe':'felling','pickaxe':'long_pickaxe','hammer_club':'club','spear_staff':'short_spear','digging_tool':'shovel','traditional_bow':'primitive','traditional_crossbow':'primitive','shield':'round','rope_cordage':'braided','fishing_rod':'primitive','raft_watercraft':'log_raft','torch':'small'}
attachment_registry={};profiles={};definitions=[];migration={}
optional_ids={'grip_wrap','guard','pommel','reinforcement','second_blade','blunt_rear_face'}
def make_profile(fid,pid,bid,enabled=True):
 b=copy.deepcopy(back.get(bid,{}));materials=b.get('materials',{});params=copy.deepcopy(b.get('parameters',[]));comps=[];atts=[]
 for key,choices in materials.items():
  ident='connection' if key=='fittings' else 'grip_wrap' if key=='wrap' else key
  comps.append(dict(id=ident,label=ident.replace('_',' ').title(),required=ident!='grip_wrap',enabled_default=ident!='grip_wrap',materials=list(dict.fromkeys(canonical(x) for x in choices)),default_material=canonical(choices[0]) if choices else '',backend_material=key))
 for p in params:p.setdefault('unit','×' if p['id'] in ['exterior_length','housing_width'] else 'm' if any(k in p['id'] for k in ['length','width','height','depth','thickness','diameter','curvature','span']) else '')
 for a in b.get('attachments',[]):
  if a['id']=='grip_wrap':continue
  aid=a['id'];sock=aid+'_mount';available=enabled and bool(b)
  atts.append(dict(id=aid,label=a.get('label',aid),socket_id=sock,available=available,reason='' if available else 'Profile geometry/module is not available.',backend_attachment=aid))
  entry=attachment_registry.setdefault(aid,dict(id=aid,name=a.get('label',aid),category=a.get('category','accessory'),compatible_sockets=[],compatible_item_types=[],size_requirements={'max_extent_m':a.get('max_size',.5)},mass_kg=.08,material='canvas',visual_model={'kind':'procedural','backend_attachment':aid},functional_modifiers={},required_mounting_interface=sock))
  if sock not in entry['compatible_sockets']:entry['compatible_sockets'].append(sock)
  if fid not in entry['compatible_item_types']:entry['compatible_item_types'].append(fid)
 profile=dict(id=pid,name=pid.replace('_',' ').title(),backend_id=bid,available=bool(b) and enabled,geometry_available=bool(b) and enabled,visually_verified=False,parameters=params,components=comps,attachments=atts,optional_components=[],appearance_controls=[],construction_status='existing_geometry_pending_visual_review' if bool(b) and enabled else 'profile_not_implemented',unavailable_reason='' if bool(b) and enabled else 'Required distinct profile geometry or authored module is not yet implemented.')
 return profile
for fid,name,cat,text in rows:
 plist=[];seen=set()
 for pair in text.split():
  pid,bid=pair.split(':');enabled=bid not in seen
  if fid in existing_default:enabled=pid==existing_default[fid]
  profile=make_profile(fid,pid,bid,enabled);plist.append(profile);seen.add(bid)
  if bid in back and bid not in migration:migration[bid]={'blueprint_id':fid,'profile_id':pid,'note':'Migrated legacy item into a family design profile.'}
 default=existing_default.get(fid,plist[0]['id']);profiles[fid]=plist
 definitions.append(dict(id=fid,name=name,category=cat,kind='equipment',method='hybrid',description='Customizable equipment family; inspect profile availability and visual-review status separately.',default_profile=default,profiles=[p['id'] for p in plist],registered=True,geometry_available=any(p['available'] for p in plist),visually_verified=False))
firearms=['pipe_pistol','scrap_revolver','single_shot_survival_rifle','scrap_shotgun','musket','blunderbuss','glock_17','glock_19','m1911','beretta_m9','desert_eagle','fn_five_seven','smith_wesson_model_686','colt_python','ruger_super_redhawk','snub_nose_revolver','double_barrel_shotgun','remington_870','mossberg_500','benelli_m4','bolt_action_hunting_rifle','lee_enfield','winchester_lever_action_rifle','single_shot_break_action_rifle','m14','dragunov_svd','awm_sniper_rifle','mp5','uzi','mac_10','akm','m16a4','fal','g36','barrett_m82','aa_12','spas_12','saiga_12','fn_p90','hk_mp7','kriss_vector','fn_scar_h','hk416','m249_saw','m60','m1_garand','steyr_aug','ks_23']
# Resolve exact existing spellings, never another weapon as fallback.
for i,fid in enumerate(firearms):
 if fid not in back:
  candidates={'fn_five_seven':'fn_five_seven','smith_wesson_model_686':'smith_wesson_model_686'}
 b=back.get(fid,{});p=make_profile(fid,'default',fid,bool(b));p['authored_variants']=[{'id':'default','barrel_exterior_length_m':None,'barrel_outer_radius_m':None,'available':bool(b),'note':'Authored dimensions require measured asset metadata; arbitrary resizing disabled.'}]
 if i>=6:p['parameters']=[]
 p['disabled_parameters']=[{'id':'barrel_exterior_length','label':'Barrel exterior length','reason':'No additional authored variant validated.'},{'id':'barrel_outer_radius','label':'Barrel outer radius','reason':'No additional authored variant validated.'}]
 profiles[fid]=[p];definitions.append(dict(id=fid,name=b.get('name',fid.replace('_',' ').title()),category='Handmade firearms' if i<6 else 'Manufactured firearms',kind='firearm',method='hybrid' if i<6 else 'premade',description='Exterior game asset only. Model-compatible authored variants; no fabrication mechanics.',default_profile='default',profiles=['default'],registered=True,geometry_available=p['available'],visually_verified=False));migration[fid]={'blueprint_id':fid,'profile_id':'default','note':'Preserved exact firearm identity.'}
assert len(definitions)==80 and len(firearms)==48
# Strong explicit removal, while hatchet now maps to requested Axe profile.
migration['round_shield']={'blueprint_id':'shield','profile_id':'round','note':'Preserved round shield profile.'}
migration['armor_metal_plated']={'blueprint_id':'armor_rigid_plated','profile_id':'steel','note':'Preserved metal plate construction.'}
migration['hatchet']={'blueprint_id':'axe','profile_id':'hatchet','note':'Hatchet is now an Axe design profile, not a standalone item.'}
for fid in ['mining_hammer','sawed_off_double_barrel']:migration[fid]={'removed':True,'reason':'Explicitly removed by owner; no replacement substituted.'}
for file,data in [('families.json',definitions),('profiles.json',profiles),('attachments.json',list(attachment_registry.values())),('legacy_family_migration.json',migration)]:
 (R/'definitions'/file).write_text(json.dumps(data,indent=2)+'\n')
print('Registered',len(definitions),'public definitions with',sum(len(p) for p in profiles.values()),'profiles')
