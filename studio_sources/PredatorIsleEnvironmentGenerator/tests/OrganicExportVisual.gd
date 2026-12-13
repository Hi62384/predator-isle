extends SceneTree
## Headless export of actual generated Godot meshes for permitted CPU pixel QA.
## Blender rendering of these GLBs is not a screenshot of Godot's UI/viewport.
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var generator: RefCounted = Generator.new()
	generator.prepare()
	var specimens: Array = [
		["Giant termite mounds","insect"], ["Cocoon clusters","insect"],
		["Web tunnels","insect"], ["Egg casings","insect"],
		["Brain-like neural masses","alien"], ["Sponge-like organic tissue","alien"],
		["Large pulsating sacs","alien"], ["Membrane walls","alien"]
	]
	var realism: bool = "--realism" in OS.get_cmdline_user_args()
	var quality: int = 2 if "--high" in OS.get_cmdline_user_args() else 1
	if realism: specimens = [["Giant termite mounds","insect",785122],["Cocoon clusters","insect",785145],["Sponge-like organic tissue","alien",785237],["Membrane walls","alien",785283]]
	var output: String = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/organic_realism_glb" if realism else "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/organic_visual_glb"
	if quality==2: output += "_high"
	DirAccess.make_dir_recursive_absolute(output)
	var records: Array = []
	var failures: Array = []
	for i in range(specimens.size()):
		var name: String = specimens[i][0]
		var definition: Dictionary = {"display_name":name,"prop_id":name.to_lower().replace(" ","_").replace("-","_"),"generator_family":specimens[i][1],"generation_method":"procedural","collision_profile":"none"}
		var dna: Dictionary = DNA.normalize({"seed":specimens[i][2] if specimens[i].size()>2 else 785122+i*23,"quality":quality,"detail":0.7,"weathering":0.14})
		var payload: Dictionary = generator.generate(definition,dna)
		var result: Dictionary = generator.build_result(definition,dna,payload)
		if result.has("error"):
			failures.append({"name":name,"error":result.error})
			continue
		var path: String = output+"/"+str(i+1).pad_zeros(2)+"_"+definition.prop_id+".glb"
		var exported: Dictionary = Exporter.export_prop(result.node,path)
		if exported.has("error"): failures.append({"name":name,"error":exported.error})
		else: records.append({"name":name,"path":path,"triangles":result.triangles,"surfaces":result.surfaces,"bytes":exported.bytes,"seed":dna.seed,"quality":quality,"quality_label":"HIGH" if quality==2 else "MEDIUM","generator_ms":result.generation_ms})
		result.node.free()
	var report: Dictionary = {"suite":"organic_export_visual","passed":failures.is_empty(),"failures":failures,"files":records,"evidence":"Godot-generated and GLB-exported real meshes; PNG rendering is separate CPU Blender stage, not Godot UI screenshot"}
	var file: FileAccess = FileAccess.open(output+"/export_manifest.json",FileAccess.WRITE)
	if file: file.store_string(JSON.stringify(report,"\t"))
	print(JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)
