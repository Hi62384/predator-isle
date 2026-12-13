extends SceneTree
## Actual Main DNA fixtures, fresh CPU buffers and exact untouched LOD comparison.
## --capture-baseline must run before production edits; it never accepts budgets.
const Rock = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Ore = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const Cave = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CaveFormationGenerator.gd")
const Budgets = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PerformanceBudgets.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const ROOT = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_low_lod_096"
const CHANGED = ["rock_gravel_clusters", "rock_pebble_clusters", "ore_titanium__placer", "ore_titanium__gravel", "ore_gold__placer", "ore_gold__gravel", "cave_cave_popcorn_deposits"]
var records: Array = []
var failures: Array = []
func _initialize() -> void: call_deferred("run")
func run() -> void:
	var baseline := "--capture-baseline" in OS.get_cmdline_user_args()
	var stage := "baseline" if baseline else "final"
	var folder := ROOT.path_join(stage)
	DirAccess.make_dir_recursive_absolute(folder)
	DirAccess.make_dir_recursive_absolute(ROOT.path_join("baseline_buffers"))
	var manifest: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_repair_096/all_grouped_q0/manifest.json"))
	var catalog: Dictionary = {}
	for definition in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")): catalog[definition.prop_id] = definition
	var generator := Generator.new()
	for fixture in manifest.records:
		if fixture.family not in ["rock", "ore", "cave"]: continue
		var definition: Dictionary = catalog[fixture.prop_id]
		var counts: Array = []
		for seed_value in [731, 0, 785122]:
			counts.clear()
			for quality in range(3):
				var dna: Dictionary = fixture.dna.duplicate(true)
				dna.seed = seed_value
				dna.quality = quality
				var label := "%s_s%d_q%d" % [fixture.prop_id, seed_value, quality]
				var started := Time.get_ticks_usec()
				var payload: Dictionary = {"rock":Rock, "ore":Ore, "cave":Cave}[fixture.family].generate(definition, dna)
				var generation_ms := (Time.get_ticks_usec() - started) / 1000.0
				var triangles := 0
				var min_y := INF
				for part in payload.parts:
					triangles += part.indices.size() / 3
					for i in part.vertices.size():
						min_y = minf(min_y, part.vertices[i].y)
						if not part.vertices[i].is_finite() or not part.normals[i].is_finite() or not part.uvs[i].is_finite(): fail(label + ": nonfinite attribute")
				var budget: Dictionary = Budgets.assess(definition, dna, triangles, payload.parts.size())
				var data := var_to_bytes(payload.parts)
				var buffer_path := ROOT.path_join("baseline_buffers").path_join(label + ".bin")
				var identical := false
				if baseline:
					var file := FileAccess.open(buffer_path, FileAccess.WRITE)
					file.store_buffer(data); file.close()
				else:
					identical = FileAccess.file_exists(buffer_path) and FileAccess.get_file_as_bytes(buffer_path) == data
					if quality > 0 and not identical: fail(label + ": Medium/High buffer changed")
					if quality == 0 and budget.triangles_over_target: fail(label + ": Low exceeds " + str(budget.triangle_target))
				counts.append(triangles)
				var record := {"prop_id":fixture.prop_id, "seed":seed_value, "quality":quality, "triangles":triangles, "triangle_target":budget.triangle_target, "generation_ms":generation_ms, "parts_sha256":digest(data), "exact_baseline_match":identical, "min_y":min_y, "dna":dna}
				if fixture.prop_id in CHANGED:
					var built: Dictionary = generator.build_result(definition, dna, payload)
					if built.has("error"):
						fail(label + ": " + str(built.error))
					else:
						var path := folder.path_join(label + ".glb")
						record.path = path
						record.export = Exporter.export_prop(built.node, path)
						if record.export.has("error"): fail(label + ": export failed")
						built.node.free()
					records.append(record)
				else: records.append(record)
				print("GEOLOGY_LOW_LOD ", stage, " ", label, " ", triangles)
			if not baseline and not (counts[0] < counts[1] and counts[1] < counts[2]): fail(str(fixture.prop_id) + ": nonmonotonic " + str(counts))
	var hashes: Dictionary = {}
	for path in ["scripts/generators/RockGenerator.gd", "scripts/generators/OreNodeGenerator.gd", "scripts/generators/CaveFormationGenerator.gd", "scripts/geometry/MineralSurface.gd", "scripts/geometry/GeometryBuilder.gd", "scripts/performance/PerformanceBudgets.gd"]: hashes[path] = FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/" + path)
	FileAccess.open(ROOT.path_join(stage + ".json"), FileAccess.WRITE).store_string(JSON.stringify({"source_sha256":hashes, "records":records, "failures":failures, "failed":failures.size(), "scope":"Main UI q0 DNA reused for fresh generator cases at three seeds/all LODs; byte-exact Medium/High preservation; selected GLB exports need independent topology audit"}, "\t"))
	print("GEOLOGY_LOW_LOD ", stage, " ", records.size(), " cases; ", failures.size(), " failures")
	quit(0 if failures.is_empty() else 1)
func fail(message: String) -> void:
	if not failures.has(message): failures.append(message)

func digest(data: PackedByteArray) -> String:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	context.update(data)
	return context.finish().hex_encode()
