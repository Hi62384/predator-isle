extends RefCounted
## Versioned parameter data. Categories are stable; families are registered only
## after a real constructor exists (never represented by placeholder geometry).
const CATEGORIES=['Eyes','Head','Hair','Face','Neck','Ears','Arms','Wrists','Hands','Torso & Waist','Legs & Feet']
const MATERIALS={
 'Gold':['#d6ac54',.95,.25], 'Silver':['#bfc5cb',.95,.22], 'Copper':['#b66b46',.95,.32],
 'Bronze':['#96724a',.9,.36], 'Brass':['#bba14d',.9,.29], 'Steel':['#8c969f',.95,.3],
 'Titanium':['#737d88',.9,.38], 'Plastic':['#25282e',0.,.36], 'Rubber':['#24262a',0.,.8],
 'Leather':['#573e2c',0.,.65], 'Cloth':['#444b55',0.,.88], 'Wood':['#885735',0.,.62],
 'Bone':['#cfc5a5',0.,.55], 'Horn':['#514534',0.,.4], 'Stone':['#797d79',0.,.82],
 'Glass':['#d9e8ed',0.,.08], 'Crystal':['#b4d8dd',0.,.06], 'Ceramic':['#d7d8d0',0.,.24]}
static func defaults()->Dictionary:return {'version':1,'next_id':1,'active':'','items':[]}
const FAMILIES={
 "Blindfold":{"category":"Eyes","constructor":"soft_band","schema":"blindfold","parts":["Fabric","Trim","Knot","Tails"]},
 "Neck gaiter":{"category":"Neck","constructor":"soft_band","schema":"neck_gaiter","parts":["Fabric","Trim"]},
 "Botanical headpiece":{"category":"Head","constructor":"botanical_headpiece","schema":"botanical_headpiece","parts":["Band","Leaves","Petals","Centers","Horns"]},
 "Headset":{"category":"Ears","constructor":"headset","schema":"headset","parts":["Band","BandPadding","Cups","Pads","Yokes","Microphone","Grille"]},
 "Torso ornament":{"category":"Torso & Waist","constructor":"torso_ornament","schema":"torso_ornament","parts":["Body","Trim","Ornament","Fastener","Flap"]},
 "Hair fastener":{"category":"Hair","constructor":"hair_fastener","schema":"hair_fastener","parts":["Band","Trim","Ornaments","Chain"]},
 "Body adornment":{"category":"Torso & Waist","constructor":"body_adornment","schema":"body_adornment","parts":["Paths","Waistband","Connectors","Ornament"]},
 "Leg adornment":{"category":"Legs & Feet","constructor":"leg_adornment","schema":"leg_adornment","parts":["Band","Chain","Trim","Fastener","Ornaments"]},
 "Hand chain":{"category":"Hands","constructor":"hand_chain","schema":"hand_chain","parts":["Wrist","Ring","Chains","Charm"]},
 "Neckwear":{"category":"Neck","constructor":"neckwear","schema":"neckwear","parts":["Wrap","Tails","Trim","Clasp"]},
 "Toe rings":{"category":"Legs & Feet","constructor":"rings","schema":"toe_rings","parts":["Band","Setting","Stones","Prongs"]},
 "Nail ornaments":{"category":"Hands","constructor":"nails","schema":"nails","parts":["Plate","Trim","Stones"]},
 "Head wrap":{"category":"Head","constructor":"head_adornment","schema":"head_wrap","parts":["Fabric","Bands","Knot","Tails","Trim"]},
 "Headpiece":{"category":"Head","constructor":"head_adornment","schema":"headpiece","parts":["Band","Crest","Trim","Jewels"]},
 "Eyepatch":{"category":"Eyes","constructor":"eyegear","schema":"eyepatch","parts":["Body","Padding","Trim","Straps","Buckle"]},
 "Goggles":{"category":"Eyes","constructor":"eyegear","schema":"goggles","parts":["Frame","Lenses","Bridge","Padding","Trim","Straps","Buckle","Vents"]},
 "Glasses": {
  "category": "Eyes",
  "constructor": "glasses",
  "schema": "glasses",
  "parts": [
   "Frame",
   "Lenses",
   "Bridge",
   "Temples",
   "Tips",
   "Hinges",
   "Pads",
   "Accents"
  ]
 },
 "Sunglasses": {
  "category": "Eyes",
  "constructor": "glasses",
  "schema": "glasses",
  "parts": [
   "Frame",
   "Lenses",
   "Bridge",
   "Temples",
   "Tips",
   "Hinges",
   "Pads",
   "Accents"
  ]
 },
 "Monocle": {
  "category": "Eyes",
  "constructor": "glasses",
  "schema": "monocle",
  "parts": [
   "Frame",
   "Lenses",
   "Bridge",
   "Temples",
   "Tips",
   "Hinges",
   "Pads",
   "Accents",
   "Chain"
  ]
 },
 "Earrings": {
  "category": "Ears",
  "constructor": "earrings",
  "schema": "earrings",
  "parts": [
   "Frame",
   "Links",
   "Ornaments",
   "Backing"
  ]
 },
 "Necklace": {
  "category": "Neck",
  "constructor": "necklace",
  "schema": "necklace",
  "parts": [
   "Chain",
   "Pendant",
   "Beads",
   "Clasp"
  ]
 },
 "Rings": {
  "category": "Hands",
  "constructor": "rings",
  "schema": "rings",
  "parts": [
   "Band",
   "Setting",
   "Stones",
   "Prongs"
  ]
 },
 "Hat": {
  "category": "Head",
  "constructor": "hats",
  "schema": "hats",
  "parts": [
   "Crown",
   "Brim",
   "Band",
   "Seams",
   "Button"
  ]
 },
 "Mask": {
  "category": "Face",
  "constructor": "masks",
  "schema": "masks",
  "parts": [
   "Panel",
   "PanelFrame",
   "Body",
   "Straps",
   "Edges",
   "Seams",
   "Buckles",
   "Filters",
   "Vents",
   "Bridge",
   "Lenses",
   "Ornaments"
  ]
 },
 "Bracelet": {
  "category": "Wrists",
  "constructor": "bands",
  "schema": "bands",
  "parts": [
   "Band",
   "Beads",
   "Chain",
   "Ornaments",
   "Clasp",
   "Trim"
  ]
 },
 "Arm band": {
  "category": "Arms",
  "constructor": "bands",
  "schema": "bands",
  "parts": [
   "Band",
   "Beads",
   "Chain",
   "Ornaments",
   "Clasp",
   "Trim"
  ]
 },
 "Anklet": {
  "category": "Legs & Feet",
  "constructor": "bands",
  "schema": "bands",
  "parts": [
   "Band",
   "Beads",
   "Chain",
   "Ornaments",
   "Clasp",
   "Trim"
  ]
 },
 "Watch": {
  "category": "Wrists",
  "constructor": "watch",
  "schema": "watch",
  "parts": [
   "Band",
   "Beads",
   "Chain",
   "Ornaments",
   "Clasp",
   "Trim",
   "Case",
   "Dial",
   "Hands",
   "Glass",
   "Buttons"
  ]
 },
 "Piercing": {
  "category": "Face",
  "constructor": "piercing",
  "schema": "piercing",
  "parts": [
   "Metal",
   "Ornament"
  ]
 },
 "Belt": {
  "category": "Torso & Waist",
  "constructor": "belt",
  "schema": "belt",
  "parts": [
   "SlotEdges",
   "Keepers",
   "Band",
   "Buckle",
   "Trim",
   "Studs",
   "Chain"
  ]
 },
 "Hair ornament": {
  "category": "Hair",
  "constructor": "hair_ornament",
  "schema": "hair_ornament",
  "parts": [
   "Body",
   "Teeth",
   "Ornaments",
   "Ribbon"
  ]
 }
}
static func families(category:String)->Array:
 var result=[]
 for family in FAMILIES:
  if FAMILIES[family].category==category:result.append(family)
 return result
