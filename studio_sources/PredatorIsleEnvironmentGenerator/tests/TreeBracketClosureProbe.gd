extends SceneTree
const Details=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeVariantDetails.gd")
const G=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize() -> void:
	var records:Array=[]
	for item in [[.13,12,.0],[.28,18,1.37],[.21,24,4.5]]:
		var parts:Array=[]
		for i in 3: parts.append(G.part("bracket_band_%d"%i,{}))
		Details._bracket(parts,Vector3.ZERO,Vector3(0,0,1),item[0],item[1],item[2])
		var root:=Node3D.new();root.name="ClosedBracket"
		for p in parts:
			var arrays:Array=[];arrays.resize(Mesh.ARRAY_MAX)
			arrays[Mesh.ARRAY_VERTEX]=p.vertices;arrays[Mesh.ARRAY_NORMAL]=p.normals;arrays[Mesh.ARRAY_TEX_UV]=p.uvs;arrays[Mesh.ARRAY_INDEX]=p.indices
			var mesh:=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
			var material:=StandardMaterial3D.new();material.albedo_color=Color(.43,.31,.18);mesh.surface_set_material(0,material)
			var node:=MeshInstance3D.new();node.name=p.name;node.mesh=mesh;root.add_child(node)
		var path:="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/organic_repair_096/bracket_%d.glb"%item[1]
		var result:Dictionary=Exporter.export_prop(root,path)
		assert(not result.has("error"),str(result));root.free()
		records.append({"path":path,"sha256":FileAccess.get_sha256(path)})
	var f:=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/organic_repair_096/bracket_probe.json",FileAccess.WRITE)
	f.store_string(JSON.stringify({"records":records,"source_sha256":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeVariantDetails.gd")},"\t"))
	quit(0)
