extends SceneTree
const Rock=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize() -> void:
	var definition: Dictionary={}
	for entry in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):
		if entry.prop_id=="rock_pumice_pieces": definition=entry
	var dna: Dictionary={"seed":785122,"quality":2,"size":1.0,"variation":0.6,"detail":0.85,"weathering":0.18,"damage":0.0,"params":{}}
	var output: Dictionary=Rock.generate(definition,dna)
	var bad:=0
	var smallest:=INF
	for part in output.parts:
		for offset in range(0,part.indices.size(),3):
			var a: Vector3=part.vertices[part.indices[offset]]
			var b: Vector3=part.vertices[part.indices[offset+1]]
			var c: Vector3=part.vertices[part.indices[offset+2]]
			var area_squared: float=(c-a).cross(b-a).length_squared()
			smallest=minf(smallest,area_squared)
			if area_squared<=1e-26:
				bad+=1
				print("BAD_AREA ",area_squared," points ",a," ",b," ",c)
	var generator:=Generator.new()
	var built: Dictionary=generator.build_result(definition,dna,output)
	Exporter.export_prop(built.node,"res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_repair096/pumice_stress.glb")
	built.node.free()
	print("PUMICE smallest_squared_twice_area=",smallest," invalid=",bad)
	quit(0 if bad==0 else 1)
