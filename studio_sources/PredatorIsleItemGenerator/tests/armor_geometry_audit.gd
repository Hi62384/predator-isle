extends SceneTree
const Armor=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
func _initialize() -> void:
	var out:Dictionary={"meshes":[],"bad":0,"degenerate":0}
	for id in ["armor_padded","armor_metal_plated","armor_chemical"]:
		var root:Node3D=Armor.generate({"id":id},{"blueprint_id":id,"seed":731,"parameters":{},"lod":1})
		var stack:Array=[root]
		while not stack.is_empty():
			var node:Node=stack.pop_back();stack.append_array(node.get_children())
			if not node is MeshInstance3D:continue
			var bad:int=0;var degenerate:int=0
			for s in range(node.mesh.get_surface_count()):
				var a:Array=node.mesh.surface_get_arrays(s);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX]
				if ix.is_empty():
					for j in range(v.size()):ix.append(j)
				for k in range(0,ix.size(),3):
					var c:Vector3=(v[ix[k+1]]-v[ix[k]]).cross(v[ix[k+2]]-v[ix[k]])
					if c.length()<1e-10:degenerate+=1
					elif c.normalized().dot((n[ix[k]]+n[ix[k+1]]+n[ix[k+2]]).normalized())>.15:bad+=1
			if bad or degenerate:out.meshes.append({"id":id,"node":str(node.name),"bad":bad,"degenerate":degenerate})
			out.bad+=bad;out.degenerate+=degenerate
		root.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/armor_geometry_audit.json",FileAccess.WRITE);f.store_string(JSON.stringify(out,"  "));f.close();print(out);quit()
