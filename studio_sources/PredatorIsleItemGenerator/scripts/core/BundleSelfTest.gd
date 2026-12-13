extends SceneTree
## Optional headless integrity diagnostic; also usable against the embedded PCK.
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Generator=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var failures:Array=[]
func _init()->void:call_deferred("run")
func run()->void:
	var count:=0
	var triangles:=0
	var slowest:=0.0
	for bp in Registry.all():
		if str(bp.get("availability",""))!="available":
			failures.append(str(bp.id)+": required asset/generator unavailable");continue
		var result=Generator.generate(Registry.default_config(bp.id))
		if result.root==null or int(result.triangles)<=0 or str(result.status)!="ready":
			failures.append(str(bp.id)+": generation failed "+str(result.validation))
		else:
			count+=1;triangles+=int(result.triangles);slowest=maxf(slowest,float(result.generation_ms))
		if result.root!=null:result.root.free()
	var report={"registered":Registry.all().size(),"generated_or_loaded":count,"triangles":triangles,"slowest_cpu_ms":slowest,"failures":failures,"visual_approval":false,"native_windows_launch_test":false}
	print("BUNDLE_SELF_TEST ",JSON.stringify(report))
	quit(0 if failures.is_empty() and count==154 else 1)
