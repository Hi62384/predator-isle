extends RefCounted
## Godot 4.6 writes the reconstructed tangent Z directly into PNG blue rather
## than encoding it from [-1,1] to [0,1]. Repair exported normal-only image copies.
## Original/shared albedo/ORM images and every existing BIN view stay untouched.
const MAX_NORMAL_IMAGES = 128
const MAX_IMAGE_SIDE = 4096
const MAX_SOURCE_BYTES = 128 * 1024 * 1024
const MAX_OUTPUT_BYTES = 256 * 1024 * 1024
const MAX_TOTAL_NORMAL_PIXELS = 32 * 1024 * 1024
static var last_error: String = ""
static var _blue_lut: PackedByteArray = PackedByteArray()

static func repair(path: String) -> Error:
	last_error = ""
	var input = FileAccess.open(path, FileAccess.READ)
	if not input: return _fail(FileAccess.get_open_error(), "Cannot read exported file: " + path)
	if input.get_length() <= 0 or input.get_length() > MAX_SOURCE_BYTES:
		return _fail(ERR_INVALID_DATA, "Export exceeds the 128MiB normal-repair input budget. Export fewer objects or reduce texture size.")
	var bytes = input.get_buffer(input.get_length())
	input.close()
	var is_glb = path.get_extension().to_lower() == "glb"
	var document: Variant = null
	var binary = PackedByteArray()
	var extras = PackedByteArray()
	if is_glb:
		if bytes.size() < 20 or bytes.decode_u32(0) != 0x46546C67 or bytes.decode_u32(4) != 2: return _fail(ERR_FILE_CORRUPT, "Exported GLB header is invalid.")
		var cursor = 12
		while cursor + 8 <= bytes.size():
			var length = bytes.decode_u32(cursor)
			var kind = bytes.decode_u32(cursor + 4)
			if cursor + 8 + length > bytes.size(): return _fail(ERR_FILE_CORRUPT, "Exported GLB chunk exceeds the file boundary.")
			var payload = bytes.slice(cursor + 8, cursor + 8 + length)
			if kind == 0x4E4F534A: document = JSON.parse_string(payload.get_string_from_utf8())
			elif kind == 0x004E4942: binary = payload
			else: extras.append_array(bytes.slice(cursor, cursor + 8 + length))
			cursor += 8 + length
	else:
		document = JSON.parse_string(bytes.get_string_from_utf8())
	if not document is Dictionary: return _fail(ERR_PARSE_ERROR, "Cannot parse exported glTF JSON.")
	var images: Array = document.get("images", [])
	var textures: Array = document.get("textures", [])
	var views: Array = document.get("bufferViews", [])
	var corrected: Dictionary = {}
	var total_pixels = 0
	var changed = false
	for material in document.get("materials", []):
		if not material.has("normalTexture"): continue
		var slot: Dictionary = material.normalTexture
		var old_texture = int(slot.get("index", -1))
		if old_texture < 0 or old_texture >= textures.size(): return _fail(ERR_FILE_CORRUPT, "Normal texture index is invalid.")
		if corrected.has(old_texture):
			slot.index = corrected[old_texture]
			continue
		if corrected.size() >= MAX_NORMAL_IMAGES: return _fail(ERR_INVALID_DATA, "Export has more than 128 normal textures. Split the export into smaller groups.")
		var texture: Dictionary = textures[old_texture]
		var old_image = int(texture.get("source", -1))
		if old_image < 0 or old_image >= images.size(): return _fail(ERR_FILE_CORRUPT, "Normal image index is invalid.")
		var source: Dictionary = images[old_image]
		if source.get("extras", {}).get("pi_normal_encoding", "") == "tangent_xyz_unit_v1": continue
		var encoded = _image_bytes(source, document, binary, path)
		if encoded.is_empty(): return _fail(ERR_FILE_CORRUPT, "Cannot read normal image " + str(source.get("name", old_image)) + ". Check its local PNG dependency and the 128MiB input budget.")
		var dimensions = _png_dimensions(encoded)
		if dimensions.x <= 0 or dimensions.y <= 0:
			return _fail(ERR_FILE_UNRECOGNIZED, "Normal image is not a valid PNG. Re-export the source asset with PNG normal maps.")
		if dimensions.x > MAX_IMAGE_SIDE or dimensions.y > MAX_IMAGE_SIDE:
			return _fail(ERR_INVALID_DATA, "Normal image " + str(source.get("name", old_image)) + " is " + str(dimensions.x) + "x" + str(dimensions.y) + "; maximum is 4096px per side. Resize the source normal map to 4K or smaller.")
		total_pixels += dimensions.x * dimensions.y
		if total_pixels > MAX_TOTAL_NORMAL_PIXELS:
			return _fail(ERR_INVALID_DATA, "Normal maps exceed the combined 32-megapixel repair budget. Export fewer objects or reduce source texture resolution.")
		var image = Image.new()
		var error = image.load_png_from_buffer(encoded)
		if error != OK: return _fail(error, "Cannot decode normal PNG: " + str(source.get("name", old_image)))
		image.convert(Image.FORMAT_RGBA8)
		var pixels = image.get_data()
		_prepare_lut()
		for offset in range(0, pixels.size(), 4):
			pixels[offset + 2] = _blue_lut[(int(pixels[offset]) << 8) | int(pixels[offset + 1])]
		var repaired = Image.create_from_data(image.get_width(), image.get_height(), false, Image.FORMAT_RGBA8, pixels)
		var png = repaired.save_png_to_buffer()
		if png.is_empty(): return _fail(ERR_CANT_CREATE, "Cannot encode the repaired PNG normal map.")
		var new_image = source.duplicate(true)
		new_image.erase("uri")
		new_image.erase("bufferView")
		new_image["mimeType"] = "image/png"
		var metadata: Dictionary = new_image.get("extras", {}).duplicate(true)
		metadata["pi_normal_encoding"] = "tangent_xyz_unit_v1"
		new_image["extras"] = metadata
		if is_glb:
			while binary.size() % 4: binary.append(0)
			if binary.size() + png.size() > MAX_OUTPUT_BYTES:
				return _fail(ERR_INVALID_DATA, "Repaired GLB exceeds the 256MiB output budget. Export fewer objects or reduce texture resolution.")
			new_image["bufferView"] = views.size()
			views.append({"buffer":0, "byteOffset":binary.size(), "byteLength":png.size()})
			binary.append_array(png)
		else:
			var filename = path.get_file().get_basename() + "_normal_pbr_" + str(old_texture) + ".png"
			var output = FileAccess.open(path.get_base_dir().path_join(filename), FileAccess.WRITE)
			if not output: return _fail(FileAccess.get_open_error(), "Cannot write repaired PNG into the export folder.")
			output.store_buffer(png)
			output.close()
			new_image["uri"] = filename
		var new_texture = texture.duplicate(true)
		new_texture["source"] = images.size()
		images.append(new_image)
		corrected[old_texture] = textures.size()
		slot.index = textures.size()
		textures.append(new_texture)
		changed = true
	if not changed: return OK
	document.images = images
	document.textures = textures
	if is_glb:
		document.bufferViews = views
		var buffers: Array = document.get("buffers", [])
		if buffers.is_empty(): return _fail(ERR_FILE_CORRUPT, "Exported GLB has no BIN buffer.")
		buffers[0]["byteLength"] = binary.size()
		document.buffers = buffers
	var json = JSON.stringify(_integer_tokens(document)).to_utf8_buffer()
	if is_glb:
		while json.size() % 4: json.append(32)
		while binary.size() % 4: binary.append(0)
		if 28 + json.size() + binary.size() + extras.size() > MAX_OUTPUT_BYTES:
			return _fail(ERR_INVALID_DATA, "Corrected GLB exceeds the 256MiB complete-file budget. Export fewer objects or smaller textures.")
	elif json.size() > MAX_OUTPUT_BYTES:
		return _fail(ERR_INVALID_DATA, "Corrected glTF JSON exceeds the 256MiB output budget. Export fewer objects.")
	var output = FileAccess.open(path, FileAccess.WRITE)
	if not output: return _fail(FileAccess.get_open_error(), "Cannot write corrected glTF file: " + path)
	if is_glb:
		output.store_32(0x46546C67)
		output.store_32(2)
		output.store_32(12 + 8 + json.size() + 8 + binary.size() + extras.size())
		output.store_32(json.size())
		output.store_32(0x4E4F534A)
		output.store_buffer(json)
		output.store_32(binary.size())
		output.store_32(0x004E4942)
		output.store_buffer(binary)
		output.store_buffer(extras)
	else: output.store_buffer(json)
	output.close()
	return OK

