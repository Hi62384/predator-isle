extends RefCounted
const NormalExport = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/GLTFNormalExport.gd")
const ProjectionBake = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PortableProjectionBake.gd")
static func export_mesh(node: Node3D, path: String) -> Dictionary:
	if not is_instance_valid(node): return {"error": "Generate or load an asset first"}
	var pristine = node.duplicate(7)
	_restore_preview(pristine)
	var result = _export_pristine(pristine, path)
	pristine.free()
	return result
static func _restore_preview(node: Node) -> void:
	node.scene_file_path=""
	if node is MeshInstance3D and node.has_meta("_studio_preview_state"):
		var state = node.get_meta("_studio_preview_state")
		node.visible = state.visible
		node.material_override = state.material_override
		node.remove_meta("_studio_preview_state")
	for child in node.get_children(): _restore_preview(child)
static func _export_pristine(node: Node3D, path: String) -> Dictionary:
	var extension = path.get_extension().to_lower()
	var error = OK
	var projection:Dictionary={"baked":0,"fallback":0,"pixels":0}
	if extension == "glb" or extension == "gltf":
		# Bake supported local-space projection into bounded portable UV/PBR
		# atlases. Unsupported features remain explicitly disclosed fallbacks.
		projection=ProjectionBake.prepare(node)
		var document = GLTFDocument.new()
		var state = GLTFState.new()
		error = document.append_from_scene(node, state)
		if error == OK: error = document.write_to_filesystem(state, path)
		if error == OK: error = _repair_texture_transforms(path)
		if error == OK:
			error = NormalExport.repair(path)
			if error != OK:
				# Do not leave a knowingly incorrect normal-map artifact looking usable.
				DirAccess.remove_absolute(path)
				return {"error": NormalExport.last_error if not NormalExport.last_error.is_empty() else "Cannot finish portable normal-map export; use a smaller texture or export the source model directly."}
	elif extension == "tscn" or extension == "scn":
		var copy = node.duplicate(7)
		var portability_errors: Array[String] = []
		_portable_node_resources(copy, {}, portability_errors)
		if not portability_errors.is_empty():
			copy.free()
			return {"error": "Cannot embed model resources: " + "; ".join(portability_errors)}
		_set_owners(copy, copy)
		var packed = PackedScene.new()
		error = packed.pack(copy)
		if error == OK: error = ResourceSaver.save(packed, path, ResourceSaver.FLAG_BUNDLE_RESOURCES)
		copy.free()
	elif extension == "obj":
		return _export_obj(node, path)
	elif extension == "res" or extension == "tres":
		var mesh = _merge_meshes(node)
		var portability_errors: Array[String] = []
		mesh = _portable_value(mesh, {}, portability_errors)
		if not portability_errors.is_empty(): return {"error": "Cannot embed mesh resources: " + "; ".join(portability_errors)}
		error = ResourceSaver.save(mesh, path, ResourceSaver.FLAG_BUNDLE_RESOURCES)
	else:
		return {"error": "Unsupported export type. Choose .glb, .tscn, .obj, .res or .tres"}
	if error != OK: return {"error": "Export failed with error " + str(error)}
	if not FileAccess.file_exists(path): return {"error": "Export did not create a file"}
	var note:String=""
	if int(projection.fallback)>0:note="Some GLB surfaces exceeded the projection bake budget or used unsupported features and retain UV fallback. Native Godot scenes retain exact projection."
	elif int(projection.baked)>0:note="Triplanar PBR sampled into portable UV atlases; native shader filtering remains exclusive to native Godot scenes."
	return {"ok":true,"path":path,"bytes":FileAccess.get_file_as_bytes(path).size(),"projection_fallback":int(projection.fallback)>0,"projection_baked_surfaces":int(projection.baked),"projection_fallback_surfaces":int(projection.fallback),"projection_baked_pixels":int(projection.pixels),"projection_reused_surfaces":int(projection.get("reused",0)),"projection_unique_bakes":int(projection.get("unique_baked",0)),"projection_fallback_reasons":projection.get("fallback_reasons",{}),"note":note}
static func _portable_uv_fallback(node:Node,cache:Dictionary)->bool:
	var changed:bool=false
	if node is MeshInstance3D and node.mesh:
		for i in node.mesh.get_surface_count():
			var mat=node.get_active_material(i)
			if mat is StandardMaterial3D and mat.uv1_triplanar:
				var key:int=mat.get_instance_id()
				if not cache.has(key):
					var copy:StandardMaterial3D=mat.duplicate()
					copy.uv1_triplanar=false;copy.uv1_scale.z=1.0;cache[key]=copy
				if node.material_override==mat:node.material_override=cache[key]
				else:node.set_surface_override_material(i,cache[key])
				changed=true
	for child in node.get_children():
		if _portable_uv_fallback(child,cache):changed=true
	return changed
