extends SceneTree
const U=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/UtilityToolProfiles.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var failures:Array=[];var cases:=0;var triangle_count:=0
func _init()->void:call_deferred("run")
func inspect(root:Node3D,id:String)->void:
	for n in root.find_children("*","MeshInstance3D",true,false):
		var volume:=0.0;var edges:Dictionary={}
		for s in n.mesh.get_surface_count():
			var a=n.mesh.surface_get_arrays(s);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX];var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL]
			var welded:Dictionary={};var ids:Array=[]
			for point in v:
				var key:=Vector3i(roundi(point.x*1000000),roundi(point.y*1000000),roundi(point.z*1000000))
				if not welded.has(key):welded[key]=welded.size()
				ids.append(welded[key])
			for k in range(0,ix.size(),3):
				var p:Vector3=v[ix[k]];var q:Vector3=v[ix[k+1]];var r:Vector3=v[ix[k+2]];var cross_value=(q-p).cross(r-p);triangle_count+=1
				volume+=p.dot(q.cross(r))/6.0
				for j in range(3):
					var ia:int=ids[ix[k+j]];var ib:int=ids[ix[k+(j+1)%3]];var ek:int=mini(ia,ib)*1000000+maxi(ia,ib)
					var edge:Vector2i=edges.get(ek,Vector2i.ZERO);edge.x+=1;edge.y+=1 if ia<ib else -1;edges[ek]=edge
				if not p.is_finite() or cross_value.length_squared()<1e-20:failures.append(id+" bad_triangle "+str(n.name))
				if cross_value.dot(normals[ix[k]]+normals[ix[k+1]]+normals[ix[k+2]])>=0:failures.append(id+" inward_normal "+str(n.name))
		for edge in edges.values():
			if edge.x!=2 or edge.y!=0:
				failures.append(id+" nonmanifold_or_winding "+str(n.name));break
		if volume>=-1e-12:failures.append(id+" nonpositive_solid "+str(n.name))
	var contacts=C.validate(root)
	if not contacts.get("passed",false):failures.append(id+" contacts "+str(contacts))
func inspect_wrap(root:Node3D,cfg:Dictionary,label:String)->void:
	var found:=false
	for node in root.find_children("*","MeshInstance3D",true,false):
		var name_string:=str(node.name)
		if name_string.begins_with("GripWrap") or name_string.begins_with("GripSleeve") or name_string.begins_with("RubberGripRib"):
			found=true
			if str(node.get_meta("material_id",""))!=str(cfg.materials.wrap):failures.append(label+" wrong_wrap_material "+name_string)
		if name_string.contains("SteelGripFerrule"):failures.append(label+" obsolete_steel_grip")
		if name_string.contains("Lanyard") and U.AX.is_metal(str(node.get_meta("material_id",""))):failures.append(label+" rigid_metal_lanyard")
	if not found:failures.append(label+" missing_grip_wrap")
func digest(root:Node3D)->int:
	var data:Array=[]
	for n in root.find_children("*","MeshInstance3D",true,false):
		data.append(n.transform)
		for s in n.mesh.get_surface_count():data.append(n.mesh.surface_get_arrays(s)[Mesh.ARRAY_VERTEX])
	return hash(data)
func positions(root:Node3D)->Dictionary:
	var out:Dictionary={}
	for node in root.find_children("*","MeshInstance3D",true,false):
		for surface in node.mesh.get_surface_count():
			var arrays=node.mesh.surface_get_arrays(surface)
			out[str(node.name)+"/"+str(surface)]={"vertices":arrays[Mesh.ARRAY_VERTEX],"indices":arrays[Mesh.ARRAY_INDEX]}
	return out
func sampled_surface_distance(a:Dictionary,b:Dictionary)->float:
	var distance:=0.0;var av:PackedVector3Array=a.vertices;var bv:PackedVector3Array=b.vertices;var bi:PackedInt32Array=b.indices
	for i in range(0,av.size(),maxi(1,av.size()/64)):
		var nearest:=INF
		for j in range(0,bi.size(),3):nearest=minf(nearest,C._triangle_distance(av[i],bv[bi[j]],bv[bi[j+1]],bv[bi[j+2]]))
		distance=maxf(distance,nearest)
	return distance