static func schema(family:String)->Array:
 if not FAMILIES.has(family):return []
 return JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/accessories/'+str(FAMILIES[family].schema)+'_schema.json'))
static func material_parts(family:String)->Array:return FAMILIES.get(family,{}).get('parts',[])
static func constructor(family:String)->String:return str(FAMILIES.get(family,{}).get('constructor',''))
static func shared_item(item:Dictionary)->bool:
 return item.family in ['Necklace','Hat','Mask','Belt','Goggles','Head wrap','Headpiece','Neckwear','Hair fastener','Blindfold','Neck gaiter'] or (item.family=='Botanical headpiece' and item.parameters.get('construction','')!='Ear flower') or (item.family=='Hair ornament' and item.parameters.get('construction','')=='Headband')
static func shared_control(item:Dictionary,c:Dictionary)->bool:
 return shared_item(item) or c.component in ['Bridge','Accents'] or (item.family=='Headset' and (str(c.id).begins_with('band_') or c.id=='construction')) or (item.family in ['Botanical headpiece','Hair ornament'] and c.id=='construction')
static func shared_material(item:Dictionary,part:String)->bool:
 return shared_item(item) or part in ['Bridge','Accents'] or (item.family=='Headset' and part in ['Band','BandPadding'])
static func upgrade_continuous_item(item:Dictionary)->void:
 if item.family=='Hair ornament':
  # Construction selects one whole headband versus side-mounted ornaments.
  # Older asymmetric edits stored it on only the chosen side, which made the
  # constructor emit Body while the UI still targeted Body_Left/Body_Right.
  var selected:Dictionary=item.side_parameters.get(str(item.side).to_lower(),{})
  if selected.has('construction'):item.parameters.construction=selected.construction
  for side in ['left','right']:item.side_parameters[side].erase('construction')
 if item.family=='Headset':
  var chosen:Dictionary=item.side_parameters.get(str(item.side).to_lower(),{})
  for c in schema(item.family):
   if shared_control(item,c):
    if chosen.has(c.id):item.parameters[c.id]=chosen[c.id]
    for side in ['left','right']:item.side_parameters[side].erase(c.id)
  return
 if item.symmetrical or item.family not in ['Blindfold','Neck gaiter','Botanical headpiece','Hair ornament'] or not shared_item(item):return
 var side=str(item.side);var selected:Dictionary=item.side_parameters.get(side.to_lower(),{});var construction=item.parameters.get('construction','')
 item.parameters.merge(selected,true)
 if not construction.is_empty():item.parameters.construction=construction
 for part in material_parts(item.family):
  if item.materials.has(part+'_'+side):item.materials[part]=item.materials[part+'_'+side].duplicate(true)
  for suffix in ['_Left','_Right']:item.materials[part+suffix]=item.materials[part].duplicate(true)
 item.side_parameters={'left':{},'right':{}};item.symmetrical=true
