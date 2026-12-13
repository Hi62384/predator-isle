extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
func _init():
 var report=[]
 for id in ["knife","dagger"]:
  for material in ["steel","flint","obsidian"]:
   var cfg=R.default_config(id);cfg.materials.head=material
   var n=P.generate(R.get_blueprint(id),cfg);var count=0;var finite=true;var degenerate=0
   for m in n.find_children("*","MeshInstance3D",true,false):
    for s in m.mesh.get_surface_count():
     var a=m.mesh.surface_get_arrays(s);var v=a[Mesh.ARRAY_VERTEX];var indices=a[Mesh.ARRAY_INDEX];count+=indices.size()/3
     for p in v:finite=finite and p.is_finite()
     for i in range(0,indices.size(),3):
      if (v[indices[i+1]]-v[indices[i]]).cross(v[indices[i+2]]-v[indices[i]]).length_squared()<1e-20:degenerate+=1
   report.append({"id":id,"material":material,"triangles":count,"finite":finite,"degenerate":degenerate,"knapped":n.has_node("KnappedBlade"),"bound_tang":n.has_node("StoneTangBinding")});n.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/stone_blade_audit.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"  "));print(report);quit(1 if report.any(func(row):return not row.finite or row.degenerate>0 or row.triangles<=0) else 0)
