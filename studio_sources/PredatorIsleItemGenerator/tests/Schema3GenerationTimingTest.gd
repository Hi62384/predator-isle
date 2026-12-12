extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
var rows=[];var errors=[]
func _init():call_deferred("run")
func run():
 for pair in [["axe","felling"],["blade_weapon","knife"],["armor_cloth_padded","quilted"],["compound_crossbow","hunting"],["storage_container","barrel"],["shelter","dome"]]:
  G.clear_cache();var cfg=R.default_config(pair[0],pair[1]);var row={"family":pair[0],"profile":pair[1]}
  for label in ["cold","repeat"]:
   var start=Time.get_ticks_usec();var result=G.generate(cfg);row[label+"_wall_ms"]=float(Time.get_ticks_usec()-start)/1000.0;row[label+"_reported_ms"]=result.generation_ms;row[label+"_cache_hit"]=result.get("cache_hit",false)
   row.triangles=result.triangles
   if result.root:result.root.free()
   else:errors.append(pair+result.validation.errors)
  rows.append(row)
 G.clear_cache()
 var report={"cases":rows,"errors":errors,"scope":"Cloud CPU/headless wall timings including validation and cache work; not a guarantee for an average Windows PC. No rendering/GPU benchmark implied."}
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/schema3_generation_timings.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"));print(report);quit(0 if errors.is_empty() else 1)
