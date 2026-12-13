extends RefCounted
## CPU-only mesh assembly. Clockwise winding, explicit outward normals, UVs,
## no RenderingServer/scene-tree work; suitable for the generation worker.

static func make_part(label: String, material: Dictionary = {}) -> Dictionary:
	return {"name": label, "vertices": PackedVector3Array(), "normals": PackedVector3Array(),
		"uvs": PackedVector2Array(), "indices": PackedInt32Array(), "colors": PackedColorArray(), "material": material}

static func tri(part: Dictionary, a: Vector3, b: Vector3, c: Vector3,
		uv_a: Vector2 = Vector2.ZERO, uv_b: Vector2 = Vector2.RIGHT,
		uv_c: Vector2 = Vector2.UP, outward: Vector3 = Vector3.ZERO,
		color: Color = Color.WHITE) -> void:
	var normal := (c - a).cross(b - a)
	# Relative degeneracy, not a world-unit cutoff: tiny valid minerals/
	# pebbles must retain their closed caps when the user scales them down.
	if normal.length_squared() <= maxf((b-a).length_squared()*(c-a).length_squared()*1.0e-14, 1.0e-30):
		return
	if outward.length_squared() > 0.0000001 and normal.dot(outward) < 0.0:
		var temp := b
		b = c
		c = temp
		var temp_uv := uv_b
		uv_b = uv_c
		uv_c = temp_uv
		normal = -normal
	normal = normal.normalized()
	var start: int = part.vertices.size()
	part.vertices.append_array(PackedVector3Array([a, b, c]))
	part.normals.append_array(PackedVector3Array([normal, normal, normal]))
	part.uvs.append_array(PackedVector2Array([uv_a, uv_b, uv_c]))
	part.colors.append_array(PackedColorArray([color, color, color]))
	part.indices.append_array(PackedInt32Array([start, start + 1, start + 2]))

static func quad(part: Dictionary, a: Vector3, b: Vector3, c: Vector3, d: Vector3,
		outward: Vector3 = Vector3.ZERO, uv_scale: float = 1.0, color: Color = Color.WHITE) -> void:
	tri(part, a, b, c, Vector2.ZERO, Vector2(uv_scale, 0), Vector2(uv_scale, uv_scale), outward, color)
	tri(part, a, c, d, Vector2.ZERO, Vector2(uv_scale, uv_scale), Vector2(0, uv_scale), outward, color)

static func planar_uv(point: Vector3, normal: Vector3) -> Vector2:
	var n := normal.abs()
	if n.y >= n.x and n.y >= n.z:
		return Vector2(point.x,point.z)
	if n.x >= n.z:
		return Vector2(point.z,point.y)
	return Vector2(point.x,point.y)

static func projected_quad(part: Dictionary, a: Vector3, b: Vector3, c: Vector3, d: Vector3,
		outward: Vector3 = Vector3.ZERO, uv_scale: float = 1.0, color: Color = Color.WHITE) -> void:
	var projection := (c-a).cross(b-a)
	if projection.length_squared()<1.0e-20: projection=(d-a).cross(c-a)
	tri(part,a,b,c,planar_uv(a,projection)*uv_scale,planar_uv(b,projection)*uv_scale,planar_uv(c,projection)*uv_scale,outward,color)
	var second: Vector3=(d-a).cross(c-a).normalized()
	var axis:=projection.abs()
	var chart_axis:=Vector3.UP if axis.y>=axis.x and axis.y>=axis.z else (Vector3.RIGHT if axis.x>=axis.z else Vector3.BACK)
	if absf(second.dot(chart_axis))<0.55: projection=second
	tri(part,a,c,d,planar_uv(a,projection)*uv_scale,planar_uv(c,projection)*uv_scale,planar_uv(d,projection)*uv_scale,outward,color)

static func metric_uv(point: Vector3, normal: Vector3) -> Vector2:
	var axis:=normal.cross(Vector3.UP).normalized()
	if axis.length_squared()<0.01: axis=normal.cross(Vector3.RIGHT).normalized()
	return Vector2(point.dot(axis),point.dot(normal.cross(axis).normalized()))

static func metric_triangle(part: Dictionary,a: Vector3,b: Vector3,c: Vector3,outward: Vector3,color: Color=Color.WHITE) -> void:
	var normal: Vector3=(c-a).cross(b-a).normalized()
	tri(part,a,b,c,metric_uv(a,normal),metric_uv(b,normal),metric_uv(c,normal),outward,color)

