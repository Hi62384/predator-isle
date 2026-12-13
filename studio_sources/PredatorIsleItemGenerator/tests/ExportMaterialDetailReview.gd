extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
func _init():call_deferred("run")
func run():
 DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_detail_exports"))
 for name in ["rope_grip","leather_grip","quality_high","quality_low"]:
  var cfg=R.default_config("axe","felling");cfg.condition=1;cfg.quality=.1 if name=="quality_low" else 1
  if name.ends_with("grip"):cfg.components.grip_wrap={"enabled":true,"material_id":"braided_natural_rope" if name=="rope_grip" else "leather"}
  var generated=G.generate(cfg)
  if generated.root==null or generated.status!="ready":push_error(str(generated.validation));quit(1);return
  var result=E.export_mesh(generated.root,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_detail_exports/"+name+".glb")
  if result.has("error"):push_error(str(result));quit(1);return
  generated.root.free()
 print("MATERIAL_DETAIL_EXPORTS_COMPLETE");quit()
