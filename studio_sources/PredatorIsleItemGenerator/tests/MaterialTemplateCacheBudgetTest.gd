extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 M._materials.clear()
 var retained=M.make("steel",.45,731,.65);var color=retained.albedo_color;var roughness=retained.roughness;var texture=retained.albedo_texture
 var digest=texture.get_image().get_data().hex_encode().sha256_text()
 for i in range(128):
  M.make("steel",float(i%21)/20.0,i,float((i*3)%21)/20.0)
  if M._materials.size()>M.MAX_MATERIAL_TEMPLATES:errors.append("Material cache exceeds bound")
  await process_frame
 if M._materials.size()!=M.MAX_MATERIAL_TEMPLATES:errors.append("Stress fixture did not fill and exercise cache eviction")
 if retained.albedo_color!=color or retained.roughness!=roughness or retained.albedo_texture!=texture:errors.append("Eviction mutated retained material")
 var recreated=M.make("steel",.45,731,.65)
 if recreated.albedo_texture.get_image().get_data().hex_encode().sha256_text()!=digest:errors.append("Evicted material regeneration nondeterministic")
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_template_cache_budget.json",FileAccess.WRITE);f.store_string(JSON.stringify({"requests":128,"templates":M._materials.size(),"limit":M.MAX_MATERIAL_TEMPLATES,"errors":errors},"\t"))
 print("MATERIAL_TEMPLATE_CACHE ",M._materials.size()," errors ",errors);quit(0 if errors.is_empty() else 1)
