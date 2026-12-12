extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
func _init():call_deferred("run")
func run():
 var cfg=R.default_config("bedroll","fur_bedroll");var result=G.generate(cfg);var records=[]
 for node in result.root.find_children("*","MeshInstance3D",true,false):
  var m=node.get_active_material(0)
  if str(node.name)!="ContinuousSleepingSurface" and str(m.resource_name)!="Canvas":continue
  var im=m.albedo_texture.get_image();if im.is_compressed():im.decompress()
  var mean=Color(0,0,0,0);var n=0
  for y in range(0,im.get_height(),8):
   for x in range(0,im.get_width(),8):mean+=im.get_pixel(x,y);n+=1
  mean/=float(n)
  var c=m.albedo_color;var linear=c.srgb_to_linear()
  records.append({"node":str(node.name),"material":m.resource_name,"tint_srgb":[c.r,c.g,c.b],"tint_linear":[linear.r,linear.g,linear.b],"albedo_texture_mean":[mean.r,mean.g,mean.b],"uv_scale":[m.uv1_scale.x,m.uv1_scale.y],"normal_scale":m.normal_scale,"roughness":m.roughness,"surface_source":m.get_meta("surface_source","")})
 result.root.free();var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/fur_runtime_material_diagnostic.json",FileAccess.WRITE);f.store_string(JSON.stringify(records,"\t"));print("FUR_RUNTIME_DIAGNOSTIC ",records);quit()
