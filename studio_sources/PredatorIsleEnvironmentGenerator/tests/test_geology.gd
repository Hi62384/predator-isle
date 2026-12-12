extends SceneTree
## Run: godot --headless --path . --script tests/test_geology.gd
const Rock = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Ore = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const Crystal = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CrystalGenerator.gd")
const Cave = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CaveFormationGenerator.gd")
var failures: Array[String] = []
var records: Array = []
var lod_records: Array = []

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	var cases: Array = []
	for rock in ["granite", "basalt", "sandstone", "limestone", "slate", "shale", "marble", "obsidian", "pumice", "scoria"]:
		cases.append([Rock, rock + " rock", {"rock_type":rock}])
	for shape in ["rounded", "slab", "fractured", "rubble", "outcrop", "column"]:
		cases.append([Rock, shape, {"shape":shape}])
	for mineral in ["iron","copper","titanium","gold","silver","tin","bauxite","lead","zinc","nickel","tungsten","uranium","coal","graphite","bitumen","oil","sulfur","quartz","flint","limestone","gypsum","salt","clay","obsidian","pumice","basalt","granite","marble"]:
		cases.append([Ore, mineral + " ore", {"resource_type":mineral}])
	for shape in ["ore_rock", "loose_fragment", "vein", "nodule", "crust", "outcrop", "placer", "gravel", "crystal_bearing", "geode"]:
		cases.append([Ore, "copper " + shape, {"resource_type":"copper", "node_shape":shape}])
	for habit in ["prism", "blade", "needle", "plate", "branching", "flower", "crust", "geode"]:
		cases.append([Crystal, "Crystal " + habit, {"habit":habit}])
	cases.append([Crystal, "Rainbow Prismatic Crystal", {"prismatic":true}])
	cases.append([Crystal, "Small crystal fragments", {}])
	for morphology in ["stalactite","stalagmite","column","flowstone","curtain","straw","helictite","popcorn","nodule","crust"]:
		cases.append([Cave, "Calcite " + morphology, {"morphology":morphology}])
	var began := Time.get_ticks_msec()
	for entry in cases:
		var definition := {"display_name":entry[1], "prop_id":entry[1].to_lower().replace(" ","_"), "generation_parameters":entry[2]}
		var dna := {"seed":4127,"size":1.0,"quality":1,"variation":0.6,"weathering":0.35,"damage":0.0,"params":{}}
		var start := Time.get_ticks_usec()
		var output: Dictionary = entry[0].generate(definition,dna)
		var elapsed := float(Time.get_ticks_usec()-start)/1000.0
		var tris := validate(entry[1],output)
		var digest := fingerprint(output)
		var repeat: Dictionary = entry[0].generate(definition,dna)
		check(digest == fingerprint(repeat),entry[1]+": deterministic seed")
		dna.seed = 6551
		var varied: Dictionary = entry[0].generate(definition,dna)
		check(digest != fingerprint(varied),entry[1]+": different seed changes geometry")
		if entry[0] == Ore:
			check(output.metadata.resource_metadata.resource_type == entry[2].get("resource_type","copper"),entry[1]+": mineral metadata")
			check(output.metadata.resource_metadata.maximum_resources > 0,entry[1]+": harvest amount")
		records.append({"case":entry[1],"triangles":tris,"generation_ms":elapsed,"surfaces":output.parts.size()})
	# Every geometric lane must offer a real lower-detail mesh, not just metadata.
	for entry in [[Rock,"sandstone outcrop",{}],[Ore,"gold vein",{"resource_type":"gold"}],[Ore,"copper gravel high",{"resource_type":"copper","node_shape":"gravel"}],[Ore,"carbon high",{"resource_type":"coal"}],[Crystal,"quartz geode",{"habit":"geode"}],[Cave,"calcite column",{"morphology":"column"}]]:
		var definition := {"display_name":entry[1],"generation_parameters":entry[2]}
		var low: Dictionary = entry[0].generate(definition,{"seed":71,"quality":0})
		var high: Dictionary = entry[0].generate(definition,{"seed":71,"quality":2})
		check(triangle_count(low) < triangle_count(high), entry[1]+": low LOD triangle reduction")
		var high_count := validate(entry[1]+" high",high)
		lod_records.append({"case":entry[1],"low_triangles":triangle_count(low),"high_triangles":high_count})
	# Family controls must influence the output, including catalog-only presets.
	for control in [[Rock,"Sandstone",{"rock_type":"sandstone"},"angularity",0.0,1.0],
		[Rock,"Sandstone",{"rock_type":"sandstone"},"strata",0.0,1.0],
		[Rock,"Granite",{},"fracture",0.0,1.0],
		[Rock,"Pebbles",{},"scale_hint",0.2,3.5],
		[Crystal,"Quartz",{},"height",0.5,4.0],
		[Crystal,"Quartz",{},"cluster_density",3,12],
		[Crystal,"Quartz",{},"facets",4,8],
		[Cave,"Stalagmite",{},"height",0.8,4.0],
		[Ore,"Copper",{"resource_type":"copper"},"richness",0.2,0.9]]:
		var definition := {"display_name":control[1],"generation_parameters":control[2]}
		var parameters: Dictionary = {control[3]:control[4]}
		var first: Dictionary = control[0].generate(definition,{"seed":19,"quality":1,"params":parameters})
		parameters[control[3]] = control[5]
		var second: Dictionary = control[0].generate(definition,{"seed":19,"quality":1,"params":parameters})
		check(fingerprint(first)!=fingerprint(second),str(control[1])+": functional parameter "+str(control[3]))
	var report := {"cases":records.size(),"failed":failures.size(),"failures":failures,"elapsed_ms":Time.get_ticks_msec()-began,"records":records,"lod_records":lod_records}
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports")
	var file := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_tests.json",FileAccess.WRITE)
	if file:
		file.store_string(JSON.stringify(report,"\t"))
	print("GEOLOGY TESTS: ",records.size()," cases; ",failures.size()," failures; ",report.elapsed_ms," ms")
	for failure in failures:
		push_error(failure)
	quit(0 if failures.is_empty() else 1)

