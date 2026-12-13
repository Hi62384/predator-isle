extends SceneTree
const Plant=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/PlantGenerator.gd")
const Root=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RootVineGenerator.gd")
func _initialize() -> void:
	var catalog: Array=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var ids=["plant_prickly_pear_cactus","plant_barrel_cactus","plant_columnar_cactus","harvest_cacti","tree_banana_plant","harvest_banana_plants","root_vine_tree_stumps","root_vine_broken_stumps"]
	var errors: Array=[];var records: Array=[]
	for d in catalog:
		if not d.prop_id in ids:continue
		for seed in [731,785122,91]:
			var previous_triangles=-1
			for q in 3:
				var dna={"seed":seed,"quality":q,"size":1.0,"variation":.55,"detail":.65,"weathering":.15,"damage":0.0,"params":{}}
				var time=Time.get_ticks_usec()
				var payload: Dictionary=Root.generate(d,dna) if str(d.prop_id).begins_with("root_") else Plant.generate(d,dna)
				var ms=(Time.get_ticks_usec()-time)/1000.0
				var repeat: Dictionary=Root.generate(d,dna) if str(d.prop_id).begins_with("root_") else Plant.generate(d,dna)
				var label=str(d.prop_id)+" q"+str(q)+" seed"+str(seed)
				if var_to_bytes(payload)!=var_to_bytes(repeat):errors.append(label+":not deterministic")
				for contact in payload.metadata.get("construction",{}).get("joint_contacts",[]):
					if contact.parent_surface_fraction_squared>1.00001:errors.append(label+":detached pad base")
				if str(d.prop_id).begins_with("root_"):
					var shell={};var cap={}
					for part in payload.parts:
						if part.name=="weathered_bark":shell=part
						if part.name=="exposed_wood":cap=part
					var shared=0
					for v in cap.vertices:
						for w in shell.vertices:
							if v.distance_squared_to(w)<0.0000000001:shared+=1;break
					if shared<[16,24,32][q]:errors.append(label+":cutface rim mismatch")
				var triangles=0;var min_y=INF;var max_y=-INF;var invalid=0;var bad_normals=0
				for part in payload.parts:
					triangles+=part.indices.size()/3
					if d.prop_id in ["plant_prickly_pear_cactus","plant_barrel_cactus","plant_columnar_cactus","root_vine_tree_stumps","root_vine_broken_stumps"] and directed_mismatches(part)>0:errors.append(label+":"+str(part.name)+":inconsistent winding")
					for v in part.vertices:
						min_y=minf(min_y,v.y);max_y=maxf(max_y,v.y)
						if not v.is_finite():invalid+=1
					for n in part.normals:
						if not n.is_finite() or absf(n.length()-1)>.001:bad_normals+=1
					for i in part.indices:
						if i<0 or i>=part.vertices.size():invalid+=1
				if d.prop_id in ["plant_columnar_cactus","harvest_cacti"]:
					if payload.metadata.get("construction",{}).get("cactus_form","")!="ribbed_column":errors.append(label+":missing completed cactus construction")
					for part in payload.parts:
						if part.name!="living_stems":continue
						var topology=_closed_components(part)
						if topology.open_edges!=0 or topology.components!=1:errors.append(label+":column topology "+str(topology))
				if invalid or bad_normals:errors.append(label+":attributes/index "+str(invalid)+" normals "+str(bad_normals))
				if absf(min_y)>.00001:errors.append(label+":ground contact "+str(min_y))
				if triangles<=previous_triangles:errors.append(label+":LOD not increasing")
				if triangles>32000:errors.append(label+":triangle budget")
				previous_triangles=triangles
				records.append({"id":d.prop_id,"seed":seed,"quality":q,"triangles":triangles,"generation_ms":ms,"min_y":min_y,"height":max_y,"invalid":invalid,"bad_normals":bad_normals})
	var f=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/plant_stump_repair/tests.json",FileAccess.WRITE);f.store_string(JSON.stringify({"passed":errors.is_empty(),"errors":errors,"records":records},"\t"))
	print("PLANT_STUMP_TESTS ",records.size()," ERRORS ",JSON.stringify(errors))
	quit(0 if errors.is_empty() else 1)

func _closed_components(part: Dictionary) -> Dictionary:
	var welded: Dictionary={};var remap: Array=[];var edges: Dictionary={};var adj: Dictionary={}
	for v in part.vertices:
		var key: Vector3=v.snapped(Vector3.ONE*.000001)
		if not welded.has(key):welded[key]=welded.size()
		remap.append(welded[key])
	for k in range(0,part.indices.size(),3):
		for j in 3:
			var a: int=remap[part.indices[k+j]];var b: int=remap[part.indices[k+(j+1)%3]]
			var key=Vector2i(mini(a,b),maxi(a,b));edges[key]=edges.get(key,0)+1
			if not adj.has(a):adj[a]=[]
			if not adj.has(b):adj[b]=[]
			adj[a].append(b);adj[b].append(a)
	var open_edges=0
	for key in edges:
		if edges[key]!=2:open_edges+=1
	var seen: Dictionary={};var components=0
	for a in adj:
		if seen.has(a):continue
		components+=1;var todo=[a];seen[a]=true
		while not todo.is_empty():
			var item=todo.pop_back()
			for other in adj[item]:
				if not seen.has(other):seen[other]=true;todo.append(other)
	return {"open_edges":open_edges,"components":components}

func directed_mismatches(part: Dictionary) -> int:
	var welded := {};var remap := PackedInt32Array();var counts := {};var directions := {}
	for v in part.vertices:
		var key := "%d,%d,%d" % [roundi(v.x*1e7),roundi(v.y*1e7),roundi(v.z*1e7)]
		if not welded.has(key):welded[key]=welded.size()
		remap.append(welded[key])
	for i in range(0,part.indices.size(),3):
		for j in 3:
			var a=remap[part.indices[i+j]];var b=remap[part.indices[i+(j+1)%3]]
			var key="%d,%d" % [mini(a,b),maxi(a,b)]
			counts[key]=counts.get(key,0)+1
			directions[key]=directions.get(key,0)+(1 if a<b else -1)
	var bad=0
	for key in counts:
		if counts[key]==2 and directions[key]!=0:bad+=1
	return bad
