extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/ExactCurrentGenerator.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/ExactCurrentPremade.gd")
var errors=[];var rows=[]
func _init():call_deferred("run")
func run():
 for id in ["m1911","remington_870","glock_17"]:
  G.clear_cache();var cfg=R.default_config(id);var cold=G.generate(cfg)
  if cold.root==null:push_error(str(cold.validation));quit(1);return
  var row={"id":id,"cold_ms":cold.generation_ms,"triangles":cold.triangles};cold.root.free();await process_frame;await process_frame
  var warm=G.generate(cfg)
  if warm.root==null:push_error(str(warm.validation));quit(1);return
  row.warm_ms=warm.generation_ms;row.scene_cache_count=P._scenes.size();row.finish_cache_count=P._finish_materials.size();warm.root.free()
  if row.scene_cache_count>1 or row.finish_cache_count>16:errors.append([id,"cache bound violated"])
  if row.warm_ms>maxf(120,row.cold_ms*.5):errors.append([id,"warm repeat unexpectedly slow",row])
  rows.append(row);print("PRODUCTION_AUTHORED_TIMING ",row);await process_frame;await process_frame
 G.clear_cache();await process_frame
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/performance/exactage_current_timing.json",FileAccess.WRITE).store_string(JSON.stringify({"rows":rows,"errors":errors,"scope":"Cloud headless CPU; not average-PC guarantee"},"\t"));quit(0 if errors.is_empty() else 1)
