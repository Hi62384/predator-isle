extends RefCounted
## Independent reference-sheet details; zero defaults retain existing characters.
## Fine maps encode signed tangent SLOPES around byte 128, not normal-map XY.
## Broad tissue fields and fine residuals are authored separately, never doubled.
static var data:Dictionary={}
static var normal_manifest:Dictionary={}
static var sparse=PackedByteArray()
static var relief_texture:Texture2DArray
static func initialize()->void:
 if data.is_empty():data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/face_details.json'))
 if normal_manifest.is_empty():normal_manifest=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/appearance/face_details/manifest.json'))
static func controls()->Array:
 initialize();var out=[]
 for row in data.specs:
  out.append({'id':'morphs.detail_'+str(row.name),'label':'Temple contour' if row.name=='temple_hollow' else row.label,'group':'Neck' if row.section=='Neck' else 'Face','type':'float','min':-1. if row.name in ['lid_fullness','temple_hollow'] else 0.,'max':1.,'default':0.,'step':.01,'description':'Thin to fuller eyelid tissue, with the eyelid rim and globe clearance protected.' if row.name=='lid_fullness' else 'Smooth/subtle to pronounced '+str(row.label).to_lower()+'. Independent local surface anatomy; does not change overall age.'})
 return out
static func names()->Array:
 initialize();var out=[]
 for row in data.specs:out.append('detail_'+str(row.name))
 return out
static func material_only(key:String)->bool:
 initialize()
 for row in data.specs:
  if key=='morphs.detail_'+str(row.name):return not bool(row.geometry)
 return false
static func apply(source:PackedVector3Array,rest:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 initialize()
 for name_ in data.fields:
  var key='detail_'+str(name_);var shared=float(values.get(key,0.));var left=float(values.get('_face_sides',{}).get('left',{}).get(key,shared));var right=float(values.get('_face_sides',{}).get('right',{}).get(key,shared))
  if is_zero_approx(left) and is_zero_approx(right):continue
  for row in data.fields[name_]:
   var i=int(row[0]);var amount=lerpf(right,left,smoothstep(-.004,.004,rest[i].x))
   source[i]+=Vector3(row[1],row[2],row[3])*amount
 return source
static func settings(config:Dictionary)->PackedFloat32Array:
 initialize();var out=PackedFloat32Array()
 for name_ in normal_manifest.normal_features:
  var key='morphs.detail_'+str(name_);var value=float(config.get('morphs',{}).get('detail_'+str(name_),0.));var sides:Dictionary=config.get('side_overrides',{}).get(key,{})
  out.append(float(sides.get('left',value)));out.append(float(sides.get('right',value)))
 return out
static func bind(material:ShaderMaterial,config:Dictionary)->void:
 initialize();var values=settings(config);var any_active=false
 for value in values:if value!=0.:any_active=true;break
 material.set_shader_parameter('face_details_enabled',any_active)
 if not any_active:return # Zero/default detail must not allocate the relief array.
 material.set_shader_parameter('face_detail_side',load('res://character_lab/assets/appearance/face_details/side.png'))
 if relief_texture==null:
  var images:Array[Image]=[]
  for k in range(0,normal_manifest.normal_features.size(),2):
   var image=load('res://character_lab/assets/appearance/face_details/relief_%02d.png' % (k/2)).get_image();image.convert(Image.FORMAT_RGBA8);image.generate_mipmaps();images.append(image)
  relief_texture=Texture2DArray.new();relief_texture.create_from_images(images)
 material.set_shader_parameter('face_detail_maps',relief_texture)
 for k in range(0,normal_manifest.normal_features.size(),2):
  var packed=Vector4(values[k*2],values[k*2+1],values[k*2+2] if k+1<normal_manifest.normal_features.size() else 0.,values[k*2+3] if k+1<normal_manifest.normal_features.size() else 0.)
  material.set_shader_parameter('face_detail_weights_'+str(k/2),packed)
static func bake(values:PackedFloat32Array)->PackedFloat32Array:
 initialize();var active=false
 for value in values:if value!=0.:active=true;break
 if not active:return PackedFloat32Array()
 if sparse.is_empty():sparse=FileAccess.get_file_as_bytes('res://character_lab/assets/appearance/face_details/relief_sparse.bin')
 var out=PackedFloat32Array();out.resize(int(normal_manifest.size)*int(normal_manifest.size)*2)
 for k in normal_manifest.normal_features.size():
  var left=float(values[k*2]);var right=float(values[k*2+1])
  if is_zero_approx(left) and is_zero_approx(right):continue
  var row:Dictionary=normal_manifest.records[normal_manifest.normal_features[k]]
  for i in int(row.count):
   var at=int(row.offset)+i*8;var pixel=int(sparse.decode_u32(at));var dx=int(sparse[at+4]);var dy=int(sparse[at+5]);var side=float(sparse[at+6])/255.
   if dx>127:dx-=256
   if dy>127:dy-=256
   var amount=lerpf(right,left,side)/127.;out[pixel*2]+=dx*amount;out[pixel*2+1]+=dy*amount
 return out
