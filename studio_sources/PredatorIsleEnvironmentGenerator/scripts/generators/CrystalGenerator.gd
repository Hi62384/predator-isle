extends RefCounted
## Crystallographic prisms, tabular blades, radiating habits and open geodes.
## Face planes and termination caps remain planar; no round primitive shards.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")
const Rock = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var p := G.params(definition, dna)
	var text := G.label(definition)
	var random := G.rng(dna, 4909)
	var size := clampf(float(dna.get("size", 1.0)), 0.03, 100.0)
	var quality := clampi(int(dna.get("quality", 1)), 0, 2)
	var variation := clampf(float(dna.get("variation", 0.6)), 0.0, 1.0)
	var damage := clampf(float(dna.get("damage", 0.0)), 0.0, 1.0)
	var habit := str(p.get("habit", p.get("crystal_habit", infer_habit(text)))).to_lower()
	var rubble := text.contains("fragment") or text.contains("rubble") or text.contains("gravel") or str(p.get("shape", "")) == "rubble"
	if rubble:
		size *= 0.45
	damage = maxf(damage, clampf(float(p.get("fracture", 0.0)), 0.0, 1.0))
	var height_scale := clampf(float(p.get("height", 1.8)) / 1.8, 0.1, 12.0)
	var prismatic := bool(p.get("prismatic", text.contains("rainbow") or text.contains("prismatic")))
	var base_color := crystal_color(text, p)
	var profile: Dictionary = definition.get("material_profile", {}) if definition.get("material_profile", {}) is Dictionary else {}
	# Default milky mineral is opaque. Near-opaque alpha blending of a whole
	# crystal batch created depth/sorting patches at intersections. Explicit
	# user transparency and clear-quartz variants retain the opt-in behavior.
	var default_transparency := float(profile.get("transparency", 0.0)) if text.contains("clear") else 0.0
	var transparency := clampf(float(p.get("transparency", default_transparency)), 0.0, 0.8)
	base_color.a = 1.0 - transparency * 0.65
	var shader := G.material(base_color, float(p.get("roughness", profile.get("roughness", 0.2))), "crystal", 0.0)
	shader["transparent"] = transparency > 0.0
	shader["double_sided"] = false
	# Small reusable maps retain planar facets while adding real surface
	# roughness/growth variation. No refraction-only or preview-only shader.
	shader["albedo_texture_path"] = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/mineral_surfaces/quartz_albedo.png"
	shader["roughness_texture_path"] = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/mineral_surfaces/quartz_roughness.png"
	shader["atlas"] = false
	shader["scale"] = 2.0
	shader["normal_strength"] = 0.0
	shader["emission"] = base_color
	shader["emission_energy"] = maxf(0.0, float(p.get("luminescence", 0.0)))
	var main := G.make_part("Crystal prism facets", shader)
	var tip_mat: Dictionary = shader.duplicate(true)
	tip_mat.color = base_color.lightened(0.015)
	tip_mat.roughness = maxf(0.18, float(shader.roughness) * 0.9)
	var tips := G.make_part("Termination / growth zoning", tip_mat)
	var broken := G.make_part("Conchoidal broken crystal", G.material(base_color.lightened(0.38), 0.52, "crystal"))
	var parts: Array = [main, tips, broken]
	var density := int(p.get("cluster_density", p.get("count", 11)))
	if text.contains("individual") or text.contains("pillar") or text.contains("spire"):
		density = int(p.get("cluster_density", 1))
	if habit in ["needle", "crust"]:
		density = int(p.get("cluster_density", 25))
	if habit == "flower":
		density = int(p.get("cluster_density", 13))
	density = clampi(density, 1, 56)
	if habit == "geode":
		density = mini(96, density * 3)
	if (text.contains("halite") or text.contains("salt")) and density > 1:
		# A cube is already a minimal closed solid: distance LOD drops minor
		# members instead of pointlessly subdividing its perfectly flat faces.
		density = maxi(1, int(ceil(density * [0.5, 0.75, 1.0][quality])))
	var facets := clampi(int(p.get("facets", 6)), 3, 10)
	if habit in ["blade", "plate"]:
		facets = 4
	if text.contains("halite") or text.contains("salt"):
		facets = 4
	var shell_inner_points: Array[Vector3] = []
	if habit == "geode":
		_geode_shell(parts, shell_inner_points, size, random, quality)
	elif not rubble:
		var host_def := {"display_name": "Crystal host", "generation_parameters": {"rock_type": str(p.get("host_rock", "basalt")), "shape": "slab", "count": 1}}
		var host_dna: Dictionary = dna.duplicate(true)
		host_dna.size = size * (0.8 if density > 1 else 0.33)
		host_dna.params = {}
		var host: Dictionary = Rock.generate(host_def, host_dna)
		for host_part in host.parts:
			host_part.name = "Host matrix · " + host_part.name
			parts.append(host_part)
	for i in range(density):
		var angle := float(i) * 2.39996322973 + random.randf_range(-0.2, 0.2) * (0.25 + variation * 1.25)
		var radial := sqrt(float(i) / float(maxi(density, 1))) * size * 0.66
		var origin := Vector3(cos(angle) * radial, size * (0.09 if density == 1 else 0.18), sin(angle) * radial)
		var axis := Vector3(cos(angle) * radial * 0.7 / size, 1, sin(angle) * radial * 0.7 / size).normalized()
		var height := size * lerpf(1.175, random.randf_range(0.6, 1.75), 0.25 + variation * 1.25) * (1.15 - radial / size * 0.45)
		var width := size * lerpf(0.16, random.randf_range(0.1, 0.22), 0.25 + variation * 1.25)
		var ratio := 1.0
		if density == 1:
			height = size * lerpf(2.15, random.randf_range(1.8, 2.5), 0.25 + variation * 1.25)
			width = size * lerpf(0.38, random.randf_range(0.3, 0.46), 0.25 + variation * 1.25)
		if habit == "needle":
			width *= 0.27
			height *= 1.35
		elif habit == "blade":
			width *= 1.8
			ratio = 0.2
		elif habit == "plate":
			width *= 2.3
			height *= 0.38
			ratio = 0.27
		elif habit == "flower":
			origin = Vector3(0, size * 0.25, 0)
			axis = Vector3(cos(angle) * 0.85, random.randf_range(0.35, 0.95), sin(angle) * 0.85).normalized()
			width *= 0.7
		elif habit == "crust":
			height *= 0.23
			width *= 0.7
		elif habit == "geode":
			origin = shell_inner_points[random.randi_range(0, shell_inner_points.size() - 1)]
			axis = (Vector3(0, size * 1.03, 0) - origin + Vector3.UP * size * 0.12).normalized()
			origin -= axis * size * 0.012
			height *= 0.22
			width *= 0.36
		if text.contains("halite") or text.contains("salt"):
			height = width * 1.9
		var fractured := random.randf() < damage
		if rubble:
			axis = Vector3(cos(angle), 0.14, sin(angle)).normalized()
			origin.y = width * 0.9
			height *= 0.55
			fractured = true
		if text.contains("halite") or text.contains("salt"):
			cuboid(main, tips, origin, axis, width, random.randf() * TAU)
		else:
			prism(main, tips, broken, origin, axis, height, width, facets, random.randf() * TAU, ratio, fractured, prismatic, quality)
		if habit == "branching" or bool(p.get("branching", false)):
			for branch in range(2 + quality):
				var branch_angle := angle + branch * 2.1
				var branch_axis := (axis * 0.6 + Vector3(cos(branch_angle), 0.5, sin(branch_angle))).normalized()
				prism(main, tips, broken, origin + axis * height * (0.3 + branch * 0.15), branch_axis, height * 0.55, width * 0.48, facets, branch_angle, 1.0, false, prismatic, quality)
	if not is_equal_approx(height_scale, 1.0):
		var proportions:=Vector3(1,height_scale,1)
		if text.contains("halite") or text.contains("salt"):
			# Halite cleavage is cubic. Generic Y-only height scaling had turned
			# salt pieces into wafer-thin tiles. Height changes overall crystal
			# scale here without distorting the crystallographic axes.
			var low:=INF
			var high:=-INF
			for part in parts:
				for point in part.vertices:
					low=minf(low,point.y)
					high=maxf(high,point.y)
			var uniform_scale:=float(p.get("height",1.8))*size/maxf(high-low,0.00001)
			proportions=Vector3.ONE*uniform_scale
		for part in parts:
			G.transform_part(part, Transform3D(Basis.from_scale(proportions), Vector3.ZERO))
			G.reproject_geology_uv(part)
	return {"parts": G.nonempty(parts), "components": [], "metadata": {
		"algorithm": "faceted crystal habit and crystallographic growth", "habit": habit,
		"crystal_count": density, "variation": variation, "facets": facets, "prismatic": prismatic, "rubble": rubble,
		"collision": "compound_convex", "lod_strategy": "reduced_growth_rings", "attachment_axis": "+Y", "terrain_modified": false}}

