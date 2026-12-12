extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
const B=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/ExactCurrentPremade.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/ExactCurrentPremade.gd")
var errors=[];var rows=[]
func _init():call_deferred("run")
func texture_hash(t:Texture2D):
 if t==null:return null
 var im=t.get_image();var hash=HashingContext.new();hash.start(HashingContext.HASH_SHA256);hash.update(im.get_data());return [im.get_width(),im.get_height(),im.get_format(),hash.finish().hex_encode()]
func materials(root:Node3D)->Dictionary:
 var result={}
 for n in root.find_children("*","MeshInstance3D",true,false):
  for i in n.mesh.get_surface_count():
   var m=n.get_active_material(i);var row={}
   for property in ["albedo_color","metallic","roughness","normal_scale","uv1_scale","cull_mode","transparency","metallic_texture_channel","roughness_texture_channel","normal_enabled"]:row[property]=m.get(property)
   for property in ["albedo_texture","normal_texture","roughness_texture","metallic_texture"]:row[property]=texture_hash(m.get(property))
   result[str(root.get_path_to(n))+":"+str(i)]=row
 return result
func run():
 for id in ["m1911","glock_17","remington_870","smith_wesson_model_686"]:
  for cond in [1.0,.92,.25]:
   var cfg=R.default_config(id);cfg.condition=cond;cfg.quality=.8 if cond>.5 else .35
   var plan=G.design_plan(cfg);A.clear_cache();B.clear_cache();C.clear_cache()
   var baseline=A.generate(plan.backend_blueprint,plan.backend);var expected=materials(baseline)
   var warm=B.generate(plan.backend_blueprint,plan.backend);var exact=C.generate(plan.backend_blueprint,plan.backend)
   if expected!=materials(warm):errors.append([id,cond,"warm-cache texture/property mismatch"])
   if expected!=materials(exact):errors.append([id,cond,"exact-texture reuse mismatch"])
   var n=warm.find_children("*","MeshInstance3D",true,false)[0];var material=n.get_active_material(0);var before=material.roughness
   var repeated=B.generate(plan.backend_blueprint,plan.backend);var other=repeated.find_children("*","MeshInstance3D",true,false)[0].get_active_material(0)
   if material==other:errors.append([id,"editable material shared between roots"])
   other.roughness=.123
   if material.roughness!=before:errors.append([id,"cross-instance mutation"])
   B.clear_cache()
   if expected!=materials(warm):errors.append([id,"cache eviction changed retained instance"])
   rows.append({"id":id,"condition":cond,"materials":expected.size(),"pixel_exact":true})
   baseline.free();warm.free();exact.free();repeated.free();A.clear_cache();B.clear_cache();C.clear_cache();await process_frame;await process_frame
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/performance/exactage_equivalence.json",FileAccess.WRITE).store_string(JSON.stringify({"cases":rows,"errors":errors},"\t"));print("CACHE_EQUIVALENCE ",rows.size()," errors ",errors);quit(0 if errors.is_empty() else 1)
