from pathlib import Path
import json
R=Path(__file__).resolve().parents[1]
def param(id,label,a,b,d,unit='m'):return dict(id=id,label=label,min=a,max=b,default=d,unit=unit,step=.001)
def comp(id,materials,default=None,required=True,enabled=True,**kw):return dict(id=id,label=id.replace('_',' ').title(),materials=materials,default_material=default or materials[0],required=required,enabled_default=enabled,backend_material=id,**kw)
rigid=['hardwood','softwood','bamboo','steel','iron','stainless_steel','aluminum_alloy','copper','bronze','hard_polymer','fiberglass_composite','fired_clay','glass']
rows=[]
for id,size in {'basket':(.38,.32,.29),'box':(.42,.30,.30),'crate':(.60,.36,.40),'chest':(.72,.34,.40),'barrel':(.38,.50,.38),'equipment_case':(.43,.19,.31)}.items():
 body=['bamboo','plant_fiber','hardwood'] if id=='basket' else rigid
 default='hard_polymer' if id=='equipment_case' else 'hardwood' if id!='basket' else 'bamboo'
 components=[comp('body',body,default),comp('rim',['hardwood','steel','aluminum_alloy','hard_polymer'],'hardwood' if id in ['box','crate','basket'] else 'steel'),comp('connections',['steel','bronze','braided_natural_rope'],'braided_natural_rope' if id=='basket' else 'steel')]
 components.extend([comp('handles',['hardwood','steel','hard_polymer'],'hardwood',False,True),comp('lid',rigid,default if default in rigid else 'hardwood',False,id in ['chest','equipment_case','barrel']),comp('dividers',rigid,'hardwood',False,False),comp('reinforcement',['steel','bronze','leather'],'steel',False,False)])
 if id=='basket':components=[c for c in components if c['id'] not in ['lid','dividers','reinforcement']]
 if id=='barrel':components=[c for c in components if c['id'] not in ['dividers','reinforcement']]
 rows.append(dict(id=id,name=id.replace('_',' ').title(),backend_id='container_storage_backend',available=False,geometry_available=False,visually_verified=False,required_assemblies=['body'],components=components,parameters=[param('width','Width',.22,.9,size[0]),param('height','Height',.16,.75,size[1]),param('depth','Depth',.18,.6,size[2]),param('wall_thickness','Wall thickness',.003,.024,.012)],attachments=[dict(id=x,label=x.replace('_',' ').title(),socket_id=x+'_mount',available=False,reason='Distinct removable accessory model is not yet implemented.') for x in ['container_lock','carrying_strap','container_label']],seed_behavior='Bounded woven/stave construction variation; fixed box profile retains chosen design.'))
for row in rows:
 if row['id'] in ['basket']:row['parameters']=[p for p in row['parameters'] if p['id']!='wall_thickness']
 if row['id']=='basket':
  row['components']=[c for c in row['components'] if c['id']!='connections']
  rim=next(c for c in row['components'] if c['id']=='rim');rim['materials']=['braided_natural_rope','leather','bamboo'];rim['default_material']='braided_natural_rope'
 if row['id']=='barrel':row['components']=[c for c in row['components'] if c['id']!='connections']
