extends SceneTree
const Ore = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
var failures: Array = []
func _initialize() -> void:
	call_deferred("run")
func run() -> void:
	var cases:=0
	for mineral in ["quartz","sulfur","copper","gold"]:
		for quality in range(3):
			for seed_value in [71,4127,24681]:
				var output: Dictionary=Ore.generate({"generation_parameters":{"resource_type":mineral}},{"seed":seed_value,"quality":quality})
				if output.metadata.anchored_pockets!=output.metadata.mineral_pockets:
					failures.append([mineral,quality,seed_value])
				cases+=1
	print("MINERAL GROWTH ANCHORS: ",cases," cases; ",failures.size()," failures")
	for failure in failures:
		push_error(str(failure))
	quit(0 if failures.is_empty() else 1)
