extends RefCounted
## Joint-bounded convex geology, not displaced sphere primitives. Seeded fracture
## planes define the macroform; erosion, dissolution and sediment bands act on
## the resulting closed surface. Rubble/outcrops are coherent block assemblies.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")

static func generate(definition: Dictionary, dna: Dictionary, triangle_budget_override: int = 0) -> Dictionary:
	var p := G.params(definition, dna)
	var text := G.label(definition)
	var rock_type := str(p.get("rock_type", p.get("host_rock", infer_type(text)))).to_lower().replace(" ", "_")
	var shape := str(p.get("shape", infer_shape(text))).to_lower()
	var fine_scatter := shape in ["gravel", "pebble"] and str(definition.get("prop_id", "")).begins_with("rock_")
	var random := G.rng(dna, 463 if rock_type == "sandstone" else 0)
	var quality := clampi(int(dna.get("quality", 1)), 0, 2)
	var size := clampf(float(dna.get("size", 1.0)), 0.03, 100.0)
	size *= clampf(float(p.get("scale_hint", 1.0)), 0.05, 8.0)
	var angularity := clampf(float(p.get("angularity", 0.65)), 0.0, 1.0)
	var strata_strength := clampf(float(p.get("strata", 0.7)), 0.0, 1.0)
	var fracture := clampf(float(p.get("fracture", 0.3)), 0.0, 1.0)
	var variation := clampf(float(dna.get("variation", 0.6)), 0.0, 1.0)
	var weathering := clampf(float(dna.get("weathering", 0.25)), 0.0, 1.0)
	var damage := clampf(float(dna.get("damage", 0.0)), 0.0, 1.0)
	var palette := materials(rock_type)
	if fine_scatter and rock_type == "granite":
		for material in palette: material.scale = 4.0
	var surface := G.make_part("Host rock · " + rock_type, palette[0])
	var layers := G.make_part("Exposed strata / fresh fracture", palette[1])
	var weather := G.make_part("Weathered mineral rind", palette[2])
	var parts: Array = [surface, layers, weather]
	var count := int(p.get("count", 1))
	if shape in ["rubble", "pile", "gravel", "pebble", "outcrop", "fractured"]:
		count = int(p.get("count", {"rubble": 8, "pile": 6, "gravel": 28, "pebble": 22, "outcrop": 4, "fractured": 3}[shape]))
	if fine_scatter and quality == 2:
		# Fine pebbles add coverage at close range, rather than spending four
		# times the triangles on nearly flat subdivisions of the same pebble.
		count = int(ceil(float(count) * 1.35))
	# Low scatter keeps complete closed stones, not clipped faces. Nine
	# joint-bounded pieces fit the shared 1,000-triangle distant budget.
	count = clampi(count, 1, ([9, 32, 48] if fine_scatter else [14, 22, 28])[quality])
	# A cluster shares one mesh budget. Giving each pebble the boulder budget
	# multiplies invisible erosion triangles without improving its silhouette.
	var triangle_budget: int = [1000, 2800, 5000][quality] if fine_scatter else [950, 2850, 5800][quality]
	if triangle_budget_override > 0:
		triangle_budget = mini(triangle_budget,triangle_budget_override)
	var layered := rock_type in ["sandstone", "slate", "shale", "claystone", "mudstone", "marble", "petrified_wood"]
	var column := shape == "column" or (rock_type == "basalt" and shape == "outcrop")
	var blocks: Array = []
	var total_weight := 0.0
	for i in range(count):
		var extent := Vector3(random.randf_range(0.77, 1.17), random.randf_range(0.7, 1.08), random.randf_range(0.68, 1.07))
		var origin := Vector3.ZERO
		var block_scale := size
		var rotation := Basis(Vector3.UP, random.randf() * TAU)
		if count > 1:
			var angle := TAU * float(i) / float(count) + random.randf_range(-0.3, 0.3)
			var distance := sqrt(float(i) / float(count)) * size * 0.8
			block_scale *= random.randf_range(0.26, 0.55) if shape != "outcrop" else random.randf_range(0.43, 0.72)
			origin = Vector3(cos(angle) * distance, 0, sin(angle) * distance)
			if shape == "pile":
				origin.y = maxf(0, 1.0 - distance / size) * size * 0.3
		if fine_scatter:
			# Gravel is a ground scatter of centimetre stones, not a miniature
			# boulder pile. A golden-angle layout distributes small grounded
			# pieces without the large overlapping central block silhouette.
			var angle := float(i) * 2.39996323 + random.randf_range(-0.18, 0.18)
			var radial := sqrt((float(i) + 0.3) / float(count)) * size * 0.42
			origin = Vector3(cos(angle) * radial, 0.0, sin(angle) * radial * 0.8)
			block_scale = size * random.randf_range(0.014, 0.034)
			extent.y *= random.randf_range(0.55, 0.9)
		if shape == "boulder":
			# Grounded weathered boulders are broader than tall; sediment beds
			# weather into a flatter profile than massive crystalline stone.
			extent *= Vector3(1.12, 0.67, 1.05) if rock_type == "sandstone" else Vector3(1.05, 0.84, 1.0)
		if shape == "angular":
			angularity = maxf(angularity, 0.85)
		if shape == "slab" or rock_type in ["slate", "shale"]:
			extent *= Vector3(1.3, 0.24, 0.9)
		if column:
			extent *= Vector3(0.48, 1.8, 0.48)
		if shape in ["pebble", "gravel"]:
			extent *= Vector3(0.8, 0.56, 0.75)
		if shape == "rounded":
			extent *= Vector3(1.1, 0.65, 0.92)
		if damage > 0.7:
			extent.y *= 0.65
		var faces := _jointed_faces(random, column, variation, maxf(damage, fracture * 0.45))
		var weight := block_scale * block_scale * extent.length_squared()
		total_weight += weight
		blocks.append({"extent":extent,"origin":origin,"scale":block_scale,"rotation":rotation,"faces":faces,"weight":weight})
	# Allocate to projected piece area before tessellating. Small peripheral
	# gravel receives less detail, without deleting pieces or fracture planes.
	for i in range(blocks.size()):
		var block: Dictionary = blocks[i]
		var extent: Vector3 = block.extent
		var origin: Vector3 = block.origin
		var block_scale: float = block.scale
		var rotation: Basis = block.rotation
		var faces: Array = block.faces
		var piece_budget := maxi(24,int(triangle_budget * float(block.weight) / total_weight))
		var field := G.noise(int(dna.get("seed", 1)) + i * 101, 2.4)
		var local_min := 10000.0
		var generated: Array = [G.make_part("", {}), G.make_part("", {}), G.make_part("", {})]
		var fan_triangles := 0
		for face in faces:
			fan_triangles += face.size()
		var divisions: int = [2, 5, 8][quality]
		if fine_scatter:
			divisions = [1, 1, 2][quality]
		elif count > 1:
			# Joint planes and every block survive; only sub-face erosion samples
			# are reduced on physically smaller pieces. Outcrops keep more relief.
			divisions = mini(divisions, [1, 2, 4 if block_scale / size > 0.55 else 3][quality])
		divisions = mini(divisions, maxi(1, int(sqrt(float(piece_budget) / maxi(fan_triangles, 1)))))
		if float(dna.get("detail", 0.5)) < 0.15:
			divisions = maxi(1, divisions - 1)
		# Shared radial erosion samples retain closed faces; modest relief
		# resolves weathering without turning fracture planes into clay dimples.
		for face in faces:
			if face.size() < 3:
				continue
			var center := Vector3.ZERO
			for point in face:
				center += point
			center /= float(face.size())
			# Newell area sum survives a short/collinear first clipped edge.
			var face_normal := Vector3.ZERO
			for edge_index in range(face.size()):
				face_normal += (face[(edge_index + 1) % face.size()] - center).cross(face[edge_index] - center)
			face_normal = face_normal.normalized()
			if face_normal.dot(center) < 0.0:
				face_normal = -face_normal
			for edge in range(face.size()):
				var a: Vector3 = center
				var b: Vector3 = face[edge]
				var c: Vector3 = face[(edge + 1) % face.size()]
				for row in range(divisions):
					for col in range(divisions - row):
						var v0 := _triangle_point(a, b, c, row, col, divisions)
						var v1 := _triangle_point(a, b, c, row + 1, col, divisions)
						var v2 := _triangle_point(a, b, c, row, col + 1, divisions)
						_emit_patch(generated, [v0, v1, v2], face_normal, extent, field, rock_type, shape, variation, weathering, layered, angularity, strata_strength)
						if col + row < divisions - 1:
							var v3 := _triangle_point(a, b, c, row + 1, col + 1, divisions)
							_emit_patch(generated, [v1, v3, v2], face_normal, extent, field, rock_type, shape, variation, weathering, layered, angularity, strata_strength)
		for part in generated:
			for point in part.vertices:
				local_min = minf(local_min, point.y)
		for part_index in range(3):
			var source: Dictionary = generated[part_index]
			var target: Dictionary = parts[part_index]
			var offset: int = target.vertices.size()
			for v_index in range(source.vertices.size()):
				var point: Vector3 = source.vertices[v_index]
				point.y -= local_min
				target.vertices.append(origin + rotation * point * block_scale)
				target.normals.append(rotation * source.normals[v_index])
				target.uvs.append(source.uvs[v_index] * block_scale)
				target.colors.append(source.colors[v_index])
			for index in source.indices:
				target.indices.append(offset + index)
	if shape == "pile":
		# A raised pile must still have a lowest stone touching its attachment
		# plane; previously every block was lifted, floating the whole asset.
		var ground:=INF
		for part in parts:
			for point in part.vertices: ground=minf(ground,point.y)
		if is_finite(ground):
			for part in parts:
				for index in range(part.vertices.size()): part.vertices[index].y-=ground
	if shape not in ["angular", "fractured"] and rock_type not in ["basalt", "obsidian", "volcanic_glass", "slate"]:
		G.smooth_creases(parts, 0.60)
	else:
		G.smooth_creases(parts, 0.78)
	return {"parts": G.nonempty(parts), "components": [], "metadata": {
		"algorithm": "joint-plane clipped polyhedra + multiscale erosion", "rock_type": rock_type,
		"shape": shape, "stratified": layered, "block_count": count,
		"collision": "convex_hull_per_block", "lod_strategy": "aggregate_budgeted_face_subdivision", "triangle_budget": triangle_budget,
		"attachment_axis": "+Y", "terrain_modified": false}}

