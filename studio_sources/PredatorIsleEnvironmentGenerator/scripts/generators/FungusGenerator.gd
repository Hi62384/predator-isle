extends RefCounted
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const O = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/OrganicGeometry.gd")

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var p: Dictionary = G.bounded_params(G.params(definition,dna), {
		"height":Vector3(.05,30,.85), "count":Vector3(1,24,4),
		"cluster_count":Vector3(1,24,4), "cluster_density":Vector3(1,24,4),
		"cap_width":Vector3(.05,4,1), "cap_radius_ratio":Vector3(.05,2,.55),
		"luminescence":Vector3(0,4,0)})
	var name: String = G.label(definition)
	var rng: RandomNumberGenerator = G.rng_for(dna,3121)
	var q: int = G.quality(dna)
	var size := clampf(float(dna.get("size",1)),0.1,10)
	var damage := clampf(float(dna.get("damage",0)),0,1)
	var form := str(p.get("growth_form",""))
	if form.is_empty():
		form = "mushroom"
		if G.has_any(name,["shelf","bracket","covering wood","covering rock"]): form = "shelf"
		if G.has_any(name,["puffball","spore sac","fruiting bod"]): form = "puffball"
		if G.has_any(name,["coral","branching"]): form = "coral"
		if G.has_any(name,["mycelium","thread","network","mat","mold","strand"]): form = "mycelium"
		if G.has_any(name,["club","pillar","tower"]): form = "club"
	var stem_mat := G.biological_material(Color(0.65,0.57,0.40),"fiber",0.84)
	var cap_mat := G.biological_material(Color(0.47,0.19,0.075),"pores",0.72)
	var gill_mat := G.biological_material(Color(0.46,0.36,0.23),"fiber",0.92)
	if form == "puffball":
		cap_mat=G.biological_material(Color(.70,.66,.52),"pores",.96)
		cap_mat["normal_strength"]=.24
		gill_mat=G.biological_material(Color(.25,.20,.13),"pores",1.0)
	elif form == "coral":
		stem_mat=G.biological_material(Color(.68,.57,.34),"organic",.87)
		stem_mat["normal_strength"]=.13
		gill_mat=G.biological_material(Color(.78,.70,.48),"organic",.9)
		gill_mat["normal_strength"]=.10
	var luminous: bool = G.has_any(name,["biolumin","luminous","glow"]) or float(p.get("luminescence",0))>0
	if luminous:
		cap_mat.color = Color(0.09,0.53,0.48)
		gill_mat.color = Color(0.18,0.77,0.62)
		gill_mat.emission = Color(0.10,0.56,0.38)
		gill_mat.emission_energy = float(p.get("luminescence",1.4)) if float(p.get("luminescence",0))>0 else 1.4
	var stem := G.part("stalk_tissue",stem_mat)
	var cap := G.part("cap_surface",cap_mat)
	var gills := G.part("gills_and_pores",gill_mat)
	var spots := G.part("spore_tissue",G.biological_material(Color(0.79,0.71,0.50),"pores"))
	var count := clampi(int(p.get("cluster_count",1)),1,24)
	if form == "mycelium": count = mini(9+q*9,24)
	if form in ["shelf","coral"]: count = 3+q*2
	if form == "club": count = 5+q*2
	if G.has_any(name,["cluster","colon","garden"]): count = 4+q*2
	if "carpet" in name: count = 8+q*5
	count = clampi(int(p.get("count",p.get("cluster_count",p.get("cluster_density",count)))),1,24)
	# Bounded cluster roots prevent count × recursive detail from multiplying unchecked.
	# Normal catalog coral count (four) is untouched at every tier.
	if form == "coral": count = mini(count, int([8,9,11][q]))
	var h := float(p.get("height",0.85))*size
	if not p.has("height"):
		if "small" in name: h *= 0.43
		if "large" in name: h *= 1.7
		if "giant" in name: h *= 3.6
		if "tree" in name: h *= 1.5
	h *= .82+clampf(float(dna.get("variation",.5)),0,1)*.36
	h *= 1-damage*.2
	match form:
		"mycelium":
			_mycelium(stem,gills,name,h,size,q,rng,count)
		"coral":
			for i in count:
				var a := i*2.4
				_branch(stem,gills,Vector3(cos(a),0,sin(a))*h*.075,Vector3(cos(a)*.16,1,sin(a)*.16),h*rng.randf_range(.22,.30),h*.060,(1 if q==0 else (2 if count>4 else 3)),q,rng,h*.060)
		"shelf":
			for i in count:
				var center := Vector3(rng.randf_range(-.18,.18)*h,float(i)*h*.17,0)
				var radius := h*rng.randf_range(.42,.70)*float(p.get("cap_width",1.0))
				_cap(cap,gills,spots,center,radius,h*.15,12+q*8,q,rng,damage,PI*1.2,false)
		"puffball":
			for i in count:
				var a := i*2.4
				var center := Vector3(cos(a),0,sin(a))*sqrt(float(i))*h*.50
				var r := h*rng.randf_range(.25,.49)*float(p.get("cap_width",1.0))
				var first_vertex:int=cap.vertices.size()
				G.radial_profile(cap,center,[Vector2(0,0),Vector2(r*.4,r*.06),Vector2(r*.88,r*.33),Vector2(r,r*.72),Vector2(r*.91,r*1.15),Vector2(r*.60,r*1.46),Vector2(r*.14,r*1.6),Vector2(0,r*1.52)],16+q*8,a,.065)
				_tint_new_vertices(cap,first_vertex,rng.randf_range(.81,1.08),a)
				G.radial_profile(gills,center+Vector3.UP*r*1.53,[Vector2(0,-r*.045),Vector2(r*.09,-r*.025),Vector2(r*.16,0)],8,a,.05)
		"club":
			for i in count:
				var a := i*2.3999
				var length := h*rng.randf_range(.55,1.25)
				var points := G.curved_path(Vector3(cos(a),0,sin(a))*h*.22,Vector3.UP,length,Vector3(cos(a),0,sin(a))*length*.14,7+q*2,a)
				var radii := PackedFloat32Array()
				for j in points.size():
					var t := float(j)/(points.size()-1)
					radii.append(h*(.035+.075*pow(sin(PI*t),.7)))
				radii[-1] = h*.006
				G.tube(cap,points,radii,7+q*3,a,.08)
		_:
			for i in count:
				var a := i*2.399963+rng.randf_range(-.2,.2)
				var height := h*rng.randf_range(.38,1.17)
				var center := Vector3(cos(a),0,sin(a))*sqrt(float(i))*h*.48
				var cap_radius := height*float(p.get("cap_radius_ratio",.55))*float(p.get("cap_width",1.0))*rng.randf_range(.72,1.25)
				if "wide" in name: cap_radius *= 1.65
				if "tall" in name: cap_radius *= .55
				var points := G.curved_path(center,Vector3.UP,height,Vector3(cos(a),0,sin(a))*height*.15,5+q*2,a)
				var radii := PackedFloat32Array()
				for j in points.size():
					var t := float(j)/(points.size()-1)
					radii.append(height*(.075+.045*pow(1-t,3)+.028*pow(t,4))*(1+.07*sin(t*9+a)))
				var hollow: bool = "hollow" in name or bool(p.get("hollow",false))
				G.tube(stem,points,radii,7+q*3,a,.045,not hollow)
				if hollow:
					var inner := G.part("inner_stalk",gill_mat)
					var ir := radii.duplicate()
					for j in ir.size(): ir[j] *= .7
					G.tube(inner,points,ir,7+q*3,a,.025,false)
					for j in inner.normals.size(): inner.normals[j] = -inner.normals[j]
					for j in range(0,inner.indices.size(),3):
						var temp: int = inner.indices[j+1]
						inner.indices[j+1] = inner.indices[j+2]
						inner.indices[j+2] = temp
					_append(gills,inner)
				if damage < .94:
					var first_vertex:int=cap.vertices.size()
					# Far LOD retains every fruiting body and the complete cap profile,
					# but does not spend detail-slider tessellation on each small cap.
					var cap_sides:=10 if q==0 else (12+q*10+int(float(dna.get("detail",.5))*6)-(1 if q==1 else 0))
					_cap(cap,gills,spots,points[-1],cap_radius,cap_radius*rng.randf_range(.28,.62),cap_sides,q,rng,damage,TAU,rng.randf()<.3)
					_tint_new_vertices(cap,first_vertex,rng.randf_range(.72,1.08),a)
				# Attached annulus beneath cap, sculpted with a sagging curled rim.
				if q>0 and not "tall" in name:
					G.radial_profile(gills,points[points.size()-2],[Vector2(height*.08,0),Vector2(height*.17,-height*.035),Vector2(height*.19,-height*.08)],12+q*4,a,.13)
	if form == "mycelium":
		var minimum:=INF
		for part in [stem,gills]:
			for vertex:Vector3 in part.vertices:minimum=minf(minimum,vertex.y)
		if is_finite(minimum):
			for part in [stem,gills]:
				for i in part.vertices.size():part.vertices[i].y-=minimum
	return {"parts":G.clean_parts([stem,cap,gills,spots]),"components":[],"metadata":{"growth_form":form,"cluster_roots":count,"coral_branch_budget":"fine terminal forks for four or fewer roots; bounded colony detail otherwise","material_regions":["stalk","cap","gills","spores"],"luminous_tissue":luminous,"local_effect_hook":"spores" if G.has_any(name,["spore","giant"]) else "none","lod_quality":q,"generator_version":"botanical-2.2-bounded-foliage"}}

