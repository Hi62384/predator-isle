extends SceneTree
## External harness: never included in the production PCK.
const Botanical = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const Assets = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd")
var errors = []
var texture_cache = {}
var retained_textures = []
func _initialize(): call_deferred("run")
func texture_signature(texture, target_size=Vector2i.ZERO):
	if texture == null: return null
	var id = str(texture.get_instance_id()) + ":" + str(target_size)
	if texture_cache.has(id): return texture_cache[id]
	var image = texture.get_image()
	if image == null or image.is_empty():
		errors.append("Unreadable texture " + texture.resource_path); return {"error":true}
	if image.is_compressed(): image.decompress()
	image.clear_mipmaps(); image.convert(Image.FORMAT_RGBA8)
	if target_size != Vector2i.ZERO and image.get_size() != target_size:
		image.resize(target_size.x, target_size.y, Image.INTERPOLATE_LANCZOS)
	var hash = HashingContext.new(); hash.start(HashingContext.HASH_SHA256); hash.update(image.get_data())
	var result = {"width":image.get_width(), "height":image.get_height(), "rgba_sha256":hash.finish().hex_encode()}
	var bytes = image.get_data(); var rg = PackedByteArray(); var channels = [PackedByteArray(),PackedByteArray(),PackedByteArray(),PackedByteArray()]
	for i in range(0,bytes.size(),4):
		rg.append(bytes[i]); rg.append(bytes[i+1])
		for channel in 4: channels[channel].append(bytes[i+channel])
	var channel_hashes = []
	for bytes_channel in channels:
		var channel_hash = HashingContext.new(); channel_hash.start(HashingContext.HASH_SHA256); channel_hash.update(bytes_channel); channel_hashes.append(channel_hash.finish().hex_encode())
	var rg_hash = HashingContext.new(); rg_hash.start(HashingContext.HASH_SHA256); rg_hash.update(rg)
	result["channel_sha256"] = channel_hashes; result["rg_sha256"] = rg_hash.finish().hex_encode()
	retained_textures.append(texture)
	texture_cache[id] = result
	return result
func describe(node, pixel_hashes=true):
	var hash = HashingContext.new(); hash.start(HashingContext.HASH_SHA256)
	var materials = []; var triangles = 0
	for mesh_node in Generator._mesh_nodes(node):
		hash.update(var_to_bytes(mesh_node.transform))
		for surface in mesh_node.mesh.get_surface_count():
			var arrays = mesh_node.mesh.surface_get_arrays(surface)
			hash.update(var_to_bytes(arrays))
			triangles += (arrays[Mesh.ARRAY_INDEX].size() if arrays[Mesh.ARRAY_INDEX] != null and not arrays[Mesh.ARRAY_INDEX].is_empty() else arrays[Mesh.ARRAY_VERTEX].size()) / 3
			var m = mesh_node.get_active_material(surface)
			if not m is BaseMaterial3D: errors.append("Missing standard material"); continue
			var info = {"name":m.resource_name,"transparency":m.transparency,"cull_mode":m.cull_mode,"normal_enabled":m.normal_enabled,"albedo_texture":m.albedo_texture != null,"normal_texture":m.normal_texture != null,"roughness_texture":m.roughness_texture != null,"roughness_texture_channel":m.roughness_texture_channel}
			if pixel_hashes:
				info.merge({"color":[m.albedo_color.r,m.albedo_color.g,m.albedo_color.b,m.albedo_color.a],"roughness":m.roughness,"metallic":m.metallic,"normal_scale":m.normal_scale,"alpha_scissor_threshold":m.alpha_scissor_threshold,"uv1_scale":[m.uv1_scale.x,m.uv1_scale.y,m.uv1_scale.z],"albedo_pixels":texture_signature(m.albedo_texture),"normal_pixels":texture_signature(m.normal_texture),"roughness_pixels":texture_signature(m.roughness_texture)})
				# Godot GLTF ORM packing resizes roughness to the material image size.
				# Keep raw signatures above for exact source/PCK parity; additionally
				# certify the exact expected Lanczos-resampled export pixels.
				if m.roughness_texture != null:
					var export_size = Vector2i(m.roughness_texture.get_width(), m.roughness_texture.get_height())
					if m.albedo_texture != null:
						export_size.x = maxi(export_size.x, m.albedo_texture.get_width())
						export_size.y = maxi(export_size.y, m.albedo_texture.get_height())
					info["roughness_export_pixels"] = texture_signature(m.roughness_texture, export_size)
			materials.append(info)
	var bounds = Generator.compute_bounds(node)
	return {"bounds_min":[bounds.position.x,bounds.position.y,bounds.position.z],"bounds_size":[bounds.size.x,bounds.size.y,bounds.size.z],"triangles":triangles,"surfaces":materials.size(),"geometry_sha256":hash.finish().hex_encode(),"materials":materials}