static func prism(main: Dictionary, tips: Dictionary, broken: Dictionary, origin: Vector3, axis: Vector3,
		height: float, width: float, facets: int = 6, twist: float = 0.0, ratio: float = 1.0,
		fractured: bool = false, prismatic: bool = false, quality: int = 1) -> void:
	var tangent := axis.normalized()
	var u := tangent.cross(Vector3.FORWARD).normalized()
	if u.length_squared() < 0.01:
		u = tangent.cross(Vector3.RIGHT).normalized()
	var v := tangent.cross(u).normalized()
	var levels: Array = [[0.0, 0.76], [0.72 if not fractured else 0.56, 1.0]]
	if quality > 0:
		levels.insert(1, [0.1, 0.76 + 0.24 * 0.1 / (0.56 if fractured else 0.72)])
	if quality > 1:
		levels.insert(2, [0.38, 0.76 + 0.24 * 0.38 / (0.56 if fractured else 0.72)])
	var rings: Array = []
	for level in levels:
		var ring: Array[Vector3] = []
		for j in range(facets):
			var angle := TAU * float(j) / float(facets) + twist
			ring.append(origin + tangent * height * float(level[0]) + (u * cos(angle) + v * sin(angle) * ratio) * width * float(level[1]))
		rings.append(ring)
	for r in range(rings.size() - 1):
		for j in range(facets):
			var next := (j + 1) % facets
			var center: Vector3 = (rings[r][j] + rings[r][next]) * 0.5
			var normal := (center - origin) - tangent * (center - origin).dot(tangent)
			var color := Color.WHITE
			if prismatic:
				color = Color.from_hsv(float(j) / facets + float(r) * 0.07, 0.5, 1.0)
			G.metric_quad(main, rings[r][j], rings[r][next], rings[r + 1][next], rings[r + 1][j], normal, color)
	# A clean termination does not need a bright separate paint cap.
	var tip := origin + tangent * height + u * width * 0.12
	if fractured:
		tip = origin + tangent * height * 0.58
	var top: Array = rings[-1]
	for j in range(facets):
		var next := (j + 1) % facets
		var normal: Vector3 = (top[j] - origin).normalized() + tangent
		var color := Color.from_hsv(float(j) / facets, 0.38, 1.0) if prismatic else Color.WHITE
		G.metric_triangle(broken if fractured else tips, top[j], top[next], tip, normal, color)
		G.metric_triangle(main, origin, rings[0][next], rings[0][j], -tangent)

