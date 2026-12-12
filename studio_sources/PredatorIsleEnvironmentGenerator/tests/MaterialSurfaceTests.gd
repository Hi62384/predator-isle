extends SceneTree
## Structural/export tests. Actual mesh render acceptance is a separate gate.
const Materials = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/MaterialLibrary.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const NormalRepair = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/GLTFNormalExport.gd")
var checks: Array = []
var failures: Array = []

func _initialize() -> void: call_deferred("run")
func check(condition: bool, label: String, detail: Variant = "") -> void:
	checks.append({"name": label, "passed": condition, "detail": detail})
	if not condition:
		failures.append(label)
		push_error(label + ": " + str(detail))

func run() -> void:
	var library = Materials.new()
	for surface in Materials.SURFACES:
		var profile = {"pattern": surface, "scale": 2.25, "color": "#87745c"}
		var material: StandardMaterial3D = library.get_material(profile)
		check(material.albedo_texture != null and material.normal_texture != null and material.roughness_texture != null, surface + " all PBR maps loaded")
		if not material.albedo_texture: continue
		check(material.albedo_texture.get_width() >= 256, surface + " map resolution >=256")
		check(material.albedo_texture.get_image().has_mipmaps(), surface + " filtered mipmaps available")
		check(not material.uv1_triplanar, surface + " portable mesh UV mapping")
		check(material == library.get_material(profile), surface + " repeated material reuses resource")
		check(material.roughness_texture_channel == BaseMaterial3D.TEXTURE_CHANNEL_RED, surface + " roughness red channel")
		var expected = Vector3.ONE if surface in ["leaf", "petal", "rings"] else Vector3(2.25,2.25,1.0)
		check(material.uv1_scale == expected, surface + " intended UV scale")
	var bark: StandardMaterial3D = library.get_material({"pattern":"bark"}, {"detail":0.1})
	var bark_high: StandardMaterial3D = library.get_material({"pattern":"bark"}, {"detail":1.0})
	check(bark != bark_high and bark.normal_scale < bark_high.normal_scale, "detail participates in material identity")
	check(bark.albedo_texture == bark_high.albedo_texture, "detail/seed do not duplicate PBR textures")
	for seed_value in range(330): library.get_material({"pattern":"bark"}, {"seed":seed_value})
	check(library.cache.size() <= Materials.MAX_MATERIALS and library.material_order.size() <= Materials.MAX_MATERIALS, "material cache bounded after 330 seeds", library.cache.size())
	for key in range(100): library.pattern_texture("unknown_descriptor_"+str(key))
	check(library.texture_cache.size() <= Materials.SURFACES.size(), "canonical albedo cache bounded under unknown input", library.texture_cache.size())
	check(library.normal_cache.size() <= Materials.SURFACES.size() and library.roughness_cache.size() <= Materials.SURFACES.size(), "canonical PBR map caches bounded")
	check(library.canonical_surface("porous", "mud") == "soil", "mud gets granular soil not generic organic pores")
	check(library.canonical_surface("organic", "membrane") == "membrane", "membrane gets subtle wrinkles/vessels")
	var atlas_profile = {"pattern":"leaf", "albedo_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/needle_spray.png", "alpha_scissor":0.38, "scale":9.0}
	var atlas: StandardMaterial3D = library.get_material(atlas_profile)
	check(atlas.albedo_texture != null and atlas.albedo_texture.get_image().detect_alpha() != Image.ALPHA_NONE, "needle atlas alpha preserved")
	check(atlas.transparency == BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR and is_equal_approx(atlas.alpha_scissor_threshold,0.38), "needle mask cutoff preserved")
	check(atlas.uv1_scale == Vector3.ONE and not atlas.uv1_triplanar and not atlas.normal_enabled, "atlas bypasses generic veins and repetition")
	check(atlas.cull_mode == BaseMaterial3D.CULL_DISABLED, "atlas double-sided preserved")
	check(atlas.albedo_texture.get_image().has_mipmaps(), "runtime needle atlas has mip chain")
	var bounded: StandardMaterial3D = library.get_material({"color":Color(1.2,-.1,.5,1.3),"pattern":"none"})
	check(bounded.albedo_color == Color(1,0,.5,1), "base reflectance and alpha bounded for glTF")
	var output = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/material_surfaces"
	DirAccess.make_dir_recursive_absolute(output)
	var root = Node3D.new()
	for item in [["bark",2.25],["stone",1.75],["leaf",1.0]]:
		var box = MeshInstance3D.new()
		box.name = str(item[0])
		var mesh = BoxMesh.new()
		mesh.material = library.get_material({"pattern":item[0],"scale":item[1],"color":"#87745c"})
		box.mesh = mesh
		box.position.x = root.get_child_count()*1.5
		root.add_child(box)
	atlas.resource_name = "PBR_needle_atlas"
	var card = MeshInstance3D.new()
	var plane = PlaneMesh.new()
	plane.material = atlas
	card.mesh = plane
	card.position.x = 4.5
	root.add_child(card)
	var path = output.path_join("uv_pbr_contract.glb")
	var exported = Exporter.export_prop(root,path)
	check(not exported.has("error"), "PBR contract exports actual GLB", exported)
	var gltf_path = output.path_join("uv_pbr_contract.gltf")
	var gltf_exported = Exporter.export_prop(root,gltf_path)
	check(not gltf_exported.has("error"), "PBR contract exports external-image GLTF", gltf_exported)
	root.free()
	if not exported.has("error"):
		var bytes = FileAccess.get_file_as_bytes(path)
		check(NormalRepair.repair(path) == OK and bytes == FileAccess.get_file_as_bytes(path), "GLB normal repair is byte-idempotent")
		var parsed = JSON.parse_string(bytes.slice(20,20+bytes.decode_u32(12)).get_string_from_utf8())
		check(parsed is Dictionary, "exported GLB JSON parses")
		if parsed is Dictionary:
			for entry in parsed.get("materials",[]):
				var name = str(entry.get("name",""))
				var pbr: Dictionary = entry.get("pbrMetallicRoughness",{})
				check(pbr.has("baseColorTexture"), name + " GLB albedo retained")
				if name == "PBR_needle_atlas":
					check(entry.get("alphaMode","") == "MASK" and is_equal_approx(float(entry.get("alphaCutoff",0)),0.38), "GLB atlas mask preserved")
					continue
				check(entry.has("normalTexture") and pbr.has("metallicRoughnessTexture"), name + " GLB normal and roughness retained")
				var expected_scale = 2.25 if name == "PBR_bark" else 1.75 if name == "PBR_stone" else 1.0
				for texture in [pbr.get("baseColorTexture",{}),entry.get("normalTexture",{}),pbr.get("metallicRoughnessTexture",{})]:
					var transform: Dictionary = texture.get("extensions",{}).get("KHR_texture_transform",{})
					var scale = transform.get("scale",[1.0,1.0])
					check(is_equal_approx(float(scale[0]),expected_scale) and is_equal_approx(float(scale[1]),expected_scale), name + " GLB texture UV scale matches preview", texture)
			for image_data in parsed.get("images",[]):
				check(image_data.has("bufferView") and not image_data.has("uri"), "GLB texture bytes embedded", image_data)
	if not gltf_exported.has("error"):
		var before = FileAccess.get_file_as_bytes(gltf_path)
		check(NormalRepair.repair(gltf_path) == OK and before == FileAccess.get_file_as_bytes(gltf_path), "external GLTF normal repair is byte-idempotent")
	var report = {"passed":failures.is_empty(),"checks":checks,"failures":failures,"scope":"Material resources, finite caches and actual GLB texture/UV/alpha serialization; not visual/native Windows acceptance"}
	var file = FileAccess.open(output.path_join("material_surface_tests.json"),FileAccess.WRITE)
	file.store_string(JSON.stringify(report,"\t"))
	print("MATERIAL_SURFACE_TESTS checks=",checks.size()," failures=",failures.size())
	quit(0 if failures.is_empty() else 1)