static func new_item(family:String,id:String)->Dictionary:
 var item={'id':id,'family':family,'name':family,'enabled':true,'materials_auto':true,'parameters':{},'side_parameters':{'left':{},'right':{}},'materials':{},'placement':{'position_mm':[0.,0.,0.],'rotation_deg':[0.,0.,0.],'scale':1.},'symmetrical':family not in ['Monocle','Eyepatch','Watch','Piercing','Hair ornament'],'side':'Left','detail':2}
 for c in schema(family):item.parameters[c.id]=c.default
 for part in material_parts(family):
  var type_='Cloth' if family=='Hair ornament' and part=='Ribbon' else 'Silver' if family=='Hair ornament' else 'Leather' if family=='Belt' and part=='Band' else 'Steel' if family=='Belt' else 'Cloth' if family in ['Hat','Mask'] else 'Silver' if family in ['Earrings','Necklace','Rings','Bracelet','Arm band','Anklet','Watch','Piercing'] else 'Glass' if part=='Lenses' else 'Rubber' if part=='Pads' else 'Plastic'
  if family in ['Glasses','Sunglasses','Monocle'] and part=='Tips':type_='Rubber'
  if family in ['Glasses','Sunglasses','Monocle'] and part=='Hinges':type_='Steel'
  if family=='Monocle' and part=='Chain':type_='Gold'
  if family=='Torso ornament':type_='Gold' if part in ['Body','Trim','Fastener'] else 'Crystal' if part=='Ornament' else 'Leather'
  if family=='Hair fastener':type_='Cloth' if part in ['Band','Trim'] else 'Gold'
  if family=='Body adornment':type_='Gold'
  if family=='Leg adornment':type_='Leather' if part=='Band' else 'Gold'
  if family=='Hand chain':type_='Gold'
  if family=='Neckwear':type_='Steel' if part=='Clasp' else 'Cloth'
  if family in ['Toe rings','Nail ornaments']:type_='Crystal' if part=='Stones' else 'Ceramic' if part=='Plate' else 'Silver'
  if family=='Head wrap':type_='Cloth'
  if family in ['Blindfold','Neck gaiter']:type_='Cloth'
  if family=='Botanical headpiece':type_='Horn' if part=='Horns' else 'Gold' if part=='Band' else 'Cloth'
  if family=='Headset':type_='Rubber' if part in ['Pads','BandPadding'] else 'Steel' if part in ['Yokes','Grille'] else 'Plastic'
  if family=='Headpiece':type_='Crystal' if part=='Jewels' else 'Gold'
  if family=='Eyepatch':type_='Leather' if part in ['Body','Trim'] else 'Cloth' if part=='Straps' else 'Rubber' if part=='Padding' else 'Steel'
  if family=='Goggles':type_='Glass' if part=='Lenses' else 'Rubber' if part=='Padding' else 'Cloth' if part=='Straps' else 'Plastic'
  if family=='Watch' and part=='Band':type_='Leather'
  elif family=='Watch' and part=='Dial':type_='Plastic'
  elif family=='Watch' and part=='Glass':type_='Glass'
  elif part=='Stones':type_='Crystal'
  elif family=='Mask' and part=='Panel':type_='Plastic'
  elif family=='Mask' and part=='PanelFrame':type_='Steel'
  elif family=='Mask' and part=='Lenses':type_='Glass'
  elif family=='Mask' and part=='Ornaments':type_='Gold'
  elif family=='Mask' and part in ['Straps','Filters','Vents','Buckles']:type_='Rubber' if part=='Straps' else 'Plastic'
  elif family=='Necklace' and part=='Beads':type_='Stone'
  var m=MATERIALS[type_];item.materials[part]={'type':type_,'color':m[0],'metallic':m[1],'roughness':m[2],'wear':.06}
 if family=='Botanical headpiece':
  item.materials.Leaves.color='#477343';item.materials.Petals.color='#bf7895';item.materials.Centers.color='#d8ad57'
 if family=='Belt':item.materials.Keepers=item.materials.Band.duplicate(true)
 for part in item.materials.keys():
  item.materials[part+'_Left']=item.materials[part].duplicate(true);item.materials[part+'_Right']=item.materials[part].duplicate(true)
 if family=='Sunglasses':item.parameters.lens_tint=.85;item.parameters.lens_transparency=.2
 if family=='Arm band':item.parameters.width=28.
 if family=='Anklet':item.parameters.width=7.
 if family=='Monocle':item.parameters.temples=false;item.parameters.nose_pads=false;item.parameters.frame_shape='Round';item.parameters.lens_width=38.;item.parameters.lens_height=38.
 return item
