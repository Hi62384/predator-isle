extends SceneTree
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const W=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/materials/ConditionWear.gd")
func _init()->void:call_deferred("run")
func run()->void:
	var initial=OS.get_static_memory_usage();var max_ms:=0.0
	for i in 44:
		var t=Time.get_ticks_usec();M.make(["hardwood","leather","steel","bamboo"][i%4],float(i%20)/20.0,i,float((i*7)%20)/20.0)
		max_ms=maxf(max_ms,(Time.get_ticks_usec()-t)/1000.0)
	var fail=M._materials.size()>24 or W._images.size()>48
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/photographic_material_memory.json",FileAccess.WRITE)
	f.store_string(JSON.stringify({"passed":not fail,"materials_retained":M._materials.size(),"wear_images_retained":W._images.size(),"static_memory_delta_bytes":OS.get_static_memory_usage()-initial,"slowest_cold_material_ms":max_ms,"scope":"Headless CPU allocation/cache bounds, not native texture/GPU memory or average-PC frame rate."},"\t"))
	print("PHOTO MATERIAL MEMORY passed=",not fail);quit(1 if fail else 0)
