extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
func _init():
 for state in [[1.0,1.0],[.92,.8],[.1,1.0],[1.0,.1]]:
  var mat=M.make("steel",state[0],731,state[1]);var img=mat.albedo_texture.get_image();if img.is_compressed():img.decompress()
  img.save_png("res://studio_sources/PredatorIsleItemGenerator/reports/revision/steel_runtime_%s_%s.png"%[state[0],state[1]])
  print(state," ",mat.roughness," ",mat.normal_scale)
 for name in ["ferrous_wear_02","ferrous_metal_02","metal_craft_04"]:
  var source=Image.load_from_file("res://studio_sources/PredatorIsleItemGenerator/assets/materials/wear/"+name+".png");var cached=load("res://studio_sources/PredatorIsleItemGenerator/assets/materials/wear/"+name+".png").get_image();if cached.is_compressed():cached.decompress()
  print(name," source ",source.get_pixel(120,120)," cached ",cached.get_pixel(120,120))
 quit()