static func _emit_patch(parts: Array, triangle: Array, face_normal: Vector3, extent: Vector3, field: FastNoiseLite,
		rock_type: String, shape: String, variation: float, weathering: float, layered: bool, angularity: float, strata_strength: float) -> void:
	var points: Array[Vector3] = []
	for point in triangle:
		# One continuous radial surface map, including shared edge samples.
		# Interior tessellation now resolves weathering instead of merely adding
		# coplanar triangles to a low-poly clipped box.
		points.append(_erode(point, field, rock_type, shape, variation, weathering, angularity, strata_strength) * extent)
	var center: Vector3 = (points[0] + points[1] + points[2]) / 3.0
	var band := sin(center.y * (27.0 if rock_type in ["slate", "shale"] else 17.0) + center.x * 1.8 + field.get_noise_3dv(center * 0.8) * 2.0)
	var slot := 0
	if layered and band > 0.9 - strata_strength * 0.8:
		slot = 1
	# Weathering is a continuous vertex field below. Assigning entire
	# triangles to a different roughness generated random paper patches,
	# particularly matte labels on glossy obsidian. Keep one coherent skin.
	var brightness := clampf(0.95 + field.get_noise_3dv(center * 6.0) * 0.17, 0.72, 1.1)
	var normal := (face_normal / extent).normalized()
	# One metric chart for the entire geological face, never a near-edge-on
	# axis projection selected by a stale pre-erosion triangle normal.
	var axis := normal.cross(Vector3.UP).normalized()
	if axis.length_squared() < 0.01:
		axis = normal.cross(Vector3.RIGHT).normalized()
	var other := normal.cross(axis).normalized()
	var uv: Array[Vector2] = []
	for point in points:
		uv.append(Vector2(point.dot(axis), point.dot(other)))
	var actual_normal: Vector3=(points[2]-points[0]).cross(points[1]-points[0]).normalized()
	if absf(actual_normal.dot(normal))<0.6:
		# A tiny clipped corner can tilt away from its parent chart under a
		# rounded silhouette. Give only that corner a metric face chart instead
		# of permitting near-zero UV area / visible vertical texture smears.
		axis=(points[1]-points[0]).normalized()
		other=actual_normal.cross(axis).normalized()
		for i in range(3): uv[i]=Vector2(points[i].dot(axis),points[i].dot(other))
	var start: int = parts[slot].vertices.size()
	# Erosion is a radial map of a closed star-convex polyhedron. Its true
	# exterior is defined by the object center, NOT the old fracture normal:
	# on skinny clipped facets that old normal flipped isolated triangles.
	G.tri(parts[slot], points[0], points[1], points[2], uv[0], uv[1], uv[2], center, Color.WHITE)
	# Continuous vertex masks eliminate triangle-shaped weathering blotches.
	for index in range(start, parts[slot].vertices.size()):
		var point: Vector3 = parts[slot].vertices[index]
		var macro := field.get_noise_3dv(point * 0.72)
		var grain := clampf(0.94 + macro * 0.14 + field.get_noise_3dv(point * 3.0) * 0.025, 0.80, 1.0)
		var stain := clampf((field.get_noise_3dv(point * 1.1) + 0.30) * (0.15 + weathering) * 1.2, 0.0, 0.45)
		stain *= smoothstep(-0.1, extent.y * 0.65, point.y)
		var vertex_tint := Color(grain, grain, grain).lerp(Color(0.83, 0.78, 0.64), stain)
		if layered:
			var stratum := sin(point.y * (27.0 if rock_type in ["slate", "shale"] else 17.0) + point.x * 1.8 + field.get_noise_3dv(point * 0.8) * 2.0)
			var layer_mask := smoothstep(0.12, 0.88, stratum) * strata_strength
			vertex_tint = vertex_tint.darkened(layer_mask * (0.46 if rock_type == "marble" else 0.28))
		parts[slot].colors[index] = vertex_tint

