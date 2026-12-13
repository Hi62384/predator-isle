extends SceneTree
## Real production material/viewer screenshots. Requires a display (Xvfb works).
## Run: godot --path . --script tests/GeologyVisual.gd --rendering-method gl_compatibility
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Viewer = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/ui/PropViewer.gd")
var generator = Generator.new()
var viewer
var title: Label

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	root.size = Vector2i(1000,800)
	generator.prepare()
	var canvas := Control.new()
	canvas.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.add_child(canvas)
	viewer = Viewer.new()
	viewer.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	canvas.add_child(viewer)
	title = Label.new()
	title.position = Vector2(28,22)
	title.add_theme_font_size_override("font_size",24)
	title.add_theme_color_override("font_color",Color("e3e8ed"))
	canvas.add_child(title)
	await process_frame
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
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_visual")
	for example in examples:
		var definition := {"display_name":example[0],"prop_id":str(example[0]).to_snake_case(),"generation_method":"procedural","generator_family":example[1],"generation_parameters":example[2],"collision_profile":"box"}
		var dna := {"seed":4127,"quality":2,"size":1.0,"variation":0.7,"weathering":0.22,"damage":0.08,"params":{}}
		var raw: Dictionary = generator.generate(definition,dna)
		var result: Dictionary = generator.build_result(definition,dna,raw)
		if result.has("error"):
			push_error(str(example[0])+": "+str(result.error))
			quit(1)
			return
		viewer.set_prop(result.node,result.bounds)
		title.text = str(example[0])+"  ·  "+str(result.triangles)+" triangles"
		for frame in range(8):
			await process_frame
		await RenderingServer.frame_post_draw
		var path := "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_visual/"+str(example[0]).to_snake_case().replace("/", "_")+".png"
		var error := root.get_texture().get_image().save_png(path)
		print("GEOLOGY VISUAL: ",path," ",error)
	viewer.clear_prop()
	await process_frame
	quit()
