extends RefCounted
## Surface-attached calcite growth: fluted drip profiles, genuinely hollow soda
## straws, sinuous helictites and thin corrugated flowstone/curtain sheets.
## These are standalone props; no chambers, tunnels or cave wall geometry.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")
const Crystal = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CrystalGenerator.gd")
const Rock = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var p := G.params(definition, dna)
	var text := G.label(definition)
	var morphology := str(p.get("morphology", infer_morphology(text))).to_lower()
	var mineral := str(p.get("mineral", infer_mineral(text))).to_lower()
	var quality := clampi(int(dna.get("quality", 1)), 0, 2)
	var size := clampf(float(dna.get("size", 1.0)), 0.03, 100.0)
	var random := G.rng(dna, 6101)
	var field := G.noise(int(dna.get("seed", 1)), 1.6)
	var colors: Array = {"calcite": [Color("bdb49a"), Color("8e7659")], "gypsum": [Color("d5cdbb"), Color("ab9980")], "salt": [Color("d4d6ce"), Color("a8aea5")], "sulfur": [Color("cbc351"), Color("8d8439")], "lava": [Color("3f3938"), Color("815347")], "ice": [Color("abd0da"), Color("6e9ba9")]}.get(mineral, [Color("bdb49a"), Color("8e7659")])
	var body := G.make_part("Deposited " + mineral, G.material(colors[0], 0.2 if mineral == "ice" else 0.67, "calcite"))
	var bands := G.make_part("Accretion bands / mineral staining", G.material(colors[0], 0.64, "calcite"))
	var wet := G.make_part("Fresh wet growth", G.material(colors[0].lightened(0.17), 0.18, "calcite"))
	var parts: Array = [body, bands, wet]
	var count := int(p.get("count", 1))
	if morphology in ["straw", "helictite", "popcorn", "crust"]:
		count = int(p.get("count", {"straw": 16, "helictite": 8, "popcorn": 28, "crust": 20}[morphology]))
	elif text.contains("cluster") or text.contains("icicle") or text.contains("hanging"):
		count = int(p.get("count", 9))
	count = clampi(count, 1, 42)
	if quality == 0 and morphology == "popcorn":
		# Four closed buds need at least 160 triangles per group. Distant
		# clutter keeps at most sixteen complete groups, including high counts.
		count = mini(count, 16)
	# Profile tessellation is shared by the whole formation, not independently
	# multiplied across every popcorn bud / cluster member.
	var profile_count := count * (4 if morphology == "popcorn" else 1)
	var profile_budget := maxi(40, int([2600, 6500, 14000][quality]) / profile_count)
	if morphology in ["flowstone", "curtain"]:
		_sheet(body, bands, size, quality, field, morphology)
	elif morphology == "helictite":
		for i in range(count):
			_helictite(body, wet, size, quality, random, i)
	elif morphology == "straw":
		for i in range(count):
			_straw(body, bands, size, quality, random, i, count)
	elif morphology in ["popcorn", "nodule", "crust"]:
		for i in range(count):
			var angle := i * 2.39996323
			var radius := sqrt(float(i) / maxf(count,1)) * size * 0.85
			var origin := Vector3(cos(angle) * radius, 0, sin(angle) * radius)
			var width := size * random.randf_range(0.1, 0.22)
			var height := width * random.randf_range(1.1, 2.2)
			_drip(body, bands, wet, origin, height, width, quality, field, random, "nodule", mineral, float(dna.get("damage", 0.0)), profile_budget)
			if morphology == "popcorn":
				for bud in range(3):
					var offset := Vector3(cos(bud * 2.1 + angle), 0.8, sin(bud * 2.1 + angle)) * width * 0.75
					_drip(body, bands, wet, origin + offset, height * 0.55, width * 0.63, quality, field, random, "nodule", mineral, 0, profile_budget)
	elif morphology == "crystal":
		var crystal_definition := {"display_name": mineral + " mineral formation", "generation_parameters": {"color": colors[0], "habit": "blade" if mineral == "gypsum" else "prism", "cluster_density": count + 8, "facets": 4 if mineral == "salt" else 6}}
		var crystal_dna: Dictionary = dna.duplicate(true)
		crystal_dna.params = {}
		return Crystal.generate(crystal_definition, crystal_dna)
	elif morphology == "stone":
		var stone_definition := {"display_name": text, "generation_parameters": {"rock_type": "limestone", "shape": "rounded"}}
		var stone_dna: Dictionary = dna.duplicate(true)
		stone_dna.params = {}
		return Rock.generate(stone_definition, stone_dna)
	else:
		for i in range(count):
			var angle := i * 2.39996323
			var distance := 0.0 if count == 1 else sqrt(float(i) / count) * size * 0.7
			var origin := Vector3(cos(angle) * distance, 0, sin(angle) * distance)
			var width := size * random.randf_range(0.29, 0.44) / (1.0 if count == 1 else 1.8)
			var height := size * random.randf_range(1.4, 2.5)
			if count > 1:
				height *= 0.5 + random.randf() * 0.5
			_drip(body, bands, wet, origin, height, width, quality, field, random, morphology, mineral, float(dna.get("damage", 0.0)), profile_budget)
	var height_scale := clampf(float(p.get("height", 2.6)) / 2.6, 0.1, 12.0)
	if not is_equal_approx(height_scale, 1.0):
		for part in parts:
			G.transform_part(part, Transform3D(Basis.from_scale(Vector3(1, height_scale, 1)), Vector3.ZERO))
			G.reproject_geology_uv(part)
	# Continuous mineral stain masks, never rectangular tessellation patches.
	for part in [body, bands]:
		for index in range(part.vertices.size()):
			var point: Vector3 = part.vertices[index] / size
			var streak := field.get_noise_3dv(point * Vector3(2.0, 0.35, 2.0))
			var deposit_band := sin(point.y * 23.0 + streak * 6.0 + point.x * 2.5)
			var mask := clampf(smoothstep(-0.08, 0.38, streak) * 0.35 + smoothstep(0.6, 1.0, deposit_band) * 0.12, 0.0, 0.55)
			part.colors[index] = Color.WHITE.lerp(Color(0.78,0.69,0.52), mask)
	if morphology not in ["flowstone", "curtain"]:
		G.smooth_parts(parts)
	return {"parts": G.nonempty(parts), "components": [], "metadata": {
		"algorithm": "accretion profiles / corrugated sheets / hollow straws", "morphology": morphology,
		"mineral": mineral, "attachment_axis": "+Y", "preferred_surface": "ceiling" if morphology in ["stalactite", "straw", "curtain"] else "floor",
		"collision": "convex_hull", "lod_strategy": "aggregate_budgeted_profile_rings", "terrain_modified": false}}

