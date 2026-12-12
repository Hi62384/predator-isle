extends SceneTree
## Headless export of actual Godot meshes/materials for offline render QA.
## Exported GLBs are evidence of the generated asset; Blender renders are NOT
## evidence that the Godot graphical application/display path was exercised.
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
var generator = Generator.new()

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	generator.prepare()
	var examples := [
		["Granite jointed boulder","rock",{"rock_type":"granite"}],
		["Sedimentary sandstone slab","rock",{"rock_type":"sandstone","shape":"slab","strata":0.8}],
		["Basalt column outcrop","rock",{"rock_type":"basalt","shape":"outcrop"}],
		["Copper malachite / azurite node","ore",{"resource_type":"copper","host_rock":"basalt"}],
		["Iron oxide nodule","ore",{"resource_type":"iron","host_rock":"granite","node_shape":"nodule"}],
		["Gold bearing quartz vein","ore",{"resource_type":"gold","host_rock":"granite","node_shape":"vein"}],
		["Coal sedimentary seams","ore",{"resource_type":"coal","host_rock":"shale"}],
		["Sulfur crystalline deposit","ore",{"resource_type":"sulfur","host_rock":"basalt","node_shape":"crust"}],
		["Quartz crystal cluster","crystal",{"habit":"prism","color":"#a8c2cf","cluster_density":11}],
		["Amethyst open geode","crystal",{"habit":"geode","color":"#a48bbb","cluster_density":30}],
		["Rare prismatic growth","crystal",{"prismatic":true,"cluster_density":9}],
		["Halite cubic cleavage","crystal",{"cluster_density":18,"color":"#d4d9ce"}],
		["Fluted calcite stalagmite","cave",{"morphology":"stalagmite","mineral":"calcite"}],
		["Calcite cave curtain","cave",{"morphology":"curtain","mineral":"calcite"}],
		["Hollow soda straw cluster","cave",{"morphology":"straw","mineral":"calcite"}],
		["Twisting helictite growth","cave",{"morphology":"helictite","mineral":"calcite"}]]
	for mineral in ["iron","copper","titanium","gold","silver","tin","bauxite","lead","zinc","nickel","tungsten","uranium","coal","graphite","bitumen","oil","sulfur","quartz","flint","limestone","gypsum","salt","clay","obsidian","pumice","basalt","granite","marble"]:
		examples.append(["Ore habit - "+mineral,"ore",{"resource_type":mineral}])
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_visual_glb")
	var records: Array = []
	var failures: Array = []
	for example in examples:
		var definition := {"display_name":example[0],"prop_id":str(example[0]).to_snake_case(),"generation_method":"procedural","generator_family":example[1],"generation_parameters":example[2],"collision_profile":"box"}
		var dna := {"seed":4127,"quality":1,"size":1.0,"variation":0.7,"weathering":0.22,"damage":0.08,"params":{}}
		var raw: Dictionary = generator.generate(definition,dna)
		var result: Dictionary = generator.build_result(definition,dna,raw)
		if result.has("error"):
			failures.append(str(example[0])+": "+str(result.error))
			continue
		var path := "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_visual_glb/"+str(example[0]).to_snake_case().replace("/", "_")+".glb"
		var exported := Exporter.export_prop(result.node,path)
		records.append({"caption":example[0],"path":path,"triangles":result.triangles,"bytes":exported.get("bytes",0),"family":example[1]})
		if exported.has("error"):
			failures.append(str(example[0])+": "+str(exported.error))
		result.node.free()
		print("GEOLOGY EXPORT: ",path," ",exported)
	var file := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_visual_glb/manifest.json",FileAccess.WRITE)
	file.store_string(JSON.stringify({"records":records,"failures":failures,"renderer_note":"Actual Godot exports; offline Blender CPU visual QA, not Godot GUI screenshots"},"\t"))
	quit(0 if failures.is_empty() else 1)
