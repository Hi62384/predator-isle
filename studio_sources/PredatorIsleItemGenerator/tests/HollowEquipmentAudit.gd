extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
func key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func _init():
 var report=[]
 for id in ["kettle","canoe","rowboat","small_sailboat"]:
  var n=P.generate(R.get_blueprint(id),R.default_config(id)) if id=="kettle" else H.generate(R.get_blueprint(id),R.default_config(id))
  var mesh_node=n.get_node("PourSpout" if id=="kettle" else "HullShell")
  var edges={};var winding={};var a=mesh_node.mesh.surface_get_arrays(0);var v=a[Mesh.ARRAY_VERTEX];var idx=a[Mesh.ARRAY_INDEX]
  for j in range(0,idx.size(),3):
   for k in range(3):
    var p=key(v[idx[j+k]]);var q=key(v[idx[j+(k+1)%3]]);var e=p+"|"+q if p<q else q+"|"+p
    edges[e]=edges.get(e,0)+1;winding[e]=winding.get(e,0)+(1 if p<q else -1)
  var boundary=0;var nonmanifold=0;var reversed=0
  for e in edges:
   if edges[e]==1:boundary+=1
   if edges[e]>2:nonmanifold+=1
   if edges[e]==2 and winding[e]!=0:reversed+=1
  report.append({"id":id,"boundaries":boundary,"nonmanifold_edges":nonmanifold,"winding_errors":reversed,"triangles":idx.size()/3})
  n.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/hollow_equipment_audit.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"  "));print(report)
 var failures=0
 for row in report:
  failures+=int(row.boundaries)+int(row.nonmanifold_edges)+int(row.winding_errors)
 quit(1 if failures else 0)
