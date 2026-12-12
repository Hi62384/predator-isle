extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
var rows:Array=[]
func _init()->void:call_deferred("run")
func scan(n:Node,d:Dictionary)->void:
 if n.has_meta("moving") and n.get_meta("moving"):d.moving+=1
 if n is MeshInstance3D and n.mesh:
  d.mesh_nodes+=1
  d.surfaces+=n.mesh.get_surface_count()
  for i in n.mesh.get_surface_count():
   var m=n.get_active_material(i)
   if m and not d.material_ids.has(m.get_instance_id()):d.material_ids.append(m.get_instance_id())
 for c in n.get_children():scan(c,d)
func run()->void:
 for bp in R.all():
  var result=G.generate(R.default_config(bp.id))
  var d={"id":bp.id,"method":bp.method,"family":bp.family,"mesh_nodes":0,"surfaces":0,"moving":0,"material_ids":[],"triangles":result.triangles,"generation_ms":result.generation_ms}
  if result.root:
   scan(result.root,d);result.root.free()
  d.unique_materials=d.material_ids.size();d.erase("material_ids");rows.append(d)
 rows.sort_custom(func(a,b):return a.surfaces>b.surfaces)
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/independent/render_cost.json",FileAccess.WRITE);f.store_string(JSON.stringify({"note":"Default config mesh surfaces are potential base draw submissions, not measured GPU draw calls; shadows and passes add costs. Shared materials alone do not batch arbitrary MeshInstances.","items":rows},"\t"));f.close()
 for d in rows.slice(0,25):print(JSON.stringify(d))
 quit()
