#!/usr/bin/env python3
"""Reconcile explicit authored assets and valid controls; never invent missing models."""
import json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
p=ROOT/'definitions/blueprints.json'
rows=json.loads(p.read_text())
control_file=ROOT/'definitions/inactive_control_overrides.json'
pruned=json.loads(control_file.read_text()) if control_file.exists() else {}
visual_reviews=json.loads((ROOT/'definitions/visual_review.json').read_text()) if (ROOT/'definitions/visual_review.json').exists() else {}
asset_dirs=['equipment','stations','utility','fieldgear','consumables','crystal']
nominal_mass={'flashlight':.28,'headlamp':.12,'lantern':.65,'portable_floodlight':3.8,'battery_pack':1.6,'power_distribution_box':2.4,'portable_generator':19.0,'solar_power_unit':4.2,'radio':.42,'portable_receiver':.55,'air_quality_monitor':.25,'radiation_detector':.65,'field_research_scanner':1.8,'navigation_device':.22,'light_stake':.4,'area_light_beacon':1.2,'cave_light_marker':.15,'cable_assembly':.8,'motion_alarm':.3,'surveillance_camera':.65}
for b in rows:
    id=b['id']
    for folder in asset_dirs:
        asset=ROOT/'assets'/folder/(id+'.glb')
        if asset.is_file():
            b.update(asset_path=f'res://assets/{folder}/{id}.glb',method='premade',availability='available')
            b['parameters']=[]
            b['attachments']=[]
            b['asset_kind']='original_authored_fixed_model'
            break
    if b.get('method')=='premade' and b.get('family')!='manufactured_firearm':
        b['materials']={} if b.get('family')=='consumable' else {'finish':['steel','stainless_steel','iron']}
        b['parameters']=[]
        b['attachments']=[]
    if b.get('family')=='consumable':
        b['inventory']={'stackable':True,'quantity_unit':'visual package','default_quantity':1,'max_stack':10}
        b['parameters']=[{'id':'quantity','label':'Package quantity','min':1,'max':10,'default':1,'step':1,'integer':True}]
    if b.get('family')=='armor':
        b['required_assets']=['res://assets/armor/fittings/buckle.glb','res://assets/armor/fittings/snap.glb']
        if id in ['armor_chemical','armor_alien_contamination','armor_diving']:
            b['required_assets'].append('res://assets/armor/fittings/respirator.glb')
    if id in ['small_pouch','tool_belt','satchel','small_backpack','expedition_backpack','heavy_cargo_pack','medical_bag','quiver','weapon_sheath','holster'] and b.get('method')!='premade':
        b['required_assets']=['res://assets/armor/fittings/buckle.glb']
        b['materials']['handle']=['leather','heavy_fabric','woven_rope']
        b['materials']['fittings']=['leather','heavy_fabric','woven_rope']
    authored_hybrid={'small_pouch','satchel','small_backpack','expedition_backpack','heavy_cargo_pack','medical_bag','storage_case','medical_pouch','first_aid_kit','bait_container','holster'}
    if b.get('method')=='hybrid' and b.get('family') not in ['armor','handmade_firearm'] and id not in authored_hybrid:
        b['method']='procedural'
    if id in authored_hybrid and b.get('method')!='premade':b['method']='hybrid'
    if b.get('method')=='premade' and b.get('family')!='manufactured_firearm' and id not in nominal_mass:
        mass=.5
        if b['asset_path'].startswith('res://assets/stations/'):
            mass={'forge':200,'anvil_station':65,'sewing_station':28,'stoneworking_station':55,'water_purification_station':18,'chemistry_laboratory':30}.get(id,35)
        elif b['asset_path'].startswith('res://assets/utility/'):
            mass={'portable_drill':1.6,'woodworking_plane':1.2,'wrench':.45,'pliers':.3,'multi_tool':.2}.get(id,.5)
        elif b['asset_path'].startswith('res://assets/fieldgear/'):
            mass={'breathing_equipment':12,'portable_winch':8,'surveying_tool':3,'climbing_footwear':1.1,'water_purifier':1.3,'dive_mask':.2,'swimming_fins':.7,'filter_bottle':.25,'portable_stove':.65}.get(id,.4)
        elif b.get('family')=='consumable':mass=.3
        b['stat_profile']={'family':b.get('family','equipment'),'nominal_game_mass_kg':mass,'mass_note':'Illustrative authored game balance, not certified equipment specifications.'}
    if id in nominal_mass:
        b['stat_profile']={'family':'electronics','nominal_game_mass_kg':nominal_mass[id],'mass_note':'Illustrative authored game balance, not exact commercial specifications.','power_watts':4.0,'battery_wh':24.0,'effective_range_class':'local'}
    energy_roles={'portable_generator':('fuel_generator','Output and fuel consumption are game-integration settings; no battery runtime is implied.'),'solar_power_unit':('solar_source','Output depends on configured daylight/exposure; no integral battery or fixed runtime is implied.'),'battery_pack':('energy_storage','Usable capacity is a configurable game balance; runtime requires a connected load.'),'power_distribution_box':('distribution','Passive distribution; no integral energy storage or fixed runtime is implied.'),'cable_assembly':('distribution','Passive connection; no integral energy storage or fixed runtime is implied.')}
    if id in nominal_mass:
        profile=b['stat_profile']
        profile['energy_role']='consumer'
        if id in energy_roles:
            role,note=energy_roles[id];profile['energy_role']=role;profile['energy_note']=note
            profile.pop('power_watts',None);profile.pop('effective_range_class',None)
            if role!='energy_storage':profile.pop('battery_wh',None)
    if id in ['quiver','weapon_sheath','resource_basket','ore_container']:
        b['required_components']=['body','straps']
    if id in ['harvesting_basket','ore_collection_container']:
        b['required_components']=['body','handle']
    if id=='rope':b['required_components']=['body']
    pack_sizes={'small_backpack':(.34,.26,.14),'expedition_backpack':(.55,.35,.20),'heavy_cargo_pack':(.70,.43,.25)}
    if id in pack_sizes:
        dims=dict(zip(['length','width','depth'],pack_sizes[id]))
        for param in b['parameters']:
            if param['id'] in dims:param['default']=dims[param['id']]
    if id in ['weapon_sheath','holster']:
        b['materials']['body']=['leather','heavy_fabric','hide']
    if id in ['tent','tarp_shelter','bedroll']:
        b['materials']['fittings']=['woven_rope','leather']
    if id in ['sword','machete']:
        b['materials']['head']=['steel','iron','bronze']
    if id in ['sword','dagger']:
        b['materials']['handle']=['leather','hardwood']
    parameter_overrides={
        'sword':{'curvature':(-.04,.04,0.0)},
        'dagger':{'curvature':(-.04,.04,0.0)},
        'canteen':{'length':(.08,.45,.20),'width':(.10,.45,.15)},
        'kettle':{'length':(.08,.45,.17),'width':(.10,.45,.19)},
        'storage_chest':{'length':(.25,.8,.45),'width':(.5,1.5,1.0),'depth':(.3,.9,.5)},
        'planter':{'length':(.2,.7,.38),'width':(.5,2.0,1.0),'depth':(.3,1.0,.6)},
        'stairs':{'length':(.3,2.0,1.0),'depth':(1.0,3.5,1.7),'width':(.6,2.0,1.1)},
        'ramp':{'length':(.3,2.0,.5),'depth':(1.5,4.0,2.0),'width':(.6,2.0,1.2)},
        'sickle':{'length':(.14,.35,.20)},
        'mining_hammer':{'length':(.25,.65,.38)},
        'scythe':{'length':(1.0,1.8,1.50),'head_size':(.20,.42,.30)},
        'hand_saw':{'curvature':(-.015,.015,0.0)},
        'chisel':{'curvature':(-.004,.004,0.0)},
        'excavation_brush':{'head_size':(.025,.10,.045)},
        'tool_belt':{'length':(.025,.065,.035),'width':(.30,.50,.38),'depth':(.20,.35,.26)},
        'holster':{'length':(.18,.30,.24),'width':(.08,.14,.10),'thickness':(.035,.07,.05)},
        'waterskin':{'length':(.22,.45,.30),'width':(.16,.30,.22),'depth':(.08,.18,.12)},
        'water_collector':{'length':(.6,2.4,1.2),'width':(.6,2.4,1.2),'thickness':(.0008,.006,.0012)},
        'crossbow':{'length':(.55,.95,.75),'width':(.5,.9,.70),'thickness':(.04,.075,.055)},
        'snare':{'length':(.25,1.2,.5),'width':(.12,.4,.24),'thickness':(.002,.008,.004)}}
    if id in ['wall','door','window','fence','gate','barricade']:parameter_overrides[id]={'depth':(.04,.20,.08)}
    if b.get('method')!='premade' and id in parameter_overrides:
        current={q['id']:q for q in b['parameters']}
        for key,(low,high,default) in parameter_overrides[id].items():
            current.setdefault(key,{'id':key,'label':key.replace('_',' ').title(),'step':.001 if high<.1 else .01})
            current[key].update(min=low,max=high,default=default)
        if id=='holster':current.pop('capacity',None)
        b['parameters']=list(current.values())
    if id=='crystal_containment_case':
        b['description']='Deployed inspection assembly. Closed/stowed case configuration is not represented.'
    if b.get('family')=='crystal_equipment':
        b['materials']={'finish':['steel','stainless_steel','iron'],'crystal':['processed_crystal','crystal_red','crystal_blue','crystal_green','crystal_yellow','crystal_purple','crystal_prismatic','crystal_composite']}
        b['crystal_effects']={}
        b['crystal_effects_note']='Unconfigured fictional gameplay effects; colors do not imply canon powers.'
    # Remove proven inert generic controls, not required geometry features.
    for key in pruned.get(id,{}).get('material',[]):b['materials'].pop(key,None)
    b['attachments']=[a for a in b['attachments'] if a['id'] not in pruned.get(id,{}).get('attachment',[])]
    b.setdefault('visual_review','pending')
    if id in visual_reviews:
        b['visual_review']=visual_reviews[id]['status']
        b['visual_review_scope']=visual_reviews[id]['scope']
from apply_component_revision import apply
rows=apply(rows)
p.write_text(json.dumps(rows,indent=2)+'\n')
print('Synchronized',len(rows),'explicit blueprints')
