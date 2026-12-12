extends SceneTree
const Handmade=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HandmadeFirearmGenerator.gd")
var failures: Array=[]
var results: Array=[]
func _initialize() -> void:
	call_deferred("run")
func run() -> void:
	for id in Handmade.SOURCES:
		var bp: Dictionary={"id":id,"asset_path":"res://studio_sources/PredatorIsleItemGenerator/assets/manufactured/"+Handmade.SOURCES[id]+".glb"}
		var cfg: Dictionary={"seed":42,"condition":.9,"parameters":{},"materials":{"body":"steel","furniture":"hardwood","wrap":"leather"},"attachments":{}}
		var t: int=Time.get_ticks_usec()
		var a: Node3D=Handmade.generate(bp,cfg)
		if a==null: failures.append(id+": generation null"); continue
		var first: Dictionary=inspect(a)
		var b: Node3D=Handmade.generate(bp,cfg)
		var same: Dictionary=inspect(b)
		if first.digest!=same.digest: failures.append(id+": nondeterministic")
		cfg.parameters={"exterior_length":1.15,"grip_size":1.15,"stock_drop":.015,"housing_width":1.08}
		cfg.attachments={"grip_wrap":true,"carrying_sling":true}
		var changed: Node3D=Handmade.generate(bp,cfg)
		var third: Dictionary=inspect(changed)
		if first.digest==third.digest: failures.append(id+": parameters do not change mesh")
		if inspect(a).digest!=first.digest: failures.append(id+": cached resource mutation")
		if first.bad>0 or third.bad>0: failures.append(id+": nonfinite/invalid normals")
		if first.moving<2: failures.append(id+": lost moving parts")
		results.append({"id":id,"triangles":first.triangles,"variation_triangles":third.triangles,"moving":first.moving,"milliseconds_three_generations":(Time.get_ticks_usec()-t)/1000.0,"bounds":str(first.bounds)})
		a.free(); b.free(); changed.free()
	var report={"passed":failures.is_empty(),"failures":failures,"cases":results}
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/handmade_tests.json",FileAccess.WRITE)
	if f: f.store_string(JSON.stringify(report,"\t")); f.close()
	print(JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)
func inspect(root: Node3D) -> Dictionary:
	var result: Dictionary={"triangles":0,"bad":0,"moving":0,"bounds":AABB(),"digest":""}
	var hash:=HashingContext.new(); hash.start(HashingContext.HASH_SHA256)
	visit(root,Transform3D.IDENTITY,result,hash)
	result.digest=hash.finish().hex_encode()
	return result
func visit(node: Node3D, parent_transform: Transform3D, result: Dictionary, hash: HashingContext) -> void:
	var t: Transform3D=parent_transform*node.transform
	if bool(node.get_meta("moving",false)): result.moving+=1
	if node is MeshInstance3D and node.mesh:
		for surface in node.mesh.get_surface_count():
			var arrays: Array=node.mesh.surface_get_arrays(surface)
			var vertices: PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
			var normals: PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
			var indices: PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
			result.triangles+=indices.size()/3 if not indices.is_empty() else vertices.size()/3
			hash.update(vertices.to_byte_array())
			for i in vertices.size():
				var v: Vector3=t*vertices[i]
				result.bounds=result.bounds.expand(v)
				if not v.is_finite(): result.bad+=1
				if i>=normals.size() or not normals[i].is_finite() or absf(normals[i].length()-1.0)>.01: result.bad+=1
	for child in node.get_children():
		if child is Node3D: visit(child,t,result,hash)
