extends SceneTree
const Registry=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const Instances=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PropInstancing.gd")
func _initialize() -> void: call_deferred("run")
func run() -> void:
	var registry: RefCounted=Registry.new();registry.load_catalog()
	var generator: RefCounted=Generator.new();generator.prepare()
	var output: Node3D=Node3D.new();output.name="DensePooledPatch_277Props_LowLOD"
	var rng: RandomNumberGenerator=RandomNumberGenerator.new();rng.seed=785122
	var total_triangles: int=0
	var instance_count: int=0
	for spec: Dictionary in [{"id":"plant_meadow_grass","count":225,"width":15,"step":.7,"scale":1.0},{"id":"rock_small_stones","count":40,"width":8,"step":1.3,"scale":.35},{"id":"plant_small_generic_bush","count":12,"width":4,"step":2.5,"scale":.8}]:
		var definition: Dictionary=registry.get_definition(spec.id)
		var meshes: Array=[]
		for variant: int in range(4):
			var dna: Dictionary={"seed":785122+variant*137,"quality":0,"detail":.6,"weathering":.2,"variation":.65}
			var payload: Dictionary=generator.generate(definition,dna)
			if payload.has("error"):push_error(str(payload.error));quit(1);return
			var result: Dictionary=generator.build_result(definition,dna,payload)
			if result.has("error"):push_error(str(result.error));quit(1);return
			meshes.append(Exporter._merge_meshes(result.node));result.node.free()
		for index: int in range(int(spec.count)):
			var node: MeshInstance3D=MeshInstance3D.new();node.name="%s_%d" % [spec.id,index];node.mesh=meshes[index%4]
			var x: float=float(index%int(spec.width))*float(spec.step)+rng.randf_range(.1,.4)
			var z: float=float(index/int(spec.width))*float(spec.step)+rng.randf_range(.1,.4)
			if spec.id=="plant_small_generic_bush":z+=2.5
			node.transform=Transform3D(Basis(Vector3.UP,rng.randf()*TAU).scaled(Vector3.ONE*float(spec.scale)),Vector3(x,0,z))
			output.add_child(node);instance_count+=1;total_triangles+=Instances.mesh_triangle_count(node.mesh)
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/dense_scene_visual_glb")
	var exported: Dictionary=Exporter.export_prop(output,"res://studio_sources/PredatorIsleEnvironmentGenerator/reports/dense_scene_visual_glb/dense_pooled_patch.glb")
	exported["instance_count"]=instance_count;exported["triangles"]=total_triangles;exported["scope"]="277-prop visual subset using the dense benchmark's real low-LOD cached profiles. Not all12500 instances; not a GPU benchmark."
	var file: FileAccess=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/dense_scene_visual_subset.json",FileAccess.WRITE)
	if file:file.store_string(JSON.stringify(exported,"\t",true,true))
	print(JSON.stringify(exported));output.free();quit(0 if exported.get("ok",false) else 1)