func validate(label: String, output: Dictionary) -> int:
	check(output.has("parts") and not output.parts.is_empty(),label+": nonempty geometry")
	var triangles := 0
	for part in output.get("parts",[]):
		var vertices: PackedVector3Array = part.vertices
		var normals: PackedVector3Array = part.normals
		var uvs: PackedVector2Array = part.uvs
		var indices: PackedInt32Array = part.indices
		check(vertices.size()==normals.size(),label+": normal count")
		check(vertices.size()==uvs.size(),label+": UV count")
		check(indices.size()%3==0,label+": triangle index count")
		check(not part.get("material",{}).is_empty(),label+": semantic material")
		for i in range(vertices.size()):
			check(vertices[i].is_finite(),label+": finite vertex")
			check(normals[i].is_finite() and absf(normals[i].length()-1.0)<0.001,label+": unit normal")
			check(uvs[i].is_finite(),label+": finite UV")
		for index in indices:
			check(index>=0 and index<vertices.size(),label+": index range")
		for i in range(0,indices.size(),3):
			var a := indices[i]
			var b := indices[i+1]
			var c := indices[i+2]
			var geometric := (vertices[c]-vertices[a]).cross(vertices[b]-vertices[a])
			# A world-area cutoff previously encouraged dropping valid clipped
			# mineral slivers, creating holes. Reject true zero-area geometry;
			# independent whole-solid edge/volume tests validate the tiny facets.
			check(geometric.length_squared()>1.0e-26,label+": nondegenerate triangle")
			check(geometric.dot(normals[a]+normals[b]+normals[c])>=-0.000001,label+": outward normal / clockwise winding")
		triangles += indices.size()/3
	check(triangles<150000,label+": bounded geometry")
	return triangles

func triangle_count(output: Dictionary) -> int:
	var count := 0
	for part in output.parts:
		count += part.indices.size()/3
	return count

func fingerprint(output: Dictionary) -> String:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	for part in output.parts:
		context.update(var_to_bytes(part.vertices))
		context.update(var_to_bytes(part.indices))
		context.update(var_to_bytes(part.normals))
	return context.finish().hex_encode()

func check(condition: bool, detail: String) -> void:
	if not condition and not failures.has(detail):
		failures.append(detail)
