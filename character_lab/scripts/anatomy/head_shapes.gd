extends RefCounted
static var data:Dictionary={}
static func initialize()->void:
 if data.is_empty():data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/head_shape_fields.json'))
static func controls()->Array:
 initialize();var out=[]
 for row in data.specs:out.append({'id':'morphs.head_shape_'+str(row.name),'label':row.label,'group':'Face','type':'float','min':-1.,'max':1.,'default':0.,'step':.01,'description':row.description})
 return out
static func names()->Array:
 initialize();var out=[]
 for row in data.specs:out.append('head_shape_'+str(row.name))
 return out
static func apply(source:PackedVector3Array,rest:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 initialize()
 for name_ in data.fields:
  var key='head_shape_'+str(name_);var shared=float(values.get(key,0.))
  for side in ['left','right']:
   var amount=float(values.get('_face_sides',{}).get(side,{}).get(key,shared))
   if is_zero_approx(amount):continue
   for row in data.fields[name_]['positive' if amount>0. else 'negative']:
    var i=int(row[0]);var support=smoothstep(-.004,.004,rest[i].x)
    if side=='right':support=1.-support
    source[i]+=Vector3(row[1],row[2],row[3])*absf(amount)*support
 return source
