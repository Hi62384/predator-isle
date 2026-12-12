extends RefCounted
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var p: Dictionary = G.params(definition,dna)
	var name: String = G.label(definition)
	var rng: RandomNumberGenerator = G.rng_for(dna,5219)
	var q: int = G.quality(dna)
	var size := clampf(float(dna.get("size",1)),.1,10)
	var form := str(p.get("growth_form",""))
	if form.is_empty():
		form = "leaf_litter"
		if G.has_any(name,["twig","stick","branch","reed","stem"]): form = "twigs"
		if G.has_any(name,["bark","wood","chip","charcoal"]): form = "bark"
		if G.has_any(name,["seed","pod","acorn"]): form = "seed"
		if "petal" in name or "flower" in name: form = "petal"
		if "frond" in name: form = "frond"
		if "moss" in name: form = "moss"
	var body := G.part("organic_debris",G.biological_material(Color(.30,.19,.075),"bark"))
	var detail := G.part("fresh_breaks",G.biological_material(Color(.57,.39,.19),"rings"))
	var components: Array = []
	var amount := clampi(int(p.get("count",8))+q*4,1,40)
	if G.has_any(name,["pile","cluster","clippings"]): amount += 8
	if "acorn" in name and q==0: amount=mini(amount,5) # Preserve recognizable cups within Low debris target.
	# Keep intact grounded pieces, reducing only distant-LOD scatter density.
	if q==0 and "needle" in name: amount=mini(amount,4)
	if q==0 and "pod" in name: amount=mini(amount,7)
	var foliage := G.foliage_material(dna,Color(.48,.29,.07))
	var variation := clampf(float(dna.get("variation",.5)),0,1)
	body.material["scale"] = 3.0+float(dna.get("detail",.5))*9.0
	if form == "bark": body.material = G.oak_bark_material(dna)
	if "acorn" in name:
		body.material = G.biological_material(Color(.34,.17,.065),"wood",.62)
		detail.material = G.biological_material(Color(.24,.18,.11),"bark",.96)
	var component_sources: Dictionary = {}
	var grounded_items := 0
	for i in amount:
		var body_start: int = body.vertices.size()
		var detail_start: int = detail.vertices.size()
		var component_start: int = components.size()
		var a := rng.randf()*TAU
		var heading := rng.randf()*TAU
		var r := sqrt(rng.randf())*size*.6
		if "acorn" in name: r *= .28
		var origin := Vector3(cos(a)*r,0,sin(a)*r)
		var scale := size*rng.randf_range(.12,.30)*(.7+variation*.6)*(1-clampf(float(dna.get("damage",0)),0,1)*.4)
		match form:
			"twigs":
				var direction := Vector3(cos(heading),rng.randf_range(.03,.12),sin(heading)).normalized()
				var path := G.curved_path(origin,direction,scale*2,Vector3(0,scale*.10,scale*.12),4,a)
				G.tube(body,path,G.tapered_radii(scale*.045,5,.25),4+q,a,.07)
				if i%2 == 0:
					G.tube(body,G.curved_path(path[2],direction.rotated(Vector3.UP,.7),scale*.6,Vector3.UP*scale*.1,3,a),G.tapered_radii(scale*.022,4,.05),4,a,0)
			"bark":
				_bark_chip(body,detail,origin,heading,scale,q,a)
				if "charcoal" in name: body.material.color = Color(.06,.047,.035)
			"seed":
				var radius := scale*.17
				if "acorn" in name:
					radius = size*rng.randf_range(.007,.012)*10.0 # Work in decimetres to retain tiny stem triangles.
					var height := radius*1.7
					G.radial_profile(body,Vector3.ZERO,[Vector2(0,0),Vector2(radius*.5,height*.07),Vector2(radius*.88,height*.28),Vector2(radius,height*.65)],7+q*2,a,0)
					G.radial_profile(detail,Vector3.ZERO,[Vector2(radius,height*.65),Vector2(radius*1.09,height*.70),Vector2(radius*1.06,height*.84),Vector2(radius*.78,height*.98),Vector2(radius*.18,height*1.04),Vector2(radius*.12,height*1.16),Vector2(0,height*1.18)],7+q*2,a,0)
					var rotation := G.basis_y(Vector3(cos(heading),rng.randf_range(.15,.65),sin(heading)),a)
					for index in range(body_start,body.vertices.size()):
						body.vertices[index] = rotation*(body.vertices[index]/10.0)+origin
						body.normals[index] = rotation*body.normals[index]
					for index in range(detail_start,detail.vertices.size()):
						detail.vertices[index] = rotation*(detail.vertices[index]/10.0)+origin
						detail.normals[index] = rotation*detail.normals[index]
				else: G.radial_profile(body,origin,[Vector2(0,0),Vector2(radius*.65,radius*.05),Vector2(radius,radius*.6),Vector2(radius*.82,radius*1.4),Vector2(radius*.35,radius*1.9),Vector2(0,radius*2.3)],6+q*3,a,.08)
				if "pod" in name:
					G.tube(detail,G.curved_path(origin,Vector3(cos(a),.2,sin(a)),scale*.6,Vector3.UP*scale*.1,3,a),G.tapered_radii(radius*.7,4,.03),5,a,.12)
			"moss":
				for j in range(3+q):
					var direction := Vector3(cos(a+j)*.3,1,sin(a+j)*.3)
					G.tube(body,G.curved_path(origin,direction,scale*.35,Vector3.ZERO,3,a),G.tapered_radii(scale*.07,4,.005),4,a,.05)
				body.material.color = Color(.18,.29,.055)
			_:
				var id := "leaf_oak"
				foliage = G.oak_foliage_material(dna)
				foliage.color = Color(.85,.25,.10)
				scale *= .65
				if "needle" in name:
					id = "leaf_needle"
					foliage = G.foliage_material(dna,Color(.36,.24,.08))
				if form == "petal":
					id = "petal"
					foliage = G.foliage_material(dna,Color(.66,.25,.28))
				if form == "frond":
					id = "leaf_palm"; scale *= 3.0
					foliage = G.foliage_material(dna,Color(.48,.29,.07))
				if form == "petal": foliage.color = Color(.66,.25,.28)
				G.component(components,id,origin,Vector3(cos(heading),rng.randf_range(.03,.12),sin(heading)),Vector3.ONE*scale,PI+rng.randf_range(-.18,.18),foliage)
		# Settle each actual piece, not a guessed center or an index-based floating offset.
		var lowest := INF
		for index in range(body_start,body.vertices.size()): lowest=minf(lowest,body.vertices[index].y)
		for index in range(detail_start,detail.vertices.size()): lowest=minf(lowest,detail.vertices[index].y)
		if lowest < INF:
			for index in range(body_start,body.vertices.size()): body.vertices[index].y-=lowest
			for index in range(detail_start,detail.vertices.size()): detail.vertices[index].y-=lowest
			grounded_items+=1
		for index in range(component_start,components.size()):
			var instance:Dictionary=components[index]
			var id:String=instance.component_id
			if not component_sources.has(id):component_sources[id]=_component_vertices(id)
			var vertices:PackedVector3Array=component_sources[id]
			if vertices.is_empty():continue # External non-OBJ replacements need caller surface placement.
			var transform:Transform3D=instance.transform
			var minimum:=INF
			for vertex in vertices:minimum=minf(minimum,(transform*vertex).y)
			transform.origin.y-=minimum
			instance.transform=transform
			grounded_items+=1
	var compacted := G.compact_foliage(components)
	var parts: Array = G.clean_parts([body,detail])
	parts.append_array(compacted.parts)
	return {"parts":parts,"components":compacted.components,"metadata":{"growth_form":form,"scatter_count":amount,"individually_grounded_items":grounded_items,"grounding":"actual piece minimum on local Y=0; custom non-OBJ components retain caller placement","collision_recommendation":"none_until_promoted","lod_quality":q,"generator_version":"debris-3.0", "acorn_cup": "acorn" in name, "bark_closed_slab":form=="bark","component_source":"original simple botanical templates; no realistic shell/anatomy substitutes"}}

