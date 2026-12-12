extends RefCounted
const SHADER=preload('res://character_lab/scripts/clothing/fabric.gdshader')
static var textures={}
static func _texture(fabric:String,channel:String):
 var key=fabric+'_'+channel
 if not textures.has(key):
  var path='res://character_lab/assets/clothing/fabrics/'+key+'.png';textures[key]=load(path) if ResourceLoader.exists(path) else null
 return textures[key]
static func create(item:Dictionary,role:String='fabric')->ShaderMaterial:
 var material=ShaderMaterial.new();material.shader=SHADER;update(material,item,role);return material
static func update(material:ShaderMaterial,item:Dictionary,role:String='fabric')->void:
 var settings:Dictionary=item.material;var color=Color(str(settings.get('color','#738192')));var fabric=str(settings.get('fabric','jersey'))
 if role=='sole':color=color.darkened(.65);fabric='leather'
 elif role in ['buttons','eyelets']:color=Color('#c5c2b9')
 elif role=='cord':color=color.lightened(.30)
 material.set_shader_parameter('garment_color',color)
 for channel in ['albedo','normal','roughness']:material.set_shader_parameter('fabric_'+channel,_texture(fabric,channel))
 material.set_shader_parameter('fabric_uv_scale',24. if role=='fabric' else 12.)
 material.set_shader_parameter('garment_roughness',float(settings.get('roughness',.65)))
 material.set_shader_parameter('fabric_normal_strength',.65 if role=='fabric' else .35)
 material.set_shader_parameter('garment_metallic',.8 if role in ['buttons','eyelets'] else 0.)
