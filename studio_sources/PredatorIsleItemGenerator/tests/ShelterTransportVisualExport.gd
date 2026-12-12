extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
func _init():call_deferred("run")
func run():
 var errors=[];DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://studio_sources/PredatorIsleItemGenerator/reports/revision/shelter_transport_exports"))
 for pair in [["bedroll","sleeping_mat"],["bedroll","fur_bedroll"],["raft_watercraft","log_raft"],["raft_watercraft","platform_raft"],["shelter","lean_to"],["shelter","a_frame"],["shelter","dome"],["bedroll","padded_bedroll"],["bedroll","sleeping_bag"],["raft_watercraft","bamboo_raft"],["raft_watercraft","primitive_boat"]]:
  var cfg=R.default_config(pair[0],pair[1]);var result=G.generate(cfg)
  if result.root==null:errors.append([pair,result.status,result.validation]);continue
  var exported=IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/shelter_transport_exports/"+pair[1]+".glb")
  if not exported.get("ok",false):errors.append([pair,exported])
  result.root.free()
 print("SHELTER_TRANSPORT_PUBLIC_EXPORT errors ",errors);quit(0 if errors.is_empty() else 1)