static func cuboid(main: Dictionary, top: Dictionary, origin: Vector3, normal: Vector3, width: float, twist: float) -> void:
	var u := normal.cross(Vector3.FORWARD).normalized()
	if u.length_squared() < 0.01:
		u = normal.cross(Vector3.RIGHT).normalized()
	u = u.rotated(normal, twist)
	var v := normal.cross(u)
	var corners: Array[Vector3] = []
	for y in [-0.15, 1.7]:
		for xz in [Vector2(-1,-1), Vector2(1,-1), Vector2(1,1), Vector2(-1,1)]:
			corners.append(origin + (u * xz.x + v * xz.y + normal * y) * width)
	for i in range(4):
		var next := (i + 1) % 4
		G.projected_quad(main, corners[i],corners[next],corners[next + 4],corners[i + 4], (corners[i] + corners[next]) * 0.5 - origin)
	G.projected_quad(top,corners[4],corners[5],corners[6],corners[7],normal)
	G.projected_quad(main,corners[0],corners[1],corners[2],corners[3],-normal)

static func _geode_shell(parts: Array, inner_points: Array[Vector3], size: float, random: RandomNumberGenerator, quality: int) -> void:
	var outer := G.make_part("Geode host shell", Rock.materials("basalt")[0])
	var agate := G.make_part("Banded chalcedony rind", G.material(Color("9b8c9d"), 0.4, "sediment"))
	var inner := G.make_part("Exposed drusy cavity", G.material(Color("c1b4ce"), 0.38, "crystal"))
	var radial_steps: int = [12, 20, 28][quality]
	var rings: int = [4, 7, 9][quality]
	var field := G.noise(random.randi(), 2.4)
	var center := Vector3(0, size * 1.03, 0)
	for ring in range(rings):
		for side in range(radial_steps):
			var vertices: Array[Vector3] = []
			for ij in [Vector2(ring, side), Vector2(ring, side + 1), Vector2(ring + 1, side + 1), Vector2(ring + 1, side)]:
				var phi := float(int(ij.y) % radial_steps) / radial_steps * TAU
				var rim_angle := 1.55 + 0.18 * sin(phi * 3.0 + 0.7) + 0.1 * sin(phi * 7.0 + 1.4)
				var theta := float(ij.x) / rings * rim_angle
				var direction := Vector3(sin(theta) * cos(phi), -cos(theta), sin(theta) * sin(phi))
				var rough := 1.0 + field.get_noise_3dv(direction) * 0.18 + sin(phi * 3.0 + theta) * sin(theta) * 0.045
				vertices.append(center + direction * Vector3(1.13, 1.0, 0.87) * size * rough)
			var normal: Vector3 = (vertices[0] + vertices[2]) * 0.5 - center
			G.projected_quad(outer, vertices[0], vertices[1], vertices[2], vertices[3], normal)
			var inside: Array[Vector3] = []
			for vertex in vertices:
				inside.append(center + (vertex - center) * (0.79 + field.get_noise_3dv(vertex / size) * 0.035))
			G.projected_quad(inner, inside[0], inside[1], inside[2], inside[3], -normal)
			if ring == rings - 1:
				G.projected_quad(agate, vertices[3], vertices[2], inside[2], inside[3], Vector3.UP)
			inner_points.append((inside[0] + inside[2]) * 0.5)
	parts.append_array([outer, agate, inner])

