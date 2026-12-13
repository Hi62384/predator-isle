extends RefCounted
## Surface-conforming mineral seams, oxide rinds and embedded crystal/nodule
## habits. The host is separate geology; deposits are never a solid recolor.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")
const Rock = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Crystal = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CrystalGenerator.gd")
const MineralSurface = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/MineralSurface.gd")
const Budgets = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PerformanceBudgets.gd")

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var p := G.params(definition, dna)
	var resource: Dictionary = definition.get("resource_definition", {})
	var text := G.label(definition)
	var mineral := str(p.get("resource_type", p.get("mineral", resource.get("resource_type", infer_resource(text))))).to_lower().replace(" ", "_")
	var resource_id := mineral
	mineral = _canonical(mineral)
	var shape := _shape(str(p.get("node_shape", text)).to_lower())
	var host := str(p.get("host_rock", resource.get("host_rock", "shale" if mineral in ["coal", "graphite", "bitumen", "oil"] else ("basalt" if mineral in ["iron", "titanium", "nickel", "sulfur"] else "granite")))).to_lower()
	if mineral in ["gold", "silver"] and not p.has("host_rock"):
		host = "granite"
	if mineral in ["sulfur", "uranium"] and not p.has("host_rock"):
		host = "basalt"
	var size := clampf(float(dna.get("size", 1.0)), 0.03, 100.0)
	if shape == "ore_rock":
		size *= 0.55
	elif shape == "loose_fragment":
		size *= 0.3
	var quality := clampi(int(dna.get("quality", 1)), 0, 2)
	var richness := clampf(float(p.get("richness", resource.get("richness", 0.6))), 0.03, 1.0)
	var mineral_salt := int(posmod(mineral.hash(), 10007))
	var random := G.rng(dna, 827 + mineral_salt)
	var colors := mineral_palette(mineral)
	var maximum := maxi(1, int(100.0 * richness * pow(size, 1.6)))
	var resource_metadata := {
		"resource_type": resource_id, "resource_types": [resource_id], "host_rock": host,
		"secondary_minerals": p.get("secondary_minerals", resource.get("secondary_minerals", _secondary(mineral))),
		"richness": richness, "hardness": float(p.get("hardness", resource.get("hardness", 5.0))),
		"size": size, "remaining_resources": maximum, "maximum_resources": maximum,
		"current_resource_amount": maximum, "maximum_resource_amount": maximum,
		"harvesting_requirements": resource.get("harvesting_requirements", ["pickaxe"]),
		"current_condition": 1.0 - clampf(float(dna.get("damage", 0)), 0.0, 1.0),
		"damage_state": "partially_fractured" if float(dna.get("damage", 0)) > 0.3 else "undamaged",
		"depletion_state": "available",
		"world_persistence_id": str(definition.get("prop_id", "ore")) + ":" + str(dna.get("seed", 1))}
	if shape == "geode":
		# A geode replaces the host entirely. Do not build and partition an ore
		# boulder, search its attachment triangles, then discard all that work.
		var crystal_def := {"display_name": mineral + " geode", "generation_parameters": {"habit": "geode", "color": colors[0], "cluster_density": 24, "host_rock": host}}
		var geode_dna: Dictionary = dna.duplicate(true)
		geode_dna.params = {}
		var geode: Dictionary = Crystal.generate(crystal_def, geode_dna)
		geode.metadata.merge({"resource":resource_metadata,"resource_metadata":resource_metadata,
			"node_shape":shape,"mineral":mineral,"host_rock":host,"mineral_pockets":0,
			"anchored_pockets":0,"mineral_surface":"drusy_cavity_shell","growth_attachment":"geode_inner_surface"},true)
		return geode
	var mineral_material := G.material(colors[0], colors[2], "ore", colors[3])
	var deposit := G.make_part("Primary mineral · " + mineral, mineral_material)
	var secondary := G.make_part("Secondary alteration minerals", G.material(colors[1], 0.82, "ore", 0.05))
	var fresh := G.make_part("Mineral growth / fresh break", G.material(Color("a56f44") if mineral == "copper" else colors[0].lightened(0.045), maxf(0.16, colors[2] - 0.12), "crystal", colors[3]))
	var vein := G.make_part("Quartz / mineral seam", G.material(Color("d1cec0") if mineral == "gold" else (Color("8d7548") if mineral == "copper" else colors[0]), 0.64, "ore", 0.0))
	if mineral == "gold":
		# Gold remains identifiable after removing oversized external nuggets:
		# the resource itself is exposed inside a conforming mineral seam.
		vein.material.color = colors[0]
		vein.material.metallic = 0.72
		vein.material.roughness = 0.38
		vein.name = "Embedded native gold bearing seam"
	var host_shape := "boulder"
	if shape in ["vein", "crust"]:
		host_shape = "slab"
	elif shape in ["ore_cluster", "outcrop"]:
		host_shape = "outcrop"
	elif shape in ["placer", "gravel", "loose_fragment"]:
		host_shape = "gravel" if shape != "loose_fragment" else "fractured"
	if mineral in ["coal", "graphite"]:
		host_shape = "fractured"
	var host_definition := {"display_name": host + " host", "generation_parameters": {"rock_type": host, "shape": host_shape}}
	if quality == 0 and host_shape == "gravel":
		# Distant gravel omits minor pieces instead of restoring the old
		# nonconforming surface refinement just to inflate medium LOD counts.
		host_definition.generation_parameters["count"] = 9
	var host_dna: Dictionary = dna.duplicate(true)
	host_dna.params = {}
	host_dna.size = size
	host_dna.seed = int(dna.get("seed", 1)) + mineral_salt
	# Reserve most of an aggregate ore budget for its genuinely integrated
	# mineral boundaries / growth, rather than giving 14 pebbles boulder detail.
	var host_budget: int = [1200, 2400, 4200][quality] if shape in ["placer","gravel"] else 0
	var result: Dictionary = Rock.generate(host_definition, host_dna, host_budget)
	var host_parts: Array = result.parts
	var parts: Array = host_parts.duplicate()
	if mineral == "titanium":
		secondary.material = deposit.material
		fresh.material = deposit.material
	var samples := _samples(host_parts)
	var exposed_samples: Array = samples.duplicate()
	var vein_field := G.noise(int(dna.get("seed", 1)) + 913, 1.7 / size)
	_tint_alteration(host_parts, mineral, vein_field, richness)
	if mineral in ["copper", "nickel", "uranium", "iron", "titanium"]:
		var coating_color: Color = {"copper":Color("697564"),"iron":Color("5e4432"),"titanium":Color("343540")}.get(mineral,colors[1])
		var malachite := G.make_part("Exposed irregular " + mineral + " mineral crust", G.material(coating_color, 0.83, "ore", 0.02))
		# At gameplay LOD, gravel's small pieces use their existing host facets
		# for coating boundaries. Fine granular relief is a close-up LOD feature,
		# not another fourfold mesh multiplier across every pebble.
		var coat_quality := 0 if quality == 1 and shape in ["placer","gravel","loose_fragment"] else quality
		MineralSurface.coat(host_parts, malachite, vein_field, (0.31 if mineral == "copper" else (0.23 if mineral == "iron" else 0.14)) - richness * 0.04, size * 0.006, coat_quality, mineral)
		parts.append(malachite)
	if mineral in ["coal", "graphite", "bitumen", "oil"]:
		# Actual sediment blocks are dark carbon-bearing strata, not an unrelated
		# host tinted uniformly; fracture/rind remain separate surface regions.
		for part in host_parts:
			part.material = Rock.materials("shale")[0]
			part.material.color = Color("0b0a0b") if mineral == "coal" else Color("222229")
			part.material.roughness = 0.42 if mineral == "coal" else 0.29
			part.material.metallic = 0.0 if mineral == "coal" else 0.12
			part.name = "Carbonaceous fractured stratum"
	var concentrated_samples: Array = []
	for sample in samples:
		if vein_field.get_noise_3dv(sample.point * 0.82) > -0.04:
			concentrated_samples.append(sample)
	if concentrated_samples.size() > 5:
		samples = concentrated_samples
	var plane := Vector3(0.38, 0.77, 0.42).normalized()
	if shape == "vein" or mineral in ["quartz", "gypsum", "sulfur", "tin", "titanium"]:
		plane = Vector3(0.65, 0.22, 0.7).normalized()
	var seam_count := 3 if mineral in ["coal", "silver", "tin"] or shape == "vein" else (2 if mineral in ["gold", "copper", "quartz", "sulfur", "gypsum"] else 1)
	var vein_samples: Array = []
	for seam in range(seam_count):
		var seam_plane := plane
		if mineral not in ["coal", "graphite"]:
			seam_plane = plane.rotated(Vector3.UP, (float(seam) - 0.8) * 0.43)
		# Fractures pass through the actual host volume, not a hard-coded world
		# height that can miss exposed upper faces after ground anchoring.
		var lo := INF
		var hi := -INF
		for surface_sample in exposed_samples:
			var projection: float = seam_plane.dot(surface_sample.point)
			lo = minf(lo,projection)
			hi = maxf(hi,projection)
		var fraction := 0.48 if seam_count == 1 else 0.32 + 0.36 * float(seam) / float(seam_count-1)
		var distance := lerpf(lo,hi,fraction)
		var seam_width := size * (0.025 + richness * 0.035)
		if mineral in ["copper", "nickel", "uranium", "iron"]:
			seam_width *= 0.45
		elif mineral == "coal":
			seam_width *= 1.8
		if mineral == "gold":
			seam_width *= 1.3 if seam == 0 else 0.65
		var found := MineralSurface.seam(host_parts, vein, seam_plane, distance, seam_width, vein_field, size * 0.22, quality, false)
		vein_samples.append_array(found)
	# Finalize the combined seam once, not repeatedly after every fracture.
	
	# Vein normals remain interpolated from the adjoining host skin.
	# Inclusions grow inside actual exposed seam polygons, not arbitrary dots
	# scattered on the host or at unrelated triangle centroids.
	if mineral in ["gold", "copper"] and shape not in ["placer", "gravel", "loose_fragment"] and not vein_samples.is_empty():
		samples = vein_samples
	# Mineral growth is localized into a few genetically related pockets rather
	# than evenly sprinkled points. Vein polygons anchor crystals to fractures.
	if mineral not in ["coal", "graphite", "oil", "bitumen"] and not vein_samples.is_empty():
		samples = vein_samples
	var clusters: Array = []
	var desired_clusters := clampi(int(p.get("mineral_cluster_count", 3 + int(richness * 4))), 2, 9)
	# Choose distinct geological face sectors without using camera direction.
	# A small upper druse and discontinuous side pockets keep exposed mineral
	# legible from a gameplay orbit, rather than hiding all growth on one face.
	var sectors: Array[Vector3] = [Vector3.UP,Vector3.RIGHT,Vector3.FORWARD,Vector3.LEFT,Vector3.BACK]
	for sector in sectors:
		if clusters.size() >= desired_clusters:
			break
		var pool: Array = exposed_samples if sector == Vector3.UP else samples
		var best: Dictionary = {}
		var best_score := -INF
		for candidate in pool:
			if candidate.normal.dot(sector) < 0.55:
				continue
			var spaced := true
			for chosen in clusters:
				if candidate.point.distance_to(chosen.point) < size*0.32:
					spaced = false
			if not spaced:
				continue
			var score: float = vein_field.get_noise_3dv(candidate.point*1.3) + candidate.normal.dot(sector)*0.22
			if score > best_score:
				best_score = score
				best = candidate
		if not best.is_empty():
			clusters.append(best)
	for attempt in range(48):
		if samples.is_empty() or clusters.size() >= desired_clusters:
			break
		var candidate: Dictionary = samples[random.randi_range(0,samples.size()-1)]
		var spaced := true
		for chosen in clusters:
			if candidate.point.distance_to(chosen.point) < size * 0.3:
				spaced = false
		if spaced:
			clusters.append(candidate)
	var anchored_pockets := 0
	for cluster in clusters:
		var nearby: Array = []
		for surface_sample in exposed_samples:
			if surface_sample.point.distance_to(cluster.point) < size*0.42 and surface_sample.normal.dot(cluster.normal)>0.35:
				nearby.append(surface_sample)
		if nearby.is_empty() and not exposed_samples.is_empty():
			var nearest: Dictionary = exposed_samples[0]
			var nearest_distance := INF
			for surface_sample in exposed_samples:
				var distance: float = surface_sample.point.distance_squared_to(cluster.point)
				if distance<nearest_distance:
					nearest_distance=distance
					nearest=surface_sample
			nearby.append(nearest)
		if not nearby.is_empty():
			anchored_pockets+=1
		cluster.nearby = nearby
	if not clusters.is_empty():
		samples = clusters
	var crystalline_druse := mineral in ["quartz", "gypsum", "sulfur"]
	var count := clampi(int(10 + richness * 28), 6, 45)
	if crystalline_druse:
		count = [12,24,36][quality]
	if shape in ["crust", "placer", "gravel"]:
		count += 12
	if shape == "loose_fragment":
		count = 8
	if not crystalline_druse:
		# Massive oxide surfaces and carbonaceous strata fracture into flakes; they do not sprout prismatic
		# crystals. The host and exposed seam bands carry their entire morphology.
		count = 0
		clusters.clear()
	# Distant aggregate ore shares one budget across the host, stitched mineral
	# boundaries and complete growth solids. Medium/High retain their exact
	# original order and buffers; no material or individual face is discarded.
	var low_budgeted_growth := quality == 0 and shape in ["placer", "gravel", "ore_cluster"]
	var low_triangle_limit: int = int(Budgets.MEDIUM_TRIANGLES.ore) / 3
	var low_host_triangles := 0
	if low_budgeted_growth:
		var low_host_parts: Array = parts.duplicate()
		low_host_parts.append(vein)
		MineralSurface.stitch_partitions(low_host_parts, size)
		low_host_triangles = _triangle_count(low_host_parts)
	for i in range(count):
		var growth_sizes: Array = []
		if low_budgeted_growth:
			for growth in [deposit, secondary, fresh]:
				growth_sizes.append(Vector2i(growth.vertices.size(), growth.indices.size()))
		if samples.is_empty():
			break
		var sample: Dictionary = samples[i if i < samples.size() else random.randi_range(0, samples.size() - 1)]
		var point: Vector3 = sample.point
		var normal: Vector3 = sample.normal
		var width := size * random.randf_range(0.05, 0.12) * (0.65 + richness)
		if crystalline_druse:
			width *= random.randf_range(0.32,1.35)
		var height := width * random.randf_range(0.55, 1.3)
		var origin := point
		var facets := 5
		var ratio := 1.0
		if mineral in ["gold", "silver"]:
			width *= 0.75
			height *= 0.6
		elif mineral in ["titanium", "tungsten", "tin"]:
			facets = 4
			height *= 1.7
			ratio = 0.36
			width *= 0.35 if mineral == "titanium" else 0.6
			height *= 0.3 if mineral == "titanium" else 0.65
		elif mineral in ["copper", "iron", "bauxite"]:
			facets = 7
			height *= 0.7
			if mineral == "copper":
				width *= 0.4
				height *= 0.35
		elif mineral in ["nickel", "uranium"]:
			# Green nickel silicate and secondary uranium coatings remain thin
			# alterations on rock surfaces rather than generic metallic nuggets.
			facets = 4 if mineral == "uranium" else 6
			width *= 1.25
			height *= 0.22
			ratio = 0.72
		elif mineral == "zinc":
			facets = 4
			height *= 0.85
		elif mineral in ["quartz", "gypsum", "sulfur"]:
			facets = 6 if mineral == "quartz" else 4
			height *= 3.4 if mineral == "quartz" else 2.6
			ratio = 0.5 if mineral == "gypsum" else (0.68 if mineral == "sulfur" else 1.0)
			width *= 0.45
			height *= 0.32
		elif mineral in ["coal", "graphite", "bitumen", "oil"]:
			width *= 1.3
			height *= 0.35
			facets = 4
		if shape == "nodule":
			width *= 1.5
			height *= 0.7
		if shape == "crust":
			height *= 0.32
		if mineral in ["nickel", "uranium"]:
			if i % 4 != 0:
				continue
			width *= 0.25
			height *= 0.25
		var surface_u := normal.cross(Vector3.FORWARD).normalized()
		if surface_u.length_squared() < 0.01:
			surface_u = normal.cross(Vector3.RIGHT).normalized()
		var surface_v := normal.cross(surface_u)
		var pocket_radius := size * 0.13 if crystalline_druse else width * 1.2
		var radius := sqrt(random.randf()) * pocket_radius
		var theta := random.randf() * TAU
		point += (surface_u * cos(theta) + surface_v * sin(theta)) * radius
		# Jitter stays on the actual pre-partition host, including near corners.
		# This is bounded to the local pocket neighborhood, not a mesh-wide raycast.
		var closest_distance := INF
		var anchored := point
		var anchor_normal := normal
		for neighbor in sample.get("nearby",[]):
			var projected := MineralSurface.closest_on_triangle(point,neighbor.triangle)
			var distance := point.distance_squared_to(projected)
			if distance<closest_distance:
				closest_distance=distance
				anchored=projected
				anchor_normal=(neighbor.triangle[2]-neighbor.triangle[0]).cross(neighbor.triangle[1]-neighbor.triangle[0]).normalized()
		point=anchored
		normal=anchor_normal
		# Deeply embedded growth is meaningful only on exposed upper surfaces.
		# Do not let its hidden base protrude below the grounded host block.
		if crystalline_druse and point.y < height * 0.80 + width * 1.5:
			continue

		var splay := 0.52 if crystalline_druse else 0.28
		normal = (normal + surface_u * random.randf_range(-splay,splay) + surface_v * random.randf_range(-splay,splay)).normalized()
		var embed := 0.78 if mineral in ["quartz", "gypsum", "sulfur"] else (0.35 if mineral in ["gold", "silver"] else 0.48)
		origin = point - normal * height * embed
		if mineral in ["iron", "bauxite", "gold", "copper"]:
			_nodule(deposit, origin, normal, width, height, quality, random.randf() * TAU)
		elif mineral in ["salt", "lead"]:
			_cube(deposit, origin, normal, width, random.randf() * TAU)
		else:
			Crystal.prism(deposit, fresh, secondary, origin, normal, height, width, facets, random.randf() * TAU, ratio, random.randf()<0.15 if crystalline_druse else false, false, quality)
		if mineral == "silver" and i % 2 == 0:
			var u := normal.cross(Vector3.FORWARD).normalized()
			if u.length_squared() < 0.01:
				u = normal.cross(Vector3.RIGHT).normalized()
			var v := normal.cross(u)
			var wire: Array[Vector3] = [origin, origin + (normal * 0.4 + u * 0.3) * width, origin + (normal * 0.8 + u * 0.5 + v * 0.2) * width, origin + (normal + u * 0.3 + v * 0.3) * width]
			var thickness: Array[float] = [width * 0.16, width * 0.13, width * 0.09, width * 0.025]
			G.tube(deposit, wire, thickness, 5, true, true)
		if low_budgeted_growth and low_host_triangles + _triangle_count([deposit, secondary, fresh]) > low_triangle_limit:
			# Reject only the just-completed solid (and its optional wire), so
			# the retained mesh never gains holes or partial crystal/nodule caps.
			var growth_parts: Array = [deposit, secondary, fresh]
			for growth_index in growth_parts.size():
				var growth: Dictionary = growth_parts[growth_index]
				var previous: Vector2i = growth_sizes[growth_index]
				for attribute in ["vertices", "normals", "uvs", "colors"]:
					growth[attribute].resize(previous.x)
				growth.indices.resize(previous.y)
			break
		# Copper pockets are embedded irregular metal, not extra green crystal spikes.
	if mineral in ["iron", "bauxite", "gold", "copper"]:
		G.smooth_parts([deposit])
	parts.append_array([deposit, secondary, fresh, vein])
	if not low_budgeted_growth:
		MineralSurface.stitch_partitions(parts, size)
	if mineral == "titanium":
		for detail_part in [secondary, fresh]:
			var offset: int = deposit.vertices.size()
			deposit.vertices.append_array(detail_part.vertices)
			deposit.normals.append_array(detail_part.normals)
			deposit.uvs.append_array(detail_part.uvs)
			deposit.colors.append_array(detail_part.colors)
			for index in detail_part.indices: deposit.indices.append(offset + index)
			detail_part.vertices.clear()
			detail_part.normals.clear()
			detail_part.uvs.clear()
			detail_part.colors.clear()
			detail_part.indices.clear()
		_titanium_surface(parts, deposit, vein_field)
	return {"parts": G.nonempty(parts), "components": [], "metadata": {
		"algorithm": "surface-clipped mineral veins and embedded habit growth", "resource": resource_metadata,
		"resource_metadata": resource_metadata, "node_shape": shape, "mineral": mineral,
		"host_rock": host, "mineral_pockets": clusters.size(), "mineral_surface": "host_partition_with_granular_relief", "growth_attachment": "nearest_original_host_triangle", "anchored_pockets": mini(anchored_pockets,clusters.size()), "collision": "convex_hull", "lod_strategy": "reduced_host_subdivision",
		"attachment_axis": "+Y", "terrain_modified": false}}