static func _drip(body: Dictionary, bands: Dictionary, wet: Dictionary, origin: Vector3, height: float, width: float,
		quality: int, field: FastNoiseLite, random: RandomNumberGenerator, morphology: String, mineral: String, damage: float, triangle_budget: int = 0) -> void:
	var sides: int = [10, 18, 24][quality] if morphology != "nodule" else [8, 12, 18][quality]
	var steps: int = [8, 16, 24][quality] if morphology != "nodule" else [6, 12, 19][quality]
	if triangle_budget > 0:
		var minimum_sides: int = [5, 6, 7][quality] if morphology == "nodule" else [7, 9, 11][quality]
		var minimum_steps: int = [3, 4, 5][quality] if morphology == "nodule" else [6, 8, 10][quality]
		while 2 * sides * (steps + 1) > triangle_budget and (sides > minimum_sides or steps > minimum_steps):
			if steps >= sides and steps > minimum_steps:
				steps -= 1
			elif sides > minimum_sides:
				sides -= 1
			else:
				steps -= 1
	var phase := random.randf() * TAU
	var knot_a := random.randf_range(0.18, 0.38)
	var knot_b := random.randf_range(0.51, 0.74)
	var lean := Vector3(random.randf_range(-0.18,0.18),0,random.randf_range(-0.18,0.18)) * height
	var rings: Array = []
	var centers: Array[Vector3] = []
	for row in range(steps + 1):
		var t := float(row) / steps
		var center := origin + Vector3.UP * height * t + lean * pow(t, 1.5)
		center += Vector3(sin(t * 4 + phase), 0, cos(t * 3 + phase)) * width * 0.2 * sin(t * PI)
		centers.append(center)
		var profile := pow(maxf(0.015, 1.0 - t), 0.86)
		if morphology == "stalagmite":
			profile = pow(maxf(0.015, 1.0 - t), 0.42) * (0.9 + sin(t * PI) * 0.1)
		elif morphology == "column":
			profile = 0.5 + 0.6 * pow(absf(t - 0.5) * 2.0, 1.8)
		elif morphology == "nodule":
			profile = 0.12 + pow(maxf(0, sin(t * PI)), 0.55) * 0.88
		if morphology != "nodule":
			profile *= 1.0 + 0.23 * exp(-pow((t - knot_a) / 0.09, 2.0)) + 0.17 * exp(-pow((t - knot_b) / 0.075, 2.0)) + 0.065 * sin(t * 13.0 + phase)
		if damage > 0.3:
			profile = maxf(profile, damage * 0.24)
		var ring: Array[Vector3] = []
		for col in range(sides):
			var angle := TAU * col / sides
			var flute := sin(angle * 5 + phase) * 0.14 + sin(angle * 3 + phase * 2 + t * 2.8) * 0.13 + sin(angle * 8 + phase) * 0.025
			var accretion := sin(t * 54.0 + flute * 4.0) * 0.025
			var radial := width * profile * (1.0 + flute + accretion)
			var noise_point := center / maxf(width, 0.001) + Vector3(cos(angle), 0, sin(angle))
			radial *= 1.0 + field.get_noise_3dv(noise_point) * (0.04 if mineral == "ice" else 0.1)
			ring.append(center + Vector3(cos(angle), 0, sin(angle)) * radial)
		rings.append(ring)
	for row in range(steps):
		for side in range(sides):
			var next := (side + 1) % sides
			var t := (float(row) + 0.5) / steps
			var angle := TAU * (float(side) + 0.5) / sides
			var sample: Vector3 = (rings[row][side] + rings[row + 1][next]) * 0.5
			var streak := field.get_noise_3dv(sample / maxf(width, 0.001) * Vector3(1.4, 0.16, 1.4))
			var band := sin(t * 39.0 + cos(angle * 3 + phase) * 1.8 + streak * 4.0)
			var target: Dictionary = bands if (band > 0.78 and streak > -0.1) or streak > 0.25 else body
			if row >= steps - 2:
				target = wet
			var outward: Vector3 = rings[row][side] - centers[row]
			G.projected_quad(target, rings[row][side], rings[row][next], rings[row + 1][next], rings[row + 1][side], outward)
	for side in range(sides):
		var next := (side + 1) % sides
		G.metric_triangle(body, centers[0], rings[0][side], rings[0][next], Vector3.DOWN)
		G.metric_triangle(wet, centers[-1], rings[-1][side], rings[-1][next], Vector3.UP)

