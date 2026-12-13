extends SceneTree
const Alien=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/AlienGrowthGenerator.gd")
const Materials=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/MaterialLibrary.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize() -> void:
	var source_paths: Array = ["res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/AlienGrowthGenerator.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/OrganicGeometry.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/MaterialLibrary.gd","res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd"]
	var source_hashes: Dictionary = {}
	for path in source_paths: source_hashes[path] = FileAccess.get_sha256(path)
	var definition:Dictionary={}
	for candidate in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):
		if candidate.prop_id=="alien_alien_biomass_masses":definition=candidate;break
	assert(not definition.is_empty())
	var materials:=Materials.new();var records:Array=[]
	for item in [[731,0],[731,1],[731,2],[24681,1],[785122,1]]:
		var dna:Dictionary={"seed":item[0],"quality":item[1],"size":1.0,"detail":.65,"variation":.55,"material_variation":.25,"weathering":.15,"damage":0.0,"params":{}}
		var start:=Time.get_ticks_usec();var payload:Dictionary=Alien.generate(definition,dna)
		var generation_ms:float=(Time.get_ticks_usec()-start)/1000.0
		var root:=Node3D.new();root.name="actual_biomass_s%d_q%d"%item
		var tris:=0
		for part in payload.parts:
			var arrays:Array=[];arrays.resize(Mesh.ARRAY_MAX)
			arrays[Mesh.ARRAY_VERTEX]=part.vertices;arrays[Mesh.ARRAY_NORMAL]=part.normals;arrays[Mesh.ARRAY_TEX_UV]=part.uvs;arrays[Mesh.ARRAY_INDEX]=part.indices
			if part.has("colors"):arrays[Mesh.ARRAY_COLOR]=part.colors
			var mesh:=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
			mesh.surface_set_material(0,materials.get_material(part.material,dna));mesh.regen_normal_maps()
			var node:=MeshInstance3D.new();node.name=part.name;node.mesh=mesh;root.add_child(node);tris+=part.indices.size()/3
		var path:="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/organic_repair_096/biomass_s%d_q%d.glb"%item
		var result:Dictionary=Exporter.export_prop(root,path)
		assert(not result.has("error"),str(result))
		records.append({"seed":item[0],"quality":item[1],"triangles":tris,"raw_generation_ms":generation_ms,"path":path,"sha256":FileAccess.get_sha256(path)})
		root.free()
	var source_unchanged := true
	for path in source_paths: source_unchanged = source_unchanged and source_hashes[path] == FileAccess.get_sha256(path)
	assert(source_unchanged,"Source changed during organic export probe")
	var f:=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/organic_repair_096/cable_probe.json",FileAccess.WRITE)
	f.store_string(JSON.stringify({"mode":"Actual AlienGrowthGenerator + shared production materials/export; not UI interaction or native GPU rendering","records":records,"source_sha256":source_hashes,"source_unchanged":source_unchanged},"\t"))
	print("ORGANIC_CABLE_REPAIR_PROBE ",JSON.stringify(records))
	quit(0)
