extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
var failures:Array=[]
var results:Array=[]
func _init()->void:call_deferred("run")
func inspect(label:String,m:Mesh,closed:bool=true)->void:
	var volume:=0.0;var edges:Dictionary={};var misaligned:=0;var degenerate:=0
	for s in m.get_surface_count():
		var a=m.surface_get_arrays(s);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX];var ns:PackedVector3Array=a[Mesh.ARRAY_NORMAL]
		for i in range(0,ix.size(),3):
			var p:Vector3=v[ix[i]];var q:Vector3=v[ix[i+1]];var r:Vector3=v[ix[i+2]];var cross_value:Vector3=(q-p).cross(r-p)
			if cross_value.length_squared()<1e-20:degenerate+=1
			volume+=p.dot(q.cross(r))/6.0
			if cross_value.dot(ns[ix[i]]+ns[ix[i+1]]+ns[ix[i+2]])>=0:misaligned+=1
			var ps=[p,q,r]
			for j in range(3):
				var ka=key(ps[j]);var kb=key(ps[(j+1)%3]);var ek=ka+"|"+kb if ka<kb else kb+"|"+ka
				if not edges.has(ek):edges[ek]=[0,0]
				edges[ek][0]+=1;edges[ek][1]+=1 if ka<kb else -1
	var bad_edges:=0
	for e in edges.values():
		if e[0]!=2 or e[1]!=0:bad_edges+=1
	var record={"name":label,"signed_volume":volume,"bad_edges":bad_edges,"normal_mismatch":misaligned,"degenerate":degenerate};results.append(record);print(record)
	if volume>=0 or misaligned>0 or degenerate>0 or (closed and bad_edges>0):failures.append(label)
func key(v:Vector3)->String:return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]
func roundtrip(label:String,mesh:Mesh)->void:
	var root:=Node3D.new();var n:=MeshInstance3D.new();n.mesh=mesh
	var material:=StandardMaterial3D.new();material.cull_mode=BaseMaterial3D.CULL_BACK;n.material_override=material;root.add_child(n)
	var doc:=GLTFDocument.new();var state:=GLTFState.new()
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision_winding_exports")
	var path:="res://studio_sources/PredatorIsleItemGenerator/reports/revision_winding_exports/"+label+".glb"
	if doc.append_from_scene(root,state)!=OK or doc.write_to_filesystem(state,path)!=OK:failures.append(label+"_export")
	else:
		var reloaded:=GLTFState.new();var reader:=GLTFDocument.new()
		if reader.append_from_file(path,reloaded)!=OK:failures.append(label+"_reload")
		else:
			var scene:=reader.generate_scene(reloaded)
			for child in scene.find_children("*","MeshInstance3D",true,false):
				inspect(label+"_roundtrip",child.mesh)
				if child.get_active_material(0).cull_mode!=BaseMaterial3D.CULL_BACK:failures.append(label+"_cull_changed")
			scene.free()
	root.free()
func run()->void:
	inspect("loft",G.loft([Vector3(0,.02,.015),Vector3(.2,.018,.014),Vector3(.4,.02,.015)],20,.015,.03,13))
	inspect("profile",G.profile(PackedVector2Array([Vector2(-.2,-.1),Vector2(.2,-.1),Vector2(.2,.1),Vector2(-.2,.1)]),.04,.003))
	inspect("box",G.rounded_box(Vector3(.1,.2,.3),.01))
	inspect("tube_y",G.tube([Vector3.ZERO,Vector3(0,.3,0)],.015,12))
	inspect("tube_x",G.tube([Vector3.ZERO,Vector3(.3,0,0)],.015,12))
	inspect("tube_curve",G.tube([Vector3.ZERO,Vector3(0,.1,0),Vector3(.04,.2,.02),Vector3(.09,.3,.03)],.008,12))
	inspect("pipe_y",G.pipe([Vector3.ZERO,Vector3(0,.3,0)],.02,.003,12))
	inspect("lathe_closed",G.lathe([Vector2(0,0),Vector2(.1,0),Vector2(.1,.2),Vector2(0,.2)],20))
	inspect("pocket",G.pocket_shell([Vector3(0,.05,.03),Vector3(.2,.06,.04)],.003,20))
	for radius in [.001,.015,.05]:
		inspect("tube_radius_"+str(radius),G.tube([Vector3.ZERO,Vector3(0,.3,0)],radius,16))
		inspect("pipe_radius_"+str(radius),G.pipe([Vector3.ZERO,Vector3(0,.3,0)],radius,radius*.15,16))
	var loop:Array=[]
	for i in range(65):
		var angle:=TAU*i/64;loop.append(Vector3(cos(angle)*.15,.025*sin(angle*3),sin(angle)*.15))
	inspect("closed_tube",G.tube(loop,.006,12))
	inspect("closed_pipe",G.pipe(loop,.010,.002,12))
	inspect("duplicate_points",G.tube([Vector3.ZERO,Vector3.ZERO,Vector3(0,.3,0),Vector3(0,.3,0)],.01,12))
	roundtrip("closed_tube",G.tube(loop,.006,12))
	roundtrip("pipe",G.pipe([Vector3.ZERO,Vector3(0,.3,0)],.02,.003,16))
	roundtrip("profile",G.profile(PackedVector2Array([Vector2(-.2,-.1),Vector2(.2,-.1),Vector2(.2,.1),Vector2(-.2,.1)]),.04,.003))
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision_winding.json",FileAccess.WRITE);f.store_string(JSON.stringify({"results":results,"failures":failures},"\t"));print("WINDING_FAILURES ",failures);quit(0 if failures.is_empty() else 1)
