extends RefCounted
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const Understory = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/UnderstoryGeometry.gd")
const Cactus = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/CactusGeometry.gd")

static func generate_banana(definition: Dictionary, dna: Dictionary) -> Dictionary:
	return preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BananaGeometry.gd").generate(definition,dna)

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	if "banana" in G.label(definition): return generate_banana(definition,dna)
	var p: Dictionary = G.bounded_params(G.params(definition,dna), {
		"height":Vector3(.05,30,.85), "density":Vector3(.15,2.5,1),
		"blade_count":Vector3(4,120,28), "branch_count":Vector3(3,18,7),
		"blade_width":Vector3(.001,.5,.035), "blade_curvature":Vector3(0,2,.4),
		"leaf_size":Vector3(.01,2,.28), "wind_response":Vector3(0,2,.65),
		"seed_head_probability":Vector3(0,1,.2), "age":Vector3(0,1,.5)})
	p["blade_count"] = clampi(int(float(p.get("blade_count",28))*clampf(float(p.get("density",1)),.15,2.5)),4,120)
	p["branch_count"] = clampi(int(float(p.get("branch_count",7))*clampf(float(p.get("density",1)),.15,2.5)),3,18)
	var name: String = G.label(definition)
	var rng: RandomNumberGenerator = G.rng_for(dna,2099)
	var q: int = G.quality(dna)
	var form := str(p.get("growth_form",""))
	if form.is_empty(): form = _form(name)
	var size := clampf(float(dna.get("size",1)),0.1,10)
	var damage := clampf(float(dna.get("damage",0)),0,1)
	var age := clampf(float(p.get("age",.5)),0,1)
	var foliage: Dictionary = G.foliage_material(dna)
	foliage.color = (foliage.color as Color).lerp(Color(.48,.35,.12),maxf(0,age-.75)*2.8)
	foliage["scale"] = 3.0+float(dna.get("detail",.5))*9.0
	if G.has_any(name,["dry","dead","yellow","savanna"]): foliage.color = Color(0.54,0.42,0.15)
	if G.has_any(name,["frost","snow"]): foliage.color = Color(0.62,0.72,0.57)
	var stems := G.part("living_stems",G.biological_material(Color(0.24,0.31,0.065),"fiber"))
	var blades := G.part("folded_blades",foliage)
	var heads := G.part("seeds_and_flower_centers",G.biological_material(Color(0.44,0.29,0.07),"pores"))
	var components: Array = []
	var construction: Dictionary = {}
	var variation := clampf(float(dna.get("variation",.5)),0,1)
	var h := float(p.get("height",0.85))*size*(.8+variation*.4)*(1-damage*.18)*(.55+.9*age)
	if form in ["shrub","agave","succulent","broadleaf","moss","ground_cover"] or (form == "grass" and not G.has_any(name,["cattail","reed","sedge","wheat","oats"])):
		return Understory.generate(name,form,p,dna,h,size,q,rng)
	match form:
		"grass", "reed", "moss", "ground_cover":
			_grass(stems,blades,heads,components,name,p,h,size,q,rng,foliage,damage)
		"shrub":
			_shrub(stems,heads,components,name,p,h,size,q,rng,foliage,damage)
		"flower", "herb":
			_flowers(stems,heads,components,name,h,size,q,rng,foliage,damage,p)
		"fern":
			_fern(stems,components,name,h,size,q,rng,foliage)
		"cactus":
			construction = _cactus(stems,heads,name,h,size,q,rng)
		"agave", "succulent":
			_rosette(stems,blades,components,name,h,size,q,rng,foliage)
		"aquatic", "kelp", "algae":
			_aquatic(stems,blades,components,name,form,h,size,q,rng,foliage)
		_:
			_broadleaf(stems,components,name,h,size,q,rng,foliage)
	var leaf_scale := clampf(float(p.get("leaf_size",.28))/.28,.2,3)
	for item in components:
		item.transform.basis = item.transform.basis.scaled_local(Vector3.ONE*leaf_scale)
	# Surface-detail changes the authored foliage's material vein frequency, not a false density promise.
	for part in [stems,blades,heads]:
		if form != "cactus": part.material["scale"] = 3.0+float(dna.get("detail",.5))*9.0
	var compact: Dictionary = G.compact_foliage(components)
	var parts := G.clean_parts([stems,blades,heads])
	parts.append_array(compact.parts)
	return {"parts":parts,"components":compact.components,"metadata":{"construction":construction,"growth_form":form,"foliage_instances_compacted":compact.compiled_instances,"age":age,"wind_response":clampf(float(p.get("wind_response",.65)),0,2),"wind_rest_direction":Vector3.RIGHT,"wind_mode":"coherent rest-bend; susceptibility metadata for host wind shader, not a global weather system","component_source":"original authored low-poly botanical templates","lod_quality":q,"placement":"water_relative" if form in ["aquatic","kelp","algae"] else "ground","generator_version":"botanical-2.2-bounded-foliage"}}

