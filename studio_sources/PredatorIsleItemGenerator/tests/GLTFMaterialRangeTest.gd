extends SceneTree
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 for id in ["cloth","softwood","hardwood","steel","leather"]:
  var color=M.make(id,.92,731,.8).albedo_color
  for value in [color.r,color.g,color.b,color.a]:
   if value<0 or value>1:errors.append("Generated factor outside glTF range: "+id)
 var root=Node3D.new();var n=MeshInstance3D.new();n.mesh=BoxMesh.new();var mat=StandardMaterial3D.new();mat.albedo_color=Color(1.3,1.15,.8,1);n.material_override=mat;root.add_child(n)
 var path="user://gltf_material_range.glb";var result=E.export_mesh(root,path)
 if not result.get("ok",false):errors.append(result)
 else:
  var bytes=FileAccess.get_file_as_bytes(path);var document=JSON.parse_string(bytes.slice(20,20+bytes.decode_u32(12)).get_string_from_utf8())
  for material in document.materials:
   for value in material.get("pbrMetallicRoughness",{}).get("baseColorFactor",[]):
    if value<0 or value>1:errors.append("Exported factor outside glTF range")
 if absf(mat.albedo_color.r-1.3)>.00001:errors.append("Exporter mutated source material")
 root.free()
 var report={"passed":errors.is_empty(),"errors":errors};FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/gltf_material_range_test.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"));print(report);quit(0 if errors.is_empty() else 1)