static func _component_vertices(id:String) -> PackedVector3Array:
	var registry=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd").new()
	var path:String=registry.component_path(id)
	if path.get_extension().to_lower()!="obj":return PackedVector3Array()
	if not FileAccess.file_exists(path):
		if FileAccess.file_exists(path+".txt"):path+=".txt"
		elif ResourceLoader.exists(path):
			# Packed imports may retain the ArrayMesh without the original OBJ text.
			var mesh=load(path)
			var imported:=PackedVector3Array()
			if mesh is Mesh:
				for surface in mesh.get_surface_count():
					var arrays:Array=mesh.surface_get_arrays(surface)
					if arrays[Mesh.ARRAY_VERTEX]!=null:imported.append_array(arrays[Mesh.ARRAY_VERTEX])
			return imported
		else:return PackedVector3Array()
	var result:=PackedVector3Array()
	for line in FileAccess.get_file_as_string(path).split("\n"):
		if not line.begins_with("v "):continue
		var values=line.split(" ",false)
		if values.size()>=4:result.append(Vector3(float(values[1]),float(values[2]),float(values[3])))
	return result

static func _bark_chip(top:Dictionary, underside:Dictionary, origin:Vector3, angle:float, length:float, quality:int, phase:float) -> void:
	# Closed curled bark shard: textured outer face, exposed wood sides and back.
	var rows := 3+quality
	var columns := 2
	var width := length*.40
	var thickness := maxf(.0015,length*.025)
	var basis := Basis(Vector3.UP,angle)
	var points:Array[Vector3]=[]
	for j in range(rows+1):
		var v:=float(j)/rows
		for k in range(columns+1):
			var u:=float(k)/columns
			var x:=(u-.5)*width*(.8+.2*sin(v*PI+phase))
			var y:=width*.35*pow((u-.5)*2,2)+length*.06*sin(v*PI)
			points.append(origin+basis*Vector3(x,y,v*length))
	for j in rows:
		for k in columns:
			var a:=j*(columns+1)+k
			var b:=a+1
			var c:=b+columns+1
			var d:=a+columns+1
			_chip_quad(top,[points[a],points[b],points[c],points[d]],Vector3.UP,phase)
			_chip_quad(underside,[points[a]-Vector3.UP*thickness,points[b]-Vector3.UP*thickness,points[c]-Vector3.UP*thickness,points[d]-Vector3.UP*thickness],Vector3.DOWN,phase)
	var rim:Array[int]=[]
	for k in range(columns+1):rim.append(k)
	for j in range(1,rows+1):rim.append(j*(columns+1)+columns)
	for k in range(columns-1,-1,-1):rim.append(rows*(columns+1)+k)
	for j in range(rows-1,0,-1):rim.append(j*(columns+1))
	for i in rim.size():
		var a:=points[rim[i]]
		var b:=points[rim[(i+1)%rim.size()]]
		var normal:=Vector3.UP.cross(b-a).normalized()
		_chip_quad(underside,[a,b,b-Vector3.UP*thickness,a-Vector3.UP*thickness],normal,phase)

static func _chip_quad(part:Dictionary, points:Array, desired:Vector3, offset:float) -> void:
	var normal:Vector3=(points[1]-points[0]).cross(points[2]-points[0]).normalized()
	if normal.dot(desired)<0:normal=-normal
	var ids:Array[int]=[]
	for point in points:ids.append(G.vertex(part,point,normal,Vector2(point.x,point.z)*2+Vector2(offset,offset)))
	G.quad(part,ids[0],ids[1],ids[2],ids[3])