static func _cap(cap: Dictionary, gills: Dictionary, spots: Dictionary, center: Vector3, radius: float, height: float, sides: int, q: int, rng: RandomNumberGenerator, damage: float, extent: float, with_spots: bool) -> void:
	var phase := rng.randf()*TAU
	var arc := extent*(1.0-damage*.26)
	# Rolled lip -> domed crown; asymmetric radius harmonics break rotational symmetry.
	G.radial_profile(cap,center,[Vector2(radius*.90,-height*.08),Vector2(radius,0),Vector2(radius*.97,height*.18),Vector2(radius*.82,height*.54),Vector2(radius*.53,height*.85),Vector2(radius*.18,height),Vector2(0,height*1.015)],sides,phase,.09,arc)
	G.radial_profile(gills,center,[Vector2(radius*.12,-height*.12),Vector2(radius*.5,-height*.11),Vector2(radius*.9,-height*.08)],sides,phase,.09,arc)
	# Actual underside gill folds, not a color-only region. Ridge strips share rim.
	if q > 0:
		var count := 16+q*12
		for i in count:
			var angle := float(i)/count*arc-arc*.5
			var radial := Vector3(cos(angle),0,sin(angle))
			var tangent := Vector3(-sin(angle),0,cos(angle))
			var inner := center+radial*radius*.14-Vector3.UP*height*.1
			var outer := center+radial*radius*.89-Vector3.UP*height*.08
			var middle := center+radial*radius*.53-Vector3.UP*height*.24
			var ids := PackedInt32Array()
			ids.append(G.vertex(gills,inner,-Vector3.UP,Vector2(0,0)))
			ids.append(G.vertex(gills,middle-tangent*radius*.009,(-Vector3.UP-tangent).normalized(),Vector2(.5,0)))
			ids.append(G.vertex(gills,outer,-Vector3.UP,Vector2(1,0)))
			ids.append(G.vertex(gills,middle+tangent*radius*.009,(-Vector3.UP+tangent).normalized(),Vector2(.5,1)))
			G.quad(gills,ids[0],ids[1],ids[2],ids[3])
	if with_spots and q > 0:
		for i in range(6+q*5):
			var a := rng.randf()*arc-arc*.5
			var r := sqrt(rng.randf())*radius*.82
			var y := height*pow(maxf(0,1-pow(r/radius,2)),.65)
			var c := center+Vector3(cos(a)*r,y,sin(a)*r)
			var s := radius*rng.randf_range(.025,.055)
			G.radial_profile(spots,c,[Vector2(s,0),Vector2(s*.6,s*.18),Vector2(0,s*.27)],5,a,.2)

