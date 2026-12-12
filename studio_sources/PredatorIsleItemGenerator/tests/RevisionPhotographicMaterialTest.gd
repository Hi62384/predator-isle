extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var fails:Array=[]
func check(ok:bool,msg:String)->void:
	if not ok:fails.append(msg)
func _init()->void:call_deferred("run")
func run()->void:
	var rows:Array=[]
	for id in ["hardwood","leather","bamboo","stone"]:
		var m=M.make(id,1,731,1)
		var n:=MeshInstance3D.new();n.mesh=BoxMesh.new();n.material_override=m;n.set_meta("uv_units","metres")
		var root:=Node3D.new();root.add_child(n)
		M.apply_workmanship(root,{"condition":1,"quality":1,"seed":731})
		var applied:StandardMaterial3D=n.material_override
		var tile:float={"hardwood":.6,"leather":.4,"bamboo":.25,"stone":.35}[id]
		check(is_equal_approx(applied.uv1_scale.x,1/tile),id+" physical scale")
		check(is_equal_approx(m.uv1_scale.x,1),id+" shared original scale mutated")
		if id in ["hardwood","leather"]:
			check(m.get_meta("surface_source","").contains("Poly Haven"),id+" missing photo source")
			check(m.albedo_texture.get_width()==1024,id+" source resolution lost")
		var aged=M.make(id,.1,731,1)
		var image=aged.albedo_texture.get_image();image.save_png("res://studio_sources/PredatorIsleItemGenerator/reports/revision/"+id+"_aged_albedo.png")
		rows.append({"id":id,"tile_m":tile,"uv_scale":applied.uv1_scale.x,"texture_size":[m.albedo_texture.get_width(),m.albedo_texture.get_height()],"source":m.get_meta("surface_source","original/provenanced existing")})
		root.free()
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/photographic_material_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"failures":fails,"materials":rows},"\t"))
	print("PHOTO MATERIAL TEST failures=",fails);quit(0 if fails.is_empty() else 1)