static func _form(name: String) -> String:
	if G.has_any(name,["grass","sedge","cattail","reed","oats","wheat"]): return "grass"
	if G.has_any(name,["bush","shrub","bramble","sagebrush","rabbitbrush","rhododendron","azalea","hibiscus"]): return "shrub"
	if G.has_any(name,["fern","bracken"]): return "fern"
	if G.has_any(name,["cactus","cacti","prickly"]): return "cactus"
	if G.has_any(name,["agave","aloe","yucca","succulent","bromeliad","air plant"]): return "agave"
	if G.has_any(name,["kelp","seaweed"]): return "kelp"
	if G.has_any(name,["aquatic","water lil","duckweed","hyacinth","algae"]): return "aquatic"
	if G.has_any(name,["moss","liverwort","ground-cover","cushion"]): return "moss"
	if G.has_any(name,["flower","daisy","poppy","dandelion","buttercup","clover","thistle","nettle","herb","plantain","orchid","heliconia","bird-of-paradise","thrift","cotton"]): return "flower"
	return "broadleaf"

static func _grass(stems: Dictionary, blades: Dictionary, heads: Dictionary, components: Array, name: String, p: Dictionary, h: float, size: float, q: int, rng: RandomNumberGenerator, foliage: Dictionary, damage: float) -> void:
	var count := clampi(int(p.get("blade_count",28))+q*16,8,120)
	var reed: bool = G.has_any(name,["cattail","reed","sedge"])
	var ground: bool = G.has_any(name,["moss","liverwort","ground","cushion"])
	if not p.has("height"):
		if G.has_any(name,["short","alpine","sparse"]): h *= 0.48
		if G.has_any(name,["tall","elephant","tropical","reed","cattail"]): h *= 2.0
	if ground: h *= 0.15
	for i in count:
		var angle := rng.randf()*TAU
		var base := Vector3(cos(angle),0,sin(angle))*sqrt(rng.randf())*size*0.30
		var height := h*rng.randf_range(0.50,1.12)*(1.0-damage*0.78)
		var lean := Vector3(cos(angle),0,sin(angle))*height*rng.randf_range(0.2,0.65)*float(p.get("blade_curvature",.4))/.4
		lean += Vector3.RIGHT*height*clampf(float(p.get("wind_response",.65)),0,2)*.18
		var points := G.curved_path(base,Vector3.UP,height,lean,3+q,angle)
		var widths := PackedFloat32Array()
		for j in points.size():
			var t := float(j)/(points.size()-1)
			widths.append(size*float(p.get("blade_width",.035))*(.63 if reed else .8)*pow(1.0-t,0.72)+size*0.0004)
		G.ribbon(blades,points,widths,angle)
		if reed or (rng.randf()<float(p.get("seed_head_probability",.2))*lerpf(.1,1.6,float(p.get("age",.5))) and G.has_any(name,["seed","wheat","oats","meadow"])):
			G.tube(stems,points,G.tapered_radii(size*0.008,points.size(),0.45),4,0,0)
			var tip: Vector3 = points[-1]
			if "cattail" in name:
				# Seed head scales with its stalk, not a fixed quarter-metre club.
				var head_length:float=height*.23
				var head_radius:float=head_length*.085
				heads.material=G.biological_material(Color(.25,.14,.055),"pores",.94)
				G.radial_profile(heads,tip,[Vector2(0,0),Vector2(head_radius*.65,head_length*.03),Vector2(head_radius,head_length*.08),Vector2(head_radius,head_length*.90),Vector2(head_radius*.65,head_length*.97),Vector2(0,head_length)],6+q*2,angle,0)
			else:
				for j in range(3+q):
					var dir := Vector3(cos(j*2.4+angle)*0.4,0.8,sin(j*2.4+angle)*0.4).normalized()
					G.component(components,"leaf_lance",tip+Vector3.UP*float(j)*size*0.035,dir,Vector3.ONE*size*0.16,0,{"color":Color(0.57,0.43,0.13),"double_sided":true,"roughness":0.9})
		if ground and i%2 == 0:
			G.component(components,"leaf_lobed",points[-1],Vector3(cos(angle),0.1,sin(angle)),Vector3.ONE*size*0.12,0,foliage)

