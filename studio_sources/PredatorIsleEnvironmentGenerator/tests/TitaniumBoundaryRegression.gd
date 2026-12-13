extends SceneTree
const Ore = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize() -> void: call_deferred("run")
func run() -> void:
	var definition: Dictionary = {}
	for row in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):
		if row.prop_id=="ore_titanium": definition=row
	var dna := {"seed":785122,"size":1.0,"quality":1,"variation":0.55,"detail":0.65,"weathering":0.15,"material_variation":0.25,"params":{}}
	var out := Ore.generate(definition,dna)
	var colors: Dictionary = {}
	var skin_material: Dictionary = {}
	var failures: Array = []
	var shared_positions := 0
	for part in out.parts:
		if str(part.name).begins_with("Primary mineral"): continue
		if skin_material.is_empty(): skin_material=part.material
		elif skin_material!=part.material: failures.append("Different material at skin boundary")
		for i in range(part.vertices.size()):
			var position: Vector3 = part.vertices[i].snapped(Vector3.ONE*0.000001)
			var color: Color = part.colors[i]
			if colors.has(position):
				shared_positions+=1
				var previous: Color=colors[position]
				if absf(previous.r-color.r)+absf(previous.g-color.g)+absf(previous.b-color.b)>0.0001: failures.append("Color discontinuity at common boundary")
			else: colors[position]=color
	var generator:=Generator.new()
	var result:=generator.build_result(definition,dna,out)
	if result.triangles!=3616: failures.append("Unexpected geometry count change")
	var exported:=Exporter.export_prop(result.node,"res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_native_followthrough/titanium_continuous.glb")
	result.node.free()
	var report:={"seed":785122,"quality":1,"triangles":result.triangles,"parts":out.parts.size(),"shared_positions_checked":shared_positions,"failures":failures,"export":exported,"source_sha256":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")}
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_native_followthrough/titanium_boundary.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"))
	print("TITANIUM BOUNDARY ",shared_positions," shared positions, ",failures.size()," failures")
	for failure in failures:push_error(failure)
	quit(0 if failures.is_empty() else 1)