static func _repair_texture_transforms(path: String) -> Error:
	# Godot 4.6 emits the common UV1 transform for base color / ORM but omits it
	# from normalTexture. Preserve each texture's UV set and copy the same-set
	# transform to omitted slots; normalTexture.scale is normal strength, not UV scale.
	var binary = path.get_extension().to_lower() == "glb"
	var bytes = FileAccess.get_file_as_bytes(path)
	var json_bytes = bytes
	var tail = PackedByteArray()
	if binary:
		if bytes.size() < 20 or bytes.decode_u32(0) != 0x46546c67 or bytes.decode_u32(16) != 0x4e4f534a: return ERR_FILE_CORRUPT
		var json_length = bytes.decode_u32(12)
		if 20 + json_length > bytes.size(): return ERR_FILE_CORRUPT
		json_bytes = bytes.slice(20, 20 + json_length)
		tail = bytes.slice(20 + json_length)
	var document = JSON.parse_string(json_bytes.get_string_from_utf8())
	if not document is Dictionary: return ERR_FILE_CORRUPT
	var changed = false
	for material in document.get("materials", []):
		var pbr: Dictionary = material.get("pbrMetallicRoughness", {})
		# glTF PBR color factors are bounded even if a Godot material used HDR tint.
		# Clamp legacy/imported overbright factors; generated materials are already bounded.
		if pbr.has("baseColorFactor"):
			for channel in pbr.baseColorFactor.size():
				var bounded=clampf(float(pbr.baseColorFactor[channel]),0,1)
				if bounded!=pbr.baseColorFactor[channel]:pbr.baseColorFactor[channel]=bounded;changed=true
		for factor in ["metallicFactor","roughnessFactor"]:
			if pbr.has(factor):
				var bounded=clampf(float(pbr[factor]),0,1)
				if bounded!=pbr[factor]:pbr[factor]=bounded;changed=true
		var slots: Array = []
		for key in ["baseColorTexture", "metallicRoughnessTexture"]:
			if pbr.has(key): slots.append(pbr[key])
		for key in ["normalTexture", "occlusionTexture", "emissiveTexture"]:
			if material.has(key): slots.append(material[key])
		var transforms = {}
		for slot in slots:
			var transform: Dictionary = slot.get("extensions", {}).get("KHR_texture_transform", {})
			if not transform.is_empty(): transforms[int(slot.get("texCoord", 0))] = transform
		for slot in slots:
			var uv_set = int(slot.get("texCoord", 0))
			if not transforms.has(uv_set) or slot.get("extensions", {}).has("KHR_texture_transform"): continue
			if not slot.has("extensions"): slot["extensions"] = {}
			slot.extensions["KHR_texture_transform"] = transforms[uv_set].duplicate(true)
			changed = true
	if not changed: return OK
	# Godot JSON.parse represents all numbers as float. glTF indices/counts must
	# remain integer JSON tokens for strict importers (including Blender).
	var encoded = JSON.stringify(_gltf_number_types(document)).to_utf8_buffer()
	var file = FileAccess.open(path, FileAccess.WRITE)
	if file == null: return FileAccess.get_open_error()
	if binary:
		while encoded.size() % 4: encoded.append(32)
		file.store_32(0x46546c67)
		file.store_32(2)
		file.store_32(20 + encoded.size() + tail.size())
		file.store_32(encoded.size())
		file.store_32(0x4e4f534a)
		file.store_buffer(encoded)
		file.store_buffer(tail)
	else: file.store_buffer(encoded)
	file.close()
	return OK
static func _gltf_number_types(value: Variant) -> Variant:
	if value is float and is_finite(value) and value == floor(value) and absf(value) <= 9007199254740991.0: return int(value)
	if value is Array:
		for i in value.size(): value[i] = _gltf_number_types(value[i])
	elif value is Dictionary:
		for key in value: value[key] = _gltf_number_types(value[key])
	return value
static func _portable_node_resources(node: Node, copies: Dictionary, errors: Array[String]) -> void:
	# Node.duplicate() intentionally shares resources. Replace only the export copy's
	# resource graph, including mesh surfaces, overrides, particle meshes and all PBR slots.
	for property in node.get_property_list():
		if not (int(property.usage) & PROPERTY_USAGE_STORAGE): continue
		var value = node.get(property.name)
		if value is Resource or value is Array or value is Dictionary: node.set(property.name, _portable_value(value, copies, errors))
	for child in node.get_children(): _portable_node_resources(child, copies, errors)
