extends RefCounted
## Small semantic controls layered over preserved legacy profile data.
const SPECS={
 'arms':[['thickness','Overall arm thickness',-.55,1.8],['shoulders','Shoulders / deltoids',-.5,2.0],['biceps','Biceps',-.5,4.5],['triceps','Triceps',-.5,4.5],['forearms','Forearms',-.5,4.5],['wrist_size','Wrist size',-.6,1.5],['tissue','Arm / shoulder: soft → muscular',0.,1.]],
 'legs':[['thickness','Overall leg thickness',-.55,1.8],['quads','Quadriceps',-.5,4.5],['hamstrings','Hamstrings',-.5,4.5],['calves','Calves',-.5,4.5],['tissue','Leg tissue: soft → muscular',0.,1.]],
 'torso':[['shoulder_separation','Shoulder separation width',-.5,1.5],['leg_separation','Leg separation',-.5,1.],['leg_length','Leg length (shorter ↔ longer)',-.8,.8],['chest','Chest / pectoral volume',-.5,1.5],['chest_width','Ribcage width',-.4,1.],['breast_size','Breast size',-1.,1.],['breast_firmness','Breast firmness',-1.,1.],['breast_shape','Legacy breast fullness',-.8,.8],['breast_height','Breast tip height',-.7,.7],['breast_separation','Breast separation',-1.,1.],['breast_side_size','Breast side size',-1.,1.],['back_depth','Mid-back thickness',-.4,1.2],['lower_back','Lower back size',-.4,1.2],['hips','Pelvic breadth',-.4,2.6],['hip_reach','Hip lower reach',0.,3.],['glutes','Glute projection',-.4,1.6],['glute_down','Glute downward projection',0.,1.5],['waist','Waist width',-.7,3.],['waist_falloff','Waist falloff',-1.,2.],['abdomen','Abdomen fullness',-.5,1.8],['belly','Belly size',-.5,1.8],['belly_height','Belly height',-1.,1.],['belly_falloff','Belly falloff',-1.,2.],['back','Back / lats breadth',-.5,1.5],['fat','Torso fat coverage',0.,1.]],
 'neck':[['thickness','Neck thickness',-.5,1.2],['definition','Neck muscle definition',0.,1.],['traps_size','Traps size',-.5,1.8],['traps_definition','Traps definition',0.,1.]]}
const TISSUE_REGIONS={'arms':['Shoulders','Biceps','Triceps','Forearms'],'legs':['Quadriceps','Hamstrings','Calves'],'torso':['Chest','Abdomen','Back','Glutes']}
const SECTION_KEYS={
 'Chest':['chest','chest_width','breast_size','breast_height','breast_separation','breast_side_size','breast_firmness'],
 'Back':['back','back_depth','lower_back'],
 'Torso':['waist','waist_falloff','abdomen','belly','belly_height','belly_falloff','fat'],
 'Hips':['hips','hip_reach','glutes','glute_down']}
const SECTION_TISSUE={'Chest':'Chest','Back':'Back','Torso':'Abdomen','Hips':'Glutes'}
static func reset_section(config:Dictionary,section:String)->void:
 if not SECTION_KEYS.has(section):return
 if not config.has('limb_controls'):config.limb_controls=defaults()
 if not config.limb_controls.has('torso'):config.limb_controls.torso=defaults().torso
 var neutral:Dictionary=defaults().torso
 for key in SECTION_KEYS[section]:config.limb_controls.torso[key]=neutral[key]
 # Legacy profiles may span several sections. A local reset must not erase
 # another section's saved shape; the explicitly global button still can.
 config.limb_controls.torso.get('regions',{}).erase(SECTION_TISSUE[section])

static func defaults()->Dictionary:
 var out={'version':2,'arms':{'target':'Both'},'legs':{'target':'Both'},'neck':{},'torso':{}}
 for group in ['arms','legs']:
  for side in ['left','right']:
   out[group][side]={}
   for spec in SPECS[group]:out[group][side][spec[0]]=-1. if spec[0]=='tissue' else 0.
 for spec in SPECS.torso:out.torso[spec[0]]=0.
 for group in TISSUE_REGIONS:
  if group=='torso':out.torso.regions={}
  else:
   for side in ['left','right']:out[group][side].regions={}
 for spec in SPECS.neck:out.neck[spec[0]]=-1. if 'definition' in spec[0] else 0.
 return out
static func validate(raw)->Dictionary:
 if not raw is Dictionary:return {'ok':false,'error':'Invalid anatomical controls.'}
 var out=defaults()
 for group in SPECS:
  if not raw.get(group,{}) is Dictionary:return {'ok':false,'error':'Invalid anatomical region.'}
  var sides=['left','right'] if group in ['arms','legs'] else [group]
  if group in ['arms','legs']:out[group].target=str(raw.get(group,{}).get('target','Both')) if raw.get(group,{}).get('target','Both') in ['Both','Left','Right'] else 'Both'
  for side in sides:
   var values=raw.get(group,{}).get(side,{}) if group in ['arms','legs'] else raw.get(group,{})
   if not values is Dictionary:return {'ok':false,'error':'Invalid anatomical side.'}
   for spec in SPECS[group]:
    var fallback=-1. if spec[0]=='tissue' or 'definition' in spec[0] else 0.;var n=values.get(spec[0],fallback)
    if not (n is int or n is float) or not is_finite(float(n)):return {'ok':false,'error':'Invalid anatomical value.'}
    var value=clampf(float(n),-1. if fallback<0. else float(spec[2]),float(spec[3]))
    if group not in ['arms','legs']:out[group][spec[0]]=value
    else:out[group][side][spec[0]]=value
   if group in TISSUE_REGIONS:
    var regions=values.get('regions',{})
    if not regions is Dictionary:return {'ok':false,'error':'Invalid local tissue controls.'}
    var destination=out[group][side] if group in ['arms','legs'] else out[group]
    for region in TISSUE_REGIONS[group]:
     if regions.has(region):
      if not (regions[region] is float or regions[region] is int) or not is_finite(float(regions[region])):return {'ok':false,'error':'Invalid local tissue value.'}
      destination.regions[region]=clampf(float(regions[region]),0.,1.)
 return {'ok':true,'data':out}
