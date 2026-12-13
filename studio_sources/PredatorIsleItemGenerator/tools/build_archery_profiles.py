#!/usr/bin/env python3
"""Original external archery game-art profiles; no functional mechanism data."""
import json
from pathlib import Path
R=Path(__file__).resolve().parents[1]
M=json.loads((R/'definitions/material_pools.json').read_text())
def param(id,label,lo,hi,d,unit='m',step=.001):return dict(id=id,label=label,min=lo,max=hi,default=d,unit=unit,step=step)
def comp(id,label,materials,default=None,backend=None,optional=False,on=True):return dict(id=id,label=label,required=not optional,enabled_default=on,materials=materials,default_material=default or materials[0],backend_material=backend or id)
def att(id,label,socket):return dict(id=id,label=label,socket_id=socket,available=False,reason='Compatible authored visual attachment module is not yet implemented.',backend_attachment=id)
flex=['flexible_wood','bamboo','fiberglass_composite','carbon_fiber_composite']
strings=[x for x in M['cordage'] if x!='steel_cable']
stock=['hardwood','dense_hardwood','bamboo','aluminum_alloy','titanium_alloy','hard_polymer','fiberglass_composite','carbon_fiber_composite']
families={'traditional_bow':[],'traditional_crossbow':[]}
bowdata=[('primitive','Primitive self bow',1.5,.034,.021,.13,0,0),('longbow','Longbow',1.85,.031,.025,.15,0,0),('flatbow','Flatbow',1.65,.052,.018,.13,0,0),('asymmetric','Asymmetric bow',1.95,.038,.020,.16,.02,-.55),('reflex','Reflex bow',1.45,.045,.020,.16,.10,0),('recurve','Recurve bow',1.55,.043,.019,.16,.075,0)]
for id,name,length,width,depth,curve,recurve,asym in bowdata:
 cs=[comp('limbs','Flexible limbs',flex,backend='body'),comp('string','Bowstring',strings,backend='fittings'),comp('grip','Hand grip',['leather','rawhide','hardwood','horn','hard_polymer']),comp('separate_riser','Separate riser',stock,optional=True,on=False),comp('limb_reinforcement','Limb backing',['rawhide','fiberglass_composite','carbon_fiber_composite'],optional=True,on=False),comp('reinforced_tips','Reinforced tips',['horn','bone','hardwood','hard_polymer'],optional=True),comp('arrow_rest','Arrow rest',['horn','bone','hardwood','hard_polymer'],optional=True,on=False)]
 ps=[param('length','Overall length',1.1,2.1,length),param('limb_width','Limb width',.025,.065,width),param('limb_thickness','Limb thickness',.012,.030,depth),param('limb_taper','Limb taper',.4,.8,.72,'ratio',.01),param('curvature','Overall curve depth',.075,.22,curve),param('grip_length','Grip length',.10,.20,.14),param('grip_position','Grip position',.45,.55,.5,'ratio',.01)]
 if id in ['reflex','recurve']:ps.append(param('recurve','Reflex / recurve depth',.025,.13,recurve))
 if id=='asymmetric':ps.append(param('asymmetry','Upper/lower asymmetry',-.7,.4,asym,'ratio',.01))
 families['traditional_bow'].append(dict(id=id,name=name,backend_id='bow',available=True,geometry_available=True,visually_verified=False,components=cs,parameters=ps,attachments=[att('bow_sight','Sight','archery_sight_mount'),att('bow_stabilizer','Stabilizer','stabilizer_mount'),att('archery_quiver','Ordinary quiver','archery_quiver_mount'),att('arrow_feed_magazine','Arrow-feed magazine','projectile_feed_mount')],construction_status='technical_gate_passed_visual_review_pending',unavailable_reason='',appearance_controls=[]))
for id,name,length,span,thick,curve,drop in [('primitive','Primitive crossbow',.74,.76,.052,.075,.01),('historical','Historical crossbow',.86,.72,.056,.09,.035),('compact','Compact crossbow',.60,.56,.050,.065,.035),('heavy','Heavy crossbow',.96,.86,.068,.11,.04)]:
 cs=[comp('stock','Shaped stock',stock,backend='body'),comp('limbs','Flexible limbs',flex),comp('string','Bowstring',strings),comp('connection','Limb mount',['steel','bronze','hardwood','braided_natural_rope'],backend='fittings'),comp('grip','Stock grip',['leather','rawhide','hardwood','hard_polymer']),comp('foregrip','Foregrip',stock,optional=True,on=False),comp('stock_padding','Stock padding',['leather','natural_rubber','synthetic_rubber'],optional=True,on=False)]
 ps=[param('length','Stock length',.5,1.05,length),param('width','Limb span',.45,.95,span),param('thickness','Stock thickness',.045,.075,thick),param('stock_drop','Stock drop',0,.055,drop),param('limb_width','Limb width',.025,.052,.034),param('limb_curvature','Limb curve depth',.04,.13,curve)]
 families['traditional_crossbow'].append(dict(id=id,name=name,backend_id='crossbow',available=True,geometry_available=True,visually_verified=False,components=cs,parameters=ps,attachments=[att('crossbow_sight','Sight','archery_sight_mount'),att('crossbow_sling','Sling','sling_mount'),att('bolt_magazine','Bolt-feed magazine','projectile_feed_mount')],authored_modules=[dict(id='release_exterior_v1',implemented=True,animation_clips=False,note='Original fixed exterior trigger/guard game-art assembly; no mechanical simulation.')],disabled_components=[dict(id='lever_reload',reason='Compatible authored reload module not yet implemented.'),dict(id='crank_reload',reason='Compatible authored reload module not yet implemented.')],construction_status='technical_gate_passed_visual_review_pending',unavailable_reason='',appearance_controls=[]))

