extends SceneTree
const G=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const D=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeVariantDetails.gd")
func _initialize() -> void:
	var failures:Array=[];var records:Array=[]
	for label in ["Oak","Moss-covered tree","Fungal-infested tree"]:
		var wood:=G.part("trunk_and_branches",G.biological_material(Color(.3,.2,.1),"bark"))
		var points:=PackedVector3Array()
		for i in 9:points.append(Vector3(.03*sin(i),float(i)*.5,0))
		G.tube(wood,points,G.tapered_radii(.4,9,.35),12,0,.02)
		var parts:Array=[wood]
		var started:=Time.get_ticks_usec()
		var result:Dictionary=D.append_details(parts,{"display_name":label},{"seed":731,"quality":1,"size":1.0},{})
		var elapsed:float=(Time.get_ticks_usec()-started)/1000.0
		var tris:=0
		for part in parts:
			tris+=part.indices.size()/3
			for n in part.normals:
				if not n.is_finite() or n.length()<.95:failures.append(label+": bad normal");break
			for v in part.vertices:
				if not v.is_finite():failures.append(label+": nonfinite vertex");break
			for i in range(0,part.indices.size(),3):
				var a:Vector3=part.vertices[part.indices[i]];var b:Vector3=part.vertices[part.indices[i+1]];var c:Vector3=part.vertices[part.indices[i+2]]
				if (b-a).cross(c-a).length_squared()<1e-12:failures.append(label+": degenerate face");break
		if label == "Moss-covered tree":
			var found_feather := false
			for part in parts:
				if part.get("name","") != "attached_moss_cushions": continue
				if not part.material.has("alpha_scissor"): failures.append("Moss: no portable contour cutoff")
				for color:Color in part.get("colors",PackedColorArray()):
					if color.a>.01 and color.a<.99: found_feather=true
			if not found_feather: failures.append("Moss: missing feathered boundary COLOR_0 alpha")
		if label == "Fungal-infested tree" and parts.size()!=2:failures.append("Fungal tree: overlay must be one merged material surface")
		if label != "Oak" and parts.size()<=1:failures.append(label+": no details")
		if label == "Oak" and parts.size()!=1:failures.append(label+": base changed")
		records.append({"name":label,"metadata":result,"triangles":tris,"ms":elapsed})
	var f:=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_repair_096/variant_detail_tests.json",FileAccess.WRITE)
	f.store_string(JSON.stringify({"passed":failures.is_empty(),"failures":failures,"records":records,"note":"Synthetic woody surface logic validation; integrated visual acceptance pending."},"\t"))
	print("TREE_VARIANT_DETAIL_TESTS ",JSON.stringify(failures))
	quit(0 if failures.is_empty() else 1)