static func _triangle_count(parts: Array) -> int:
	var triangles := 0
	for part in parts:
		triangles += part.indices.size() / 3
	return triangles

static func _titanium_surface(parts: Array, inclusion: Dictionary, field: FastNoiseLite) -> void:
	# Ilmenite-bearing host/crust is a continuous weathered mineral fabric.
	# Coarse clipped material polygons are topology partitions, not camouflage
	# paint labels: sample one PBR/color field across their common boundaries.
	# Preserve every triangle, position, UV and small distinct mineral inclusion.
	var skin: Dictionary = Rock.materials("basalt")[0]
	skin.color = Color("686661")
	skin.roughness = 0.78
	skin.metallic = 0.10
	skin.normal_strength = 0.28
	for part in parts:
		if part == inclusion or part.vertices.is_empty(): continue
		part.material = skin
		for i in range(part.vertices.size()):
			var point: Vector3 = part.vertices[i]
			var oxide := smoothstep(-0.18, 0.24, field.get_noise_3dv(point * 2.1))
			var stain := smoothstep(0.08, 0.34, field.get_noise_3dv(point * 0.73 + Vector3(4,7,3))) * 0.18
			var color := Color(0.94,0.92,0.88).lerp(Color(0.64,0.65,0.66),oxide)
			color = color.lerp(Color(0.79,0.69,0.56),stain)
			part.colors[i] = color

