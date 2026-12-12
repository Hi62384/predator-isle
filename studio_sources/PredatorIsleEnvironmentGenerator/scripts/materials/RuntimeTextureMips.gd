extends RefCounted
## Runtime GLTFDocument PNG decoding does not create mip chains by default.
## Repair shared PBR textures once, without touching source files or scripts.
const MAX_IMAGE_PIXELS := 16 * 1024 * 1024
const MAX_TOTAL_PIXELS := 32 * 1024 * 1024
const MAX_TEXTURES := 128

static func repair(node: Node) -> String:
	var state := {"textures":{},"materials":{},"pixels":0,"count":0,"edits":[]}
	var error := _walk(node,state)
	# Do not partially mutate shared imported resources if a later map is rejected.
	if error.is_empty():
		for edit in state.edits: edit.material.set_texture(edit.slot,edit.texture)
	return error

static func _walk(node: Node, state: Dictionary) -> String:
	if node is MeshInstance3D and node.mesh:
		for surface in node.mesh.get_surface_count():
			var material: Material = node.get_active_material(surface)
			if not material is BaseMaterial3D: continue
			var identity := material.get_instance_id()
			if state.materials.has(identity): continue
			state.materials[identity] = true
			for slot in [BaseMaterial3D.TEXTURE_ALBEDO,BaseMaterial3D.TEXTURE_NORMAL,BaseMaterial3D.TEXTURE_ROUGHNESS,BaseMaterial3D.TEXTURE_METALLIC,BaseMaterial3D.TEXTURE_AMBIENT_OCCLUSION,BaseMaterial3D.TEXTURE_EMISSION,BaseMaterial3D.TEXTURE_DETAIL_ALBEDO,BaseMaterial3D.TEXTURE_DETAIL_NORMAL]:
				var texture: Texture2D = material.get_texture(slot)
				if not texture: continue
				var renormalize: bool = slot in [BaseMaterial3D.TEXTURE_NORMAL,BaseMaterial3D.TEXTURE_DETAIL_NORMAL]
				var key := str(texture.get_instance_id())+":"+str(renormalize)
				if state.textures.has(key):
					state.edits.append({"material":material,"slot":slot,"texture":state.textures[key]}); continue
				var count := texture.get_width()*texture.get_height()
				if count > MAX_IMAGE_PIXELS: return "Runtime texture exceeds 4096-equivalent mipmap safety budget; resize the texture before importing."
				var pixels := texture.get_image()
				if pixels == null or pixels.is_empty(): return "Imported PBR texture is unreadable: "+str(texture.resource_path)
				if pixels.has_mipmaps(): state.textures[key]=texture; continue
				if int(state.pixels)+count > MAX_TOTAL_PIXELS or int(state.count)>=MAX_TEXTURES:
					return "Runtime PBR mipmap generation exceeds the bounded 32 Mi-pixel /128-texture budget; resize or split this imported asset."
				if pixels.is_compressed() and pixels.decompress()!=OK: return "Cannot decode imported texture to generate mipmaps: "+str(texture.resource_path)
				var error := pixels.generate_mipmaps(renormalize)
				if error!=OK: return "Cannot create imported texture mipmaps (error "+str(error)+")."
				var filtered := ImageTexture.create_from_image(pixels)
				filtered.resource_name=texture.resource_name
				state.textures[key]=filtered
				state.pixels=int(state.pixels)+count
				state.count=int(state.count)+1
				state.edits.append({"material":material,"slot":slot,"texture":filtered})
	for child in node.get_children():
		var error := _walk(child,state)
		if not error.is_empty(): return error
	return ""