static func validate(value)->Dictionary:
 if not value is Dictionary or int(value.get('version',1))!=1:return {'ok':false,'error':'Invalid accessory collection.'}
 var out=defaults();out.next_id=maxi(1,int(value.get('next_id',1)));out.active=str(value.get('active',''))
 if not value.get('items',[]) is Array or value.get('items',[]).size()>64:return {'ok':false,'error':'Accessory collection limit is 64.'}
 var ids={}
 for raw in value.get('items',[]):
  if not raw is Dictionary:return {'ok':false,'error':'Invalid accessory item.'}
  var family=str(raw.get('family',''));var id=str(raw.get('id',''))
  if schema(family).is_empty() or not id.is_valid_identifier() or ids.has(id):return {'ok':false,'error':'Unknown accessory family or duplicate item identifier.'}
  for field in ['parameters','side_parameters','materials','placement']:
   if not raw.get(field,{}) is Dictionary:return {'ok':false,'error':'Invalid accessory parameter object.'}
  ids[id]=true;var item=new_item(family,id);item.random_step=maxi(0,int(raw.get('random_step',0)));item.name=str(raw.get('name',family)).left(80);item.materials_auto=bool(raw.get('materials_auto',true));item.enabled=bool(raw.get('enabled',true));item.symmetrical=bool(raw.get('symmetrical',true));item.side='Right' if raw.get('side','Left')=='Right' else 'Left'
  for c in schema(family):
   var v=raw.get('parameters',{}).get(c.id,c.default)
   if c.type=='float':
    if not (v is int or v is float) or not is_finite(float(v)):return {'ok':false,'error':'Invalid accessory dimension.'}
    item.parameters[c.id]=clampf(float(v),float(c.min),float(c.max))
   elif c.type=='profile':
    if not v is Array or v.size()!=8:return {'ok':false,'error':'Invalid accessory profile.'}
    var points=[]
    for number in v:
     if not (number is float or number is int) or not is_finite(float(number)):return {'ok':false,'error':'Invalid profile point.'}
     points.append(clampf(float(number),.45,1.5))
    item.parameters[c.id]=points
   elif c.type=='bool':item.parameters[c.id]=bool(v)
   elif c.type=='enum':item.parameters[c.id]=v if v in c.options else c.default
  if family=='Belt' and not raw.get('parameters',{}).has('keepers'):item.parameters.keepers=false
  if family in ['Glasses','Sunglasses','Monocle'] and not raw.get('parameters',{}).has('hinges'):item.parameters.hinges=false
  for side in ['left','right']:
   var side_values=raw.get('side_parameters',{}).get(side,{})
   if not side_values is Dictionary:return {'ok':false,'error':'Invalid accessory side parameters.'}
   for c in schema(family):
    if not side_values.has(c.id):continue
    var v=side_values[c.id]
    if c.type=='float':
     if not (v is int or v is float) or not is_finite(float(v)):return {'ok':false,'error':'Invalid accessory side dimension.'}
     item.side_parameters[side][c.id]=clampf(float(v),float(c.min),float(c.max))
    elif c.type=='profile':
     if not v is Array or v.size()!=8:return {'ok':false,'error':'Invalid side profile.'}
     var points=[]
     for number in v:
      if not (number is float or number is int) or not is_finite(float(number)):return {'ok':false,'error':'Invalid profile point.'}
      points.append(clampf(float(number),.45,1.5))
     item.side_parameters[side][c.id]=points
    elif c.type=='bool':item.side_parameters[side][c.id]=bool(v)
    elif c.type=='enum':item.side_parameters[side][c.id]=v if v in c.options else c.default
  for part in item.materials:
   var m=raw.get('materials',{}).get(part,{})
   if not m is Dictionary:continue
   var type_=str(m.get('type',item.materials[part].type));item.materials[part].type=type_ if MATERIALS.has(type_) else 'Plastic'
   var color=str(m.get('color',item.materials[part].color))
   if Color.html_is_valid(color):item.materials[part].color=color
   item.materials[part].manual_roughness=bool(m.get('manual_roughness',false))
   for key in ['metallic','roughness','wear']:
    var n=m.get(key,item.materials[part][key])
    if (n is int or n is float) and is_finite(float(n)):item.materials[part][key]=clampf(float(n),0.,1.)
  if family in ['Glasses','Sunglasses','Monocle']:
   for suffix in ['', '_Left', '_Right']:
    if not raw.get('materials',{}).has('Tips'+suffix) and raw.get('materials',{}).has('Temples'+suffix):item.materials['Tips'+suffix]=item.materials['Temples'+suffix].duplicate(true)
  var place=raw.get('placement',{})
  for key in ['position_mm','rotation_deg']:
   var a=place.get(key,[0.,0.,0.])
   if not a is Array or a.size()!=3:return {'ok':false,'error':'Invalid accessory placement.'}
   for i in 3:
    if not (a[i] is int or a[i] is float) or not is_finite(float(a[i])):return {'ok':false,'error':'Invalid accessory placement number.'}
    item.placement[key][i]=clampf(float(a[i]),-150. if key=='position_mm' else -180.,150. if key=='position_mm' else 180.)
  var scale_value=place.get('scale',1.)
  if not (scale_value is float or scale_value is int) or not is_finite(float(scale_value)):return {'ok':false,'error':'Invalid accessory scale.'}
  item.placement.scale=clampf(float(scale_value),.5,2.);item.detail=clampi(int(raw.get('detail',2)),0,2);upgrade_continuous_item(item);out.items.append(item)
 return {'ok':true,'data':out}

