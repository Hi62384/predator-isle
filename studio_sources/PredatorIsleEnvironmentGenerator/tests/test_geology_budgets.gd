extends SceneTree
## Fresh pure-CPU generation only; no cache, per-triangle QA or GPU work included
## in generation_ms. Use audit_prop_pipeline.gd for staged end-to-end timings.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")
const Rock = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Ore = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const Crystal = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CrystalGenerator.gd")
const Cave = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CaveFormationGenerator.gd")
var failures: Array[String] = []
var records: Array = []
var catalog: Dictionary = {}
func _initialize() -> void:
	call_deferred("run")
func run() -> void:
	for definition in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):
		catalog[definition.prop_id] = definition
	var cases: Array = [
		[Rock,"rock_gravel_clusters",{}], [Rock,"rock_pumice_pieces",{}],
		[Ore,"ore_copper",{}], [Ore,"ore_copper__ore_cluster",{}],
		[Ore,"ore_titanium__placer",{}], [Ore,"ore_titanium__gravel",{}],
		[Ore,"ore_gold__gravel",{}], [Ore,"ore_mineral_bearing_gravel_collections",{}],
		[Crystal,"crystal_branching_crystals",{}], [Crystal,"crystal_crystal_rubble",{}],
		[Crystal,"crystal_salt_crystals",{}], [Crystal,"crystal_geodes",{}],
		[Cave,"cave_cave_popcorn_deposits",{}], [Cave,"cave_soda_straws",{}],
		[Rock,"rock_pumice_pieces",{"count":64,"scale_hint":8.0}],
		[Ore,"ore_titanium__placer",{"richness":1.0,"mineral_cluster_count":9}],
		[Crystal,"crystal_branching_crystals",{"cluster_density":64,"facets":10}],
		[Cave,"cave_cave_popcorn_deposits",{"count":64,"height":100.0}]]
	for entry in cases:
		check(catalog.has(entry[1]),"registered budget fixture: "+entry[1])
		if not catalog.has(entry[1]): continue
		var extreme: bool = not entry[2].is_empty()
		for seed_value in [24681,785122,963173]:
			var previous := -1
			for quality in range(3):
				var dna := {"seed":seed_value,"quality":quality,"size":1.0,"variation":0.6,"detail":0.85,"weathering":0.18,"damage":0.0,"params":entry[2]}
				var start := Time.get_ticks_usec()
				var output: Dictionary = entry[0].generate(catalog[entry[1]],dna)
				var elapsed := float(Time.get_ticks_usec()-start)/1000.0
				var label: String = "%s seed %d q%d%s" % [entry[1],seed_value,quality," extreme" if extreme else ""]
				var triangles := validate(label,output)
				var limit: int = [9000,16000,28000][quality] if extreme else [6000,12000,24000][quality]
				check(triangles <= limit,label+": triangle budget <= "+str(limit))
				check(elapsed < 1000.0,label+": fresh CPU generation under one second on test host")
				check(triangles > previous,label+": actual strictly increasing LOD geometry")
				previous = triangles
				if entry[0] == Ore:
					check(output.metadata.anchored_pockets == output.metadata.mineral_pockets,label+": all growth pockets anchored")
					check(output.metadata.mineral_surface == "host_partition_with_granular_relief",label+": integrated mineral surface retained")
				records.append({"prop_id":entry[1],"params":entry[2],"seed":seed_value,"quality":quality,"triangles":triangles,"generation_ms":elapsed})
	# Scale extremes must stay finite and bounded; geometry density is not a
	# function of world size, so tiny/large instances cannot explode the budget.
	for size_value in [0.05,100.0]:
		for entry in [[Rock,"rock_pumice_pieces"],[Ore,"ore_copper"],[Crystal,"crystal_branching_crystals"],[Cave,"cave_cave_popcorn_deposits"]]:
			var output: Dictionary = entry[0].generate(catalog[entry[1]],{"seed":24681,"quality":2,"size":size_value})
			validate("scale "+str(size_value)+" "+entry[1],output)
	# Variation is a functional DNA control, not a label-only parameter.
	var first: Dictionary = Crystal.generate(catalog.crystal_crystal_clusters,{"seed":24681,"quality":1,"variation":0.0})
	var second: Dictionary = Crystal.generate(catalog.crystal_crystal_clusters,{"seed":24681,"quality":1,"variation":1.0})
	check(var_to_bytes(first.parts) != var_to_bytes(second.parts),"crystal variation changes growth")
	# Caching face directions must be exactly equivalent to the original
	# area-weighted per-position crease rule, not a new smoothing profile.
	var crease_mesh: Dictionary = Rock.generate(catalog.rock_pumice_pieces,{"seed":24681,"quality":2})
	for cosine in [0.65,0.78,0.95]:
		var expected: Array = crease_mesh.parts.duplicate(true)
		var actual: Array = crease_mesh.parts.duplicate(true)
		reference_creases(expected,cosine)
		G.smooth_creases(actual,cosine)
		for index in range(actual.size()):
			check(var_to_bytes(expected[index].normals)==var_to_bytes(actual[index].normals),"cached crease normals preserve reference profile "+str(cosine))
	var source_hashes: Dictionary = {}
	for source in ["scripts/generators/RockGenerator.gd","scripts/generators/OreNodeGenerator.gd","scripts/generators/CrystalGenerator.gd","scripts/generators/CaveFormationGenerator.gd","scripts/geometry/GeometryBuilder.gd","scripts/geometry/MineralSurface.gd","definitions/props.json"]:
		source_hashes[source] = FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/"+source)
	var report := {"source_sha256":source_hashes,"scope":"Fresh pure-CPU generators; timings exclude correctness checks and GPU work; not an average-PC claim","records":records,"failures":failures,"failed":failures.size()}
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_budget_tests.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"))
	print("GEOLOGY BUDGETS: ",records.size()," measured cases; ",failures.size()," failures")
	for failure in failures: push_error(failure)
	quit(0 if failures.is_empty() else 1)