static func _shrub(stems: Dictionary, heads: Dictionary, components: Array, name: String, p: Dictionary, h: float, size: float, q: int, rng: RandomNumberGenerator, foliage: Dictionary, damage: float) -> void:
	var dead: bool = G.has_any(name,["dead","burned"])
	var n := clampi(int(p.get("branch_count",7))+q*2,4,int([8,12,15][q]))
	if "large" in name: h *= 1.5
	if "alpine" in name or "dwarf" in name: h *= 0.55
	stems.material = G.biological_material(Color(0.25,0.18,0.09),"bark")
	for i in n:
		var a := i*2.399963
		var dir := Vector3(cos(a)*0.42,rng.randf_range(0.7,1),sin(a)*0.42).normalized()
		var length := h*rng.randf_range(0.65,1.1)
		var branch := G.curved_path(Vector3.ZERO,dir,length,Vector3(cos(a),0,sin(a))*length*0.3,4+q,a)
		G.branch_tube(stems,branch,G.tapered_radii(size*0.025,branch.size(),0.04),size*.08,q,a,0.07)
		for j in range(2,branch.size()):
			var origin: Vector3 = branch[j]
			var twig_dir := Vector3(cos(a+j*1.7),0.35,sin(a+j*1.7)).normalized()
			var twig := G.curved_path(origin,twig_dir,length*0.33,Vector3.UP*length*0.10,3,a)
			G.branch_tube(stems,twig,G.tapered_radii(size*0.009,4,0.04),size*.08,q,a,0)
			if not dead:
				for k in range(3+q*2):
					if rng.randf() < damage*0.7: continue
					var t := float(k+1)/(4+q*2)
					var at: Vector3 = origin.lerp(twig[-1],t)
					var leaf_dir := twig_dir.rotated(Vector3.UP,(1 if k%2==0 else -1)*0.8)+Vector3.UP*0.3
					G.component(components,"leaf_lance" if "sage" in name else "leaf_ovate",at,leaf_dir,Vector3.ONE*size*rng.randf_range(0.16,0.26),rng.randf_range(-0.4,0.4),foliage)
			if G.has_any(name,["berry","flower","hibiscus","azalea","rhododendron"]):
				var tip: Vector3 = twig[-1]
				if "berry" in name:
					G.radial_profile(heads,tip,[Vector2(0,-0.03*size),Vector2(0.035*size,-0.02*size),Vector2(0.042*size,0.01*size),Vector2(0.025*size,0.035*size),Vector2(0,0.04*size)],6+q*2,a,0.05)
					heads.material = G.biological_material(Color(0.31,0.035,0.10),"smooth",0.48)
				else:
					_flower_head(heads,components,tip,size*0.16,5,rng,{"color":Color.from_string(str(p.get("flower_color","#c4386b")),Color(.77,.22,.42)),"double_sided":true,"roughness":0.72})

static func _flowers(stems: Dictionary, heads: Dictionary, components: Array, name: String, h: float, size: float, q: int, rng: RandomNumberGenerator, foliage: Dictionary, damage: float, p: Dictionary) -> void:
	var color := Color(0.83,0.75,0.40)
	var petals := 7
	if "daisy" in name: color = Color(0.95,0.92,0.80); petals = 12
	if "poppy" in name: color = Color(0.78,0.055,0.02); petals = 5
	if G.has_any(name,["buttercup","dandelion"]): color = Color(0.95,0.68,0.035); petals = 10 if "dandelion" in name else 5
	if G.has_any(name,["clover","thistle","orchid","alpine","thrift"]): color = Color(0.60,0.22,0.62)
	if p.has("flower_color"):
		color = p.flower_color if p.flower_color is Color else Color.from_string(str(p.flower_color),color)
	var petal_mat := {"color":color,"double_sided":true,"roughness":0.69,"pattern":"leaf"}
	var n := 3+q*2
	for i in n:
		var a := i*2.399963
		var base := Vector3(cos(a),0,sin(a))*sqrt(rng.randf())*size*0.28
		var length := h*rng.randf_range(0.55,1.1)*(1-damage*0.7)
		var path := G.curved_path(base,Vector3.UP,length,Vector3(cos(a),0,sin(a))*size*0.17,4+q,a)
		G.tube(stems,path,G.tapered_radii(size*0.009,path.size(),0.45),4+q,a,0)
		for j in range(1,4):
			var origin: Vector3 = path[mini(j,path.size()-2)]
			var direction := Vector3(cos(a+j*2.4),0.23,sin(a+j*2.4))
			G.component(components,"leaf_lobed" if "dandelion" in name else "leaf_lance",origin,direction,Vector3.ONE*size*0.24,0,foliage)
		if rng.randf() > damage*0.85:
			_flower_head(heads,components,path[-1],size*rng.randf_range(0.10,0.18),petals,rng,petal_mat)
		if G.has_any(name,["heliconia","bird-of-paradise"]):
			for j in range(4):
				G.component(components,"petal",path[-1]-Vector3.UP*j*size*0.08,Vector3(1,0.4+j*0.1,0).rotated(Vector3.UP,a+j*0.3),Vector3(size*0.35,size*0.4,size*0.25),0,{"color":Color(0.95,0.24,0.035),"double_sided":true})