static func presets(family:String='Glasses')->Dictionary:
 if family=='Monocle':return {'Plain round monocle':{},'Fine retaining chain':{'chain_enabled':true},'Cord monocle':{'chain_enabled':true,'chain_style':'Cord','chain_wire':1.2},'Oval antique monocle':{'chain_enabled':true,'frame_shape':'Oval','lens_height':46.,'frame_thickness':2.8},'Square chain monocle':{'chain_enabled':true,'frame_shape':'Square','corner_roundness':.25,'chain_link':6.}}
 if family=='Torso ornament':return {'Oval brooch':{},'Floral brooch':{'profile':'Flower','width':45.,'length':45.},'Shield badge':{'construction':'Badge','profile':'Shield','ornament_profile':'Star','depth':2.},'Name badge':{'construction':'Badge','profile':'Rectangle','width':65.,'length':25.,'ornament_profile':'Bar'},'Belt pouch':{'construction':'Pouch','profile':'Rectangle','height':.18,'offset':100.,'width':75.,'length':100.,'depth':28.,'ornament':false},'Rounded pouch':{'construction':'Pouch','profile':'Oval','height':.15,'offset':110.,'width':70.,'length':85.,'depth':25.,'ornament':false}}
 if family=='Hair fastener':return {'Bun hair sticks':{'construction':'Hair sticks','quantity':2.,'trim':false},'Soft scrunchie':{},'Thin hair tie':{'construction':'Hair tie','width':4.,'thickness':2.,'trim':false},'Metal hair cuff':{'construction':'Cuff','quantity':1.,'width':16.},'Braid beads':{'target':'Braid','construction':'Beads','quantity':5.,'spacing':30.,'position':.25,'width':12.},'Faceted braid beads':{'target':'Braid','construction':'Beads','bead_shape':'Faceted','quantity':4.,'width':10.,'position':.35},'Linked hair cuffs':{'construction':'Linked cuffs','quantity':3.,'spacing':35.,'width':8.}}
 if family=='Body adornment':return {'Shoulder body chain':{},'V body chain':{'layout':'V front','ornament':true},'Crossed body chain':{'layout':'Crossed front','front_spread':.8},'Leather harness':{'construction':'Leather straps','strap_width':22.,'waist_width':25.},'Crossed fabric straps':{'construction':'Fabric straps','layout':'Crossed front','strap_width':28.,'waist_width':35.},'Narrow shoulder straps':{'construction':'Leather straps','strap_width':9.,'waistband':false,'connectors':false}}
 if family=='Leg adornment':return {'Thigh band':{},'Calf band':{'region':'Calf','width':35.},'Ankle wrap':{'region':'Ankle','construction':'Spiral wrap','turns':3.,'span':65.,'width':28.},'Crossed leg straps':{'construction':'Crossed straps','span':160.,'width':12.,'turns':2.},'Draped leg chain':{'construction':'Chain','region':'Thigh','span':80.,'turns':2.,'trim':false},'Studded thigh band':{'ornaments':true,'ornament_count':16.,'width':40.}}
 if family=='Hand chain':return {'Fine hand chain':{},'Triple hand chain':{'strands':3.,'spread':12.,'charm':false},'Oval centerpiece':{'charm_shape':'Oval','charm_size':14.,'strands':2.},'Diamond centerpiece':{'charm_shape':'Diamond','charm_size':12.,'finger':'Ring'},'Simple linked bracelet':{'charm':false,'link_size':3.,'wire':.45}}
 if family=='Neckwear':return {'Soft draped scarf':{},'Long scarf':{'length_cm':48.,'tail_length':340.,'tail_width':75.,'tail_stagger':65.},'Close neck wrap':{'length_cm':32.,'width':65.,'tail_length':100.,'tail_width':45.},'Loop scarf':{'construction':'Loop scarf','length_cm':57.,'wraps':2.,'width':70.,'tails':false},'Decorative collar':{'construction':'Decorative collar','width':28.,'tails':false,'fold_depth':0.,'thickness':2.,'clasp':true},'Flared collar':{'construction':'Decorative collar','width':65.,'tails':false,'collar_flare':.75,'fold_depth':0.,'thickness':2.5,'clasp':true}}
 if family=='Toe rings':return {'Plain toe band':{},'Narrow flat band':{'band_width':1.5,'cross_section':'Flat'},'Domed toe ring':{'band_width':4.,'crown':.8},'Small gem':{'setting':true,'gems':true,'gem_size':3.,'setting_size':4.,'setting_height':1.},'Big toe signet':{'toe':'Big','setting':true,'setting_shape':'Signet','setting_size':7.,'band_width':4.}}
 if family=='Nail ornaments':return {'Rounded cap':{},'Square tip':{'profile':'Square','extension':5.},'Almond extension':{'profile':'Almond','extension':12.,'length':95.},'Pointed claw':{'profile':'Pointed','extension':22.,'curvature':.65,'edge_trim':true},'Gem row':{'gems':true,'gem_count':3.,'edge_trim':true},'Matching set':{'finger':'All','profile':'Almond','extension':6.,'gems':true,'gem_count':1.}}
 if family=='Botanical headpiece':return {'Flower crown':{},'Laurel leaves':{'construction':'Leaf crown','ornament_count':16.,'ornament_size':26.},'Curved horns':{'construction':'Horn headband'},'Long horns':{'construction':'Horn headband','horn_length':135.,'horn_curve':1.},'Ear flower':{'construction':'Ear flower','ornament_size':32.}}
 if family=='Blindfold':return {'Tied cloth':{},'Wide wrap':{'width':44.,'fold_depth':3.},'Slim band':{'width':20.,'tails':false,'knot':false}}
 if family=='Neck gaiter':return {'Soft neck gaiter':{},'Tall gaiter':{'width':110.,'fold_depth':3.},'Thin neck band':{'width':35.,'thickness':.5,'fold_depth':.4}}
 if family=='Headset':return {'Studio headphones':{},'Slim headphones':{'cup_width':32.,'cup_height':40.,'cup_depth':10.,'band_width':12.},'Microphone headset':{'construction':'Mic headset'},'Compact earpiece':{'construction':'Earpiece','cup_depth':12.,'mic_size':.6}}
 if family=='Head wrap':return {'Tied bandana':{},'Folded headband':{'construction':'Headband','wrap_width':32.,'knot':false,'tails':false,'coverage':.5},'Durag':{'construction':'Durag','tail_length':155.,'tail_width':55.,'tail_spread':5.,'fold_depth':.8},'Layered turban':{'construction':'Turban','layers':6.,'wrap_width':65.,'fold_direction':.65,'knot':false,'tails':false},'Side knot wrap':{'construction':'Turban','layers':3.,'wrap_width':75.,'knot_angle':10.,'tail_length':110.,'tail_spread':32.}}
 if family=='Headpiece':return {'Arched tiara':{},'Low diadem':{'peak_height':18.,'peak_count':7.,'jewel_size':4.},'Royal crown':{'construction':'Crown','peak_height':50.,'peak_count':8.,'jewel_count':8.,'band_height':14.},'Rounded crest':{'construction':'Crown','peak_roundness':.5,'peak_height':30.,'peak_count':6.},'Simple circlet':{'construction':'Crown','crest':false,'jewels':false,'band_height':6.}}
 if family=='Eyepatch':return {'Leather shield':{},'Soft cloth oval':{'construction':'Cloth','profile':'Oval','thickness':.8,'curvature':3.,'edge_width':.7},'Padded patch':{'construction':'Padded','padding':true,'curvature':8.,'padding_width':4.},'Rigid decorative':{'construction':'Rigid','profile':'Rectangle','thickness':2.5,'roundness':.55,'strap_layout':'Double'}}
 if family=='Goggles':return {'Compact twin':{},'Vented twin':{'ventilation':true,'depth':20.,'vent_count':4},'Round goggles':{'profile':'Round','width':48.,'height':48.,'depth':18.},'Wide visor':{'construction':'Single visor','profile':'Rectangle','width':145.,'height':55.,'roundness':.6,'curvature':10.},'Tinted sport':{'profile':'Rectangle','width':62.,'height':37.,'lens_tint':.85,'lens_transparency':.25,'depth':8.,'strap_width':18.},'Large protective':{'construction':'Single visor','profile':'Shield','width':155.,'height':68.,'curvature':14.,'strap_layout':'Double','depth':20.}}
 if family=='Hair ornament':return {'Simple barrette':{},'Beaded clip':{'ornaments':true,'ornament_count':5.},'Hairpin':{'construction':'Hairpin','length':70.,'width':6.,'teeth':false},'Headband':{'construction':'Headband','width':12.,'teeth':false,'tilt':0.},'Fabric bow':{'construction':'Bow','length':60.,'width':28.,'ribbon':true,'teeth':false,'tilt':0.},'Hair ring':{'construction':'Hair ring','length':18.,'width':8.,'teeth':false}}
 if family=='Belt':return {'Leather belt':{},'Punched strap':{'slots':true},'Wide belt':{'width':65.,'buckle_height':65.,'buckle_width':60.},'Oval buckle':{'buckle_shape':'Oval','buckle_width':55.,'buckle_height':42.},'Studded belt':{'studs':true,'stud_size':6.},'Waist chain':{'construction':'Waist chain','buckle':false,'edge_trim':false},'Side chain':{'drop_chain':true,'drop_chain_depth':120.},'Fabric sash':{'construction':'Fabric sash','width':100.,'buckle':false,'edge_trim':false,'front_drop':25.}}
 if family=='Piercing':return {'Nostril stud':{},'Nostril to ear chain':{'construction':'Facial chain','chain_end':'Ear lobe','ornament_size':2.5},'Brow to ear chain':{'construction':'Facial chain','site':'Eyebrow','chain_end':'Ear lobe','chain_drop':25.,'ornament_size':2.5},'Nostril hoop':{'construction':'Hoop','ornament':false,'diameter':8.},'Septum ring':{'site':'Septum','construction':'Open ring','diameter':10.},'Brow bar':{'site':'Eyebrow','construction':'Curved bar','diameter':12.,'angle':30.},'Lip ring':{'site':'Lower lip','construction':'Hoop','diameter':10.,'ornament':false},'Gem stud':{'ornament_shape':'Gem','ornament_size':4.}}
 if family=='Watch':return {'Classic round':{},'Square dial':{'case_shape':'Square','case_width':32.,'case_height':32.},'Dress rectangle':{'case_shape':'Rectangle','case_width':26.,'case_height':39.,'case_thickness':5.},'Digital':{'case_shape':'Rectangle','face_style':'Digital','case_width':38.,'case_height':32.,'construction':'Solid band'},'Minimal':{'face_style':'Minimal','case_width':40.,'case_height':40.,'case_thickness':5.},'Octagonal sport':{'case_shape':'Octagonal','case_width':44.,'case_height':44.,'construction':'Woven band','bezel_width':3.}}
 if family in ['Bracelet','Arm band','Anklet']:return {'Plain band':{},'Open cuff':{'construction':'Open cuff','width':18.,'opening':.25},'Beaded':{'construction':'Beads','bead_size':6.,'bead_count':24.},'Linked chain':{'construction':'Chain','link_size':7.},'Leather strap':{'construction':'Leather strap','clasp':true,'width':12.},'Woven band':{'construction':'Woven band','width':15.,'edge_trim':true},'Decorated cuff':{'construction':'Open cuff','ornaments':true,'ornament_count':3.,'ornament_shape':'Faceted','width':20.}}
 if family=='Mask':return {'Cowboy bandana':{'construction':'Bandana','front_drop':160.,'drape':.6,'seam':false,'rear_tie':true},'Mesh-front mask':{'construction':'Rigid lower face','panel_style':'Mesh insert','filters':false,'vents':false},'Plate-front mask':{'construction':'Rigid lower face','panel_style':'Solid plate','filters':false,'vents':false},'Full face shell':{'construction':'Full face rigid','height':190.,'depth':6.,'seam':false,'fastening':'Head straps'},'Lensed full face':{'construction':'Full face rigid','height':190.,'depth':6.,'seam':false,'eye_lenses':true,'fastening':'Head straps'},'Decorative eye mask':{'construction':'Decorative eye mask','height':100.,'depth':6.,'seam':false,'ornaments':true},'Fitted cloth':{},'Pleated cloth':{'construction':'Pleated cloth','pleat_depth':3.,'seam':false,'nose_bridge':true},'Rigid half mask':{'construction':'Rigid lower face','thickness':3.,'depth':12.,'fastening':'Head straps'},'Dual filter':{'construction':'Respirator','filters':true,'vents':true,'depth':16.,'thickness':3.,'fastening':'Double straps','buckles':true}}
 if family=='Hat':return {'Baseball cap':{'construction':'Cap','crown_shape':'Dome','crown_height':100.,'brim_width':65.,'button':true,'band':false},'Fitted beanie':{'construction':'Beanie','crown_height':120.,'brim':false,'band_width':28.,'band_height':0.,'fold_depth':2.},'Bucket hat':{'crown_shape':'Flat','crown_height':95.,'crown_taper':.18,'brim_width':48.,'brim_angle':-25.},'Wide brim':{'crown_shape':'Flat','crown_height':105.,'brim_width':100.,'brim_curve':.1},'Cowboy':{'crown_shape':'Creased','crown_height':130.,'brim_width':100.,'brim_curve':.7},'Pinched crown':{'crown_shape':'Pinched','crown_height':115.,'brim_width':55.,'crown_taper':.2}}
 if family=='Rings':return {'Plain band':{},'Wide domed band':{'band_width':7.,'crown':.8},'Grooved band':{'cross_section':'Grooved','band_width':5.},'Solitaire':{'setting':true,'gems':true,'gem_size':6.,'setting_height':3.},'Signet':{'setting':true,'setting_shape':'Signet','setting_size':12.,'band_width':5.},'Three stones':{'setting':true,'gems':true,'gem_count':3.,'gem_size':4.},'Thumb ring':{'finger':'Thumb','band_width':6.}}
 if family=='Necklace':return {'Fine pendant':{'construction':'Chain','length_cm':48.,'thickness':1.1},'Plain chain':{'pendant':false,'construction':'Chain','thickness':2.2,'link_size':7.},'Beaded necklace':{'construction':'Beads','pendant':false,'bead_count':55.,'bead_size':6.},'Cord and locket':{'construction':'Cord','pendant_shape':'Locket','pendant_size':24.,'thickness':2.},'Close choker':{'construction':'Choker','length_cm':32.,'pendant':false,'thickness':5.},'Dog tag':{'construction':'Chain','length_cm':62.,'pendant_shape':'Dog tag','pendant_size':28.,'pendant_thickness':2.}}
 if family=='Earrings':return {'Fine hoop':{'earring_type':'Hoop','diameter':25.,'thickness':1.},'Pearl stud':{'earring_type':'Stud','ornament_shape':'Pearl','ornament_size':7.},'Huggie':{'earring_type':'Huggie','diameter':9.,'thickness':2.},'Linked drop':{'earring_type':'Drop','links':true,'ornaments':true,'drop_length':42.,'ornament_shape':'Drop'},'Sculpted cuff':{'earring_type':'Cuff','ear_height':25.,'diameter':13.,'thickness':3.,'curvature':.73,'profile':'Flat'},'Ear tunnel':{'earring_type':'Tunnel','diameter':8.,'thickness':2.},'Industrial bar':{'earring_type':'Industrial','ear_height':25.,'diameter':25.,'thickness':1.4}}
 return {
  'Small round':{'frame_shape':'Round','lens_width':39.,'lens_height':39.,'frame_thickness':1.1},
  'Thin rectangular':{'frame_shape':'Rectangle','lens_width':53.,'lens_height':30.,'frame_thickness':.8,'corner_roundness':.25},
  'Thick square':{'frame_shape':'Square','lens_width':49.,'lens_height':43.,'frame_thickness':4.,'rim_profile':'Squared'},
  'Aviator':{'frame_shape':'Aviator','lens_width':57.,'lens_height':43.,'frame_thickness':.8,'double_bridge':true,'lens_tint':.85,'lens_transparency':.2},
  'Rimless':{'rim_coverage':0.,'lens_width':50.,'lens_height':32.,'frame_shape':'Rectangle','temple_thickness':1.,'bridge_thickness':1.},
  'Cat-eye':{'frame_shape':'Cat-eye','lens_width':53.,'lens_height':34.,'frame_thickness':2.8,'upper_curve':.3},
  'Oversized sunglasses':{'frame_shape':'Square','lens_width':64.,'lens_height':52.,'frame_thickness':3.5,'lens_tint':.9,'lens_transparency':.15},
  'Half rim':{'frame_shape':'Rectangle','rim_coverage':.5,'lens_width':52.,'lens_height':34.,'frame_thickness':1.1},
  'Browline':{'frame_shape':'Browline','lens_width':50.,'lens_height':37.,'brow_bar':true,'frame_thickness':1.2,'rim_accents':true},
  'Narrow wrap':{'frame_shape':'Rectangle','lens_width':58.,'lens_height':24.,'frame_curvature':12.,'corner_roundness':.7,'temple_curve':9.}}

