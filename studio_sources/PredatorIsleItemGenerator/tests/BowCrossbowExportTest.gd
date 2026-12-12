extends SceneTree
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/BowCrossbowConstruction.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
var failures:Array=[]
func _init():call_deferred("run")
func count(node:Node)->int:
 var total:int=0
 if node is MeshInstance3D:
  for s in node.mesh.get_surface_count():
   var a:Array=node.mesh.surface_get_arrays(s);total+=(a[Mesh.ARRAY_INDEX].size() if not a[Mesh.ARRAY_INDEX].is_empty() else a[Mesh.ARRAY_VERTEX].size())/3
 for child in node.get_children():total+=count(child)
 return total
func run():
 DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/bow_exports")
 var records:Array=[]
 for id in ["bow","crossbow"]:
  var cfg:Dictionary={"seed":731,"quality":.8,"condition":.7,"lod":1,"parameters":{"length":1.5 if id=="bow" else .75},"materials":{"body":"hardwood","fittings":"woven_rope" if id=="bow" else "steel","grip":"leather","limbs":"composite","string":"woven_rope"}}
  var root:=Node3D.new();root.name=id;B.build(root,cfg,id);var before:int=count(root)
  var path:String="res://studio_sources/PredatorIsleItemGenerator/reports/revision/bow_exports/"+id+".glb";var result:Dictionary=E.export_mesh(root,path)
  if result.has("error"):failures.append(result.error)
  var doc:=GLTFDocument.new();var state:=GLTFState.new();var error:int=doc.append_from_file(path,state)
  if error!=OK:failures.append(id+": reload failed")
  else:
   var reload:Node=doc.generate_scene(state)
   if count(reload)!=before:failures.append(id+": triangle parity")
   if id=="crossbow":
    var trigger=root.get_node("Trigger")
    if trigger.position.length()<.1 or not trigger.get_meta("moving",false):failures.append("trigger local hinge pivot")
   records.append({"id":id,"triangles":before,"bytes":FileAccess.get_file_as_bytes(path).size()});reload.free()
  root.free()
 var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/bow_export_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"failures":failures},"\t"));print("BOW_EXPORT ",records," failures ",failures);quit(0 if failures.is_empty() else 1)
