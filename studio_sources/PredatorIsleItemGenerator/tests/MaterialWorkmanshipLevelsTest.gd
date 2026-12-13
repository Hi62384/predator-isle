extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var errors=[]
func _init():
 for level in range(1,21):
  for suffix in ["normal","roughness"]:
   var path="res://studio_sources/PredatorIsleItemGenerator/assets/materials/wear/metal_craft_%s_%02d.png"%[suffix,level]
   if not ResourceLoader.exists(path):errors.append(["missing import",path]);continue
   var image=load(path) as Texture2D
   if image==null:errors.append(["failed load",path])
  var mat=M.make("steel",1,731,1-float(level)/20)
  if not mat.normal_enabled or mat.normal_texture==null or mat.roughness_texture==null:errors.append(["missing workmanship",level])
 print("WORKMANSHIP_LEVELS ",errors);quit(0 if errors.is_empty() else 1)
