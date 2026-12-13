extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/GeneratedMeshCache.gd")
var errors=[]
func _init():call_deferred("run")
func mesh(root:Node)->MeshInstance3D:
 for node in root.find_children("*","MeshInstance3D",true,false):return node
 return null
func run():
 G.clear_cache();var cfg=R.default_config("axe","felling")
 var first=G.generate(cfg);var second=G.generate(cfg)
 if first.root==null or second.root==null:errors.append("Actual generation failed")
 else:
  if first.get("cache_hit",true) or not second.get("cache_hit",false):errors.append("Expected miss then hit")
  if first.stats!=second.stats or first.triangles!=second.triangles:errors.append("Cache changed derived result")
  var a=mesh(first.root);var b=mesh(second.root)
  if a.mesh==b.mesh:errors.append("Meshes shared across mutable instances")
  if a.get_active_material(0)==b.get_active_material(0):errors.append("Materials shared across instances")
  var color=b.get_active_material(0).albedo_color;a.get_active_material(0).albedo_color=Color.MAGENTA
  if b.get_active_material(0).albedo_color!=color:errors.append("Material edit propagated")
  a.mesh.clear_surfaces();first.root.set_meta("item_config",{})
  var third=G.generate(cfg)
  if third.root==null or mesh(third.root).mesh.get_surface_count()==0 or third.root.get_meta("item_config",{}).is_empty():errors.append("Cache template mutated")
  if third.root:third.root.free()
  first.root.free();second.root.free()
 for seed in range(6):
  cfg.seed=seed;var result=G.generate(cfg)
  if result.root:result.root.free()
 if C.entries.size()>4 or C._total_triangles()>100000:errors.append("Cache budget exceeded")
 var report={"passed":errors.is_empty(),"errors":errors,"entries":C.entries.size(),"triangle_budget":C._total_triangles()}
 G.clear_cache();FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/generated_mesh_cache_test.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"));print(report);quit(0 if errors.is_empty() else 1)
