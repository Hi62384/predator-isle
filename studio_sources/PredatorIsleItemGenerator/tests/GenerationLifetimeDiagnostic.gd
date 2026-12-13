extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/GenerationBackend.gd")
var rows=[]
func _init():call_deferred("run")
func run():
 for pair in [["axe","felling"],["blade_weapon","knife"],["armor_cloth_padded","quilted"],["compound_crossbow","hunting"],["storage_container","barrel"],["shelter","dome"]]:
  for mode in ["backend","public_cache"]:
   G.clear_cache();var before=Performance.get_monitor(Performance.OBJECT_NODE_COUNT)
   var cfg=R.default_config(pair[0],pair[1]);var result:Dictionary
   if mode=="backend":
    var plan=G.design_plan(cfg);result=B.generate(plan.backend,plan.backend_blueprint)
   else:result=G.generate(cfg)
   if result.root:result.root.free()
   G.clear_cache();var delta=Performance.get_monitor(Performance.OBJECT_NODE_COUNT)-before
   rows.append({"family":pair[0],"mode":mode,"orphan_node_delta":delta});print(rows[-1])
 Node.print_orphan_nodes()
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/generation_lifetime_diagnostic.json",FileAccess.WRITE).store_string(JSON.stringify(rows,"\t"))
 quit()