static func _tint_alteration(parts: Array, mineral: String, field: FastNoiseLite, richness: float) -> void:
	var tints: Dictionary = {"copper":Color(0.72,0.68,0.57),"iron":Color(1.0,0.62,0.38),"bauxite":Color(1.0,0.65,0.43),"nickel":Color(0.64,0.94,0.69),"uranium":Color(0.88,0.91,0.38)}
	if not tints.has(mineral):
		return
	for part in parts:
		for i in range(part.vertices.size()):
			var point: Vector3 = part.vertices[i]
			var zone := field.get_noise_3dv(point) + field.get_noise_3dv(point * 2.7) * 0.24
			var mask := smoothstep(-0.12, 0.28, zone) * richness * 0.95
			if mineral == "copper":
				mask = smoothstep(0.07, 0.34, zone) * (0.12 + richness * 0.16)
			var original: Color = part.colors[i]
			part.colors[i] = original * Color.WHITE.lerp(tints[mineral], mask)

static func _nodule(part: Dictionary, origin: Vector3, axis: Vector3, width: float, height: float, quality: int, phase: float) -> void:
	var u := axis.cross(Vector3.FORWARD).normalized()
	if u.length_squared()<0.01:
		u=axis.cross(Vector3.RIGHT).normalized()
	var v := axis.cross(u)
	var sides: int = [6,8,10][quality]
	var rows: int = [3,4,6][quality]
	var rings: Array = []
	for row in range(rows+1):
		var t := float(row)/rows
		var profile := 0.025+pow(maxf(0,sin(PI*t)),0.58)
		var ring: Array[Vector3] = []
		for side in range(sides):
			var angle := TAU*side/sides
			var lobes := 1.0+0.15*sin(angle*3+phase)+0.07*cos(angle*5-phase+t*2)
			var point := origin+axis*height*t+u*width*0.13*sin(t*PI+phase)*sin(t*PI)
			point += (u*cos(angle)+v*sin(angle))*width*profile*lobes
			ring.append(point)
		rings.append(ring)
	for row in range(rows):
		for side in range(sides):
			var next := (side+1)%sides
			var center: Vector3 = (rings[row][side]+rings[row+1][next])*0.5-origin-axis*height*0.5
			G.projected_quad(part,rings[row][side],rings[row][next],rings[row+1][next],rings[row+1][side],center)
	for side in range(sides):
		var next := (side+1)%sides
		G.metric_triangle(part,origin,rings[0][side],rings[0][next],-axis)
		G.metric_triangle(part,origin+axis*height,rings[-1][side],rings[-1][next],axis)