func run():
	var args = OS.get_cmdline_user_args(); var folder = args[0]; var do_export = args.has("--export")
	DirAccess.make_dir_recursive_absolute(folder)
	var registry = Registry.new(); assert(registry.load_catalog())
	var ids = []
	for base in registry.curated_ids:
		for id in registry.variant_groups.get(base,[base]):
			if not ids.has(id): ids.append(id)
	var curated_ids = ids.duplicate()
	for extra in ["debris_pine_needles", "debris_fallen_petals", "tree_spruce", "tree_fir", "plant_moss"]:
		if not ids.has(extra): ids.append(extra)
	if args.has("--exclude-family"):
		var index = args.find("--exclude-family")
		var excluded = str(args[index+1])
		ids = ids.filter(func(id): return str(registry.get_definition(id).generator_family) != excluded)
	if args.has("--ids"): ids = Array(str(args[args.find("--ids")+1]).split(","))
	if args.has("--smoke"): ids = ["tree_oak", "plant_moss", "ore_copper"]
	var rows = []; var raw_sources = {}
	for filename in DirAccess.get_files_at("res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components"):
		if filename.ends_with(".obj.txt"): raw_sources[filename] = FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/"+filename)
	var compact_templates = {}
	for filename in raw_sources:
		var component_id = str(filename).trim_suffix(".obj.txt")
		var compact = Botanical.compact_foliage([{"component_id":component_id,"transform":Transform3D.IDENTITY,"material":{}}])
		var hash = HashingContext.new(); hash.start(HashingContext.HASH_SHA256); hash.update(var_to_bytes(compact))
		compact_templates[component_id] = {"compiled_instances":compact.compiled_instances,"payload_sha256":hash.finish().hex_encode()}
	for id in ids:
		var definition = registry.get_definition(id); var dna = DNA.normalize({"seed":785122,"quality":1})
		var generator = Generator.new(); generator.prepare()
		var payload = generator.generate(definition,dna); var result = generator.build_result(definition,dna,payload)
		if result.has("error"):
			errors.append(str(id)+": "+str(result.error)); continue
		var row = {"prop_id":id,"curated_default":curated_ids.has(id),"family":definition.generator_family,"dna":dna,"source":describe(result.node), "bounds_min":[result.bounds.position.x,result.bounds.position.y,result.bounds.position.z], "bounds_size":[result.bounds.size.x,result.bounds.size.y,result.bounds.size.z]}
		if do_export:
			var path = folder.path_join(str(id)+".glb"); var exported = Exporter.export_prop(result.node,path)
			if exported.has("error"): errors.append(str(id)+": export "+str(exported.error))
			else:
				var imported = Assets.new().instantiate_path(path)
				if imported.has("error"): errors.append(str(id)+": import "+str(imported.error))
				else:
					row["roundtrip"] = describe(imported.node,false)
					if row.source.triangles != row.roundtrip.triangles: errors.append(str(id)+": triangle loss on roundtrip")
					imported.node.free()
		rows.append(row); result.node.free()
		var file = FileAccess.open(folder.path_join("probe.json"),FileAccess.WRITE)
		file.store_string(JSON.stringify({"version":DNA.GENERATOR_VERSION,"curated_count":curated_ids.size(),"curated_base_count":registry.curated_ids.size(),"rows":rows,"raw_obj_sources":raw_sources,"compact_templates":compact_templates,"errors":errors},"\t")); file.close()
		print("ASSET_PARITY ",id," ",row.source.triangles)
	print("ASSET_PARITY_DONE ",rows.size()," errors ",errors.size())
	quit(0 if errors.is_empty() else 1)
