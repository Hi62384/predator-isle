extends SceneTree
## Run from source and from the packed project. Validates real Texture2D images,
## not only metadata. Direct-load tests prove imports; cached-load tests prove
## the runtime fallback also protects newly authored/PCK textures.
const Materials = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/MaterialLibrary.gd")
var checks: Array = []
func _initialize() -> void: call_deferred("run")
func verify(texture: Texture2D, label: String) -> void:
	var ok := texture != null
	if ok:
		var pixels := texture.get_image()
		ok = pixels != null and pixels.has_mipmaps()
	checks.append({"name":label,"passed":ok})
func inspect_scene(node: Node, label: String) -> void:
	if node is MeshInstance3D and node.mesh:
		for i in node.mesh.get_surface_count():
			var material: Material = node.get_active_material(i)
			if material is StandardMaterial3D:
				for texture in [material.albedo_texture,material.normal_texture,material.roughness_texture]:
					if texture: verify(texture,label+" "+str(material.resource_name)+" embedded/reloaded mipmaps")
	for child in node.get_children(): inspect_scene(child,label)
func run() -> void:
	var library = Materials.new()
	for surface in Materials.SURFACES:
		var material: StandardMaterial3D = library.get_material({"pattern":surface})
		verify(material.albedo_texture,surface+" cached albedo mipmaps")
		verify(material.normal_texture,surface+" cached linear normal mipmaps")
		verify(material.roughness_texture,surface+" cached linear roughness mipmaps")
		checks.append({"name":surface+" anisotropic trilinear sampler","passed":material.texture_filter==BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC})
		for kind in ["albedo","normal","roughness"]:
			verify(load("res://studio_sources/PredatorIsleEnvironmentGenerator/assets/material_surfaces/"+surface+"_"+kind+".png"),surface+" imported "+kind+" mipmaps")
	var files := ["fern_pinna.png","needle_spray.png","pine_spray.png"]
	for prefix in ["oak_leaf","maple_leaf","oak_bark","oak_spray","tree_moss"]:
		for kind in ["albedo","normal","roughness"]: files.append(prefix+"_"+kind+".png")
	for filename in files:
		var path: String = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/"+str(filename)
		verify(load(path) if ResourceLoader.exists(path) else null,filename+" imported mipmaps")
		verify(library._load_texture(path),filename+" cached mipmaps")
	for prefix in ["banana","cactus"]:
		for kind in ["albedo","normal","roughness"]:
			var path: String = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/plant_surfaces/"+str(prefix)+"_"+str(kind)+".png"
			verify(load(path) if ResourceLoader.exists(path) else null,prefix+" imported "+kind+" mipmaps")
			verify(library._load_texture(path),prefix+" cached "+kind+" mipmaps")
	var pixels := Image.create_empty(16,16,false,Image.FORMAT_RGBA8)
	pixels.fill(Color(.4,.6,.3,1))
	verify(library._with_mipmaps(ImageTexture.create_from_image(pixels)),"runtime fallback fills missing mip chain")
	var glb_path := "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_rebuild/material_swatches/tree_material_swatches.glb"
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--fixture="): glb_path=argument.trim_prefix("--fixture=")
	if FileAccess.file_exists(glb_path):
		var document := GLTFDocument.new()
		var state := GLTFState.new()
		var error := document.append_from_file(glb_path,state)
		checks.append({"name":"actual GLB runtime reload succeeds","passed":error==OK})
		if error == OK:
			var scene := document.generate_scene(state)
			var repaired: String = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/RuntimeTextureMips.gd").repair(scene)
			checks.append({"name":"bounded runtime GLB mip repair succeeds","passed":repaired.is_empty(),"detail":repaired})
			inspect_scene(scene,"GLB runtime loader after production repair")
			scene.free()
		var registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd").new()
		var imported: Dictionary = registry.instantiate_path(glb_path)
		checks.append({"name":"production asset registry GLB load succeeds","passed":not imported.has("error")})
		if imported.has("node"):
			inspect_scene(imported.node,"production imported GLB")
			imported.node.free()
	var native_path := glb_path.get_basename()+".tscn"
	if ResourceLoader.exists(native_path):
		var scene = load(native_path).instantiate()
		inspect_scene(scene,"portable Godot scene")
		scene.free()
	test_shared_runtime_resources()
	test_static_scene_rejections()
	var failed := 0
	for item in checks:
		if not item.passed: failed += 1; push_error(item.name)
	var report := {"passed":failed==0,"checks":checks,"glb_fixture_exercised":FileAccess.file_exists(glb_path),"portable_fixture_exercised":ResourceLoader.exists(native_path),"scope":"Actual loaded Texture2D mip-chain and sampler checks; does not replace native distant alpha pixel review."}
	var path := "user://tree_texture_mipmap_probe.json" if OS.has_feature("standalone") else "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_rebuild/texture_mipmap_probe.json"
	var file := FileAccess.open(path,FileAccess.WRITE)
	if file: file.store_string(JSON.stringify(report,"\t"))
	print("TREE_TEXTURE_MIPMAP_PROBE ",checks.size()," CHECKS ",failed," FAILURES ",path)
	quit(0 if failed==0 else 1)