static func _samples(parts: Array) -> Array:
	var samples: Array = []
	for part in parts:
		for i in range(0, part.indices.size(), 3):
			var a: Vector3 = part.vertices[part.indices[i]]
			var b: Vector3 = part.vertices[part.indices[i + 1]]
			var c: Vector3 = part.vertices[part.indices[i + 2]]
			var normal: Vector3 = part.normals[part.indices[i]]
			if normal.y < -0.25:
				continue
			samples.append({"point": (a + b + c) / 3.0, "normal": normal, "triangle": [a,b,c]})
	return samples

static func _cube(part: Dictionary, origin: Vector3, normal: Vector3, width: float, twist: float) -> void:
	var u := normal.cross(Vector3.FORWARD).normalized()
	if u.length_squared() < 0.01:
		u = normal.cross(Vector3.RIGHT).normalized()
	u = u.rotated(normal, twist)
	var v := normal.cross(u)
	var corners: Array[Vector3] = []
	for y in [-0.15, 1.6]:
		for xz in [Vector2(-1,-1), Vector2(1,-1), Vector2(1,1), Vector2(-1,1)]:
			corners.append(origin + (u * xz.x + v * xz.y + normal * y) * width)
	for i in range(4):
		var next := (i + 1) % 4
		G.projected_quad(part, corners[i],corners[next],corners[next + 4],corners[i + 4], (corners[i] + corners[next]) * 0.5 - origin)
	G.projected_quad(part,corners[4],corners[5],corners[6],corners[7],normal)
	G.projected_quad(part,corners[0],corners[1],corners[2],corners[3],-normal)