static func _edge_point(a: Vector3, b: Vector3, step: int, divisions: int) -> Vector3:
	# The two incident faces evaluate a shared edge in precisely the same
	# order. Floating-point reverse lerps used to create microscopic cracks.
	if step == 0: return a
	if step == divisions: return b
	var forward := a.x < b.x or (a.x == b.x and (a.y < b.y or (a.y == b.y and a.z < b.z)))
	return a.lerp(b, float(step) / divisions) if forward else b.lerp(a, float(divisions - step) / divisions)

static func _triangle_point(a: Vector3, b: Vector3, c: Vector3, row: int, col: int, divisions: int) -> Vector3:
	if row == 0: return _edge_point(a, c, col, divisions)
	if col == 0: return _edge_point(a, b, row, divisions)
	if row + col == divisions: return _edge_point(b, c, col, divisions)
	return a + (b - a) * float(row) / divisions + (c - a) * float(col) / divisions

static func _erode(point: Vector3, field: FastNoiseLite, rock_type: String, shape: String, variation: float, weathering: float, angularity: float, strata_strength: float) -> Vector3:
	var p := point
	var roundness := 0.13 + weathering * 0.16 + (1.0 - angularity) * 0.15
	if shape in ["rounded", "pebble"]:
		roundness += 0.35
	if rock_type in ["obsidian", "basalt", "slate"]:
		roundness *= 0.2
	p = p.lerp(p.normalized() * 0.92, roundness)
	var warp := Vector3(field.get_noise_3dv(p * 0.7), field.get_noise_3dv(p * 0.7 + Vector3(8, 5, 3)), field.get_noise_3dv(p * 0.7 + Vector3(3, 7, 9)))
	var n := field.get_noise_3dv(p + warp * 0.33)
	var fine := field.get_noise_3dv(p * 1.7)
	var displacement := n * (0.018 + variation * 0.028) + fine * 0.003
	# Broad, non-periodic surface recession breaks uninterrupted joint planes.
	# Radial mapping keeps incident faces on identical samples, without gaps.
	var recess := smoothstep(0.02, 0.25, field.get_noise_3dv(p * 0.6 + Vector3(12.3, 7.1, 4.7)))
	displacement -= recess * (0.008 + weathering * 0.012)
	if rock_type in ["sandstone", "claystone", "mudstone", "shale", "slate"]:
		var strata := sin(point.y * 25.0 + point.x * 1.8 + n * 2.0)
		displacement += (strata * 0.003 - pow(maxf(0, strata), 6.0) * weathering * 0.004) * strata_strength
	if rock_type in ["limestone", "pumice", "scoria"]:
		var pore := maxf(0, field.get_noise_3dv(p * 5.0) - 0.1)
		displacement -= pore * (0.025 if rock_type == "limestone" else 0.045)
	if rock_type in ["obsidian", "volcanic_glass"]:
		displacement *= 0.25
	# A continuous low-amplitude bend breaks machined straight outlines.
	# Unlike radial high-frequency dents, adjacent fracture planes still
	# agree exactly along shared edges and retain broad planar interiors.
	# Basalt outcrops use columnar joint geometry even when shape is outcrop;
	# bending their narrow clipped corner fans can fold a Low-LOD triangle.
	if shape not in ["column", "angular"] and rock_type not in ["basalt", "obsidian", "volcanic_glass", "slate"]:
		var bend := (0.018 + weathering * 0.025) * (1.0 - angularity * 0.45)
		p += Vector3(sin(point.y * 4.1 + point.z * 1.3), sin(point.x * 3.2 + point.z * 2.4) * 0.6, sin(point.y * 3.7 + point.x * 1.9)) * bend
	return p + point.normalized() * displacement

