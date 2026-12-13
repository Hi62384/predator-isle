extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/ExactCurrentGenerator.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/ExactCurrentPremade.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/ExactAgeTextureCache.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var rows=[]
 for i in 24:
  var cfg=R.default_config("m1911");cfg.condition=.05+float(i%20)*.05;cfg.quality=.1+float(i%9)*.1;cfg.seed=i
  var result=G.generate(cfg)
  if result.root==null:errors.append([i,"missing model"])
  else:result.root.free()
  if A.textures.size()>16 or P._finish_materials.size()>16 or P._scenes.size()>1:errors.append([i,"cache bound"])
  rows.append({"case":i,"age_results":A.textures.size(),"finishes":P._finish_materials.size(),"static_memory":OS.get_static_memory_usage()})
  await process_frame;await process_frame
 G.clear_cache()
 if not A.textures.is_empty():errors.append("Age cache survived clear")
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/performance/exactage_variant_stress.json",FileAccess.WRITE).store_string(JSON.stringify({"rows":rows,"errors":errors},"\t"));print("EXACT_AGE_VARIANTS ",rows.size()," errors ",errors);quit(0 if errors.is_empty() else 1)
