extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var errors=[]
func mean_delta(a:Image,b:Image)->float:
 if a.is_compressed():a.decompress()
 if b.is_compressed():b.decompress()
 var total=0.0;var n=0
 for y in range(0,a.get_height(),8):
  for x in range(0,a.get_width(),8):
   var p=a.get_pixel(x,y);var q=b.get_pixel(x,y);total+=(absf(p.r-q.r)+absf(p.g-q.g)+absf(p.b-q.b))/3;n+=1
 return total/maxi(1,n)
func _init():call_deferred("run")
func run():
 var fresh=M.make("steel",1,731,1);var slight=M.make("steel",.9,731,1);var worn=M.make("steel",.1,731,1);var poor=M.make("steel",1,731,.1)
 var small=mean_delta(fresh.albedo_texture.get_image(),slight.albedo_texture.get_image());var large=mean_delta(fresh.albedo_texture.get_image(),worn.albedo_texture.get_image())
 if small>.015 or small<=0:errors.append(["early wear out of calibration",small])
 if large<small*8:errors.append(["severe wear not distinct",small,large])
 if poor.albedo_texture.get_image().get_data()==fresh.albedo_texture.get_image().get_data():errors.append("quality inert")
 if M.make("stainless_steel",.1,731,1).metallic_texture!=null:errors.append("stainless rust mask")
 if M.make("obsidian",1,731,1).roughness>=.5:errors.append("obsidian semantic roughness overwritten")
 var root=Node3D.new();var mesh=MeshInstance3D.new();mesh.mesh=BoxMesh.new();mesh.material_override=fresh;mesh.set_meta("material_id","steel");mesh.set_meta("uv_units","metres");mesh.set_meta("surface_finish_settings",[{"zone":"ground_blade","roughness_scale":.72,"normal_scale_multiplier":.45,"roughness_min":.22,"roughness_max":.68}]);root.add_child(mesh)
 M.apply_workmanship(root,{"condition":1,"quality":1,"seed":731})
 var actual=mesh.get_active_material(0)
 if mesh.material_override!=null or actual.get_meta("finish_zone","")!="ground_blade":errors.append("finish dropped")
 if absf(actual.normal_scale-fresh.normal_scale*.45)>.0001:errors.append("finish normal multiplier dropped")
 if fresh.has_meta("finish_zone"):errors.append("cache material mutated")
 var wood=M.make("hardwood",1,731,1);var metric=M._metric_instance(wood,mesh)
 if metric.uv1_scale.x<=metric.uv1_scale.y:errors.append("wood grain aspect not calibrated")
 root.free()
 var output={"early_wear_delta":small,"severe_wear_delta":large,"errors":errors}
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_calibration.json",FileAccess.WRITE);file.store_string(JSON.stringify(output,"\t"));print("MATERIAL_CALIBRATION ",output);quit(0 if errors.is_empty() else 1)