static func _jointed_faces(random: RandomNumberGenerator, column: bool, variation: float, damage: float) -> Array:
	var faces: Array = [
		[Vector3(-1,-1,-1), Vector3(-1,-1,1), Vector3(-1,1,1), Vector3(-1,1,-1)],
		[Vector3(1,-1,-1), Vector3(1,1,-1), Vector3(1,1,1), Vector3(1,-1,1)],
		[Vector3(-1,-1,-1), Vector3(1,-1,-1), Vector3(1,-1,1), Vector3(-1,-1,1)],
		[Vector3(-1,1,-1), Vector3(-1,1,1), Vector3(1,1,1), Vector3(1,1,-1)],
		[Vector3(-1,-1,-1), Vector3(-1,1,-1), Vector3(1,1,-1), Vector3(1,-1,-1)],
		[Vector3(-1,-1,1), Vector3(1,-1,1), Vector3(1,1,1), Vector3(-1,1,1)]]
	var cuts := 10 if not column else 6
	for i in range(cuts):
		var angle := TAU * float(i) / float(cuts) + random.randf_range(-0.15, 0.15)
		var normal := Vector3(cos(angle), random.randf_range(-0.85, 0.85) if not column else 0.0, sin(angle)).normalized()
		var distance := random.randf_range(0.72, 1.12) + (1.0 - variation) * 0.08
		faces = _clip_faces(faces, normal, distance)
	if not column:
		var tilt := random.randf() * TAU
		faces = _clip_faces(faces, Vector3(cos(tilt) * 0.42, 1.0, sin(tilt) * 0.42).normalized(), random.randf_range(0.85, 1.08))
		faces = _clip_faces(faces, Vector3(cos(tilt + 1.7) * 0.38, -1.0, sin(tilt + 1.7) * 0.38).normalized(), random.randf_range(0.86, 1.05))
	if damage > 0.05:
		faces = _clip_faces(faces, Vector3(0.2, 1, -0.25).normalized(), 1.15 - damage * 0.65)
	return _canonical_faces(faces)

