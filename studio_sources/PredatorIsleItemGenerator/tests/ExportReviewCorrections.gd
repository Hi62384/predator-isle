extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
func _init():call_deferred("run")
func run():
 DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://studio_sources/PredatorIsleItemGenerator/reports/revision/review_correction_exports"))
 for pair in [["compound_bow","hunting"],["compound_crossbow","hunting"],["backpack_bag","pouch"],["backpack_bag","satchel"],["backpack_bag","small_backpack"]]:
  var cfg=R.default_config(pair[0],pair[1])
  if pair[0]=="compound_crossbow":cfg.attachments.bolt_magazine=true
  var out=G.generate(cfg)
  if out.root==null or out.status!="ready":push_error(str(out));quit(1);return
  var result=E.export_mesh(out.root,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/review_correction_exports/"+pair[0]+"_"+pair[1]+".glb")
  if result.has("error"):push_error(str(result));quit(1);return
  out.root.free()
 print("REVIEW_CORRECTIONS_EXPORT_COMPLETE");quit()