static func infer_habit(text: String) -> String:
	if text.contains("geode") or text.contains("cavity"):
		return "geode"
	for habit in ["blade", "plate", "needle", "branching", "flower", "crust"]:
		if text.contains(habit):
			return habit
	return "prism"

static func crystal_color(text: String, p: Dictionary) -> Color:
	if p.has("color"):
		return p.color if p.color is Color else Color(str(p.color))
	if text.contains("prismatic") or text.contains("rainbow"):
		return Color("e4e1e8")
	for name in {"amethyst": "a58abb", "purple": "a58abb", "blue": "7ba3b7", "green": "85aa91", "red": "ae7776", "yellow": "c5b780", "black": "454653", "pink": "caa6b5", "orange": "bf9474", "white": "d7d9d4", "sulfur": "d8ce59", "ice": "abd5e0", "erythra": "af737f"}:
		if text.contains(name):
			return Color({"amethyst": "a58abb", "purple": "a58abb", "blue": "7ba3b7", "green": "85aa91", "red": "ae7776", "yellow": "c5b780", "black": "454653", "pink": "caa6b5", "orange": "bf9474", "white": "d7d9d4", "sulfur": "d8ce59", "ice": "abd5e0", "erythra": "af737f"}[name])
	return Color("b9c9cf")