static func _canonical_faces(faces: Array) -> Array:
	# Collapse below-feature-scale clipped edges across ALL incident faces,
	# not by deleting individual tiny triangles after tessellation. This keeps
	# extreme seeded cuts watertight when float32 transforms are applied.
	var points: Array[Vector3]=[]
	var result: Array=[]
	for face in faces:
		var clean: Array[Vector3]=[]
		for vertex in face:
			var point: Vector3=vertex
			var found:=false
			for existing in points:
				if point.distance_squared_to(existing)<1.0e-10:
					point=existing
					found=true
					break
			if not found: points.append(point)
			if clean.is_empty() or clean[-1]!=point: clean.append(point)
		if clean.size()>1 and clean[0]==clean[-1]: clean.pop_back()
		if clean.size()>=3: result.append(clean)
	return result

static func _clip_faces(faces: Array, normal: Vector3, distance: float) -> Array:
	var output: Array = []
	var intersections: Array[Vector3] = []
	for face in faces:
		var clipped: Array[Vector3] = []
		for i in range(face.size()):
			var a: Vector3 = face[i]
			var b: Vector3 = face[(i + 1) % face.size()]
			var da := normal.dot(a) - distance
			var db := normal.dot(b) - distance
			if da <= 0.000001:
				clipped.append(a)
			if (da > 0) != (db > 0):
				var hit := a.lerp(b, da / (da - db))
				var duplicate := false
				for previous in intersections:
					if previous.distance_squared_to(hit) < 0.00000001:
						duplicate = true
						hit = previous
						break
				clipped.append(hit)
				if not duplicate:
					intersections.append(hit)
		if clipped.size() >= 3:
			output.append(clipped)
	if intersections.size() >= 3:
		var center := Vector3.ZERO
		for point in intersections:
			center += point
		center /= float(intersections.size())
		var axis := normal.cross(Vector3.UP).normalized()
		if axis.length_squared() < 0.001:
			axis = normal.cross(Vector3.RIGHT).normalized()
		var other := normal.cross(axis)
		intersections.sort_custom(func(a: Vector3, b: Vector3) -> bool:
			return atan2((a - center).dot(other), (a - center).dot(axis)) < atan2((b - center).dot(other), (b - center).dot(axis)))
		output.append(intersections)
	return output