static func _mycelium(stem: Dictionary, gills: Dictionary, name: String, h: float, size: float, q: int, rng: RandomNumberGenerator, count: int) -> void:
	stem.material={"color":Color(.72,.70,.59),"roughness":.97,"pattern":"none"}
	gills.material={"color":Color(.61,.59,.48),"roughness":1.0,"pattern":"none"}
	var hanging:bool=G.has_any(name,["hanging","strand"])
	var radius:=h*.68
	var nodes:Array[Vector3]=[Vector3(0,.003*size,0)]
	# A connected growth graph with anastomosing links, not a few independent
	# centimetre-wide miniature tree trunks. Main cords are millimetric.
	var budget:int=[24,mini(60+count*2,80),mini(88+count*2,120)][q]
	for i in budget:
		var angle:=rng.randf()*TAU
		var reach:=sqrt(rng.randf())*radius
		var endpoint:=Vector3(cos(angle)*reach,.0025*size,sin(angle)*reach*.78)
		if hanging: endpoint=Vector3(endpoint.x,reach,endpoint.z*.22)
		var nearest:int=0;var best:=INF
		for j in nodes.size():
			var distance:=nodes[j].distance_squared_to(endpoint)
			if distance<best:best=distance;nearest=j
		var base:Vector3=nodes[nearest]
		var middle:=base.lerp(endpoint,.5)
		middle+=Vector3(rng.randf_range(-.018,.018)*h,0,rng.randf_range(-.018,.018)*h)
		var path:=G.curved_path(base,(endpoint-base).normalized(),base.distance_to(endpoint),middle-base.lerp(endpoint,.5),3+q,angle)
		# Exact endpoint makes links genuinely contact existing network nodes.
		path[0]=base;path[-1]=endpoint
		_thread_tube(stem,path,G.tapered_radii(size*rng.randf_range(.0011,.0024),path.size(),.48),3+q,q)
		nodes.append(endpoint)
		if i>5 and i%3==0:
			var alternate:int=rng.randi_range(1,nodes.size()-2)
			if nodes[alternate].distance_to(endpoint)<radius*.45:
				var link:=PackedVector3Array([endpoint,endpoint.lerp(nodes[alternate],.5)+Vector3(0,.0003*size,0),nodes[alternate]])
				_thread_tube(gills,link,G.tapered_radii(size*.0008,3,.8),3,q)
		for branch in [0,1]:
			var start:Vector3=path[1+branch]
			var twig_angle:=angle+rng.randf_range(-1.4,1.4)
			var tip:=start+Vector3(cos(twig_angle),0,sin(twig_angle))*h*rng.randf_range(.025,.09)
			var twig:=PackedVector3Array([start,start.lerp(tip,.5),tip])
			_thread_tube(gills,twig,G.tapered_radii(size*.0006,3,.12),3,q)

