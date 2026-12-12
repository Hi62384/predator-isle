extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const U=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/UtilityToolProfiles.gd")
var errors:Array=[]
func _init():call_deferred("run")
func run():
	for id in ["pickaxe","mining_hammer","shovel","hoe","sickle","scythe","hand_saw","chisel"]:
		var c=R.default_config(id);var root=U.generate(R.get_blueprint(id),c);var count=0
		for n in root.find_children("*","MeshInstance3D",true,false):
			for j in range(n.mesh.get_surface_count()):
				var a=n.mesh.surface_get_arrays(j);var v=a[Mesh.ARRAY_VERTEX];var idx=a[Mesh.ARRAY_INDEX];count+=idx.size()/3
				for p in v:
					if not p.is_finite():errors.append(id+" nonfinite")
				for k in range(0,idx.size(),3):
					if (v[idx[k+1]]-v[idx[k]]).cross(v[idx[k+2]]-v[idx[k]]).length_squared()<1e-20:errors.append(id+" degenerate")
		print(id," ",count," ",root.get_meta("assemblies",{}));root.free()
	print("ERRORS ",errors);quit(0 if errors.is_empty() else 1)