static func _image_bytes(image: Dictionary, document: Dictionary, binary: PackedByteArray, path: String) -> PackedByteArray:
	if image.has("uri"):
		var uri = str(image.uri)
		if uri.begins_with("data:image/png;base64,"): return Marshalls.base64_to_raw(uri.get_slice(",", 1))
		return _read_local_uri(path, uri)
	var views: Array = document.get("bufferViews", [])
	var index = int(image.get("bufferView", -1))
	if index < 0 or index >= views.size(): return PackedByteArray()
	var view: Dictionary = views[index]
	var data = binary
	if path.get_extension().to_lower() != "glb":
		var buffers: Array = document.get("buffers", [])
		var buffer_index = int(view.get("buffer", 0))
		if buffer_index < 0 or buffer_index >= buffers.size(): return PackedByteArray()
		data = _read_local_uri(path, str(buffers[buffer_index].get("uri", "")))
	var start = int(view.get("byteOffset", 0))
	var length = int(view.get("byteLength", 0))
	if start < 0 or length <= 0 or start + length > data.size(): return PackedByteArray()
	return data.slice(start, start + length)

static func _read_local_uri(path: String, uri: String) -> PackedByteArray:
	var decoded = uri.uri_decode().replace("\\", "/")
	if decoded.is_empty() or decoded.is_absolute_path() or ":" in decoded or ".." in decoded.split("/"): return PackedByteArray()
	var file = FileAccess.open(path.get_base_dir().path_join(decoded), FileAccess.READ)
	if not file or file.get_length() > MAX_SOURCE_BYTES: return PackedByteArray()
	return file.get_buffer(file.get_length())

