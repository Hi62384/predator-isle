extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const I=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
func _init():call_deferred("run")
func run():
 var cfg=R.default_config("traditional_bow","reflex");cfg.seed=731;cfg.condition=.92;cfg.quality=.8
 var result=I.generate(cfg)
 if result.root==null:push_error(str(result.validation));quit(1);return
 var name=OS.get_environment("REFLEX_REVIEW_NAME");if name.is_empty():name="reflex_before"
 var exported=E.export_mesh(result.root,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/archery_exports/"+name+".glb");result.root.free()
 if exported.has("error"):push_error(str(exported));quit(1);return
 print("REFLEX_REVIEW_EXPORT ",name);quit()
