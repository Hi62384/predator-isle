extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
func _init():
 var report=[]
 for module in [P,H]:
  for id in module.SUPPORTED:
   var cfg=R.default_config(id)
   var n=module.generate({"id":id},cfg)
   var degenerate=0;var finite=true;var triangles=0
   for m in n.find_children("*","MeshInstance3D",true,false):
    if not m.mesh:continue
    for surf in range(m.mesh.get_surface_count()):
     var a=m.mesh.surface_get_arrays(surf);var v=a[Mesh.ARRAY_VERTEX];var normals=a[Mesh.ARRAY_NORMAL];var idx=a[Mesh.ARRAY_INDEX]
     for q in v:finite=finite and q.is_finite()
     for q in normals:finite=finite and q.is_finite() and q.length_squared()>.1
     for i in range(0,idx.size(),3):
      triangles+=1
      if (v[idx[i+1]]-v[idx[i]]).cross(v[idx[i+2]]-v[idx[i]]).length_squared()<1e-20:degenerate+=1
   report.append({"id":id,"triangles":triangles,"degenerate":degenerate,"finite":finite})
   if degenerate or not finite:print(id," BAD ",degenerate," finite ",finite)
   n.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/equipment_mesh_audit.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"  "))
 print("AUDITED ",report.size());quit(1 if report.any(func(row):return not row.finite or row.degenerate>0 or row.triangles<=0) else 0)