func test_shared_runtime_resources() -> void:
	var root := Node3D.new()
	var image := Image.create_empty(16,16,false,Image.FORMAT_RGBA8)
	image.fill(Color(.3,.4,.5,1))
	var original := ImageTexture.create_from_image(image)
	var first := StandardMaterial3D.new()
	var second := StandardMaterial3D.new()
	first.albedo_texture=original
	second.albedo_texture=original
	for material in [first,second,first]:
		var child := MeshInstance3D.new()
		child.mesh=BoxMesh.new()
		child.material_override=material
		root.add_child(child)
	var repaired: String = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/RuntimeTextureMips.gd").repair(root)
	checks.append({"name":"runtime repair retains shared material identity","passed":repaired.is_empty() and root.get_child(0).material_override==first and root.get_child(2).material_override==first})
	checks.append({"name":"runtime repair reuses one mip texture across materials","passed":first.albedo_texture==second.albedo_texture and first.albedo_texture!=original})
	var filtered := first.albedo_texture
	repaired=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/RuntimeTextureMips.gd").repair(root)
	checks.append({"name":"runtime mip repair is idempotent","passed":repaired.is_empty() and first.albedo_texture==filtered})
	# A bounded failure must leave earlier shared resources unchanged.
	first.albedo_texture=original
	var oversized := PlaceholderTexture2D.new()
	oversized.size=Vector2(4097,4097)
	second.albedo_texture=oversized
	repaired=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/RuntimeTextureMips.gd").repair(root)
	checks.append({"name":"oversized runtime texture rejected before decode","passed":not repaired.is_empty()})
	checks.append({"name":"failed repair does not partially mutate shared materials","passed":first.albedo_texture==original and second.albedo_texture==oversized})
	root.free()

func test_static_scene_rejections() -> void:
	var registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd").new()
	var fixtures := {
		"script":'[gd_scene format=3]\n[node name="Unsafe" type="Node3D"]\nscript = ExtResource("1")\n',
		"active_node":'[gd_scene format=3]\n[node name="Unsafe" type="AnimationPlayer"]\n',
		"custom_material":'[gd_scene format=3]\n[sub_resource type="ShaderMaterial" id="x"]\n[node name="Unsafe" type="Node3D"]\n'}
	for label in fixtures:
		var path: String = "user://mipmap_safety_probe_"+str(label)+".tscn"
		var file := FileAccess.open(path,FileAccess.WRITE)
		file.store_string(fixtures[label]);file.close()
		var result: Dictionary = registry.instantiate_path(path)
		checks.append({"name":"mip repair does not bypass static-scene rejection: "+str(label),"passed":result.has("error")})
		if result.has("node"): result.node.free()
		DirAccess.remove_absolute(path)
