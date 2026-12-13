extends SceneTree
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const Contact=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var failures:Array=[]
func _init()->void:call_deferred("run")
func run()->void:
	var count:=0
	for seed_value in [1,2,731,9999]:
		for handle in ["hardwood","bamboo","polymer","rubberized_composite","aluminum","stainless_steel"]:
			for extreme in [0,1]:
				var cfg:Dictionary={"blueprint_id":"axe","seed":seed_value,"condition":.2 if extreme==0 else 1.0,"quality":.3 if extreme==0 else 1.0,"lod":extreme*2,"materials":{"handle":handle,"head":"basalt" if extreme==0 else "stainless_steel","fittings":"plant_fiber" if extreme==0 else "bronze"},"parameters":{"length":.45 if extreme==0 else 1.05,"thickness":.055 if extreme==0 else .018,"head_size":.08 if extreme==0 else .42,"curvature":-.025 if extreme==0 else .035,"beard_depth":.65 if extreme==0 else 1.35,"edge_sweep":0 if extreme==0 else 1.6}}
				var root:=Node3D.new();AX.build(root,cfg);AX.grip_wrap(root,cfg);AX.lanyard(root,cfg)
				var c:=Contact.validate(root)
				if not c.passed:failures.append({"seed":seed_value,"handle":handle,"extreme":extreme,"contacts":c.failures})
				for node in root.find_children("*","MeshInstance3D",true,false):
					for si in node.mesh.get_surface_count():
						var a=node.mesh.surface_get_arrays(si)
						for v:Vector3 in a[Mesh.ARRAY_VERTEX]:
							if not v.is_finite():failures.append("nonfinite")
				root.free();count+=1
	var file:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/axe_extremes_revision.json",FileAccess.WRITE);file.store_string(JSON.stringify({"cases":count,"failures":failures},"\t"));print("AXE EXTREMES ",count," ",failures);quit(0 if failures.is_empty() else 1)