families['compound_bow']=[]
for id,name,height,offset in [('compact','Compact compound bow',.76,.105),('hunting','Hunting compound bow',.90,.13),('long','Long compound bow',1.08,.145)]:
 cs=[comp('riser','Contoured riser',['aluminum_alloy','titanium_alloy','carbon_fiber_composite']),comp('limbs','Split composite limbs',['carbon_fiber_composite','fiberglass_composite']),comp('cam_modules','Authored cam modules',['aluminum_alloy','titanium_alloy']),comp('string','String and cables',['synthetic_rope','insect_silk_rope','alien_fiber_cord']),comp('grip','Grip panels',['natural_rubber','synthetic_rubber','hard_polymer','hardwood']),comp('cam_guards','Cam guards',['aluminum_alloy','titanium_alloy','hard_polymer'],optional=True,on=False)]
 ps=[param('axle_height','Axle-to-axle size',.68,1.12,height),param('riser_offset','Riser profile depth',.09,.17,offset),param('limb_spacing','Split limb spacing',.032,.052,.040),param('grip_position','Grip position',.46,.52,.48,'ratio',.01)]
 families['compound_bow'].append(dict(id=id,name=name,backend_id='compound_bow',available=False,geometry_available=False,visually_verified=False,components=cs,parameters=ps,attachments=[att('bow_sight','Sight','compound_sight_mount'),att('bow_stabilizer','Stabilizer','stabilizer_mount'),att('archery_quiver','Ordinary quiver','archery_quiver_mount'),att('arrow_feed_magazine','Arrow-feed magazine','projectile_feed_mount')],authored_modules=[dict(id='cam_compact' if id=='compact' else 'cam_hunting',implemented=True,animation_clips=False)],disabled_parameters=[dict(id='draw_class',reason='Gameplay class/animation mapping is pending; no unsupported force slider exposed.'),dict(id='let_off_class',reason='Not simulated by the exterior visual module.')],construction_status='implemented_pending_technical_gate',unavailable_reason='New compound profile validation pending.',appearance_controls=[]))
families['compound_crossbow']=[]
for id,name,length,span,thick in [('compact','Compact compound crossbow',.64,.44,.050),('hunting','Hunting compound crossbow',.80,.56,.052),('heavy','Heavy compound crossbow',.94,.66,.062)]:
 cs=[comp('chassis','Chassis',['hard_polymer','aluminum_alloy','titanium_alloy','carbon_fiber_composite']),comp('limbs','Split composite limbs',['carbon_fiber_composite','fiberglass_composite']),comp('cam_modules','Authored cams',['aluminum_alloy','titanium_alloy']),comp('string','String and cables',['synthetic_rope','insect_silk_rope','alien_fiber_cord']),comp('release_assembly','Authored release exterior',['steel','stainless_steel']),comp('grip','Grip',['natural_rubber','synthetic_rubber','hard_polymer']),comp('foregrip','Foregrip',['natural_rubber','synthetic_rubber','hard_polymer'],optional=True),comp('stock_padding','Stock padding',['natural_rubber','synthetic_rubber','leather'],optional=True)]
 ps=[param('length','Chassis length',.6,1.0,length),param('limb_span','Limb span',.42,.72,span),param('chassis_width','Chassis width',.045,.070,thick)]
 families['compound_crossbow'].append(dict(id=id,name=name,backend_id='compound_crossbow',available=False,geometry_available=False,visually_verified=False,components=cs,parameters=ps,attachments=[att('crossbow_optic','Optic','compound_sight_mount'),att('crossbow_sling','Sling','sling_mount'),att('bolt_magazine','Bolt-feed magazine','projectile_feed_mount'),att('crossbow_light','Light','light_mount')],authored_modules=[dict(id='cam_compact' if id=='compact' else 'cam_hunting',implemented=True,animation_clips=False),dict(id='release_exterior',implemented=True,animation_clips=False)],disabled_components=[dict(id='lever_reload',reason='Compatible authored reload module pending.'),dict(id='crank_reload',reason='Compatible authored reload module pending.')],construction_status='implemented_pending_technical_gate',unavailable_reason='New compound profile validation pending.',appearance_controls=[]))