func validate(label: String,output: Dictionary) -> int:
	check(not output.get("parts",[]).is_empty(),label+": nonempty")
	var total := 0
	for part in output.get("parts",[]):
		check(part.vertices.size()==part.normals.size() and part.vertices.size()==part.uvs.size() and part.vertices.size()==part.colors.size(),label+": attribute counts")
		check(part.indices.size()%3==0,label+": triangles")
		for i in range(part.vertices.size()):
			check(part.vertices[i].is_finite(),label+": finite vertex")
			check(part.normals[i].is_finite() and absf(part.normals[i].length()-1.0)<0.001,label+": unit finite normal")
			check(part.uvs[i].is_finite(),label+": finite UV")
		for i in range(0,part.indices.size(),3):
			var a: int = part.indices[i]
			var b: int = part.indices[i+1]
			var c: int = part.indices[i+2]
			if a<0 or b<0 or c<0 or maxi(a,maxi(b,c))>=part.vertices.size():
				check(false,label+": valid indices")
				continue
			var face: Vector3 = (part.vertices[c]-part.vertices[a]).cross(part.vertices[b]-part.vertices[a])
			# Clipped minerals and tiny physical props retain valid small faces;
			# deleting by absolute area creates open boundaries. Closure/orientation
			# is independently checked by test_geology_repair_contract.py.
			check(face.length_squared()>1.0e-26,label+": nondegenerate")
			check(face.dot(part.normals[a]+part.normals[b]+part.normals[c])>=-0.000001,label+": outward winding")
		total += part.indices.size()/3
	return total
func check(condition: bool,label: String) -> void:
	if not condition and not failures.has(label): failures.append(label)

func reference_creases(parts: Array,cosine: float) -> void:
	var neighbors: Dictionary = {}
	for part in parts:
		for i in range(0,part.indices.size(),3):
			var a: Vector3 = part.vertices[part.indices[i]]
			var b: Vector3 = part.vertices[part.indices[i+1]]
			var c: Vector3 = part.vertices[part.indices[i+2]]
			var weighted := (c-a).cross(b-a)
			for point in [a,b,c]:
				var key: Vector3 = point.snapped(Vector3.ONE*0.00001)
				if not neighbors.has(key): neighbors[key] = []
				neighbors[key].append(weighted)
	for part in parts:
		for i in range(part.vertices.size()):
			var key: Vector3 = part.vertices[i].snapped(Vector3.ONE*0.00001)
			var normal: Vector3 = part.normals[i]
			var sum := Vector3.ZERO
			for weighted in neighbors.get(key,[]):
				if normal.dot(weighted.normalized()) >= cosine: sum += weighted
			if sum.length_squared()>0.000000000001: part.normals[i] = sum.normalized()
