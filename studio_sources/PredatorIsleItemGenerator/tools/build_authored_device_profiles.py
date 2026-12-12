from pathlib import Path
import json
R=Path(__file__).resolve().parents[1]
LIGHTS=['flashlight','headlamp','lantern','floodlight','defensive'];DEVICES=['radio','motion_alarm','mineral_scanner','crystal_detector','crystal_beacon','portable_research']
metals=['steel','stainless_steel','aluminum_alloy','titanium_alloy','hard_polymer','carbon_fiber_composite'];crystals=['crystal_prismatic','crystal_red','crystal_blue','crystal_green','crystal_yellow','crystal_purple']
def component(id,materials,default=None,required=True):return dict(id=id,label=id.replace('_',' ').title(),materials=materials,default_material=default or materials[0],backend_material=id,required=required,enabled_default=True)
def attachment(id,label,available=True):return dict(id='device_'+id,label=label,default=id in ['antenna','head_strap'],socket_id=id,backend_attachment='device_'+id,available=available,visual_model='res://scripts/equipment/AuthoredDeviceProfiles.gd',material_selection={'source':'authored material'},mass_model='measured_generated_component_volume',reason='' if available else 'Compatible authored module not yet implemented.')
families={}
for family,ids in [('powered_light',LIGHTS),('electronic_crystal_device',DEVICES)]:
 rows=[]
 for id in ids:
  light=family=='powered_light';has_crystal=id in ['defensive','crystal_detector','crystal_beacon','portable_research']
  comps=[component('housing',metals,'aluminum_alloy' if light else 'hard_polymer'),component('power',crystals if id=='defensive' else ['battery_modules']),component('controls',['electronics'])]
  if light:comps += [component('emitter',['electronics']),component('lens',['glass','tempered_glass'])]
  else:comps += [component('functional_module',crystals if has_crystal else ['electronics']),component('connectors',['electronics'])]
  if id in ['flashlight','headlamp','floodlight']:comps.append(component('reflector',['aluminum_alloy'],required=False))
  if id=='headlamp':comps.append(component('secondary_emitter',['electronics'],required=False))
  params=[dict(id='size',label='Complete assembly scale',min=.85,max=1.15,default=1,step=.01,unit='×')]
  if light:params.append(dict(id='glow',label='Visible emitter glow',min=0,max=1.5,default=.12,step=.05,unit='relative'))
  at=[attachment('mount','Rear mounting bracket')]
  if id=='radio':at.append(attachment('antenna','Original radio antenna'))
  if id=='headlamp':at.append(attachment('head_strap','Fitted elastic head strap'))
  for missing in ['external_battery','sensor']:
   at.append(attachment(missing,missing.replace('_',' ').title(),False))
  rows.append(dict(id=id,name=id.replace('_',' ').title(),backend_id='powered_light_profile_backend' if light else 'electronic_device_profile_backend',available=True,geometry_available=True,visually_verified=False,required_assets=['res://assets/modules/devices/'+id+'.glb'],components=comps,parameters=params,attachments=at,required_assemblies=['housing','power','controls'],seed_behavior='Authored shape; finish/wear seed only',construction_status='authored component geometry validated; visual review pending',unavailable_reason=''))
 families[family]=rows
(R/'tools/authored_device_profiles.json').write_text(json.dumps(families,indent=2)+'\n')
