extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
var failures:Array[String]=[]
func _init()->void:call_deferred("run")
func has_triplanar(root:Node)->bool:
	for node in root.find_children("*","MeshInstance3D",true,false):
		if node.mesh==null:continue
		for i in node.mesh.get_surface_count():
			var material=node.get_active_material(i)
			if material is StandardMaterial3D and material.uv1_triplanar:return true
	return false
func run()->void:
	var cfg:=R.default_config("axe","felling")
	cfg.condition=.4;cfg.quality=.65
	var result:=G.generate(cfg)
	if result.root==null:failures.append("Missing native fixture");quit(1);return
	if not has_triplanar(result.root):failures.append("Missing actual native projection")
	var path:String="user://item_realism_portable.tscn"
	var native:=E.export_mesh(result.root,path)
	if not native.get("ok",false):failures.append("Native scene export failed: "+str(native))
	else:
		var scene:=load(path) as PackedScene
		if not scene:failures.append("Cannot load native export")
		else:
			var root:=scene.instantiate()
			if not has_triplanar(root):failures.append("Native scene lost projection")
			root.free()
	var glb_path:String="user://item_realism_portable.glb"
	var glb:=E.export_mesh(result.root,glb_path)
	if not glb.get("ok",false):failures.append("Portable export failed: "+str(glb))
	elif int(glb.get("projection_baked_surfaces",0))<1:failures.append("No triplanar surface was baked to portable UVs")
	else:
		var document:=GLTFDocument.new();var state:=GLTFState.new()
		if document.append_from_file(glb_path,state)!=OK:failures.append("Cannot load actual GLB")
		else:
			var root:=document.generate_scene(state)
			if root==null:failures.append("Empty GLB scene")
			else:
				if has_triplanar(root):failures.append("Reloaded GLB unexpectedly requires native projection")
				root.free()
	if not has_triplanar(result.root):failures.append("Export mutated original material")
	result.root.free()
	print("SURFACE_PORTABILITY ",failures)
	quit(0 if failures.is_empty() else 1)
