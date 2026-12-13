from pathlib import Path
import json
from copy import deepcopy
R=Path(__file__).resolve().parents[1];p=R/'definitions/profiles.json';profiles=json.loads(p.read_text());aliases=json.loads((R/'definitions/material_aliases.json').read_text());attachments={x['id']:x for x in json.loads((R/'definitions/attachments.json').read_text())}
for name in ['blade_axe_profiles','utility_family_profiles','armor_family_profiles','spear_shield_profiles','archery_family_profiles','survival_fiber_profiles','container_family_profiles','shelter_transport_profiles','construction_station_profiles','light_fishing_profiles','authored_device_profiles','trap_family_profiles','repeating_archery_profiles']:
 f=R/'tools'/(name+'.json')
 if not f.exists():continue
 data=json.loads(f.read_text());data=data.get('profile_patches',data.get('families',data))
 for fid,rows in data.items():
  if fid not in profiles or not isinstance(rows,list):continue
  for row in rows:
   row['geometry_available']=bool(row.get('available',False));row['visually_verified']=False
   if fid == 'spear_staff':
    row['required_assemblies']=['shaft','grip'];row['conditional_assemblies']={'point':['point','connection']}
   elif fid == 'shield':
    row['required_assemblies']=['body','grip','straps']
    # Shared shield backend is a dispatcher; shape is selected by profile_id.
    row['backend_id']='round_shield'
   for c in row.get('components',[]):
    if fid == 'spear_staff' and c['id']=='connection':
     c.update(required=False,enabled_default=True,active_when='point',required_when='point')
    c['materials']=list(dict.fromkeys(aliases.get(x,x) for x in c.get('materials',[])));c['default_material']=aliases.get(c.get('default_material',''),c.get('default_material',''))
    c['backend_material']=c.get('backend_material',c.get('backend_material_key',{'blade':'head','connection':'fittings','grip_wrap':'wrap'}.get(c['id'],c['id'])))
   for a in row.get('attachments',[]):
    a.setdefault('backend_attachment',{'carry_loop':'lanyard','carrying_loop':'lanyard'}.get(a['id'],a['id']))
    attachments.setdefault(a['id'],dict(id=a['id'],name=a.get('label',a['id']),category=a['id'],compatible_sockets=[],compatible_item_types=[],size_requirements={},mass_kg=None,material=None,visual_model=None,functional_modifiers={},required_mounting_interface=a.get('socket_id','')))
    entry=attachments[a['id']]
    backend_id=a['backend_attachment']
    if a.get('available') and backend_id != a['id'] and backend_id in attachments:
     # An alias is the same implemented attachment, not an empty new asset.
     inherited=deepcopy(attachments[backend_id])
     inherited.update(id=a['id'],name=a.get('label',a['id']),alias_of=backend_id,
                      compatible_sockets=entry.get('compatible_sockets',[]),
                      compatible_item_types=entry.get('compatible_item_types',[]),
                      required_mounting_interface=a.get('socket_id',''))
     attachments[a['id']]=entry=inherited
    if backend_id == 'lanyard' and a.get('available'):
     entry.pop('material',None);entry.pop('mass_kg',None)
     entry['material_selection']={'source':'connection','backend_source':'fittings','fallback_for_metals':'leather'}
     entry['mass_model']='measured_generated_component_volume'
     entry['mass_note']='Derived at generation from the rendered component volume and selected material density; not a fixed attachment mass.'
    elif backend_id == 'belt_pouches' and a.get('available'):
     entry.pop('mass_kg',None);entry['mass_model']='measured_generated_component_volume'
    for field in ['visual_model','material_selection','mass_model','required_assets','parameters','functional_modifiers','size_requirements']:
     if field in a:entry[field]=deepcopy(a[field])
    entry['geometry_available']=bool(a.get('available',False)) and bool(entry.get('visual_model'))
    entry['visually_verified']=False
    for key,value in [('compatible_sockets',a.get('socket_id','')),('compatible_item_types',fid)]:
     if value and value not in entry[key]:entry[key].append(value)
  if name == "repeating_archery_profiles":
   patches={row["id"]:row for row in rows}
   unknown=set(patches)-{row["id"] for row in profiles[fid]}
   if unknown:raise ValueError("Unknown repeating profile patch: "+str(unknown))
   profiles[fid]=[patches.get(row["id"],row) for row in profiles[fid]]
  else:profiles[fid]=rows
available_attachment_ids={a['id'] for rows in profiles.values() for row in rows if row.get('available',False) for a in row.get('attachments',[]) if a.get('available',False)}
for ident,entry in attachments.items():
 dependencies_ready=all((R/str(path).removeprefix('res://')).is_file() for path in entry.get('required_assets',[]))
 entry['geometry_available']=ident in available_attachment_ids and bool(entry.get('visual_model')) and dependencies_ready
 if entry.get('mass_model'):entry.pop('mass_kg',None)
 if entry.get('material_selection'):entry.pop('material',None)
for rows in profiles.values():
 for row in rows:
  for parameter in row.get('parameters',[]):
   if parameter['id'] in ['exterior_length','housing_width']:parameter['unit']='×'
   # Explicit discrete construction domains, independent of slider step.
   if parameter['id'] in {'flange_count','plate_count','strand_count','compartments','section_count','entrance_class','tread_count'}:parameter['value_type']='integer'
# Factory assets retain their authored surface identities. A generic alloy choice
# is not an authored compatible model variant and must not be exposed as one.
for family in json.loads((R/'definitions/families.json').read_text()):
 if family.get('kind')=='firearm' and family.get('method')=='premade':
  for profile in profiles.get(family['id'],[]):
   for component in profile.get('components',[]):
    if component['id']=='finish':
     component.update(materials=['steel'],default_material='steel',label='Authored surfaces',material_labels={'steel':'Original authored finish'},help='Factory wood, polymer, rubber and metal identities are preserved. Alternate alloy/finish variants require a model-specific authored asset and are not available yet.',stat_role='surface_finish')
   profile['seed_behavior']='Fixed factory geometry; seed affects bounded surface ageing/finish variation only.'
   profile['finish_compatibility']='original_authored_only'
p.write_text(json.dumps(profiles,indent=2)+'\n');(R/'definitions/attachments.json').write_text(json.dumps(list(attachments.values()),indent=2)+'\n')
definitions=json.loads((R/'definitions/families.json').read_text())
for d in definitions:
 if d['id'] in profiles:
  d['profiles']=[x['id'] for x in profiles[d['id']]]
  if d['default_profile'] not in d['profiles']:d['default_profile']=d['profiles'][0]
(R/'definitions/families.json').write_text(json.dumps(definitions,indent=2)+'\n')
print('Merged profile fragments')
