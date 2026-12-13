extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/WarmCachePremadeLoader.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const Seeds=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/SeedStructure.gd")
const Backend=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/GenerationBackend.gd")
func _init():call_deferred("run")
func run():
 var ids=[OS.get_environment("ITEM_PERF_ID")] if not OS.get_environment("ITEM_PERF_ID").is_empty() else []
 if ids.is_empty():ids=["m1911"]
 var rows=[]
 for id in ids:
  for mode in ["cold","warm","fresh_surface"]:
   if mode!="warm":P.clear_cache();G.clear_cache()
   var cfg=R.default_config(id)
   if mode=="fresh_surface":cfg.condition=1.0;cfg.quality=1.0
   var plan=G.design_plan(cfg);var start=Time.get_ticks_usec()
   if id=="axe":
    var result=G.generate(cfg);rows.append({"id":id,"mode":mode,"public_total_ms":result.generation_ms,"triangles":result.triangles,"static_memory":OS.get_static_memory_usage()})
    if result.root:result.root.free()
   else:
    var root=P.generate(plan.backend_blueprint,plan.backend)
    if root==null:push_error("Missing actual model "+id);quit(1);return
    var row=P.measurements.duplicate(true);row.id=id;row.mode=mode
    var phase=Time.get_ticks_usec();Seeds.apply(root,plan.backend_blueprint,plan.backend);M.apply_workmanship(root,plan.backend);row.shape_workmanship_ms=(Time.get_ticks_usec()-phase)/1000.0
    phase=Time.get_ticks_usec();row.triangles=Backend.triangle_count(root);row.triangle_count_ms=(Time.get_ticks_usec()-phase)/1000.0
    phase=Time.get_ticks_usec();var stats=S.calculate(plan.backend_blueprint,plan.backend,root);row.stats_ms=(Time.get_ticks_usec()-phase)/1000.0;row.mass=stats.mass_kg
    row.staged_total_ms=(Time.get_ticks_usec()-start)/1000.0;row.static_memory=OS.get_static_memory_usage();rows.append(row);root.free()
   print("PROFILE_COST ",JSON.stringify(rows[-1]));await process_frame;await process_frame
 P.clear_cache();G.clear_cache();await process_frame
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/performance/warmcache_cost_"+str(ids[0])+".json",FileAccess.WRITE);f.store_string(JSON.stringify(rows,"\t"));quit()
