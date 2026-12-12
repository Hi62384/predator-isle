extends RefCounted
## Authored signed muscle slopes/roughness; independent left/right tissue weights.
const SLOPE_SCALE=.75
const ROUGHNESS_SCALE=.06
static var detail=PackedByteArray()
static var regions=PackedByteArray()
static var region_blend=PackedByteArray()
static func settings(config:Dictionary)->PackedFloat32Array:
 var out=PackedFloat32Array();var api=preload('res://character_lab/scripts/limb_controls.gd');var settings=config.get('limb_controls',api.defaults())
 for group in ['arms','legs']:
  for side in ['left','right']:
   for region in api.TISSUE_REGIONS[group]:out.append(float(settings[group][side].get('regions',{}).get(region,api._legacy_tissue(config,group,region,side))))
 out.append(api.get_value(config,'neck','definition'));out.append(api.get_value(config,'neck','traps_definition'))
 for region in api.TISSUE_REGIONS.torso:out.append(api.local_value(config,'torso',region)*pow(1.-clampf(float(settings.get('torso',{}).get('fat',0.)),0.,1.),2.))
 return out
static func bind(material:ShaderMaterial,config:Dictionary)->void:
 material.set_shader_parameter('limb_detail_map',load('res://character_lab/assets/appearance/limb_detail.png'))
 material.set_shader_parameter('limb_region_map',load('res://character_lab/assets/appearance/limb_regions.png'))
 material.set_shader_parameter('limb_region_blend_map',load('res://character_lab/assets/appearance/limb_region_blend.png'))
 material.set_shader_parameter('limb_definition',settings(config))
static func initialize()->void:
 if not detail.is_empty():return
 var image=load('res://character_lab/assets/appearance/limb_detail.png').get_image();image.convert(Image.FORMAT_RGBA8);image.clear_mipmaps();detail=image.get_data()
 image=load('res://character_lab/assets/appearance/limb_regions.png').get_image();image.convert(Image.FORMAT_RGB8);image.clear_mipmaps();regions=image.get_data()
 image=load('res://character_lab/assets/appearance/limb_region_blend.png').get_image();image.convert(Image.FORMAT_RGBA8);image.clear_mipmaps();region_blend=image.get_data()
static func strength(pixel:int,weights:PackedFloat32Array)->float:
 var region=int(regions[pixel*3])-1
 var value=float(weights[region])*regions[pixel*3+1]/255. if region>=0 and region<weights.size() else 0.
 var second=int(region_blend[pixel*4])-1;var third=int(region_blend[pixel*4+2])-1
 if second>=0 and second<weights.size():value+=float(weights[second])*region_blend[pixel*4+1]/255.
 if third>=0 and third<weights.size():value+=float(weights[third])*region_blend[pixel*4+3]/255.
 return value