static func _portable_value(value: Variant, copies: Dictionary, errors: Array[String]) -> Variant:
	if value is Resource:
		var identity: int = value.get_instance_id()
		if copies.has(identity): return copies[identity]
		if value is Texture2D:
			# Bundling a CompressedTexture2D alone still stores its original .ctex load_path.
			# An ImageTexture embeds decoded pixels and works without the originating project.
			var pixels: Image = value.get_image()
			if pixels == null or pixels.is_empty():
				errors.append("Unreadable texture " + str(value.resource_path))
				return null
			if pixels.is_compressed():
				pixels = pixels.duplicate()
				if pixels.decompress() != OK:
					errors.append("Texture cannot be decoded: " + str(value.resource_path))
					return null
			var embedded := ImageTexture.create_from_image(pixels)
			embedded.resource_name = value.resource_name
			copies[identity] = embedded
			return embedded
		var copied: Resource = value.duplicate(false)
		if copied == null:
			errors.append("Resource cannot be copied: " + value.get_class())
			return null
		copies[identity] = copied
		for property in value.get_property_list():
			if not (int(property.usage) & PROPERTY_USAGE_STORAGE): continue
			if str(property.name) in ["resource_path", "resource_scene_unique_id"]: continue
			var member = value.get(property.name)
			if member is Resource or member is Array or member is Dictionary:
				copied.set(property.name, _portable_value(member, copies, errors))
		# PrimitiveMesh and ArrayMesh differ in how surface materials are serialized.
		if value is ArrayMesh and copied is ArrayMesh:
			for surface in value.get_surface_count():
				copied.surface_set_material(surface, _portable_value(value.surface_get_material(surface), copies, errors))
		return copied
	if value is Array:
		var result = value.duplicate()
		for i in result.size(): result[i] = _portable_value(value[i], copies, errors)
		return result
	if value is Dictionary:
		var result = value.duplicate()
		for key in result: result[key] = _portable_value(value[key], copies, errors)
		return result
	return value
static func _set_owners(node: Node, owner_node: Node) -> void:
	node.scene_file_path = ""
	if node != owner_node: node.owner = owner_node
	for child in node.get_children(): _set_owners(child, owner_node)
static func _collect(root: Node, transform: Transform3D, out: Array) -> void:
	if root is Node3D: transform = transform * root.transform
	if root is MeshInstance3D and root.mesh:
		for index in root.mesh.get_surface_count(): out.append({"arrays": root.mesh.surface_get_arrays(index), "transform": transform, "material": root.get_active_material(index), "name": root.name})
	for child in root.get_children(): _collect(child, transform, out)
static func _merge_meshes(root: Node3D) -> ArrayMesh:
	var surfaces = []
	_collect(root, Transform3D.IDENTITY, surfaces)
	var mesh = ArrayMesh.new()
	for source in surfaces:
		var arrays = source.arrays.duplicate(true)
		var points = arrays[Mesh.ARRAY_VERTEX]
		var normals = arrays[Mesh.ARRAY_NORMAL]
		var basis = source.transform.basis.inverse().transposed()
		for i in points.size(): points[i] = source.transform * points[i]
		for i in normals.size(): normals[i] = (basis * normals[i]).normalized()
		arrays[Mesh.ARRAY_VERTEX] = points
		arrays[Mesh.ARRAY_NORMAL] = normals
		# A mirrored node reverses triangle orientation after baking its transform.
		# Restore Godot clockwise winding before converting to another format.
		if source.transform.basis.determinant() < 0:
			var faces: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
			if faces.is_empty():
				for j in points.size(): faces.append(j)
			for j in range(0,faces.size(),3):
				var swap = faces[j+1]; faces[j+1]=faces[j+2]; faces[j+2]=swap
			arrays[Mesh.ARRAY_INDEX]=faces
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
		mesh.surface_set_material(mesh.get_surface_count() - 1, source.material)
	return mesh
static func _export_obj(root: Node3D, path: String) -> Dictionary:
	var mesh = _merge_meshes(root)
	var file = FileAccess.open(path, FileAccess.WRITE)
	if not file: return {"error": "Cannot write OBJ file"}
	file.store_line("# Predator Isle Item Studio — geometry-only OBJ; use GLB for PBR materials")
	var offset = 1
	for surface in mesh.get_surface_count():
		var arrays = mesh.surface_get_arrays(surface)
		file.store_line("o surface_" + str(surface))
		for p in arrays[Mesh.ARRAY_VERTEX]: file.store_line("v %.7f %.7f %.7f" % [p.x, p.y, p.z])
		for n in arrays[Mesh.ARRAY_NORMAL]: file.store_line("vn %.7f %.7f %.7f" % [n.x, n.y, n.z])
		var indices = arrays[Mesh.ARRAY_INDEX]
		if not indices:
			indices = PackedInt32Array()
			for index in arrays[Mesh.ARRAY_VERTEX].size(): indices.append(index)
		for i in range(0, indices.size(), 3):
			var a = offset + indices[i]
			var b = offset + indices[i + 1]
			var c = offset + indices[i + 2]
			file.store_line("f %d//%d %d//%d %d//%d" % [a, a, c, c, b, b])
		offset += arrays[Mesh.ARRAY_VERTEX].size()
	file.close()
	return {"ok": true, "path": path, "bytes": FileAccess.get_file_as_bytes(path).size(), "note": "OBJ is geometry-only; GLB preserves materials"}
