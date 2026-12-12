extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var cfg=R.default_config("building_module","stairs")
 var result=G.generate(cfg)
 if result.root==null:errors.append(["generation",result.validation])
 else:
  var output=IO.export_item(result,"user://schema3_stairs_collision.tscn")
  if not output.get("ok",false):errors.append(output)
  else:
   var sidecar=JSON.parse_string(FileAccess.get_file_as_string(output.metadata_path))
   if not sidecar.collision.get("generated",false):errors.append("static collision missing from scene metadata")
   var scene=load(output.path) as PackedScene
   if scene==null:errors.append("scene could not reload")
   else:
    var instance=scene.instantiate()
    if instance.find_children("*","StaticBody3D",true,false).is_empty():errors.append("actual scene collision body missing")
    instance.free()
  result.root.free()
 print("BUILDING_EXPORT_CAPABILITY errors ",errors)
 quit(0 if errors.is_empty() else 1)
