extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
func _init():call_deferred("run")
func run():
 var cfg=R.default_config("bedroll","fur_bedroll");var result=G.generate(cfg)
 if result.root==null:push_error(str(result));quit(1);return
 var matches=0
 for node in result.root.find_children("*","MeshInstance3D",true,false):
  var mat=node.material_override
  if mat and mat.get_meta("custom_surface",false):
   if not str(mat.get_meta("surface_source","")).contains("Curly Teddy Natural"):push_error("Photographic source not preserved");quit(1);return
   matches+=1
 if matches==0:push_error("Fur missing");quit(1);return
 var exported=IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/shelter_transport_exports/fur_bedroll.glb")
 result.root.free()
 if not exported.get("ok",false):push_error(str(exported));quit(1);return
 print("FUR_PHOTOGRAPHIC_EXPORT surfaces ",matches);quit()