static func _fail(code: Error, message: String) -> Error:
	last_error = message
	return code

static func _png_dimensions(bytes: PackedByteArray) -> Vector2i:
	if bytes.size() < 24 or bytes.slice(0, 8) != PackedByteArray([137,80,78,71,13,10,26,10]): return Vector2i.ZERO
	if bytes.slice(12,16).get_string_from_ascii() != "IHDR": return Vector2i.ZERO
	return Vector2i((int(bytes[16]) << 24) | (int(bytes[17]) << 16) | (int(bytes[18]) << 8) | int(bytes[19]), (int(bytes[20]) << 24) | (int(bytes[21]) << 16) | (int(bytes[22]) << 8) | int(bytes[23]))

static func _prepare_lut() -> void:
	if _blue_lut.size() == 65536: return
	_blue_lut.resize(65536)
	for red in 256:
		var x = float(red) / 255.0 * 2.0 - 1.0
		for green in 256:
			var y = float(green) / 255.0 * 2.0 - 1.0
			var z = sqrt(maxf(0.0, 1.0 - x * x - y * y))
			_blue_lut[(red << 8) | green] = clampi(roundi((z * 0.5 + 0.5) * 255.0), 0, 255)

static func _integer_tokens(value: Variant) -> Variant:
	if value is Dictionary:
		var result: Dictionary = {}
		for key in value: result[key] = _integer_tokens(value[key])
		return result
	if value is Array:
		var result: Array = []
		for item in value: result.append(_integer_tokens(item))
		return result
	if value is float and is_finite(value) and value == floor(value) and absf(value) < 9007199254740992.0: return int(value)
	return value