static func get_value(config:Dictionary,group:String,key:String)->float:
 var values=config.get('limb_controls',defaults());var fallback=0.
 if key=='tissue' or 'definition' in key:
  var profile=config.curves.torso if key=='traps_definition' else config.curves[group]
  if key=='traps_definition':fallback=float(profile.tissue[-1])
  else:
   for n in profile.tissue:fallback+=float(n)/profile.tissue.size()
 if group not in ['arms','legs']:
  var v=float(values.get(group,defaults()[group]).get(key,0.));return fallback if v<0. and 'definition' in key else v
 var target=values[group].target;var selected=['left','right'] if target=='Both' else [target.to_lower()];var result=0.
 for side in selected:
  var v=float(values[group][side][key]);result+=(fallback if key=='tissue' and v<0. else v)/selected.size()
 return result
static func set_value(config:Dictionary,group:String,key:String,value:float)->void:
 if not config.has('limb_controls'):config.limb_controls=defaults()
 if group not in ['arms','legs']:
  if not config.limb_controls.has(group):config.limb_controls[group]=defaults()[group]
  config.limb_controls[group][key]=value;return
 var target=config.limb_controls[group].target
 for side in ['left','right']:
  if target=='Both' or target.to_lower()==side:config.limb_controls[group][side][key]=value
static func effective(config:Dictionary)->Dictionary:
 var out:Dictionary=config.curves.duplicate(true);var settings:Dictionary=config.get('limb_controls',defaults())
 for group in ['arms','legs']:
  for side in ['left','right']:
   var p:Dictionary=config.curves[group].duplicate(true);var v:Dictionary=settings[group][side];var thickness=float(v.thickness);var modern=false
   for key in v:
    if key=='regions':modern=modern or not v.regions.is_empty();continue
    modern=modern or (float(v[key])>=0. if key=='tissue' else not is_zero_approx(float(v[key])))
   p.modern=modern
   # Overall thickness is a continuous cross-section envelope, not three added muscle peaks.
   p.mass=v.duplicate(true)
   if float(v.tissue)>=0.:
    for i in 5:p.tissue[i]=float(v.tissue)*float([1.,1.,.35,1.,.08][i])
   p.local_tissue=v.get('regions',{}).duplicate();p.profile_name=group
   out[group][side]=p
 var torso=settings.get('torso',defaults().torso)
 out.torso.core=torso.duplicate(true)
 out.torso.fat=float(torso.fat);out.torso.local_tissue=torso.get('regions',{}).duplicate();out.torso.profile_name='torso'
 out.torso.modern=not out.torso.local_tissue.is_empty() or float(torso.fat)>0.
 for key in ['chest','waist','abdomen','belly','back','chest_width','back_depth','lower_back','hips','glutes','glute_down']:out.torso.modern=out.torso.modern or not is_zero_approx(float(torso.get(key,0.)))
 var neck=settings.neck
 for i in out.neck.width.size():
  var weight=float([.3,.8,1.,.9,.3][i])
  for ch in ['width','front','back']:out.neck[ch][i]+=float(neck.thickness)*weight
  if float(neck.definition)>=0.:out.neck.tissue[i]=float(neck.definition)*weight
 out.neck.modern=float(neck.definition)>=0. or not is_zero_approx(float(neck.thickness))
 out.torso.modern_top=float(neck.traps_definition)>=0. or not is_zero_approx(float(neck.traps_size))
 out.torso.core.traps_size=float(neck.traps_size)
 out.torso.core.traps_definition=get_value(config,'neck','traps_definition')
 if out.torso.modern_top:out.torso.tissue[-1]=0. # Dedicated trapezius field replaces weak generic torso endpoint.
 return out

static func local_value(config:Dictionary,group:String,region:String)->float:
 var settings=config.get('limb_controls',defaults());var sides=['left','right'] if settings.get(group,{}).get('target','Both')=='Both' else [str(settings[group].target).to_lower()];var value=0.
 if group=='torso':return float(settings.get(group,{}).get('regions',{}).get(region,_legacy_tissue(config,group,region)))
 for side in sides:value+=float(settings[group][side].get('regions',{}).get(region,_legacy_tissue(config,group,region,side)))/sides.size()
 return value
static func _legacy_tissue(config:Dictionary,group:String,region:String,side:String='left')->float:
 if group!='torso':
  var v=float(config.get('limb_controls',defaults())[group][side].get('tissue',-1.))
  if v>=0.:return v
 var index={'Shoulders':0,'Biceps':1,'Triceps':1,'Forearms':3,'Quadriceps':1,'Hamstrings':1,'Calves':3,'Chest':4,'Abdomen':2,'Back':3,'Glutes':0}.get(region,0)
 return float(config.curves[group].tissue[index])
static func set_local(config:Dictionary,group:String,region:String,value:float,reset:bool=false)->void:
 if not config.limb_controls.has(group):config.limb_controls[group]=defaults()[group]
 var settings=config.limb_controls[group];var targets=[settings] if group=='torso' else ([settings.left,settings.right] if settings.target=='Both' else [settings[str(settings.target).to_lower()]])
 for target in targets:
  if not target.has('regions'):target.regions={}
  if reset:target.regions.erase(region)
  else:target.regions[region]=clampf(value,0.,1.)