func displacement(a:Dictionary,b:Dictionary)->float:
	var distance:=0.0
	for key in a:
		if not b.has(key):continue
		if a[key].vertices.size()==b[key].vertices.size():
			for i in range(a[key].vertices.size()):distance=maxf(distance,a[key].vertices[i].distance_to(b[key].vertices[i]))
		else:distance=maxf(distance,maxf(sampled_surface_distance(a[key],b[key]),sampled_surface_distance(b[key],a[key])))
	return distance
func run()->void:
	var mids=["hardwood","bamboo","bone","horn","steel"]
	for id in ["pickaxe","hammer_weapon","shovel","hoe","sickle","hand_saw","chisel"]:
		var bp=R.get_blueprint(id);var seen:Dictionary={}
		for mat in bp.materials.handle:
			for fit in bp.materials.fittings:
				for lod in [0,2]:
					var c=R.default_config(id);c.materials.handle=mat;c.materials.fittings=fit;c.lod=lod;c.attachments.grip_wrap=true;c.attachments.lanyard=true
					for param in bp.parameters:
						if param.id=="thickness" and id not in ["hand_saw","chisel"]:c.parameters.thickness=param.min if lod==0 else param.max
					var root=U.generate(bp,c);cases+=1;inspect(root,id+"/"+mat+"/"+fit+"/"+str(lod));seen[mat]=digest(root);root.free()
		if seen.has("bamboo") and seen["bamboo"]==seen["hardwood"]:failures.append(id+" bamboo_same_geometry")
		for wrap in bp.materials.get("wrap",[]):
			for handle in ["hardwood","steel","bamboo"]:
				if not bp.materials.handle.has(handle):continue
				for lod in [0,2]:
					var wrapped=R.default_config(id);wrapped.materials.handle=handle;wrapped.materials.fittings="steel";wrapped.materials.wrap=wrap;wrapped.lod=lod;wrapped.attachments.grip_wrap=true;wrapped.attachments.lanyard=true
					for parameter in bp.parameters:
						if parameter.id=="thickness":wrapped.parameters.thickness=parameter.min if lod==0 else parameter.max
					var model=U.generate(bp,wrapped);var label=id+"/wrap/"+wrap+"/"+handle+"/"+str(lod);cases+=1;inspect(model,label);inspect_wrap(model,wrapped,label);model.free()

		var seed_digests:Dictionary={};var baseline:Dictionary={};var seed_movement:=0.0
		for seed_value in [1,42,731,1234]:
			var seeded=R.default_config(id);seeded.seed=seed_value
			if bp.materials.handle.has("steel"):seeded.materials.handle="steel"
			var first=U.generate(bp,seeded);var second=U.generate(bp,seeded);var key=digest(first)
			if key!=digest(second):failures.append(id+" nondeterministic_seed")
			seed_digests[key]=true
			var shape=positions(first)
			if baseline.is_empty():baseline=shape
			else:seed_movement=maxf(seed_movement,displacement(baseline,shape))
			first.free();second.free()
		if seed_digests.size()<3 or seed_movement<.001:failures.append(id+" insufficient_structural_seed_variation")
		for parameter in bp.parameters:
			var lo=R.default_config(id);var hi=R.default_config(id);lo.parameters[parameter.id]=parameter.min;hi.parameters[parameter.id]=parameter.max
			var low=U.generate(bp,lo);var high=U.generate(bp,hi);cases+=2;inspect(low,id+"/min/"+parameter.id);inspect(high,id+"/max/"+parameter.id)
			if digest(low)==digest(high):failures.append(id+" inactive_parameter "+parameter.id)
			low.free();high.free()
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/utility_material_revision.json",FileAccess.WRITE);f.store_string(JSON.stringify({"cases":cases,"triangles_checked":triangle_count,"failures":failures},"\t"));print("UTILITY_MATERIAL_REVISION ",cases," failures ",failures.size())
	for failure in failures.slice(0,20):print(failure)
	quit(0 if failures.is_empty() else 1)
