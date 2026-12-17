extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const F=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/FlexibleCampProfiles.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
func _init():call_deferred("run")
func run():
	var errors:Array=[];var checked:=0
	for id in ["tent","tarp_shelter","bedroll"]:
		var bp=R.get_blueprint(id)
		var defaults=R.default_config(id)
		if bp.is_empty() or defaults.is_empty():
			errors.append([id,"missing backend fixture"])
			continue
		var configs:Array=[defaults]
		for p in bp.parameters:
			for k in ["min","max"]:
				var c=R.default_config(id);c.parameters[p.id]=p[k];configs.append(c)
		for c in configs:
			var root=Node3D.new();F.generate(root,c,id);var contact=C.validate(root)
			if root.get_child_count()==0:errors.append([id,"no generated geometry"])
			for err in contact.failures:errors.append([id,err])
			for n in root.find_children("*","MeshInstance3D",true,false):
				for s in range(n.mesh.get_surface_count()):
					var a=n.mesh.surface_get_arrays(s);var v=a[Mesh.ARRAY_VERTEX];var idx=a[Mesh.ARRAY_INDEX]
					for point in v:
						checked+=1
						if not point.is_finite():errors.append(id+" nonfinite")
					for j in range(0,idx.size(),3):
						if (v[idx[j+1]]-v[idx[j]]).cross(v[idx[j+2]]-v[idx[j]]).length_squared()<1e-20:errors.append(id+" degenerate")
			root.free()
	print({"checked_vertices":checked,"errors":errors});quit(0 if errors.is_empty() else 1)