static func _sheet(body: Dictionary, bands: Dictionary, size: float, quality: int, field: FastNoiseLite, morphology: String) -> void:
	var columns: int = [14, 24, 36][quality]
	var rows: int = [6, 12, 18][quality]
	var front: Array = []
	var back: Array = []
	for row in range(rows + 1):
		var frow: Array[Vector3] = []
		var brow: Array[Vector3] = []
		for col in range(columns + 1):
			var u := float(col) / columns
			var t := float(row) / rows
			var x := (u - 0.5) * size * 2.0
			var edge_length := 1.5 + 0.3 * sin(u * 16.0) + 0.15 * sin(u * 31.0 + 0.5)
			var y := t * size * edge_length
			var z := (sin(u * 26.0 + t * 0.6) * 0.12 + sin(u * 10.0) * 0.13) * size * (0.4 + t * 0.6)
			z += field.get_noise_3d(x / size, t, 0) * size * 0.05
			if morphology == "flowstone":
				z += t * t * size * 0.5
			frow.append(Vector3(x, y, z))
			brow.append(Vector3(x, y, z - size * 0.035))
		front.append(frow)
		back.append(brow)
	for row in range(rows):
		for col in range(columns):
			var target: Dictionary = bands if col % 5 == 2 else body
			G.projected_quad(target, front[row][col],front[row][col+1],front[row+1][col+1],front[row+1][col],Vector3.BACK)
			G.projected_quad(body, back[row][col],back[row][col+1],back[row+1][col+1],back[row+1][col],Vector3.FORWARD)
	for col in range(columns):
		G.projected_quad(body,front[0][col],front[0][col+1],back[0][col+1],back[0][col],Vector3.DOWN)
		G.projected_quad(body,front[rows][col],front[rows][col+1],back[rows][col+1],back[rows][col],Vector3.UP)
	for row in range(rows):
		G.projected_quad(body,front[row][0],front[row+1][0],back[row+1][0],back[row][0],Vector3.LEFT)
		G.projected_quad(body,front[row][columns],front[row+1][columns],back[row+1][columns],back[row][columns],Vector3.RIGHT)

