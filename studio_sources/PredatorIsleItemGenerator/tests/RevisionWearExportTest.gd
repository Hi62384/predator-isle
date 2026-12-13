extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var fails:Array=[]
func _init()->void:call_deferred("run")
func run()->void:
	var root:=Node3D.new();root.name="SurfaceWearExportFixture"
	for i in 3:
		var n:=MeshInstance3D.new();n.name="Surface_%s"%i;n.mesh=BoxMesh.new();n.position.x=i*1.4
		n.material_override=M.make("steel" if i==0 else "hardwood" if i==1 else "leather",.1,731,.3)
		n.set_meta("uv_units","metres")
		root.add_child(n);n.owner=root
	M.apply_workmanship(root,{"condition":.1,"quality":.3,"seed":731})
	var state:=GLTFState.new();var doc:=GLTFDocument.new()
	var err=doc.append_from_scene(root,state)
	if err!=OK:fails.append("append scene failed")
	var path="res://studio_sources/PredatorIsleItemGenerator/reports/revision/wear_export.glb"
	if doc.write_to_filesystem(state,path)!=OK:fails.append("write failed")
	var restored:=GLTFState.new()
	if doc.append_from_file(path,restored)!=OK:fails.append("reload failed")
	var scene=doc.generate_scene(restored)
	var count=0
	for n in scene.get_children():
		if n is MeshInstance3D:
			count+=1;var mat=n.get_active_material(0)
			if not mat is StandardMaterial3D or mat.albedo_texture==null:fails.append("export lost standard albedo texture")
			if mat is ShaderMaterial:fails.append("custom shader dependency")
			if str(n.name)=="Surface_1" and not is_equal_approx(mat.uv1_scale.x,1.0/.6):fails.append("wood physical UV transform lost")
			if str(n.name)=="Surface_2" and not is_equal_approx(mat.uv1_scale.x,1.0/.4):fails.append("leather physical UV transform lost")
	if count!=3:fails.append("expected three export swatches")
	scene.free();root.free()
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_wear_export_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"failures":fails,"restored_meshes":count,"glb_bytes":FileAccess.get_file_as_bytes(path).size()},"\t"))
	print("MATERIAL WEAR EXPORT failures=",fails);quit(0 if fails.is_empty() else 1)
