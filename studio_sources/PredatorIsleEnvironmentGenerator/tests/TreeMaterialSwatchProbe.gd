extends SceneTree
## Structural material/export color-space test. This is not a runtime pixel test.
const Materials = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/MaterialLibrary.gd")
const Botanical = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")

func rgba(c: Color) -> Array: return [c.r,c.g,c.b,c.a]
func _initialize() -> void: call_deferred("run")
func run() -> void:
	var output := "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_rebuild/material_swatches"
	DirAccess.make_dir_recursive_absolute(output)
	var dna := {"seed":731,"weathering":.15,"material_variation":.25,"detail":.65}
	var profiles := [
		{"name":"old_oak_scalar","profile":Botanical.foliage_material(dna,Color(.22,.40,.075))},
		{"name":"new_oak_atlas","profile":Botanical.oak_foliage_material(dna)},
		{"name":"new_maple_atlas","profile":Botanical.maple_foliage_material(dna)},
		{"name":"new_oak_bark","profile":Botanical.oak_bark_material(dna)},
		{"name":"neutral_gray","calibration":true,"profile":{"color":Color(.5,.5,.5),"roughness":1.0}},
		{"name":"linear_vertex_mask","calibration":true,"profile":{"color":Color(.5,.5,.5),"roughness":1.0,"calibration_case":"linear_vertex_mask"},"vertex_color":Color(.2,.8,.4,1)}]
	var palette: Array = Botanical.foliage_palette(Botanical.oak_foliage_material(dna))
	for index in palette.size(): profiles.append({"name":"oak_atlas_palette_"+str(index),"profile":palette[index]})
	profiles.append({"name":"new_oak_spray","profile":Botanical.oak_spray_material(dna)})
	var library = Materials.new()
	var specimen := Node3D.new()
	var records: Array = []
	for i in profiles.size():
		var item: Dictionary = profiles[i]
		item.profile["calibration_case"] = item.name
		var material: StandardMaterial3D = library.get_material(item.profile,dna if not item.get("calibration",false) else {})
		material.resource_name = item.name
		var mesh := QuadMesh.new()
		mesh.size = Vector2(1,1)
		mesh.material = material
		var node := MeshInstance3D.new()
		node.name = item.name
		node.mesh = mesh
		if item.has("vertex_color"):
			var arrays := mesh.get_mesh_arrays()
			var colors := PackedColorArray()
			colors.resize(arrays[Mesh.ARRAY_VERTEX].size())
			colors.fill(item.vertex_color)
			arrays[Mesh.ARRAY_COLOR] = colors
			var colored := ArrayMesh.new()
			colored.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
			colored.surface_set_material(0,material)
			node.mesh = colored
		node.position.x = i*1.2
		specimen.add_child(node)
		var textures: Dictionary = {}
		for key in ["albedo_texture_path","normal_texture_path","roughness_texture_path"]:
			if item.profile.has(key): textures[key]=item.profile[key]
		records.append({"name":item.name,"source_albedo_srgb":rgba(material.albedo_color),
			"vertex_color_is_srgb":material.vertex_color_is_srgb,
			"vertex_color_linear":rgba(item.vertex_color) if item.has("vertex_color") else [],
			"expected_glb_factor_linear":rgba(material.albedo_color.srgb_to_linear()),
			"roughness":material.roughness,"normal_strength":material.normal_scale,
			"uv_scale":[material.uv1_scale.x,material.uv1_scale.y],"textures":textures,
			"alpha_cutoff":material.alpha_scissor_threshold if material.transparency==BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR else -1,
			"double_sided":material.cull_mode==BaseMaterial3D.CULL_DISABLED})
	var exported := Exporter.export_prop(specimen,output.path_join("tree_material_swatches.glb"))
	var native_exported := Exporter.export_prop(specimen,output.path_join("tree_material_swatches.tscn"))
	var report := {"scope":"Exact production StandardMaterial values, GLB color conversion and embedded image parity; NOT native renderer pixel validation.","dna":dna,"records":records,"export":exported,"native_export":native_exported,
		"rendering_limit":"Headless test has no raster output. Native Godot Compatibility appearance must be checked separately from Blender linear-light rendering.",
		"source_references":["https://github.com/godotengine/godot/blob/4.6-stable/scene/resources/material.cpp#L905","https://github.com/godotengine/godot/blob/4.6-stable/modules/gltf/gltf_document.cpp#L2522"]}
	FileAccess.open(output.path_join("source_materials.json"),FileAccess.WRITE).store_string(JSON.stringify(report,"\t"))
	specimen.free()
	print("TREE_MATERIAL_SWATCH_EXPORT ",JSON.stringify(exported))
	quit(1 if exported.has("error") or native_exported.has("error") else 0)