static func _thread_tube(part:Dictionary,points:PackedVector3Array,widths:PackedFloat32Array,sides:int,q:int) -> void:
	# Organic sweep has fixed topological winding and curvature-aware caliber;
	# generic per-face radial normal flips break short, tightly bent cords.
	var path:Array[Vector3]=[];var radii:Array[float]=[]
	for point:Vector3 in points:path.append(point)
	for width:float in widths:radii.append(width)
	if not part.has("colors"): part["colors"]=PackedColorArray()
	part["_organic_quality"]=q
	O.profile_cable(part,path,radii,sides)
	part.erase("_organic_quality")

static func _branch(stem: Dictionary, tips: Dictionary, base: Vector3, direction: Vector3, length: float, radius: float, depth: int, q: int, rng: RandomNumberGenerator, root_radius: float = .04) -> void:
	var path := G.curved_path(base,direction,length,Vector3.UP*length*.065,3+q,rng.randf()*TAU)
	G.branch_tube(stem,path,G.tapered_radii(radius,path.size(),.70),root_radius,q,0,.06,-1)
	if depth <= 0:
		G.radial_profile(tips,path[-1],[Vector2(radius*.45,-radius),Vector2(radius*.85,0),Vector2(radius*.45,radius),Vector2(0,radius*1.3)],6,0,.12)
		return
	var count := 2 if depth < 3 else 3
	for i in count:
		var a := rng.randf()*TAU
		var dir := (direction*.60+Vector3(cos(a)*.36,1,sin(a)*.36)).normalized()
		_branch(stem,tips,path[-1],dir,length*rng.randf_range(.67,.82),radius*.72,depth-1,q,rng,root_radius)

static func _append(target: Dictionary, source: Dictionary) -> void:
	var offset: int = target.vertices.size()
	target.vertices.append_array(source.vertices)
	target.normals.append_array(source.normals)
	target.uvs.append_array(source.uvs)
	for i in source.indices: target.indices.append(i+offset)

static func _tint_new_vertices(part:Dictionary,start:int,tint:float,phase:float) -> void:
	# Subtle actual per-fruiting-body variation; no extra surfaces/draw calls.
	if not part.has("colors"): part["colors"]=PackedColorArray()
	while part.colors.size()<start: part.colors.append(Color.WHITE)
	for i in range(start,part.vertices.size()):
		var p:Vector3=part.vertices[i]
		var mottling:=.95+.05*sin(p.x*17+phase)*sin(p.z*13-phase)
		var shade:=clampf(tint*mottling,0.0,1.0)
		part.colors.append(Color(shade,shade,shade,1))
