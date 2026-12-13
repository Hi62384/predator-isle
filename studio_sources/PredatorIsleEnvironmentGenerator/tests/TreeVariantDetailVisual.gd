extends SceneTree
const G=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const D=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeVariantDetails.gd")
const Materials=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/MaterialLibrary.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize() -> void:
	var materials:=Materials.new()
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_repair_096/variant_fixture")
	for kind in ["moss","fungal"]:
		var wood:=G.part("trunk_and_branches",{"color":Color(.32,.23,.15),"roughness":.95,"pattern":"bark","scale":1.0})
		var points:=PackedVector3Array()
		for i in 9:points.append(Vector3(.03*sin(i),float(i)*.5,0))
		G.tube(wood,points,G.tapered_radii(.4,9,.35),12,0,.02)
		var parts:Array=[wood]
		var dna:Dictionary={"seed":731,"quality":1,"size":1.0}
		D.append_details(parts,{"display_name":kind+" tree"},dna,{})
		var root:=Node3D.new();root.name=kind+"_surface_fixture_NOT_FULL_TREE"
		for part in parts:
			var arrays:Array=[];arrays.resize(Mesh.ARRAY_MAX)
			arrays[Mesh.ARRAY_VERTEX]=part.vertices;arrays[Mesh.ARRAY_NORMAL]=part.normals;arrays[Mesh.ARRAY_TEX_UV]=part.uvs;arrays[Mesh.ARRAY_INDEX]=part.indices
			if part.has("colors"):arrays[Mesh.ARRAY_COLOR]=part.colors
			var mesh:=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
			mesh.surface_set_material(0,materials.get_material(part.material,dna));mesh.regen_normal_maps()
			var node:=MeshInstance3D.new();node.name=part.name;node.mesh=mesh;root.add_child(node)
		var exported:Dictionary=Exporter.export_prop(root,"res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_repair_096/variant_fixture/"+kind+".glb")
		assert(not exported.has("error"),str(exported))
		root.free()
	quit(0)