static func _flower_head(heads: Dictionary, components: Array, center: Vector3, radius: float, count: int, rng: RandomNumberGenerator, material: Dictionary) -> void:
	var phase := rng.randf()*TAU
	G.radial_profile(heads,center,[Vector2(0,-radius*0.14),Vector2(radius*0.28,-radius*0.10),Vector2(radius*0.32,radius*0.08),Vector2(radius*0.16,radius*0.19),Vector2(0,radius*0.22)],8,phase,0.05)
	for j in count:
		var angle := TAU*j/count+phase
		var direction := Vector3(cos(angle),rng.randf_range(0.03,0.28),sin(angle)).normalized()
		G.component(components,"petal",center,direction,Vector3(radius*0.95,radius,radius),0,material)

static func _fern(stems: Dictionary, components: Array, name: String, h: float, size: float, q: int, rng: RandomNumberGenerator, foliage: Dictionary) -> void:
	# The existing original pinnule mask carries the same detail at every tier;
	# high quality spends its budget on additional curved fronds, not 88-triangle pinnae.
	foliage["albedo_texture_path"] = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/fern_pinna.png"
	foliage["alpha_scissor"] = .38
	foliage["color"] = Color(.68,.78,.63)
	var palette: Array = G.foliage_palette(foliage)
	if "giant" in name: h *= 2.0
	var base := Vector3.ZERO
	if "tree" in name:
		base.y = h*1.2
		G.tube(stems,G.curved_path(Vector3.ZERO,Vector3.UP,base.y,Vector3(size*0.05,0,0),6,0),G.tapered_radii(size*0.14,7,0.6),8+q*2,0,0.15)
	for i in range(4 if q == 0 else 6+q*2):
		var a := i*2.399963+rng.randf_range(-0.15,0.15)
		var length := h*rng.randf_range(0.7,1.2)
		var dir := Vector3(cos(a)*0.6,rng.randf_range(.65,.95),sin(a)*0.6).normalized()
		var path := G.curved_path(base,dir,length,Vector3(cos(a)*0.5,-rng.randf_range(.4,.6),sin(a)*0.5)*length,6 if q == 0 else 10+q*5,a)
		G.tube(stems,path,G.tapered_radii(size*0.013,path.size(),0.03),4,a,0)
		for j in range(1,path.size()-1):
			var t := float(j)/(path.size()-1)
			var leaflet := length*0.29*pow(sin(PI*t),0.7)
			var tangent := (path[j+1]-path[j-1]).normalized()
			var side := Vector3(-sin(a),0,cos(a))
			for sign in [-1,1]:
				var length_variation := rng.randf_range(.89,1.10)
				G.component(components,"leaf_fern_card",path[j],side*sign+tangent*0.27,Vector3(leaflet*rng.randf_range(1.0,1.18),leaflet*length_variation,leaflet),rng.randf_range(-.12,.12),palette[rng.randi_range(0,2)])

