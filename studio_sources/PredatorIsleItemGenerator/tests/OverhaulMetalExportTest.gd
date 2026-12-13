extends SceneTree
const M=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd')
func _initialize():call_deferred('run')
func run():
	var failures:Array=[]
	var root=Node3D.new()
	var ids=JSON.parse_string(FileAccess.get_file_as_string('res://studio_sources/PredatorIsleItemGenerator/definitions/material_pools.json')).metals
	var signatures={}
	for i in ids.size():
		var n=MeshInstance3D.new();n.name=ids[i];n.mesh=BoxMesh.new();n.position.x=i*1.4
		var m=M.make(ids[i],1,731,1)
		var sig=str(m.albedo_color)+str(m.roughness)+str(m.albedo_texture.resource_path)
		if signatures.has(sig):failures.append(ids[i]+': duplicate finish')
		signatures[sig]=true;n.material_override=m;root.add_child(n);n.owner=root
	var doc=GLTFDocument.new();var state=GLTFState.new()
	if doc.append_from_scene(root,state)!=OK:failures.append('Append failed')
	var path='res://studio_sources/PredatorIsleItemGenerator/reports/revision/overhaul_metals.glb'
	if doc.write_to_filesystem(state,path)!=OK:failures.append('Write failed')
	var reload=GLTFState.new()
	if doc.append_from_file(path,reload)!=OK:failures.append('Reload failed')
	var scene=doc.generate_scene(reload)
	if scene.get_child_count()!=15:failures.append('Lost swatches')
	for n in scene.get_children():
		if not n.get_active_material(0) is StandardMaterial3D:failures.append('Nonportable material')
	scene.free();root.free()
	var f=FileAccess.open('res://studio_sources/PredatorIsleItemGenerator/reports/revision/overhaul_metal_export.json',FileAccess.WRITE);f.store_string(JSON.stringify({'metals':15,'distinct_finishes':signatures.size(),'failures':failures},'\t'));f.close()
	print(failures);quit(0 if failures.is_empty() else 1)
