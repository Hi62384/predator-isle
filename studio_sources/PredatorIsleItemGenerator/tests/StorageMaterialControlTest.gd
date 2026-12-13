extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
var failures:Array=[]
func _initialize():
	var cases:=0
	for id in ["tool_belt","storage_case","drying_rack","portable_ladder","expedition_backpack"]:
		var bp:Dictionary=R.get_blueprint(id)
		for mode in ["default","min","max"]:
			for variant in range(2):
				var cfg:Dictionary=R.default_config(id)
				if mode!="default":
					for p in bp.parameters:cfg.parameters[p.id]=p[mode]
				if id in ["drying_rack","portable_ladder"]:cfg.materials.body="bamboo" if variant==1 else "hardwood"
				elif id=="expedition_backpack":cfg.materials.fittings="woven_rope" if variant==1 else "leather"
				elif id=="storage_case":cfg.materials.body="polymer";cfg.materials.handle="steel"
				else:cfg.materials.fabric="leather" if variant==1 else "heavy_fabric"
				var n:Node3D=H.generate(bp,cfg) if H.supports(id) else E.generate(bp,cfg)
				if id=="tool_belt" and n.find_children("OpenToolPouch","MeshInstance3D",true,false).size()!=4:failures.append("missing open pouches")
				if id=="storage_case" and n.get_node_or_null("RigidCarryBail")==null:failures.append("missing bail")
				if id=="expedition_backpack" and variant==1 and n.find_children("*Cord*","MeshInstance3D",true,false).size()<4:failures.append("missing cord dispatch")
				for mesh:MeshInstance3D in n.find_children("*","MeshInstance3D",true,false):
					for s in mesh.mesh.get_surface_count():
						for v:Vector3 in mesh.mesh.surface_get_arrays(s)[Mesh.ARRAY_VERTEX]:
							if not v.is_finite():failures.append(id+": nonfinite")
				n.free();cases+=1
	print("STORAGE MATERIAL CONTROL ",cases," cases; failures=",failures)
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/storage_material_controls.json",FileAccess.WRITE);f.store_string(JSON.stringify({"cases":cases,"failures":failures,"scope":"Geometry presence/finite extrema only; native appearance gate separate"},"  "));f.close()
	quit(0 if failures.is_empty() else 1)
