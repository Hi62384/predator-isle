extends RefCounted
## Compact semantic mouth profiles. Neutral values preserve authored mouths.
const PAIRED_SCULPT=['mouth_width','mouth_size_height','upper_lip','lower_lip','mouth_corners','cupids_bow','upper_lip_profile','lower_lip_profile']
static var data:Dictionary={}
static func initialize()->void:
 if data.is_empty():data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/lip_shape_fields.json'))
static func controls()->Array:
 initialize();var out=[]
 for row in data.specs:out.append({'id':'morphs.lip_shape_'+str(row.name),'label':row.label,'group':'Face','type':'float','min':-1.,'max':1.,'default':0.,'step':.01,'description':row.description})
 return out
static func names()->Array:
 initialize();var out=[]
 for row in data.specs:out.append('lip_shape_'+str(row.name))
 return out
static func paired(key:String)->bool:
 return key.begins_with('morphs.lip_shape_') or (key.begins_with('sculpt.') and key.trim_prefix('sculpt.') in PAIRED_SCULPT)
static func collect_sides(config:Dictionary,values:Dictionary)->void:
 var overrides:Dictionary=config.get('side_overrides',{})
 for name_ in names():
  for side in overrides.get('morphs.'+name_,{}):values['_face_sides'][side][name_]=overrides['morphs.'+name_][side]
 values['_mouth_target_sides']={'left':{},'right':{}}
 for row in load('res://character_lab/scripts/shape_controls.gd').definitions():
  if not row[0] in PAIRED_SCULPT:continue
  var key='sculpt.'+str(row[0])
  for side in overrides.get(key,{}):
   var value=float(overrides[key][side])
   if row[0]=='lower_lip_profile':
    values['_face_sides'][side]['lower_lip_contour']=value;continue
   for target in row[3]:values['_mouth_target_sides'][side][target]=maxf(0.,-value)-float(values.get(target,0.))
   for target in row[4]:values['_mouth_target_sides'][side][target]=maxf(0.,value)-float(values.get(target,0.))
static func apply_target_sides(source:PackedVector3Array,rest:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 initialize()
 for side in values.get('_mouth_target_sides',{}):
  for target in values['_mouth_target_sides'][side]:
   var amount=float(values['_mouth_target_sides'][side][target])
   if is_zero_approx(amount):continue
   for row in data.targets.get(target,[]):
    var i=int(row[0]);var weight=smoothstep(-.003,.003,rest[i].x)
    if side=='right':weight=1.-weight
    source[i]+=Vector3(row[1],row[2],row[3])*amount*weight
 return source
static func apply_profiles(source:PackedVector3Array,rest:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 initialize()
 for name_ in data.fields:
  var key='lip_shape_'+str(name_);var shared=float(values.get(key,0.));var left=float(values.get('_face_sides',{}).get('left',{}).get(key,shared));var right=float(values.get('_face_sides',{}).get('right',{}).get(key,shared))
  if is_zero_approx(left) and is_zero_approx(right):continue
  for row in data.fields[name_]:
   var i=int(row[0]);var amount=lerpf(right,left,smoothstep(-.003,.003,rest[i].x))
   source[i]+=Vector3(row[1],row[2],row[3])*amount
 return source

static func repair_fullness(source:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 initialize()
 for target in data.get('fullness_original_targets',{}):
  var amount=clampf(float(values.get(target,0.)),0.,1.)
  if is_zero_approx(amount):continue
  var before:Array=data.fullness_original_targets[target];var after:Array=data.targets[target]
  for k in before.size():
   var a:Array=before[k];var b:Array=after[k]
   source[int(a[0])]+=Vector3(float(b[1])-float(a[1]),float(b[2])-float(a[2]),float(b[3])-float(a[3]))*amount
 return source

static func repair_position(source:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 initialize()
 for target in data.get('position_original_targets',{}):
  var amount=clampf(float(values.get(target,0.)),0.,2.)
  if is_zero_approx(amount):continue
  for row in data.position_original_targets[target]:source[int(row[0])]-=Vector3(row[1],row[2],row[3])*amount
  for row in data.targets[target]:source[int(row[0])]+=Vector3(row[1],row[2],row[3])*amount
 return source