static func metric_quad(part: Dictionary,a: Vector3,b: Vector3,c: Vector3,d: Vector3,outward: Vector3,color: Color=Color.WHITE) -> void:
	var normal: Vector3=(c-a).cross(b-a).normalized()
	tri(part,a,b,c,metric_uv(a,normal),metric_uv(b,normal),metric_uv(c,normal),outward,color)
	tri(part,a,c,d,metric_uv(a,normal),metric_uv(c,normal),metric_uv(d,normal),outward,color)

static func tube(part: Dictionary, points: Array[Vector3], radii: Array[float], sides: int = 8, cap: bool = true, metric: bool = false) -> void:
	if points.size() < 2 or points.size() != radii.size():
		return
	sides = clampi(sides, 3, 24)
	var rings: Array = []
	var lengths: Array[float] = [0.0]
	var prev_axis := Vector3.RIGHT
	for i in range(points.size()):
		var tangent := points[mini(i + 1, points.size() - 1)] - points[maxi(i - 1, 0)]
		if tangent.length_squared() < 0.000001:
			tangent = Vector3.UP
		tangent = tangent.normalized()
		var axis := (prev_axis - tangent * prev_axis.dot(tangent)).normalized()
		if axis.length_squared() < 0.0001:
			axis = tangent.cross(Vector3.FORWARD).normalized()
		var other := tangent.cross(axis).normalized()
		prev_axis = axis
		var ring: Array[Vector3] = []
		for j in range(sides):
			var theta := TAU * float(j) / float(sides)
			ring.append(points[i] + (axis * cos(theta) + other * sin(theta)) * maxf(radii[i], 0.0005))
		ring.append(ring[0]) # Exact seam identity; sin(TAU) is not exactly zero.
		rings.append(ring)
		if i > 0:
			lengths.append(lengths[i - 1] + points[i].distance_to(points[i - 1]))
	for i in range(points.size() - 1):
		for j in range(sides):
			var a: Vector3 = rings[i][j]
			var b: Vector3 = rings[i][j + 1]
			var c: Vector3 = rings[i + 1][j + 1]
			var d: Vector3 = rings[i + 1][j]
			var outward := ((a + b) * 0.5 - points[i]) + ((c + d) * 0.5 - points[i + 1])
			var u0 := float(j) / float(sides)
			var u1 := float(j + 1) / float(sides)
			var circumference0:=2.0*sides*sin(PI/sides)*maxf(radii[i],0.0005) if metric else 1.0
			var circumference1:=2.0*sides*sin(PI/sides)*maxf(radii[i+1],0.0005) if metric else 1.0
			tri(part, a, b, c, Vector2(u0*circumference0, lengths[i]), Vector2(u1*circumference0, lengths[i]), Vector2(u1*circumference1, lengths[i + 1]), outward)
			tri(part, a, c, d, Vector2(u0*circumference0, lengths[i]), Vector2(u1*circumference1, lengths[i + 1]), Vector2(u0*circumference1, lengths[i + 1]), outward)
	if cap:
		for j in range(sides):
			metric_triangle(part, points[0], rings[0][j], rings[0][j + 1], points[0] - points[1])
			var end: int = points.size() - 1
			metric_triangle(part, points[end], rings[end][j], rings[end][j + 1], points[end] - points[end - 1])

static func smooth_normals(part: Dictionary) -> void:
	var sums: Dictionary = {}
	for i in range(part.vertices.size()):
		var key: Vector3 = part.vertices[i].snapped(Vector3.ONE * 0.00001)
		sums[key] = sums.get(key, Vector3.ZERO) + part.normals[i]
	for i in range(part.vertices.size()):
		var key: Vector3 = part.vertices[i].snapped(Vector3.ONE * 0.00001)
		part.normals[i] = sums[key].normalized()

