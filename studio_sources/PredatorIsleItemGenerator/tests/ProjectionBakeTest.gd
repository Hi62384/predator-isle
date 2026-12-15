extends SceneTree
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PortableProjectionBake.gd")
func _init()->void:call_deferred("run")
func run()->void:
	var failures:Array[String]=[]
	var image:=Image.create(8,8,false,Image.FORMAT_RGBA8)
	for y in range(8):
		for x in range(8):image.set_pixel(x,y,Color(float(x)/7,float(y)/7,.30,1))
	var point:=Vector3(.3125,.5625,.8125)
	var weight:=B.weights(Vector3(0,0,1),3)
	var actual:=B.projected_sample(image,point,weight,false,true)
	if not actual.is_equal_approx(image.get_pixel(2,4)):failures.append("Z axis projection does not match source")
	var mat:=StandardMaterial3D.new();mat.uv1_triplanar=true
	mat.albedo_texture=ImageTexture.create_from_image(image)
	var normal:=Image.create(8,8,false,Image.FORMAT_RGBA8);normal.fill(Color(.5,.5,1,1))
	mat.normal_texture=ImageTexture.create_from_image(normal);mat.normal_enabled=true
	mat.roughness_texture=ImageTexture.create_from_image(image)
	var mesh:=BoxMesh.new();mesh.size=Vector3(.20,.30,.15)
	var original:Array=mesh.surface_get_arrays(0)
	var budget:Dictionary={"remaining":B.MAX_PIXELS}
	var baked:=B.bake_surface(original,mat,budget)
	if baked.is_empty():failures.append("Synthetic box bake failed")
	else:
		if baked.material.uv1_triplanar or baked.material.uv1_scale!=Vector3.ONE:failures.append("Portable material still relies on projection")
		if baked.arrays[Mesh.ARRAY_INDEX].size()!=original[Mesh.ARRAY_INDEX].size():failures.append("Triangle count changed")
		if baked.arrays[Mesh.ARRAY_TEX_UV].size()!=baked.arrays[Mesh.ARRAY_VERTEX].size():failures.append("Incomplete UV atlas")
		if int(baked.pixels)>B.MAX_PIXELS or int(budget.remaining)<0:failures.append("Bake exceeded pixel budget")
		if not mat.uv1_triplanar:failures.append("Source material was mutated")
	var fallback:=B.bake_surface(original,mat,{"remaining":1})
	if not fallback.is_empty():failures.append("Budget limit ignored")
	# Repeated identical local meshes must share one atlas even when their
	# instance transforms differ. Source materials stay untouched.
	var root:=Node3D.new()
	for i in range(3):
		var instance:=MeshInstance3D.new();instance.mesh=mesh;instance.material_override=mat
		instance.position.x=float(i);root.add_child(instance)
	var planned:=B.prepare(root)
	if planned.baked!=3 or planned.unique_baked!=1 or planned.reused!=2 or planned.fallback!=0:failures.append("Identical surface bake reuse failed: "+str(planned))
	if planned.pixels>B.MAX_PIXELS or planned.remaining+planned.pixels!=B.MAX_PIXELS:failures.append("Shared atlas budget accounting incorrect")
	if not mat.uv1_triplanar:failures.append("Shared original material changed")
	root.free()
	# A zero-area face should not discard otherwise useful atlas geometry.
	var dirty:Array=original.duplicate(true)
	var faces:PackedInt32Array=dirty[Mesh.ARRAY_INDEX];faces.append_array(PackedInt32Array([0,0,0]));dirty[Mesh.ARRAY_INDEX]=faces
	var cleaned:=B.bake_surface(dirty,mat,{"remaining":B.MAX_PIXELS})
	if cleaned.is_empty() or cleaned.get("degenerate_skipped",0)!=1:failures.append("Degenerate face caused avoidable atlas fallback")
	print("PROJECTION_BAKE ",failures)
	quit(0 if failures.is_empty() else 1)
