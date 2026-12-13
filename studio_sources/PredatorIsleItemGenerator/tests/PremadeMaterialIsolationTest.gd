extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
var errors=[]
func fixture()->Node3D:
 var root=Node3D.new()
 var shared=StandardMaterial3D.new();shared.resource_name="blued_steel";shared.metallic=1.0
 for index in 2:
  var mesh=MeshInstance3D.new();mesh.mesh=BoxMesh.new();mesh.mesh.material=shared;root.add_child(mesh)
 return root
func _init():call_deferred("run")
func run():
 var a=fixture();var b=a.duplicate();var source=a.get_child(0).get_active_material(0)
 P._prepare(a,[],1.0,"steel","",1,1.0,{})
 P._prepare(b,[],1.0,"steel","",1,1.0,{})
 var am=a.get_child(0).get_active_material(0);var bm=b.get_child(0).get_active_material(0)
 if am!=a.get_child(1).get_active_material(0):errors.append("Identical surfaces within one root should reuse a material")
 if am==bm or am==source:errors.append("Generated roots must not share mutable material or source")
 var original=bm.albedo_color;am.albedo_color=Color.MAGENTA
 if bm.albedo_color!=original or source.albedo_color==Color.MAGENTA:errors.append("Material edit contaminated another instance/imported source")
 if P._authored_material_id(source,"aluminum_alloy")!="aluminum_alloy":errors.append("Canonical aluminum finish ignored")
 a.free();b.free()
 var report={"passed":errors.is_empty(),"errors":errors,"scope":"Per-root authored material isolation and canonical alloy identity; textures remain shared immutable"}
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/premade_material_isolation.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"))
 print(report);quit(0 if errors.is_empty() else 1)
