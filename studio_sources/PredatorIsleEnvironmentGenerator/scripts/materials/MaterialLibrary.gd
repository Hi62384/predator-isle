extends RefCounted
## Shared original PBR surfaces. No pixel synthesis or texture uploads per seed.
## All generated materials use mesh UV0; no preview-only triplanar shaders.
## Imported PNGs are packaged by all_resources, and GLB embeds their image data.
var cache: Dictionary = {}
var texture_cache: Dictionary = {}
var normal_cache: Dictionary = {}
var roughness_cache: Dictionary = {}
var file_texture_cache: Dictionary = {}
var file_texture_order: Array = []
var material_order: Array = []
const MAX_MATERIALS = 256
const MAX_FILE_TEXTURES = 32
const SURFACE_ROOT = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/material_surfaces/"
const SURFACES = ["bark", "stone", "granite", "ore", "sediment", "calcite", "wood", "rings", "leaf", "petal", "organic", "porous", "fiber", "obsidian", "soil", "membrane"]
const NORMAL_STRENGTH = {"bark": 0.8, "stone": 0.68, "granite": 0.65, "ore": 0.5, "sediment": 0.7, "calcite": 0.5, "wood": 0.55, "rings": 0.4, "leaf": 0.35, "petal": 0.25, "organic": 0.35, "porous": 0.65, "fiber": 0.45, "obsidian": 0.24, "soil": 0.7, "membrane": 0.3}

func color_value(value: Variant, fallback: Color = Color(0.55, 0.55, 0.55)) -> Color:
	if value is Color: return value
	if value is String: return Color.from_string(value, fallback)
	if value is Array and value.size() >= 3: return Color(float(value[0]), float(value[1]), float(value[2]), float(value[3]) if value.size() > 3 else 1.0)
	return fallback

func get_material(profile: Dictionary, dna: Dictionary = {}) -> StandardMaterial3D:
	# Detail affects normal strength and must participate in material identity.
	var key = str(profile) + "|" + str(dna.get("weathering", 0.0)) + "|" + str(dna.get("material_variation", 0.0)) + "|" + str(dna.get("seed", 0)) + "|" + str(dna.get("detail", 0.65))
	if cache.has(key): return cache[key]
	var material = StandardMaterial3D.new()
	var base = color_value(profile.get("color", profile.get("albedo", "#808580")))
	var variation = clampf(float(dna.get("material_variation", 0.0)), 0.0, 1.0)
	var tint = float(posmod(int(dna.get("seed", 0)) * 617 + 29, 101)) / 100.0 - 0.5
	base = base.lightened(tint * variation * 0.3)
	var weathering = clampf(float(dna.get("weathering", 0.0)), 0.0, 1.0)
	base = base.lerp(Color(0.49, 0.47, 0.39, base.a), weathering * 0.18)
	# Reflectance is bounded; HDR belongs to emission, not glTF baseColorFactor.
	base = Color(clampf(base.r,0.0,1.0),clampf(base.g,0.0,1.0),clampf(base.b,0.0,1.0),clampf(base.a,0.0,1.0))
	material.albedo_color = base
	material.roughness = clampf(float(profile.get("roughness", 0.78)) + weathering * 0.15, 0.03, 1.0)
	material.metallic = clampf(float(profile.get("metallic", 0.0)), 0.0, 1.0)
	material.vertex_color_use_as_albedo = true
	# Generated COLOR arrays are linear reflectance multipliers, as required by
	# glTF COLOR_0. Literal sRGB vertex art must explicitly opt in at its source.
	material.vertex_color_is_srgb = bool(profile.get("vertex_color_is_srgb",false))
	material.cull_mode = BaseMaterial3D.CULL_DISABLED if profile.get("double_sided", false) else BaseMaterial3D.CULL_BACK
	material.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	material.uv1_triplanar = false
	var atlas_path = str(profile.get("albedo_texture_path", ""))
	if not atlas_path.is_empty():
		# Authored foliage masks own UV0, alpha and their complete sRGB pixel data.
		# Never overlay generic leaf veins or repeat a cutout atlas.
		material.albedo_texture = _load_texture(atlas_path)
		var atlas_normal := str(profile.get("normal_texture_path", ""))
		if not atlas_normal.is_empty():
			material.normal_texture = _load_texture(atlas_normal)
			material.normal_enabled = material.normal_texture != null
			material.normal_scale = float(profile.get("normal_strength", .22))
		var atlas_roughness := str(profile.get("roughness_texture_path", ""))
		if not atlas_roughness.is_empty():
			material.roughness_texture = _load_texture(atlas_roughness)
			material.roughness_texture_channel = BaseMaterial3D.TEXTURE_CHANNEL_RED
		if bool(profile.get("atlas",true)):
			material.uv1_scale = Vector3.ONE
			material.cull_mode = BaseMaterial3D.CULL_DISABLED
		else:
			var physical_scale := float(profile.get("scale",1.0))
			material.uv1_scale = Vector3(physical_scale,physical_scale,1.0)
	if profile.has("alpha_scissor"):
		material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
		material.alpha_scissor_threshold = clampf(float(profile.alpha_scissor), 0.0, 1.0)
		material.cull_mode = BaseMaterial3D.CULL_DISABLED
	elif profile.get("transparent", false) or base.a < 0.99:
		material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_DEPTH_PRE_PASS
		if not profile.has("double_sided") or bool(profile.double_sided): material.cull_mode = BaseMaterial3D.CULL_DISABLED
	var emission = color_value(profile.get("emission", "#000000"), Color.BLACK)
	if emission.get_luminance() > 0.001 and float(profile.get("emission_energy", .65)) > 0.0:
		material.emission_enabled = true
		material.emission = emission
		material.emission_energy_multiplier = float(profile.get("emission_energy", 0.65))
	var pattern = str(profile.get("pattern", "")).to_lower()
	if atlas_path.is_empty() and not pattern.is_empty() and not pattern in ["none", "glass", "crystal", "slime"]:
		var surface = canonical_surface(pattern, str(profile.get("region", "")))
		material.albedo_texture = pattern_texture(surface)
		if material.albedo_texture:
			material.normal_enabled = normal_cache.get(surface) != null
			material.normal_texture = normal_cache.get(surface)
			material.normal_scale = float(profile.get("normal_strength",NORMAL_STRENGTH.get(surface, 0.5))) * lerpf(0.75, 1.15, clampf(float(dna.get("detail", 0.65)), 0.0, 1.0))
			material.roughness_texture = roughness_cache.get(surface)
			material.roughness_texture_channel = BaseMaterial3D.TEXTURE_CHANNEL_RED
			# KHR_texture_transform is standard glTF. Dedicated leaf/petal/endgrain
			# maps are authored in normalized UVs, while bark V follows growth.
			var tex_scale = clampf(float(profile.get("scale", 1.8)), 0.01, 32.0)
			material.uv1_scale = Vector3.ONE if surface in ["leaf", "petal", "rings"] else Vector3(tex_scale, tex_scale, 1.0)
			material.resource_name = "PBR_" + surface
	cache[key] = material
	material_order.append(key)
	while material_order.size() > MAX_MATERIALS: cache.erase(material_order.pop_front())
	return material

