extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var failures:Array=[]
func check(ok:bool,msg:String)->void:
	if not ok:failures.append(msg)
func signature(m:StandardMaterial3D)->String:
	return m.albedo_texture.get_image().get_data().hex_encode().sha256_text()
func _init()->void:call_deferred("run")
func run()->void:
	var records:Array=[]
	for id in ["hardwood","bamboo","steel","stainless_steel","aluminum","titanium_alloy","leather","polymer","woven_rope","stone"]:
		var start=Time.get_ticks_usec()
		var pristine=M.make(id,1.0,731,1.0)
		var worn=M.make(id,.1,731,1.0)
		var crude=M.make(id,1.0,731,.1)
		var material_ms=(Time.get_ticks_usec()-start)/1000.0
		var a=signature(pristine);var b=signature(worn);var c=signature(crude)
		check(a!=b,id+" condition has no visible texture change")
		check(a!=c,id+" workmanship has no visible texture change")
		check(b!=c,id+" condition conflated with workmanship")
		check(signature(M.make(id,.1,731,1.0))==b,id+" deterministic")
		check(signature(pristine)==a,id+" original mutated")
		if id in ["stainless_steel","aluminum","titanium_alloy"]:check(worn.get_meta("wear_family")!="ferrous",id+" inappropriate red rust")
		records.append({"id":id,"pristine":a,"worn":b,"crude":c,"cold_three_materials_ms":material_ms})
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_wear_test.json",FileAccess.WRITE)
	f.store_string(JSON.stringify({"records":records,"failures":failures},"\t"))
	print("MATERIAL WEAR TEST ",records.size()," failures=",failures);quit(0 if failures.is_empty() else 1)
