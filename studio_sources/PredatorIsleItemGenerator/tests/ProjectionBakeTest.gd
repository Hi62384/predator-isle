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
	print("PROJECTION_BAKE ",failures)
	quit(0 if failures.is_empty() else 1)