static func _straw(body: Dictionary, inner: Dictionary, size: float, quality: int, random: RandomNumberGenerator, index: int, count: int) -> void:
	var angle := index * 2.39996323
	var distance := sqrt(float(index) / maxf(count,1)) * size * 0.7
	var origin := Vector3(cos(angle) * distance,0,sin(angle) * distance)
	var length := size * random.randf_range(0.7,2.3)
	var radius := size * random.randf_range(0.027,0.048)
	var sides: int = [6,8,12][quality]
	var outer_bottom: Array[Vector3] = []
	var outer_top: Array[Vector3] = []
	var inner_bottom: Array[Vector3] = []
	var inner_top: Array[Vector3] = []
	var offset := Vector3(random.randf_range(-0.08,0.08),length,random.randf_range(-0.08,0.08))
	for j in range(sides):
		var direction := Vector3(cos(TAU*j/sides),0,sin(TAU*j/sides))
		outer_bottom.append(origin + direction*radius)
		outer_top.append(origin + offset + direction*radius*0.9)
		inner_bottom.append(origin + direction*radius*0.61)
		inner_top.append(origin + offset + direction*radius*0.55)
	for j in range(sides):
		var n := (j+1)%sides
		var outward := outer_bottom[j] - origin
		G.projected_quad(body,outer_bottom[j],outer_bottom[n],outer_top[n],outer_top[j],outward)
		G.projected_quad(inner,inner_bottom[j],inner_bottom[n],inner_top[n],inner_top[j],-outward)
		G.projected_quad(body,outer_top[j],outer_top[n],inner_top[n],inner_top[j],Vector3.UP)
		G.projected_quad(body,outer_bottom[j],outer_bottom[n],inner_bottom[n],inner_bottom[j],Vector3.DOWN)

static func _helictite(body: Dictionary, wet: Dictionary, size: float, quality: int, random: RandomNumberGenerator, index: int) -> void:
	var angle := index * 2.39996323
	var origin := Vector3(cos(angle),0,sin(angle)) * size * 0.25
	var points: Array[Vector3] = []
	var radii: Array[float] = []
	var phase := random.randf()*TAU
	var steps: int = [6,12,18][quality]
	var height := size*random.randf_range(0.75,1.55)
	for j in range(steps+1):
		var t := float(j)/steps
		var spiral := Vector3(cos(t*7.5+phase)-cos(phase),t*3.2,sin(t*7.5+phase)-sin(phase))
		points.append(origin+spiral*height*0.32)
		radii.append(size*(0.045*(1.0-t)+0.012))
	G.tube(body,points,radii,[5,7,9][quality],true,true)
	if quality > 0:
		var branch_start: Vector3 = points[steps/2]
		var branch_points: Array[Vector3] = [branch_start,branch_start+Vector3(0.15,0.18,0.1)*size,branch_start+Vector3(0.18,0.3,-0.08)*size]
		var branch_radii: Array[float] = [size*0.024,size*0.018,size*0.004]
		G.tube(wet,branch_points,branch_radii,6,true,true)

static func infer_morphology(text: String) -> String:
	for entry in [["curtain","curtain"],["flowstone","flowstone"],["straw","straw"],["helictite","helictite"],["popcorn","popcorn"],["nodule","nodule"],["crust","crust"],["stalactite","stalactite"],["icicle","stalactite"],["hanging","stalactite"],["stalagmite","stalagmite"],["column","column"],["pillar","column"],["calcite cluster","crystal"],["gypsum","crystal"],["halite","crystal"],["sulfur mineral","crystal"],["stone","stone"],["overhang","flowstone"]]:
		if text.contains(entry[0]):
			return entry[1]
	return "stalagmite"

static func infer_mineral(text: String) -> String:
	for mineral in ["gypsum","salt","sulfur","lava","ice"]:
		if text.contains(mineral):
			return mineral
	if text.contains("halite"):
		return "salt"
	if text.contains("icicle") or text.contains("frozen"):
		return "ice"
	if text.contains("volcanic"):
		return "lava"
	return "calcite"
