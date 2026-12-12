extends SceneTree
## Actual canonical public generator/export path, not a separate showcase mesh.
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
func _init():call_deferred("run")
func run():
 var failed=false
 DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/axe_planes_exports")
 for profile in R.profiles("axe"):
  var cfg=R.default_config("axe",profile.id)
  cfg.seed=731;cfg.quality=.8;cfg.condition=.92;cfg.lod=1
  var result=G.generate(cfg)
  if result.root==null or result.status!="ready":failed=true;print(profile.id," GENERATION FAILED ",result.validation);continue
  var head=result.root.get_node_or_null("ForgedHead")
  if head==null or head.mesh.get_surface_count()!=2:failed=true;print(profile.id," FINISH SURFACES MISSING")
  elif head.get_active_material(0).get_meta("finish_zone","")!="forged_cheek" or head.get_active_material(1).get_meta("finish_zone","")!="ground_edge":failed=true;print(profile.id," PUBLIC FINISH POSTPASS LOST")
  var output=IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/axe_planes_exports/"+profile.id+".glb")
  if output.has("error"):failed=true;print(output)
  result.root.free()
 quit(1 if failed else 0)