(R/'tools/container_family_profiles.json').write_text(json.dumps({'families':{'storage_container':rows}},indent=2)+'\n')
water=[]
for id,(height,diameter,ratio) in {'waterskin':(.32,.22,.55),'bottle':(.28,.10,1),'canteen':(.22,.17,.55),'flask':(.18,.13,.35),'jug':(.29,.19,.90),'large_carrier':(.37,.28,.75)}.items():
 materials=['leather','rawhide','flexible_polymer','waterproof_fabric'] if id=='waterskin' else ['fired_clay','glass','steel','stainless_steel','aluminum_alloy','copper','hard_polymer']
 default='leather' if id=='waterskin' else 'hard_polymer' if id=='large_carrier' else 'fired_clay' if id=='jug' else 'stainless_steel'
 cs=[comp('vessel',materials,default),comp('neck',['hardwood','hard_polymer','steel','stainless_steel','aluminum_alloy','copper','fired_clay','glass'],'hardwood' if id=='waterskin' else default),comp('closure',['hardwood','hard_polymer','steel'],'hardwood' if id=='waterskin' else 'hard_polymer',False,True),comp('seal',['natural_rubber','resin'],'resin' if id=='waterskin' else 'natural_rubber'),comp('strap',['leather','braided_natural_rope','canvas'],'leather',False,id in ['waterskin','canteen'])]
 if id!='waterskin':cs[3].update(required=False,active_when='closure',required_when='closure')
 water.append(dict(id=id,name=id.replace('_',' ').title(),backend_id='container_water_backend',available=False,geometry_available=False,visually_verified=False,required_assemblies=['body'],components=cs,parameters=[param('height','Height',.15,.48,height),param('diameter','Body diameter',.07,.32,diameter),param('depth_ratio','Body depth ratio',.3,1,ratio,'ratio'),param('opening_diameter','Opening diameter',.018,.055,.03),param('wall_thickness','Wall thickness',.0015,.008,.003)],attachments=[dict(id=x,label=x.replace('_',' ').title(),socket_id=x+'_mount',available=False,reason='Distinct removable module not implemented.') for x in ['filter','drinking_cup','carrier_sling']],seed_behavior='Condition and workmanship; chosen manufactured profile silhouette is stable.'))
cooking=[]
for id,(diameter,depth) in {'bowl':(.22,.09),'pot':(.28,.19),'pan':(.28,.045),'kettle':(.22,.17),'large_vessel':(.42,.32)}.items():
 metals=['fired_clay','iron','steel','stainless_steel','copper','bronze','aluminum_alloy','titanium_alloy']
 cs=[comp('vessel',metals,'fired_clay' if id=='bowl' else 'iron' if id=='pan' else 'steel'),comp('handle',['hardwood','iron','steel','stainless_steel','copper','bronze'],'hardwood' if id=='pan' else 'steel'),comp('lid',metals,'steel',False,id=='kettle'),comp('second_handle',['hardwood','iron','steel','stainless_steel','copper','bronze'],'steel',False,id in ['pot','large_vessel'],material_source='handle',material_editable=False),comp('spout',metals,'steel',False,id=='kettle',material_source='vessel',material_editable=False),comp('hanging_bail',['hardwood','iron','steel','stainless_steel','copper','bronze'],'steel',False,id=='kettle',material_source='handle',material_editable=False)]
 if id=='bowl':cs=[c for c in cs if c['id'] not in ['second_handle','spout','hanging_bail']];cs[1].update(required=False,active_when='lid',required_when='lid')
 if id=='pan':cs=[c for c in cs if c['id'] not in ['second_handle','spout','hanging_bail']]
 ps=[param('diameter','Diameter',.15,.52,diameter),param('depth','Vessel depth',.025,.38,depth),param('wall_thickness','Wall thickness',.0015,.012,.004)]
 if id=='pan':ps.append(param('handle_length','Handle length',.14,.34,.24))
 cooking.append(dict(id=id,name=id.replace('_',' ').title(),backend_id='container_cooking_backend',available=False,geometry_available=False,visually_verified=False,required_assemblies=['body'],components=cs,parameters=ps,attachments=[dict(id=x,label=x.replace('_',' ').title(),socket_id=x+'_mount',available=False,reason='Distinct removable module not implemented.') for x in ['pot_hanger','detachable_handle','carry_case']],seed_behavior='Condition and workmanship; vessel form retains selected dimensions.'))
for row in rows:
 for component in row['components']:
  if component['id']=='handles':
   if row['id']=='barrel':component['enabled_default']=False
   if row['id']=='equipment_case':component['default_material']='hard_polymer'
(R/'tools/container_family_profiles.json').write_text(json.dumps({'families':{'storage_container':rows,'water_container':water,'cooking_vessel':cooking}},indent=2)+'\n')
