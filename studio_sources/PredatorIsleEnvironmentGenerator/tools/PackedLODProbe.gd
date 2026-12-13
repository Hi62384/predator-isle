extends SceneTree
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const IDS = ["ore_iron__loose_fragment", "ore_copper__loose_fragment", "ore_titanium__loose_fragment", "ore_nickel__loose_fragment", "ore_uranium__loose_fragment", "ore_loose_collectible_fragments"]
func _initialize() -> void: call_deferred("run")
func run() -> void:
	var registry = Registry.new(); assert(registry.load_catalog())
	var rows = []
	for id in IDS:
		for seed in [24681, 785122, 963173]:
			var previous = -1
			for quality in 3:
				var generator = Generator.new(); generator.prepare(); assert(generator.errors.is_empty())
				var definition = registry.get_definition(id); assert(not definition.is_empty())
				var dna = DNA.normalize({"seed": seed, "quality": quality})
				var started = Time.get_ticks_usec()
				var payload = generator.generate(definition, dna)
				var result = generator.build_result(definition, dna, payload)
				assert(not result.has("error"))
				var elapsed = float(Time.get_ticks_usec() - started) / 1000.0
				assert(result.triangles >= previous); previous = result.triangles
				var hash = HashingContext.new(); hash.start(HashingContext.HASH_SHA256)
				for node in Generator._mesh_nodes(result.node):
					for surface in node.mesh.get_surface_count(): hash.update(var_to_bytes(node.mesh.surface_get_arrays(surface)))
				rows.append({"prop_id": id, "seed": seed, "quality": quality, "triangles": result.triangles, "geometry_sha256": hash.finish().hex_encode(), "fresh_geometry_and_build_ms": elapsed})
				result.node.free()
	var args = OS.get_cmdline_user_args(); assert(args.size() == 1)
	var file = FileAccess.open(args[0], FileAccess.WRITE); assert(file != null)
	file.store_string(JSON.stringify({"passed": true, "generator_version": DNA.GENERATOR_VERSION, "rows": rows, "scope": "54 fresh builds and exact mesh-array SHA/LOD comparison. No cache, GPU or export timing."}, "\t")); file.close()
	print("PACKED_LOD_PROBE_PASSED ", rows.size())
	quit()