static func _broadleaf(stems: Dictionary, components: Array, name: String, h: float, size: float, q: int, rng: RandomNumberGenerator, foliage: Dictionary) -> void:
	for i in range(5+q*3):
		var a := i*2.399963
		var direction := Vector3(cos(a)*0.45,rng.randf_range(0.7,1),sin(a)*0.45).normalized()
		var length := h*rng.randf_range(0.45,0.9)
		var path := G.curved_path(Vector3.ZERO,direction,length,Vector3(cos(a),0,sin(a))*length*0.2,4,a)
		G.tube(stems,path,G.tapered_radii(size*0.013,5,0.6),4+q,a,0)
		var leaf_direction := Vector3(cos(a),rng.randf_range(-0.1,0.35),sin(a))
		var leaf_id := "leaf_lobed" if G.has_any(name,["monstera","philodendron"]) else "leaf_ovate"
		G.component(components,leaf_id,path[-1],leaf_direction,Vector3.ONE*length*0.9,0,foliage)

static func _rosette(stems: Dictionary, blades: Dictionary, components: Array, name: String, h: float, size: float, q: int, rng: RandomNumberGenerator, foliage: Dictionary) -> void:
	var n := 10+q*6
	for i in n:
		var a := i*2.399963
		var t := float(i)/n
		var length := h*lerpf(1.2,0.45,t)*rng.randf_range(0.9,1.08)
		var dir := Vector3(cos(a)*(1-t*0.6),0.20+t*0.9,sin(a)*(1-t*0.6)).normalized()
		var points := G.curved_path(Vector3.UP*t*size*0.05,dir,length,Vector3.DOWN*length*0.15,5+q,a)
		var widths := PackedFloat32Array()
		for j in points.size():
			var u := float(j)/(points.size()-1)
			widths.append((0.03+sin(PI*u)*0.08)*size*(1.0-u)+0.0008)
		G.ribbon(blades,points,widths,a)
	if "yucca" in name:
		var path := G.curved_path(Vector3.ZERO,Vector3.UP,h*1.7,Vector3(size*0.03,0,0),6,0)
		G.tube(stems,path,G.tapered_radii(size*0.035,7,0.2),6,0,0.04)
		for j in range(3,7):
			_flower_head(stems,components,path[j],size*0.10,5,rng,{"color":Color(0.90,0.89,0.67),"double_sided":true})
	if "bromeliad" in name:
		for i in 6:
			G.component(components,"petal",Vector3.UP*h*0.18,Vector3(cos(i),1,sin(i)),Vector3.ONE*h*0.55,0,{"color":Color(0.78,0.10,0.13),"double_sided":true})

static func _cactus(stems: Dictionary, heads: Dictionary, name: String, h: float, size: float, q: int, rng: RandomNumberGenerator) -> Dictionary:
	return Cactus.build(stems,heads,name,h,size,q,rng)

static func _aquatic(stems: Dictionary, blades: Dictionary, components: Array, name: String, form: String, h: float, size: float, q: int, rng: RandomNumberGenerator, foliage: Dictionary) -> void:
	if form == "kelp" or G.has_any(name,["kelp","seaweed"]):
		for i in range(4+q*2):
			var a := i*2.4
			var path := G.curved_path(Vector3(cos(a),0,sin(a))*size*0.13,Vector3.UP,h*rng.randf_range(1.2,2.2),Vector3(cos(a),0,sin(a))*h*.4,7+q*2,a)
			G.tube(stems,path,G.tapered_radii(size*0.014,path.size(),0.13),5,a,0.05)
			for j in range(2,path.size()):
				G.component(components,"leaf_lance",path[j],Vector3(cos(a+j),0.6,sin(a+j)),Vector3.ONE*size*0.48,j,foliage)
	else:
		var duck: bool = "duckweed" in name
		for i in range(8+q*6):
			var a := rng.randf()*TAU
			var radius := size*rng.randf_range(0.35,0.75)
			var c := Vector3(cos(a)*radius,0.012+float(i)*0.0006,sin(a)*radius)
			var leaf_size := size*(0.12 if duck else rng.randf_range(0.27,0.43))
			# A cupped, split lily pad is a radial surface with an open wedge, not a water plane.
			G.radial_profile(blades,c,[Vector2(0,0),Vector2(leaf_size*.45,-leaf_size*.025),Vector2(leaf_size,leaf_size*.02)],10+q*4,a,0.08,TAU*0.92)
			if i == 0 and G.has_any(name,["lil","hyacinth"]):
				_flower_head(stems,components,c+Vector3.UP*size*.08,size*.16,8,rng,{"color":Color(0.84,0.53,0.76),"double_sided":true})

static func _append(target: Dictionary, source: Dictionary) -> void:
	var offset: int = target.vertices.size()
	target.vertices.append_array(source.vertices)
	target.normals.append_array(source.normals)
	target.uvs.append_array(source.uvs)
	for i in source.indices: target.indices.append(i+offset)