static func infer_resource(text: String) -> String:
	for key in ["natural bitumen", "oil-bearing", "aluminum", "bauxite", "iron", "copper", "titanium", "gold", "silver", "tin", "lead", "zinc", "nickel", "tungsten", "uranium", "coal", "graphite", "sulfur", "quartz", "flint", "chert", "limestone", "gypsum", "salt", "halite", "clay", "obsidian", "pumice", "basalt", "granite", "marble"]:
		if text.contains(key):
			return _canonical(key)
	return "iron"

static func _canonical(value: String) -> String:
	if value.contains("bauxite") or value.contains("aluminum"):
		return "bauxite"
	if value.contains("bitumen"):
		return "bitumen"
	if value.contains("oil"):
		return "oil"
	if value.contains("halite"):
		return "salt"
	if value.contains("chert"):
		return "flint"
	if value.contains("clay"):
		return "clay"
	return value

static func _shape(text: String) -> String:
	if text == "ore_rock" or text.contains("ore-bearing rock"):
		return "ore_rock"
	for entry in [["geode", "geode"], ["crystal", "crystal_bearing"], ["vein", "vein"], ["nodule", "nodule"], ["crust", "crust"], ["placer", "placer"], ["gravel", "gravel"], ["loose", "loose_fragment"], ["fragment", "loose_fragment"], ["outcrop", "outcrop"], ["cluster", "ore_cluster"]]:
		if text.contains(entry[0]):
			return entry[1]
	return "ore_boulder"