static func infer_type(text: String) -> String:
	for name in ["petrified wood", "volcanic glass", "quartz", "granite", "basalt", "limestone", "sandstone", "slate", "shale", "marble", "claystone", "mudstone", "obsidian", "pumice", "scoria", "salt", "sulfur"]:
		if text.contains(name):
			return name.replace(" ", "_")
	if text.contains("sediment"):
		return "sandstone"
	return "granite"

static func infer_shape(text: String) -> String:
	if text.contains("slab"):
		return "slab"
	if text.contains("column") or text.contains("pillar"):
		return "column"
	if text.contains("gravel") or text.contains("pebble cluster"):
		return "gravel"
	if text.contains("pebble") or text.contains("tiny"):
		return "pebble"
	if text.contains("rubble") or text.contains("talus") or text.contains("debris") or text.contains("fragments"):
		return "rubble"
	if text.contains("pile") or text.contains("cluster"):
		return "pile"
	if text.contains("outcrop"):
		return "outcrop"
	if text.contains("fractured") or text.contains("broken"):
		return "fractured"
	if text.contains("rounded") or text.contains("worn"):
		return "rounded"
	return "boulder"

static func materials(rock_type: String) -> Array:
	var palette: Dictionary = {
		"granite": [Color("77757a"), Color("949295"), Color("807457")],
		"basalt": [Color("505254"), Color("5e6061"), Color("635b4b")],
		"limestone": [Color("a5a18a"), Color("cdc5a4"), Color("7d8570")],
		"sandstone": [Color("ae7852"), Color("d4a478"), Color("886c51")],
		"slate": [Color("414955"), Color("64707a"), Color("6e6d60")],
		"shale": [Color("55514d"), Color("7a6f5d"), Color("8a7e68")],
		"marble": [Color("bbb8b1"), Color("686d73"), Color("d4cfbc")],
		"claystone": [Color("a66d55"), Color("c59072"), Color("7e624f")],
		"mudstone": [Color("665748"), Color("8a7863"), Color("948572")],
		"quartz": [Color("b9bec0"), Color("d3d7d5"), Color("8c9294")],
		"obsidian": [Color("171b24"), Color("353544"), Color("514443")],
		"volcanic_glass": [Color("1d2629"), Color("3a4647"), Color("544e45")],
		"pumice": [Color("a49d90"), Color("c4bbae"), Color("868071")],
		"scoria": [Color("633b34"), Color("9b5844"), Color("40322f")],
		"petrified_wood": [Color("886042"), Color("c29a67"), Color("5d4c3e")],
		"salt": [Color("bebfb8"), Color("e4e2ce"), Color("999c8f")],
		"sulfur": [Color("a49b42"), Color("d4cc58"), Color("676746")]}
	var colors: Array = palette.get(rock_type, palette.granite)
	var rough := 0.91
	var pattern := "stone"
	if rock_type in ["sandstone", "slate", "shale", "marble", "claystone", "mudstone", "petrified_wood"]:
		pattern = "sediment"
	if rock_type == "granite":
		pattern = "granite"
	if rock_type in ["obsidian", "volcanic_glass"]:
		rough = 0.14
		pattern = "obsidian"
	var layer_color: Color = colors[0] if rock_type in ["sandstone", "slate", "shale", "marble", "claystone", "mudstone", "petrified_wood"] else colors[1]
	var result: Array = [G.material(colors[0], rough, pattern), G.material(layer_color, maxf(rough - 0.08, 0.05), pattern), G.material(colors[0], 0.94, pattern)]
	if pattern in ["granite", "stone", "sediment"]:
		var texture_name := "bedded_sandstone" if rock_type == "sandstone" else ("weathered_sediment" if pattern == "sediment" else "weathered_stone")
		var source_name := "cliff_side" if rock_type == "sandstone" else "rock_boulder_cracked"
		for material in result:
			material.albedo_texture_path = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/geology_surfaces/" + texture_name + "_albedo.png"
			material.normal_texture_path = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/geology_surfaces/rock_boulder_cracked_normal.png" if source_name == "rock_boulder_cracked" else "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/geology_surfaces/source/cliff_side_nor_gl_1k.jpg"
			material.roughness_texture_path = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/geology_surfaces/source/" + source_name + "_rough_1k.jpg"
			material.atlas = false
			material.scale = 0.5555556 if rock_type == "sandstone" else 0.7142857
			material.normal_strength = 0.72
	return result