static func smooth_parts(parts: Array) -> void:
	# Area-weighted smoothing across semantic regions. Skinny fracture slivers
	# must not outweigh broad faces or turn a shading normal inside the mesh.
	var sums: Dictionary = {}
	for part in parts:
		for i in range(0, part.indices.size(), 3):
			var ia: int = part.indices[i]
			var ib: int = part.indices[i + 1]
			var ic: int = part.indices[i + 2]
			var a: Vector3 = part.vertices[ia]
			var b: Vector3 = part.vertices[ib]
			var c: Vector3 = part.vertices[ic]
			var weighted := (c - a).cross(b - a)
			for point in [a,b,c]:
				var key: Vector3 = point.snapped(Vector3.ONE * 0.00001)
				sums[key] = sums.get(key, Vector3.ZERO) + weighted
	for part in parts:
		for i in range(part.vertices.size()):
			var key: Vector3 = part.vertices[i].snapped(Vector3.ONE * 0.00001)
			var candidate: Vector3 = sums.get(key, part.normals[i]).normalized()
			if candidate.dot(part.normals[i]) < 0.1:
				candidate = part.normals[i]
			part.normals[i] = candidate

static func smooth_creases(parts: Array, crease_cosine: float = 0.72) -> void:
	# Smooth only microrelief on the same fracture plane, preserving major joint
	# edges. Fixed per-position adjacency is bounded by the mesh tessellation.
	var neighbors: Dictionary = {}
	for part in parts:
		for i in range(0, part.indices.size(), 3):
			var a: Vector3 = part.vertices[part.indices[i]]
			var b: Vector3 = part.vertices[part.indices[i+1]]
			var c: Vector3 = part.vertices[part.indices[i+2]]
			var weighted := (c-a).cross(b-a)
			# Every seam/corner vertex reuses this same face direction. Normalize
			# once per face, not again for each vertex in its adjacency bucket.
			var face := [weighted,weighted.normalized()]
			for point in [a,b,c]:
				var key: Vector3 = point.snapped(Vector3.ONE*0.00001)
				if not neighbors.has(key):
					neighbors[key] = []
				neighbors[key].append(face)
	for part in parts:
		for i in range(part.vertices.size()):
			var key: Vector3 = part.vertices[i].snapped(Vector3.ONE*0.00001)
			var normal: Vector3 = part.normals[i]
			var sum := Vector3.ZERO
			for face in neighbors.get(key,[]):
				if normal.dot(face[1]) >= crease_cosine:
					sum += face[0]
			if sum.length_squared() > 0.000000000001:
				part.normals[i] = sum.normalized()

static func finish(part: Dictionary) -> Dictionary:
	return part

static func params(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var result: Dictionary = definition.get("generation_parameters", {}).duplicate(true)
	result.merge(dna.get("params", {}), true)
	return result

static func label(definition: Dictionary) -> String:
	return (str(definition.get("display_name", "")) + " " + str(definition.get("prop_id", ""))).to_lower().replace("_", " ")

static func rng(dna: Dictionary, salt: int = 0) -> RandomNumberGenerator:
	var random := RandomNumberGenerator.new()
	random.seed = int(dna.get("seed", 1)) + salt
	return random

static func noise(seed_value: int, frequency: float = 1.0) -> FastNoiseLite:
	var field := FastNoiseLite.new()
	field.seed = seed_value
	field.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
	field.frequency = frequency
	field.fractal_type = FastNoiseLite.FRACTAL_FBM
	field.fractal_octaves = 4
	field.fractal_gain = 0.53
	return field

static func material(base_color: Color, roughness: float = 0.85, pattern: String = "stone", metallic: float = 0.0) -> Dictionary:
	return {"color": base_color, "roughness": roughness, "metallic": metallic, "pattern": pattern, "scale": 2.0}

static func transform_part(part: Dictionary, transform: Transform3D) -> void:
	var normal_basis := transform.basis.inverse().transposed()
	for i in range(part.vertices.size()):
		part.vertices[i] = transform * part.vertices[i]
		part.normals[i] = (normal_basis * part.normals[i]).normalized()

static func reproject_geology_uv(part: Dictionary) -> void:
	# Only use on geology with metric surface maps, never authored leaf atlases.
	# A user height edit changes physical texel density unless charts follow it.
	for offset in range(0,part.indices.size(),3):
		var a: int=part.indices[offset]
		var b: int=part.indices[offset+1]
		var c: int=part.indices[offset+2]
		var normal: Vector3=(part.vertices[c]-part.vertices[a]).cross(part.vertices[b]-part.vertices[a])
		for index in [a,b,c]: part.uvs[index]=planar_uv(part.vertices[index],normal)

static func nonempty(parts: Array) -> Array:
	var result: Array = []
	for part in parts:
		if part.vertices.size() > 0:
			result.append(part)
	return result