static func _secondary(mineral: String) -> Array:
	return {"iron": ["hematite", "goethite"], "copper": ["malachite", "azurite"], "gold": ["quartz"], "uranium": ["secondary uranium mineral coating"], "titanium": ["ilmenite", "rutile"], "coal": ["shale"]}.get(mineral, [])

static func mineral_palette(mineral: String) -> Array:
	# Primary color, alteration color, roughness, metallic response.
	var palette: Dictionary = {
		"iron": [Color("59514a"), Color("986345"), 0.72, 0.18],
		"copper": [Color("9b6c43"), Color("4b6250"), 0.59, 0.58],
		"titanium": [Color("45464b"), Color("83745e"), 0.66, 0.28],
		"gold": [Color("c9a84d"), Color("8e7037"), 0.24, 0.86],
		"silver": [Color("b6bec2"), Color("646b77"), 0.22, 0.84],
		"tin": [Color("4b3e31"), Color("8e7251"), 0.46, 0.28],
		"bauxite": [Color("a35235"), Color("d18b59"), 0.88, 0.08],
		"lead": [Color("60646e"), Color("969595"), 0.33, 0.7],
		"zinc": [Color("806a55"), Color("baaa82"), 0.36, 0.45],
		"nickel": [Color("7d8760"), Color("6c9b74"), 0.54, 0.3],
		"tungsten": [Color("57505d"), Color("b6a68b"), 0.38, 0.55],
		"uranium": [Color("414a37"), Color("b5bc56"), 0.77, 0.15],
		"coal": [Color("232327"), Color("4c4443"), 0.51, 0.12],
		"graphite": [Color("373842"), Color("64646c"), 0.28, 0.48],
		"bitumen": [Color("28201d"), Color("534033"), 0.12, 0.0],
		"oil": [Color("332c26"), Color("756448"), 0.18, 0.0],
		"sulfur": [Color("b9ac48"), Color("8f853d"), 0.6, 0.0],
		"quartz": [Color("c9d0cc"), Color("a09b90"), 0.2, 0.0],
		"flint": [Color("4e565d"), Color("a9a58e"), 0.42, 0.0],
		"limestone": [Color("b8b49e"), Color("d9d1b4"), 0.84, 0.0],
		"gypsum": [Color("d2c3ad"), Color("c3b18f"), 0.37, 0.0],
		"salt": [Color("dbe0d6"), Color("b7baa5"), 0.23, 0.0],
		"clay": [Color("b08061"), Color("d0aa81"), 0.95, 0.0],
		"obsidian": [Color("242936"), Color("535264"), 0.12, 0.07],
		"pumice": [Color("b8b2a4"), Color("8b867b"), 0.96, 0.0],
		"basalt": [Color("383d46"), Color("626573"), 0.86, 0.0],
		"granite": [Color("8a8788"), Color("b2a5a3"), 0.85, 0.0],
		"marble": [Color("d3ccc1"), Color("7d8288"), 0.38, 0.0]}
	return palette.get(mineral, palette.iron)