static func apply_preset(item:Dictionary,name_:String)->void:
 item.parameters=new_item(item.family,item.id).parameters;item.parameters.merge(presets(item.family).get(name_,{}),true);item.side_parameters={'left':{},'right':{}}
 var changes={}
 if item.family in ['Bracelet','Arm band','Anklet','Watch','Piercing']:changes.Band='Leather' if item.parameters.construction=='Leather strap' else 'Cloth' if item.parameters.construction=='Woven band' else 'Silver'
 if item.family=='Hair ornament':changes.Body='Cloth' if item.parameters.construction=='Bow' else 'Silver'
 if item.family=='Belt':
  changes.Band='Cloth' if item.parameters.construction=='Fabric sash' else 'Leather';changes.Keepers=changes.Band
 if item.family=='Monocle':changes.Chain='Leather' if item.parameters.get('chain_style','Linked')=='Cord' else 'Gold'
 if item.family=='Torso ornament':
  for part in ['Body','Flap']:changes[part]='Leather' if item.parameters.construction=='Pouch' else 'Gold'
 if item.family=='Hair fastener':changes.Band='Cloth' if item.parameters.construction in ['Hair tie','Scrunchie'] else 'Ceramic' if item.parameters.construction=='Beads' else 'Gold';changes.Trim=changes.Band
 if item.family=='Body adornment':changes.Paths='Leather' if item.parameters.construction=='Leather straps' else 'Cloth' if item.parameters.construction=='Fabric straps' else 'Gold';changes.Waistband=changes.Paths
 if item.family=='Neckwear':changes.Wrap='Leather' if item.parameters.construction=='Decorative collar' else 'Cloth';changes.Tails=changes.Wrap;changes.Trim=changes.Wrap
 if item.family=='Eyepatch':changes.Body='Cloth' if item.parameters.construction=='Cloth' else 'Plastic' if item.parameters.construction=='Rigid' else 'Leather'
 if item.family=='Mask':changes.Body='Plastic' if item.parameters.construction in ['Rigid lower face','Respirator','Full face rigid','Decorative eye mask'] else 'Cloth';changes.Straps='Cloth' if item.parameters.construction=='Bandana' else 'Rubber'
 elif item.family=='Earrings' and name_=='Pearl stud':changes.Ornaments='Ceramic'
 elif item.family=='Necklace' and item.parameters.construction=='Cord':changes.Chain='Leather'
 if item.family=='Mask':changes.Panel='Steel' if item.parameters.get('panel_style','None')=='Mesh insert' else 'Plastic'
 for part in changes:
  var type_=changes[part];var m=MATERIALS[type_]
  for key in [part,part+'_Left',part+'_Right']:
   if item.materials.has(key):item.materials[key].merge({'type':type_,'color':m[0],'metallic':m[1],'roughness':m[2]},true)