func canonical_surface(pattern: String, region: String = "") -> String:
	# Semantic aliases cannot create unbounded per-name/per-seed texture caches.
	if region in ["mud", "mud_inner", "soil", "earth"]: return "soil"
	if region == "membrane": return "membrane"
	if pattern in SURFACES: return pattern
	if pattern.contains("bark") or pattern in ["root", "vine"]: return "bark"
	if pattern in ["sandstone", "strata", "coal", "layered", "shale"]: return "sediment"
	if pattern in ["fibrous", "silk", "fibers"]: return "fiber"
	if pattern in ["foliage", "veins"]: return "leaf"
	if pattern in ["neural", "tissue", "flesh", "sensory", "egg", "resin"]: return "organic"
	if pattern in ["pores", "fungal", "nest", "armor", "pumice"]: return "porous"
	if pattern in ["mud", "earth", "dirt"]: return "soil"
	if pattern in ["limestone", "marble", "carbonate"]: return "calcite"
	# Unknown catalogue descriptors get a documented stone fallback, never a
	# newly synthesized generic texture whose memory cost grows with input.
	return "stone"

func pattern_texture(pattern: String) -> Texture2D:
	var surface = canonical_surface(pattern)
	if texture_cache.has(surface): return texture_cache[surface]
	var albedo = _load_surface_map(surface, "albedo")
	if albedo:
		texture_cache[surface] = albedo
		normal_cache[surface] = _load_surface_map(surface, "normal")
		roughness_cache[surface] = _load_surface_map(surface, "roughness")
	return albedo

func _load_surface_map(surface: String, kind: String) -> Texture2D:
	var path = SURFACE_ROOT + surface + "_" + kind + ".png"
	if ResourceLoader.exists(path):
		var texture = load(path)
		if texture is Texture2D: return _with_mipmaps(texture, kind == "normal")
	# Source-only/headless inspection before editor import remains usable. In
	# exported builds the normal imported-resource route above is required.
	if FileAccess.file_exists(path):
		var image = Image.load_from_file(path)
		if image and not image.is_empty():
			image.generate_mipmaps(kind == "normal")
			return ImageTexture.create_from_image(image)
	push_error("Missing original PBR surface map: " + path)
	return null

func _load_texture(path: String) -> Texture2D:
	if file_texture_cache.has(path): return file_texture_cache[path]
	var texture = null
	if ResourceLoader.exists(path): texture = load(path)
	elif FileAccess.file_exists(path):
		var image = Image.load_from_file(path)
		if image and not image.is_empty():
			image.generate_mipmaps(path.get_file().contains("normal"))
			texture = ImageTexture.create_from_image(image)
	if texture is Texture2D:
		texture = _with_mipmaps(texture, path.get_file().contains("normal"))
		file_texture_cache[path] = texture
		file_texture_order.append(path)
		while file_texture_order.size() > MAX_FILE_TEXTURES: file_texture_cache.erase(file_texture_order.pop_front())
	return texture

func _with_mipmaps(texture: Texture2D, renormalize: bool = false) -> Texture2D:
	# PNGs referenced only by runtime material profiles are otherwise imported as
	# 2D art with mipmaps OFF. Import metadata is explicit; this once-per-cache
	# fallback also protects packed builds and newly authored/user atlas paths.
	var pixels := texture.get_image()
	if pixels == null or pixels.is_empty() or pixels.has_mipmaps(): return texture
	if pixels.is_compressed() and pixels.decompress() != OK: return texture
	pixels.generate_mipmaps(renormalize)
	return ImageTexture.create_from_image(pixels)