# Attachment models are independent of construction components. Their parameters
# are external game-art presets; no operation or projectile feeding is simulated.
for fid,rows in families.items():
 for row in rows:
  for a in row['attachments']:
   aid=a['id']
   if aid in ['bow_sight','crossbow_sight','bow_stabilizer','archery_quiver']:
    a.update(available=False,reason='New removable accessory validation pending.',visual_model={'kind':'procedural','generator':'ArcheryAttachments','accessory_id':aid},material_selection={'source':'authored_accessory_surfaces'},mass_model='measured_generated_component_volume')
   elif aid in ['arrow_feed_magazine','bolt_magazine']:
    bow=aid=='arrow_feed_magazine';caps=[2,4,6] if bow else [2,6,12]
    assets=['res://assets/modules/archery/'+('arrow_feed_' if bow else 'bolt_feed_')+str(n)+'.tscn' for n in caps]
    a.update(available=False,reason='Authored visual-feed assembly validation pending.',parameters=[{'id':'capacity','label':'Visible projectile capacity','options':caps,'default':4 if bow else 6},param('mount_offset','Vertical mounting offset',-.025,.025,0)],visual_model={'kind':'authored_module_presets','paths':assets,'visual_only':True,'animation_clips':False,'feed_simulation':False},required_assets=assets,material_selection={'source':'authored_accessory_surfaces'},mass_model='measured_generated_component_volume')

rigid=[]
material_definitions=json.loads((R/'definitions/materials.json').read_text())
for key,value in material_definitions.items():
 if value.get('geometry_class')=='rigid' and value.get('structural_selectable',True):rigid.append(key)
families['arrow_bolt']=[]
for id,name,backend,length,diameter,fletching in [('arrow','Arrow','arrows',.70,.008,.065),('bolt','Crossbow bolt','crossbow_bolts',.36,.009,.055)]:
 cs=[comp('shaft','Shaft',['hardwood','bamboo','aluminum_alloy','carbon_fiber_composite']),comp('tip','Point',rigid,'steel'),comp('fletching','Fletching',['cloth','hard_polymer','flexible_polymer']),comp('nock','Nock',['bone','hardwood','hard_polymer']),comp('shaft_reinforcement','Point collar',['bronze','steel','hard_polymer'],optional=True,on=False),comp('wrapping','Fletching binding',['sinew_cord','primitive_plant_cord','synthetic_rope'],optional=True,on=False)]
 ps=[param('length','Overall length',.25 if id=='bolt' else .50,.48 if id=='bolt' else .90,length),param('diameter','Shaft diameter',.006,.012,diameter),param('shaft_taper','Shaft taper',0,.18,.07,'ratio',.01),{'id':'tip_shape','label':'Point profile','options':['leaf','bodkin','broadhead'],'default':'leaf'},param('fletching_size','Fletching length',.035,.09,fletching),{'id':'fletching_count','label':'Fletching count','options':[2,3,4],'default':3}]
 families['arrow_bolt'].append(dict(id=id,name=name,backend_id=backend,available=False,geometry_available=False,visually_verified=False,components=cs,parameters=ps,attachments=[],construction_status='implemented_pending_technical_gate',unavailable_reason='Projectile profile technical validation pending.',appearance_controls=[]))


for fid in ['traditional_crossbow','compound_crossbow']:
 for row in families[fid]:
  row['disabled_components']=[]
  for ident,label in [('lever_reload','Lever reload exterior'),('crank_reload','Crank reload exterior')]:
   c=comp(ident,label,['steel','aluminum_alloy','titanium_alloy'],optional=True,on=False)
   c['incompatible_with']=['crank_reload' if ident=='lever_reload' else 'lever_reload']
   c['required_assets']=['res://assets/modules/archery/'+ident+'_exterior.tscn']
   c['description']='Authored exterior component with illustrative animation only; no operating mechanism simulated.'
   row['components'].append(c)


# Strict geometry/contact gates are necessary, not artistic approval.
for fid,rows in families.items():
 for row in rows:
  row.update(available=True,geometry_available=True,construction_status='technical_gate_passed_visual_review_pending',unavailable_reason='')
  for a in row['attachments']:
   if a['id'] in ['bow_sight','crossbow_sight','bow_stabilizer','archery_quiver','arrow_feed_magazine','bolt_magazine']:
    a.update(available=True,reason='')
# Repeating construction is registered but is NOT a renamed ordinary crossbow.
import copy
for fid in ['traditional_crossbow','compound_crossbow']:
 row=copy.deepcopy(families[fid][1]);row.update(id='repeating',name='Repeating crossbow' if fid=='traditional_crossbow' else 'Repeating compound crossbow',available=False,geometry_available=False,construction_status='missing_authored_repeating_assembly',unavailable_reason='Distinct repeating stock/receiver assembly and coordinated visual feed animation are not yet authored. No substitute is generated.')
 for a in row['attachments']:a.update(available=False,reason='Repeating construction profile is not yet available.')
 families[fid].append(row)
(R/'tools/archery_family_profiles.json').write_text(json.dumps({'families':families},indent=2)+'\n')