static func category_for(family:String)->String:
 for category in CATEGORIES:
  if family in families(category):return category
 return 'Eyes'

static func construction_materials(item:Dictionary)->void:
 if not item.get('materials_auto',true):return
 var sides=['Left','Right'] if item.symmetrical else [item.side]
 if item.family in ['Necklace','Hat','Mask','Belt','Goggles','Head wrap','Headpiece','Neckwear','Hair fastener']:sides=['']
 for side in sides:
  var parameters:Dictionary=item.parameters.duplicate()
  if side!='':parameters.merge(item.side_parameters.get(side.to_lower(),{}),true)
  var construction=str(parameters.get('construction',''));var part='';var type_=''
  if item.family in ['Bracelet','Arm band','Anklet','Watch']:part='Band';type_='Leather' if construction=='Leather strap' else 'Cloth' if construction=='Woven band' else 'Silver'
  elif item.family=='Monocle':part='Chain';type_='Leather' if parameters.get('chain_style','Linked')=='Cord' else 'Gold'
  elif item.family=='Belt':part='Band';type_='Cloth' if construction=='Fabric sash' else 'Leather'
  elif item.family=='Hair fastener':part='Band';type_='Cloth' if construction in ['Hair tie','Scrunchie'] else 'Ceramic' if construction=='Beads' else 'Gold'
  elif item.family=='Neckwear':part='Wrap';type_='Leather' if construction=='Decorative collar' else 'Cloth'
  elif item.family=='Eyepatch':part='Body';type_='Cloth' if construction=='Cloth' else 'Plastic' if construction=='Rigid' else 'Leather'
  elif item.family=='Mask':part='Body';type_='Plastic' if construction in ['Rigid lower face','Respirator','Full face rigid','Decorative eye mask'] else 'Cloth'
  elif item.family=='Hair ornament':part='Body';type_='Cloth' if construction=='Bow' else 'Silver'
  elif item.family=='Necklace':part='Chain';type_='Leather' if construction=='Cord' else 'Silver'
  if item.family=='Neckwear':
   for cloth_part in ['Tails','Trim']:
    if item.materials.has(cloth_part):
     var cloth_material=MATERIALS[type_];item.materials[cloth_part].merge({'type':type_,'color':cloth_material[0],'metallic':cloth_material[1],'roughness':cloth_material[2]},true)
  if item.family=='Hair fastener' and item.materials.has('Trim'):
   var cloth_material=MATERIALS[type_];item.materials.Trim.merge({'type':type_,'color':cloth_material[0],'metallic':cloth_material[1],'roughness':cloth_material[2]},true)
  if item.family=='Torso ornament':
   type_='Leather' if construction=='Pouch' else 'Gold'
   for body_part in ['Body','Flap']:
    var body_key=body_part+('_'+side if side!='' else '');var body_material=MATERIALS[type_]
    if item.materials.has(body_key):item.materials[body_key].merge({'type':type_,'color':body_material[0],'metallic':body_material[1],'roughness':body_material[2]},true)
    if item.symmetrical and item.materials.has(body_part):item.materials[body_part].merge({'type':type_,'color':body_material[0],'metallic':body_material[1],'roughness':body_material[2]},true)
  if item.family=='Body adornment':
   type_='Leather' if construction=='Leather straps' else 'Cloth' if construction=='Fabric straps' else 'Gold'
   for body_part in ['Paths','Waistband']:
    var body_key=body_part+('_'+side if side!='' else '');var body_material=MATERIALS[type_]
    if item.materials.has(body_key):item.materials[body_key].merge({'type':type_,'color':body_material[0],'metallic':body_material[1],'roughness':body_material[2]},true)
    if item.symmetrical and item.materials.has(body_part):item.materials[body_part].merge({'type':type_,'color':body_material[0],'metallic':body_material[1],'roughness':body_material[2]},true)
  if item.family=='Belt':
   var keeper_material=MATERIALS[type_]
   for keeper_key in ['Keepers','Keepers_Left','Keepers_Right']:
    if item.materials.has(keeper_key):item.materials[keeper_key].merge({'type':type_,'color':keeper_material[0],'metallic':keeper_material[1],'roughness':keeper_material[2]},true)
  if item.family=='Mask':
   var tie_material=MATERIALS['Cloth' if construction=='Bandana' else 'Rubber']
   for tie_key in ['Straps','Straps_Left','Straps_Right']:
    if item.materials.has(tie_key):item.materials[tie_key].merge({'type':'Cloth' if construction=='Bandana' else 'Rubber','color':tie_material[0],'metallic':tie_material[1],'roughness':tie_material[2]},true)
   var panel_type='Steel' if parameters.get('panel_style','None')=='Mesh insert' else 'Plastic';var panel_material=MATERIALS[panel_type]
   for panel_key in ['Panel','Panel_Left','Panel_Right']:
    if item.materials.has(panel_key):item.materials[panel_key].merge({'type':panel_type,'color':panel_material[0],'metallic':panel_material[1],'roughness':panel_material[2]},true)
  if part=='':continue
  var m=MATERIALS[type_];var key=part+('_'+side if side!='' else '')
  if item.materials.has(key):item.materials[key].merge({'type':type_,'color':m[0],'metallic':m[1],'roughness':m[2]},true)
  if item.symmetrical and item.materials.has(part):item.materials[part].merge({'type':type_,'color':m[0],'metallic':m[1],'roughness':m[2]},true)

static func material_construction(item:Dictionary,part:String,type_:String)->bool:
 # Only compatible lower-face layouts: never silently remove full-face coverage.
 if item.family!='Mask' or part.trim_suffix('_Left').trim_suffix('_Right')!='Body':return false
 var current=str(item.parameters.construction);var target=current
 if type_ in ['Cloth','Leather'] and current=='Rigid lower face':target='Fitted cloth'
 elif type_ in ['Gold','Silver','Copper','Bronze','Brass','Steel','Titanium','Plastic','Wood','Bone','Horn','Stone','Glass','Crystal','Ceramic'] and current in ['Fitted cloth','Pleated cloth']:target='Rigid lower face'
 if target==current:return false
 item.parameters.construction=target
 return true
