extends RefCounted
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const W = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/WoodyJunctionGeometry.gd")
const S = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeSpeciesProfiles.gd")
const V = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeVariantDetails.gd")
const B = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PerformanceBudgets.gd")

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var p: Dictionary = G.bounded_params(S.apply(definition,dna), {
		"height":Vector3(.1,80,7), "trunk_radius":Vector3(.01,8,.26),
		"trunk_curvature":Vector3(0,.6,.08), "curve":Vector3(0,3,1),
		"branch_count":Vector3(2,40,18), "branch_angle":Vector3(.15,1.5,.75),
		"branch_angle_degrees":Vector3(9,86,43), "branch_length":Vector3(.05,40,2.8),
		"canopy_density":Vector3(0,2,1), "leaf_density":Vector3(0,2,1),
		"leaf_size":Vector3(.01,4,.48), "root_density":Vector3(0,14,6),
		"buttress_intensity":Vector3(0,1,.1), "age":Vector3(.05,1,.65),
		"damage_level":Vector3(0,1,0), "trunk_taper":Vector3(.2,2,.82)})
	var name: String = G.label(definition)
	if "banana" in name or "banana" in str(p.get("species","")).to_lower():
		return load("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/PlantGenerator.gd").generate_banana(definition,dna)
	var species_override: bool = dna.get("params",{}).has("species")
	if species_override: name = str(p.species).replace("_"," ").to_lower()
	var rng: RandomNumberGenerator = G.rng_for(dna,1057)
	var q: int = G.quality(dna)
	var form := str(p.get("growth_form", ""))
	if species_override: form = ""
	if form.is_empty():
		form = "deciduous"
		if G.has_any(name,["pine","spruce","fir","conifer"]): form = "conifer"
		if G.has_any(name,["palm","banana","papaya"]): form = "palm"
		if "acacia" in name: form = "acacia"
		if "baobab" in name: form = "baobab"
		if "willow" in name: form = "willow"
		if G.has_any(name,["mangrove","wetland roots"]): form = "mangrove"
		if "bamboo" in name: form = "bamboo"
	var dead: bool = G.has_any(name,["dead","burned","charred","leafless","petrified"]) or bool(p.get("dead",false)) or not bool(p.get("alive",true))
	var damage := clampf(maxf(float(dna.get("damage",0)),float(p.get("damage_level",0))),0,1)
	var size := clampf(float(dna.get("size",1)),0.1,10)
	var variation := clampf(float(dna.get("variation",0.5)),0,1)
	var age := clampf(float(p.get("age",.65)),.05,1)
	var adaptation := str(p.get("environmental_adaptation","")).to_lower()
	var h := float(p.get("height",7.0))*size*rng.randf_range(0.9,1.13)
	h *= lerpf(.6,1.15,age)
	if not p.has("height"):
		if G.has_any(name,["giant","rainforest"]): h *= 1.55
		if G.has_any(name,["young","sapling","dwarf"]): h *= 0.46
	var radius := float(p.get("trunk_radius",0.26))*size
	if form != "palm": radius *= lerpf(.5,1.27,age)
	if form == "baobab" and not p.has("trunk_radius"): radius *= 3.5
	var bark_color := Color(.30,.28,.245)
	if "birch" in name: bark_color = Color(0.73,0.70,0.60)
	if str(p.get("species_key","")) == "beech": bark_color = Color(.49,.48,.45)
	if G.has_any(name,["charred","burned"]): bark_color = Color(0.075,0.055,0.04)
	if "petrified" in name: bark_color = Color(0.39,0.35,0.30)
	var wood := G.part("trunk_and_branches",G.biological_material(bark_color,"bark"))
	wood.material.scale = 1.65
	if str(p.get("species_key","")) == "beech": wood.material.normal_strength = .10
	if str(p.get("species_key","")) == "oak" and not "petrified" in name: wood.material = G.oak_bark_material(dna)
	var roots := G.part("connected_roots",G.biological_material(bark_color.darkened(0.12),"bark"))
	if str(p.get("species_key","")) == "oak" and not "petrified" in name: roots.material = G.oak_bark_material(dna)
	if str(p.get("species_key","")) == "beech" and not "petrified" in name:
		var beech_bark := {"color":Color(.96,.96,.95),"roughness":.92,"pattern":"bark","scale":1.65,"atlas":false,"normal_strength":.18,
			"albedo_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/beech_bark_albedo.png",
			"normal_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/beech_bark_normal.png",
			"roughness_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/beech_bark_roughness.png"}
		wood.material = beech_bark
		roots.material = beech_bark.duplicate(true)

	if G.has_any(name,["charred","burned"]):
		wood.material.color=Color(.11,.095,.08)
		roots.material.color=Color(.095,.08,.065)
	var cut := G.part("exposed_heartwood",G.biological_material(Color(0.66,0.44,0.22),"rings"))
	var components: Array = []
	var foliage: Dictionary = G.foliage_material(dna,Color(0.14,0.31,0.06) if form == "conifer" else Color(0.22,0.40,0.075))
	if form == "conifer":
		foliage["albedo_texture_path"] = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/"+str(p.get("species_key","pine"))+"_spray.png" if str(p.get("species_key","")) in ["pine","spruce","fir","cypress"] else "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/needle_spray.png"
		foliage["alpha_scissor"] = .38
		foliage["color"] = Color(.94,1,.91)
	if "snow" in name or "frost" in name: foliage["color"] = Color(0.72,0.79,0.68)
	if str(p.get("leaf_shape","")) == "leaf_oak":
		foliage = G.oak_foliage_material(dna)
		p["_spray_material"] = G.oak_spray_material(dna)
	if str(p.get("leaf_shape","")) == "leaf_maple": foliage = G.maple_foliage_material(dna)
	var spray_species := str(p.get("species_key",""))
	if spray_species in ["oak","maple","birch","beech","willow","acacia","mangrove"]:
		p["_spray_component"]="leaf_"+spray_species+"_spray"
		p["_spray_material"]=G.branch_spray_material(spray_species,dna)
	var detail := clampf(float(dna.get("detail",.5)),0,1)
	var seg := 5+q*3+int(detail*3)
	var sides := 5+q*3+int(detail*3)
	var lean := Vector3(rng.randf_range(-1,1),0,rng.randf_range(-1,1))*h*float(p.get("trunk_curvature",.04+variation*.08))*float(p.get("curve",1.0))
	if G.has_any(name,["twisted","leaning","wind","cliffside"]): lean *= 2.2
	if G.has_any(adaptation,["wind","mountain","coast"]): lean += Vector3(h*.12,0,0)
	var decurrent: bool = not form in ["conifer","palm","bamboo"]
	var connected_wood: bool = not form in ["palm","bamboo"]
	var trunk_height := h
	if decurrent:
		trunk_height = h*float(p.get("trunk_height_ratio",.50))
	var trunk := G.curved_path(Vector3.ZERO,Vector3.UP,trunk_height,lean*.65 if decurrent else lean,seg,rng.randf()*TAU)
	var radii := PackedFloat32Array()
	for i in trunk.size():
		var t := float(i)/(trunk.size()-1)
		var r := radius*(pow(1-t,clampf(float(p.get("trunk_taper",.82)),.2,2))*(.97 if decurrent else .92)+(.008 if decurrent else .075))
		if str(p.get("species_key",""))=="oak": r+=radius*.112*smoothstep(.45,1.0,t)
		if form == "baobab": r = radius*(0.3+0.77*sin((t*0.82+0.14)*PI))
		if form == "palm": r = radius*(.82-.16*t+.30*pow(1-t,5))
		if damage > 0.05 and t > 0.08 and t < 0.35: r *= 1.0-damage*0.58
		radii.append(r)
	var woody_graph: Dictionary = W.graph(trunk,radii,q) if connected_wood else {}
	if connected_wood:
		woody_graph.petioles=[]
		if str(p.get("species_key",""))=="oak": woody_graph.short_terminal_caps=true
		if form == "willow": woody_graph.minimum_skin_radius = .003*size
		woody_graph.hollow=bool(p.get("hollow",false)) or "hollow" in name
		woody_graph.young_oak_hollow=woody_graph.hollow and str(p.get("species_key",""))=="oak" and str(p.get("seeded_growth_class",""))=="young"
	var trunk_phase := rng.randf()*TAU
	if form != "bamboo" and not connected_wood: G.tube(wood,trunk,radii,sides,trunk_phase,0.085)
	if "forked" in name or "multi-trunk" in name:
		for f in range(2 if "multi-trunk" in name else 1):
			var fork_start: Vector3 = trunk[mini(2,trunk.size()-1)]
			var a := 1.4+f*2.8
			var fork := G.curved_path(fork_start,Vector3(cos(a)*.25,1,sin(a)*.25),h*.67,Vector3(cos(a),0,sin(a))*h*.12,seg,a)
			if decurrent:
				var fork_at:=(.12+f*.08) if "birch" in name else float(mini(2,trunk.size()-1))/(trunk.size()-1)+f*.065
				fork=_growing_branch(woody_graph.paths[0],fork_at,fork[-1],seg,a)
				W.add_path(woody_graph,fork,G.tapered_radii(radius*.40,fork.size(),.035),0,fork_at)
			else: G.tube(wood,fork,G.tapered_radii(radius*.7,fork.size(),.05),sides,a,.06)
	if "strangler" in name or "vine-covered" in name:
		for f in range(4+q):
			var vine := PackedVector3Array()
			for j in range(seg+1):
				var t := float(j)/seg
				var a := t*TAU*1.3+f*2.4
				vine.append(trunk[j]+Vector3(cos(a),0,sin(a))*radii[j]*1.03)
			G.tube(roots,vine,G.tapered_radii(radius*.18,vine.size(),.3),5,f,.04)
	if (bool(p.get("hollow",false)) or "hollow" in name) and not connected_wood:
		# Remove a front-facing lower-trunk opening and line the cavity with dark inner bark.
		var kept := PackedInt32Array()
		for idx in range(0,wood.indices.size(),3):
			var a: Vector3 = wood.vertices[wood.indices[idx]]
			var b: Vector3 = wood.vertices[wood.indices[idx+1]]
			var c: Vector3 = wood.vertices[wood.indices[idx+2]]
			var center := (a+b+c)/3.0
			if center.y<h*.32 and center.y>h*.035 and center.z>radius*.45 and absf(center.x)<radius*.73: continue
			kept.append_array(PackedInt32Array([wood.indices[idx],wood.indices[idx+1],wood.indices[idx+2]]))
		wood.indices = kept
		var inner := G.part("hollow_tree_interior",G.biological_material(Color(.09,.065,.035),"bark"))
		var cavity := G.curved_path(Vector3.UP*h*.025,Vector3.UP,h*.31,Vector3.ZERO,4,0)
		G.tube(inner,cavity,G.tapered_radii(radius*.62,5,.8),sides,0,.1,false)
		for j in inner.normals.size(): inner.normals[j] = -inner.normals[j]
		for j in range(0,inner.indices.size(),3):
			var swap: int = inner.indices[j+1]
			inner.indices[j+1] = inner.indices[j+2]
			inner.indices[j+2] = swap
		_append(roots,inner)
	var root_count := clampi(int(round(float(p.get("root_density",6))*(.6+q*.2))),0,14)
	if G.has_any(adaptation,["wet","swamp","mangrove"]): root_count = mini(14,root_count+2)
	# Bamboo culms grow from underground rhizomes, not an exposed central
	# broadleaf buttress. The generic trunk here is not a bamboo culm.
	if form == "bamboo": root_count = 0
	for i in root_count:
		var a := i*2.399963+rng.randf_range(-.65,.65)
		var direction := Vector3(cos(a),0,sin(a))
		var start: Vector3 = trunk[1]*0.45
		if form == "palm": start = Vector3.UP*radius*.15
		if form == "mangrove": start = trunk[mini(3,trunk.size()-1)]
		var buttress := clampf(float(p.get("buttress_intensity",.1)),0,1)
		var extent := radius*rng.randf_range(1.8,3.2)*(1.0+buttress*.8)
		if form == "mangrove": extent *= 2.0
		if form == "palm": extent *= .55
		if buttress>.3: start.y += h*buttress*.10
		var points := PackedVector3Array([start,start+direction*extent*0.35+Vector3.UP*radius*0.1,direction*extent*0.7+Vector3.UP*radius*0.06,direction*extent-Vector3.UP*0.035*size])
		if not connected_wood: G.tube(roots,points,G.tapered_radii(radius*(.15 if form == "palm" else .45),4,0.025),maxi(4,sides-2),a,0.05)
	if connected_wood:
		woody_graph.root_lobes = root_count
		woody_graph.root_flare = .85+float(p.get("buttress_intensity",.1))*2.4
	var palm_leaves := G.part("palm_pinnate_leaflets",{"color":Color(.28,.39,.14),"roughness":.86,"double_sided":true,"pattern":"fiber","scale":2.0,"atlas":false})
	var palm_anatomy := {}
	if form == "palm":
		palm_anatomy=load("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/PalmFrondGeometry.gd").build(wood,palm_leaves,trunk[-1],p,size,q,rng,dead)
	elif form == "bamboo":
		_bamboo(wood,components,h,radius,size,q,rng,foliage)
	elif decurrent:
		_broadleaf_crown(wood,components,trunk,radius,h,size,q,G.rng_for(dna,1057),foliage,p,name,form,dead,damage,age,adaptation,woody_graph)
		if str(p.get("species_key",""))=="oak": _oak_upper_axis(woody_graph,trunk,h,radius,q)
		W.build(woody_graph,wood)
	else:
		var branch_count := clampi(int(p.get("branch_count",10))+q*2,2,22)
		if form == "conifer": branch_count = clampi(int(p.get("conifer_tiers",8))*int(p.get("branches_per_whorl",4)),8,40)
		for i in branch_count:
			var branch_fraction:=float(i)/maxi(branch_count-1,1)
			if form=="conifer":branch_fraction=pow(branch_fraction,.72)
			var t := lerpf(float(p.get("conifer_crown_start",.28)),0.94,branch_fraction)
			if form == "acacia": t = lerpf(0.5,0.83,float(i)/maxi(branch_count-1,1))
			if form == "baobab": t = lerpf(0.68,0.96,float(i)/maxi(branch_count-1,1))
			var index := mini(int(t*seg),seg-1)
			var origin: Vector3 = trunk[index].lerp(trunk[index+1],t*seg-index)
			var a := i*2.399963+rng.randf_range(-0.35,0.35)*variation
			if form == "conifer":
				var whorl:=int(p.get("branches_per_whorl",4))
				a=float(i%whorl)/whorl*TAU+float(i/whorl)*.63+rng.randf_range(-.13,.13)
			var radial := Vector3(cos(a),0,sin(a))
			var width := float(p.get("branch_length",h*(.31+variation*.10)/size))*size*(1.0-t*0.48)*rng.randf_range(0.8,1.18)
			var branch_angle := clampf(float(p.get("branch_angle",.96)),.15,1.5)
			if p.has("branch_angle_degrees"): branch_angle = deg_to_rad(float(p.branch_angle_degrees))
			var rise := width/tan(branch_angle)*rng.randf_range(.75,1.2)
			if "oak" in name: width *= 1.22; rise *= .70
			if "maple" in name: width *= .85; rise *= 1.05
			if "birch" in name: width *= .65; rise *= .9
			if "beech" in name: width *= .88; rise *= .80
			if form == "conifer":
				width = h*pow(1.0-t,float(p.get("conifer_tip_bias",1)))*float(p.get("conifer_crown_width",.38))
				rise = width*0.12
			if form == "acacia":
				width *= 1.45
				rise = width*0.14+(0.85-t)*h*0.4
			if form == "willow": rise = width*0.10
			var end := origin+radial*width+Vector3.UP*rise
			var branch := G.curved_path(origin,(end-origin).normalized(),(end-origin).length(),Vector3.UP*width*0.17,4+q,a)
			var branch_radius: float = W._radius(woody_graph.paths[0],t)*float(p.get("bough_radius_ratio",.33))
			var branch_id := W.add_path(woody_graph,branch,G.tapered_radii(branch_radius,branch.size(),0.035),0,t)
			var twigs := 2+q
			for j in twigs:
				var at := 0.44+float(j)/maxi(twigs-1,1)*0.5
				var k := mini(int(at*(branch.size()-1)),branch.size()-2)
				var base: Vector3 = branch[k].lerp(branch[k+1],at*(branch.size()-1)-k)
				var twig_dir := (radial.rotated(Vector3.UP,rng.randf_range(-0.9,0.9))+Vector3.UP*rng.randf_range(0.1,0.85)).normalized()
				if form == "conifer":
					# Alternating lateral fans cannot fold through the next shoot.
					var side_angle: float=(.72+rng.randf_range(-.12,.12))*(1 if j%2==0 else -1)
					twig_dir=(radial.rotated(Vector3.UP,side_angle)+Vector3.UP*rng.randf_range(.15,.40)).normalized()
				var twig_length := width*rng.randf_range(0.30,0.56)
				var bend := Vector3.DOWN*twig_length*0.72 if form == "willow" else Vector3.UP*twig_length*0.12
				var twig := _growing_branch(woody_graph.paths[branch_id],at,base+twig_dir*twig_length+bend,3+q,a+j)
				var twig_radius: float = W._radius(woody_graph.paths[branch_id],at)*.42
				if form!="conifer":W.add_path(woody_graph,twig,G.tapered_radii(twig_radius,twig.size(),0.025),branch_id,at)
				if dead or rng.randf() < damage*0.78: continue
				var leaf_id := str(p.get("leaf_shape","leaf_ovate"))
				if G.has_any(name,["oak","maple"]): leaf_id = "leaf_lobed"
				if form == "willow": leaf_id = "leaf_lance"
				if form == "conifer": leaf_id = "leaf_needle_cluster"
				var leaf_count := clampi(int((5+q*3)*float(p.get("canopy_density",1.0))*float(p.get("leaf_density",1.0))),0,18)
				var leaf_budget: int = [180,500,1000][q] if form == "conifer" else [120,320,720][q]
				leaf_count = mini(leaf_count,maxi(1,leaf_budget/(branch_count*twigs)))
				for l in leaf_count:
					var lt := 0.2+float(l)/maxi(leaf_count-1,1)*0.78
					var li := mini(int(lt*(twig.size()-1)),twig.size()-2)
					var anchor: Vector3 = twig[li].lerp(twig[li+1],lt*(twig.size()-1)-li)
					if form=="conifer":anchor=W._point(woody_graph.paths[branch_id],clampf(at+(lt-.5)*.30,.22,.98))
					var la := l*2.399963+a
					var leaf_dir := (twig_dir*0.4+Vector3(cos(la),rng.randf_range(-0.12,0.65),sin(la))).normalized()
					if form == "conifer": leaf_dir = (twig_dir*.88+Vector3(cos(la),.2,sin(la))*.32).normalized()
					var leaf_size := float(p.get("leaf_size",0.48))*size*rng.randf_range(0.75,1.25)
					if form=="conifer":leaf_size=.95*size*rng.randf_range(.80,1.15)
					if components.size() < leaf_budget:
						G.component(components,leaf_id,anchor,leaf_dir,(Vector3(1.8,1,1.8) if form=="conifer" else Vector3.ONE)*leaf_size,rng.randf_range(-0.9,0.9),foliage)
	if connected_wood and not decurrent: W.build(woody_graph,wood)
	# Precomputed damage state: top breaks and cut planes remain ordinary bounded meshes.
	if damage > 0.2:
		var center := Vector3(radius*0.65,h*0.19,0)
		var scar := PackedVector3Array([center+Vector3(0,-radius,0),center+Vector3(0,radius,0)])
		G.tube(cut,scar,PackedFloat32Array([radius*0.42,radius*0.27]),sides,0,0.1)
	# Attached conditions spend their real geometry cost before foliage allocation.
	var variant_parts := G.clean_parts([wood,roots,cut,palm_leaves])
	var variant_details: Dictionary = V.append_details(variant_parts,definition,dna,p,woody_graph)
	# Healthy older crowns must not lose leaf area merely because collision-safe
	# woody routing pruned some terminal shoots. Spend only remaining budget on
	# attached side sprays along existing leaders, never floating crown blobs.
	var infill_count := 0
	if decurrent and not dead and damage < .2 and bool(p.get("terminal_sprays",true)) and str(p.get("species_key",""))=="oak" and str(p.get("seeded_growth_class","mature"))!="young":
		var committed := 0
		for part in variant_parts:committed+=part.indices.size()/3
		for item in components:committed+=8 if str(item.component_id).ends_with("_spray") else 28
		var spare := maxi(0,(int(B.assess(definition,dna,0,0).triangle_target)-committed-64)/8)
		spare=mini(spare,maxi(0,int([380,1400,2400][q])-components.size()))
		spare=int(spare*clampf(float(p.get("canopy_density",1))*float(p.get("leaf_density",1)),0,1))
		infill_count=_healthy_crown_infill(components,woody_graph,p,size,spare,G.rng_for(dna,8107))
	var foliage_count := components.size()
	var components_by_kind: Dictionary={}
	for item in components:
		var id:=str(item.component_id)
		components_by_kind[id]=int(components_by_kind.get(id,0))+1
	var woody_triangles: int = 0
	for structural_part in variant_parts:woody_triangles+=structural_part.indices.size()/3
	var foliage_triangle_cost := 0
	for item in components:
		var id:=str(item.component_id)
		var cost:=8 if id.ends_with("_spray") else (18 if id=="leaf_lobed" else (16 if id in ["leaf_oak","leaf_maple"] else 12))
		if decurrent and not id.ends_with("_spray") and form!="willow":cost+=12
		foliage_triangle_cost+=cost
	var average_foliage_cost := maxi(1,int(ceil(float(foliage_triangle_cost)/maxi(1,foliage_count))))
	var triangle_target: int=B.assess(definition,dna,0,0).triangle_target
	var silhouette_budget := maxi(0,(triangle_target-woody_triangles)/average_foliage_cost)
	if str(p.get("species_key",""))=="oak" and bool(woody_graph.get("hollow",false)):
		# Averages can undercount a sampled mix of 8-triangle sprays and
		# 16-triangle blades with 12-triangle petioles. Price the exact selected
		# instances for the new local cavity, without raising the tree budget.
		silhouette_budget=mini(foliage_count,mini(int([380,1400,2400][q]),silhouette_budget))
		var exact_costs:Array[int]=[]
		for item in components:exact_costs.append(8 if str(item.component_id).ends_with("_spray") else 28)
		while silhouette_budget>0:
			var selected_cost:=woody_triangles
			for i in foliage_count:
				if foliage_count>silhouette_budget and int(float(i+1)*silhouette_budget/foliage_count)==int(float(i)*silhouette_budget/foliage_count):continue
				selected_cost+=exact_costs[i]
			if selected_cost<=triangle_target:break
			silhouette_budget-=1
	if OS.get_environment("PREDATOR_FOLIAGE_SUPPORT_DIAGNOSTICS")=="1":
		wood["_qa_spray_roots"]=[]
		for item in components:
			if str(item.component_id).ends_with("_spray") or (form=="willow" and str(item.component_id)=="leaf_lance"):
				var root: Vector3=item.transform.origin
				wood._qa_spray_roots.append([root.x,root.y,root.z])
	var compact: Dictionary = G.compact_foliage(components, mini(int([380,1400,2400][q]),silhouette_budget))
	components = compact.components
	var petioles := G.part("leaf_petioles",wood.material)
	if decurrent:
		var total: int = foliage_count
		var retained: int = mini(total,mini(int([380,1400,2400][q]),silhouette_budget))
		for route in woody_graph.petioles:
			var i: int=route.component_index
			if total>retained and int(float(i+1)*retained/total)==int(float(i)*retained/total): continue
			G.tube(petioles,route.points,route.radii,3,0,0,false)
	var parts := variant_parts
	parts.append_array(G.clean_parts([petioles]))
	parts.append_array(compact.parts)
	if damage > 0.92 or "uprooted" in name:
		var rot := Basis(Vector3.FORWARD,1.35)
		for part in parts:
			for i in part.vertices.size():
				part.vertices[i] = rot*part.vertices[i]+Vector3(0,radius*1.5,0)
				part.normals[i] = rot*part.normals[i]
		for item in components:
			item.transform = Transform3D(rot,Vector3(0,radius*1.5,0))*item.transform
	return {"parts":parts,"components":components,"metadata":{"growth_form":form,"palm_anatomy":palm_anatomy,"effective_leaf_shape":p.get("leaf_shape",""),"effective_leaf_size_m":p.get("leaf_size",0),"effective_height_m":h,"components_before_compaction":components_by_kind,"species_key":p.get("species_key","unknown"),"seeded_growth_class":p.get("seeded_growth_class","mature"),"variant_details":variant_details,"woody_topology":"shared-index graph skin" if connected_wood else "nonbranching botanical stem","reoriented_limb_paths":woody_graph.get("reoriented_paths",0),"pruned_limb_paths":woody_graph.get("pruned_collision_paths",0),"hollow_shell_faces":woody_graph.get("hollow_shell_faces",0),"port_domain_violations":woody_graph.get("port_domain_violations",0),"requested_scaffold_count":woody_graph.get("requested_scaffold_count",0),"effective_scaffold_count":woody_graph.get("effective_scaffold_count",0),"healthy_crown_infill_sprays":infill_count,"foliage_components":compact.retained_instances,"foliage_instances_before_budget":foliage_count,"foliage_instances_compacted":compact.compiled_instances,"foliage_instances_omitted":compact.omitted_instances,"component_source":"original authored low-poly botanical templates","botanical_fidelity":"growth-family approximation, not species-exact anatomy","lod_quality":q,"damage_state":"fallen" if damage>0.92 else "standing","generator_version":"botanical-3.0-connected-branch-skin"}}

static func _append(target: Dictionary, source: Dictionary) -> void:
	var offset: int = target.vertices.size()
	target.vertices.append_array(source.vertices)
	target.normals.append_array(source.normals)
	target.uvs.append_array(source.uvs)
	for i in source.indices: target.indices.append(i+offset)

static func _broadleaf_crown(wood: Dictionary, components: Array, trunk: PackedVector3Array, radius: float, height: float, size: float, q: int, rng: RandomNumberGenerator, foliage: Dictionary, p: Dictionary, name: String, form: String, dead: bool, damage: float, age: float, adaptation: String, woody_graph: Dictionary) -> void:
	## Decurrent growth: a small number of irregular scaffold boughs fork into
	## divergent leaders, then leafy terminal shoots. Never radial trunk tiers.
	var leaf_rng:=RandomNumberGenerator.new()
	leaf_rng.seed=rng.seed ^ 0x5F7A2
	var dimensions: Array = p.get("canopy_dimensions",[height*.85/size,height*.48/size,height*.8/size])
	var crown_x := maxf(float(dimensions[0])*size*.5,height*.20)
	var crown_y := maxf(float(dimensions[1])*size,height*.22)
	var crown_z := maxf(float(dimensions[2])*size*.5,height*.20)
	if form == "acacia": crown_y *= .50
	if form == "willow": crown_x *= 1.15; crown_z *= 1.15
	var branch_reach := clampf(float(p.get("branch_length",2.8))/2.8,.35,2.2)
	var branch_angle := clampf(float(p.get("branch_angle",.75)),.2,1.4)
	if p.has("branch_angle_degrees"): branch_angle = deg_to_rad(float(p.branch_angle_degrees))
	crown_x *= sin(branch_angle)/sin(.75)
	crown_z *= sin(branch_angle)/sin(.75)
	crown_y *= clampf(cos(branch_angle)/cos(.75),.45,1.4)
	crown_x *= sqrt(branch_reach)
	crown_z *= sqrt(branch_reach)
	if G.has_any(adaptation,["dry","desert","savanna"]): crown_y *= .78
	var branch_count := clampi(int(p.get("branch_count",18)),2,40)
	var scaffold_count := clampi(int(p.get("scaffold_count",round(branch_count*.27))),2,8)
	var first_at: float=float(p.get("scaffold_first_attachment",.34))
	var last_at: float=float(p.get("scaffold_last_attachment",.88))
	var local_first_r: float=W._radius(woody_graph.paths[0],first_at)
	var usable: float=W._point(woody_graph.paths[0],first_at).distance_to(W._point(woody_graph.paths[0],last_at))
	woody_graph["requested_scaffold_count"]=scaffold_count
	var spatial_capacity:=maxi(2,int(floor(usable/maxf(local_first_r*2.5,.001)))+1)
	scaffold_count=mini(scaffold_count,spatial_capacity)
	woody_graph["effective_scaffold_count"]=scaffold_count
	var species_key := str(p.get("species_key",""))
	var pattern := str(p.get("branching_pattern","irregular")).to_lower()
	var leaf_budget: int = [380,1400,2400][q]
	var density := clampf(float(p.get("canopy_density",1))*float(p.get("leaf_density",1)),0,2)
	density *= lerpf(.55,1.2,age)
	if G.has_any(adaptation,["dry","desert"]): density *= .65
	var leaf_id := str(p.get("leaf_shape","leaf_lobed" if "oak" in name or "maple" in name else "leaf_ovate"))
	if form == "willow": leaf_id = "leaf_lance"
	var leaf_size: float = float(p.get("leaf_size",.11))*size*float(p.get("leaf_size_scale",1.0))
	var palette: Array = [foliage]
	var spray_palette: Array = [p.get("_spray_material",foliage)]
	# Reserve primary scaffold space before growing subordinate leaders.
	var scaffolds: Array=[]
	for i in scaffold_count:
		var angle := i*2.399963+rng.randf_range(-.48,.48)
		if pattern == "opposite": angle = float(i/2)*1.25+(PI if i%2 else 0.0)+rng.randf_range(-.14,.14)
		if pattern == "whorled": angle = float(i)/scaffold_count*TAU+rng.randf_range(-.12,.12)
		if pattern == "alternate": angle = i*2.399963+rng.randf_range(-.10,.10)
		var at := lerpf(first_at,last_at,float(i)/maxi(scaffold_count-1,1))+rng.randf_range(-.008,.008)
		var index := mini(int(at*(trunk.size()-1)),trunk.size()-2)
		var origin: Vector3 = trunk[index].lerp(trunk[index+1],at*(trunk.size()-1)-index)
		var radial := Vector3(cos(angle),0,sin(angle))
		var end := trunk[-1]+Vector3(cos(angle)*crown_x*float(p.get("bough_outward",.64)),crown_y*rng.randf_range(.7,1.4)*float(p.get("bough_rise",.16)),sin(angle)*crown_z*float(p.get("bough_outward",.64)))
		if species_key == "beech":
			# Broad lateral shelves distributed along a continuous main leader.
			# The lower boughs spread, while the upper crown narrows into a dome.
			var shelf_width := lerpf(1.0,.30,pow(float(i)/maxi(scaffold_count-1,1),1.5))
			end = origin+Vector3(radial.x*crown_x*.74*shelf_width,height*.045,radial.z*crown_z*.74*shelf_width)
		elif species_key == "maple":
			# Ascending, opposing scaffold axes build a compact rounded crown.
			end.y = trunk[-1].y+crown_y*(.19+.14*float(i)/maxi(scaffold_count-1,1))
		if form == "willow":
			# The primary wood, not a hair-thin secondary pole, carries the
			# upper curtain. Spread the crown on curved, lower arching boughs.
			end=trunk[-1]+Vector3(radial.x*crown_x*.62,crown_y*(.12+.05*float(i%3)),radial.z*crown_z*.62)
		var bough := _growing_branch(woody_graph.paths[0],at,end,8+q if species_key=="oak" else 5+q,angle)
		if species_key=="oak":
			for bi in range(2,bough.size()-1):
				var bt:=float(bi)/(bough.size()-1)
				bough[bi]+=Vector3(-radial.z,.45,radial.x)*sin(bt*PI)*sin(bt*PI)*height*.035*sin(angle*1.7)
		if form == "willow":
			for bi in range(1,bough.size()-1):
				var bt:=float(bi)/(bough.size()-1)
				bough[bi].y+=pow(sin(maxf(0.0,(bt-.24)/.76)*PI),2)*height*.13

		var local_radius: float = W._radius(woody_graph.paths[0],at)
		var bough_radius := local_radius*float(p.get("bough_radius_ratio",.58))*rng.randf_range(.92,1.08)
		var beech_scaffold: bool=str(p.get("species_key",""))=="beech"
		var bough_id := W.add_path(woody_graph,bough,G.tapered_radii(bough_radius,bough.size(),.28 if form=="willow" else (.15 if species_key=="oak" else .055),.65 if form=="willow" else (.65 if species_key=="oak" else .88)),0,at,beech_scaffold)
		if bough_id<0:continue
		if beech_scaffold:
			var crown_direction: Vector3=woody_graph.paths[bough_id].points[-1]-trunk[-1]
			angle=atan2(crown_direction.z,crown_direction.x)
			radial=Vector3(cos(angle),0,sin(angle))
		scaffolds.append({"angle":angle,"radial":radial,"path":bough_id})
	scaffold_count=scaffolds.size()
	woody_graph["effective_scaffold_count"]=scaffold_count
	for scaffold in scaffolds:
		var angle: float=scaffold.angle
		var radial: Vector3=scaffold.radial
		var bough_id: int=scaffold.path
		var forks := clampi(int(p.get("leader_count",3)),2,5)
		if q==0:forks=mini(forks,2)
		for j in forks:
			var leader_at := lerpf(.40,.87,float(j)/maxi(forks-1,1))
			if form == "willow": leader_at = lerpf(.35,.93,float(j)/maxi(forks-1,1))
			var start: Vector3 = W._point(woody_graph.paths[bough_id],leader_at)
			var fork_angle := angle+rng.randf_range(-.9,.9)
			var spread := rng.randf_range(.62,1.05)
			if j == 0: spread = rng.randf_range(.18,.48)
			elif j == 1: spread = rng.randf_range(.48,.77)
			var fork_end := trunk[-1]+Vector3(cos(fork_angle)*crown_x*spread,crown_y*rng.randf_range(.35,.95),sin(fork_angle)*crown_z*spread)
			if j == 0: fork_end.y = trunk[-1].y+crown_y*rng.randf_range(.75,1.05)
			if form == "acacia": fork_end.y = trunk[-1].y+crown_y*rng.randf_range(.6,1.0)
			if species_key == "beech":
				var bough_tip: Vector3=woody_graph.paths[bough_id].points[-1]
				fork_end=start+Vector3(cos(fork_angle)*crown_x*.26,crown_y*rng.randf_range(.07,.19),sin(fork_angle)*crown_z*.26)
				fork_end.y=maxf(fork_end.y,bough_tip.y+crown_y*.05)
			elif species_key == "maple":
				# A round/ovoid envelope rather than equally tall upright fingers.
				fork_end.y=trunk[-1].y+crown_y*(.28+.56*sqrt(maxf(0.0,1.0-spread*spread)))

			if form == "willow":
				# Alternating lateral forks spread curtains across the crown,
				# not only at a few isolated primary-bough tips.
				fork_angle=angle+(-.95 if j%2==0 else .95)+rng.randf_range(-.18,.18)
				var side_reach: float=(crown_x+crown_z)*rng.randf_range(.12,.17)
				fork_end=start+Vector3(cos(fork_angle)*side_reach,side_reach*rng.randf_range(-.15,.08),sin(fork_angle)*side_reach)
			# Leaders grow toward open crown space, never back through a neighboring scaffold.
			var outward: float=(fork_end-start).dot(radial)
			var minimum_outward: float=maxf(radius*.8,(crown_x+crown_z)*.025)
			if outward<minimum_outward:fork_end+=radial*(minimum_outward-outward)
			var leader := _growing_branch(woody_graph.paths[bough_id],leader_at,fork_end,6+q if species_key=="oak" else 4+q,fork_angle)
			if form=="willow":
				for wi in range(1,leader.size()-1):
					leader[wi].y+=pow(sin(maxf(0.0,(float(wi)/(leader.size()-1)-.24)/.76)*PI),2)*height*.035
			var leader_radius: float = W._radius(woody_graph.paths[bough_id],leader_at)*float(p.get("leader_radius_ratio",.55))
			var leader_id := W.add_path(woody_graph,leader,G.tapered_radii(leader_radius,leader.size(),.30 if form=="willow" else (.10 if species_key=="oak" else .025),.72 if form=="willow" else (.72 if species_key=="oak" else 1.0)),bough_id,leader_at,true)
			if leader_id<0:continue
			leader=woody_graph.paths[leader_id].points
			var shoots := clampi(int(p.get("terminal_shoot_count",4)),2,6)
			if q==0:shoots=mini(shoots,2)
			for k in shoots:
				var t := .22+float(k)/maxi(shoots-1,1)*.64
				var li := mini(int(t*(leader.size()-1)),leader.size()-2)
				var base: Vector3 = leader[li].lerp(leader[li+1],t*(leader.size()-1)-li)
				var a := fork_angle+lerpf(-1.05,1.05,float(k)/maxi(shoots-1,1))+rng.randf_range(-.16,.16)
				var direction := Vector3(cos(a)*.85,rng.randf_range(.25,.85),sin(a)*.85).normalized()
				var shoot_length := (crown_x+crown_z)*rng.randf_range(.12,.21)
				var bend := Vector3.UP*shoot_length*.12
				if form=="willow":
					# True pendent shoots, attached to the leader, support every spray.
					direction=Vector3(cos(a)*.65,-.72,sin(a)*.65).normalized()
					bend=Vector3(cos(a),.18,sin(a))*shoot_length*.12
				var shoot := _growing_branch(woody_graph.paths[leader_id],t,base+direction*shoot_length+bend,3+q,a)
				if form=="willow":
					var exit: Vector3=(base-trunk[0])*Vector3(1,0,1)
					exit=exit.normalized()
					var parent_tangent: Vector3=(W._point(woody_graph.paths[leader_id],minf(t+.02,1.0))-W._point(woody_graph.paths[leader_id],maxf(t-.02,0.0))).normalized()
					var side: Vector3=Vector3.UP.cross(parent_tangent).normalized()*(1.0 if k%2==0 else -1.0)
					var end: Vector3=base+exit*shoot_length*.35+side*shoot_length*.16-Vector3.UP*shoot_length*.85
					var c1: Vector3=base+side*shoot_length*.25+exit*shoot_length*.08+Vector3.UP*shoot_length*.04
					var c2: Vector3=end+Vector3.UP*shoot_length*.40
					shoot=PackedVector3Array()
					for step in range(4+q):
						var st:=float(step)/(3+q);var su:=1-st
						shoot.append(base*su*su*su+c1*3*su*su*st+c2*3*su*st*st+end*st*st*st)
				var shoot_radius: float = W._radius(woody_graph.paths[leader_id],t)*.48
				var shoot_id:=W.add_path(woody_graph,shoot,G.tapered_radii(shoot_radius,shoot.size(),.15 if form=="willow" else (.045 if species_key=="oak" else .015),.78 if form=="willow" else (.85 if species_key=="oak" else 1.0)),leader_id,t,true)
				if shoot_id<0:continue
				shoot=woody_graph.paths[shoot_id].points
				if dead or rng.randf()<damage*.75: continue
				var leaves := clampi(int((12+q*10)*density),0,36)
				leaves = mini(leaves,maxi(1,leaf_budget/(scaffold_count*forks*shoots)))
				if form=="willow":leaves=mini(leaves,14+q*3)
				for l in leaves:
					var u := (.32 if form=="willow" else .13)+float(l)/maxi(leaves-1,1)*(.65 if form=="willow" else .84)
					var si := mini(int(u*(shoot.size()-1)),shoot.size()-2)
					var leaf_base: Vector3 = shoot[si].lerp(shoot[si+1],u*(shoot.size()-1)-si)
					var leaf_angle := a+l*2.399963
					var leaf_direction := (Vector3(cos(leaf_angle),leaf_rng.randf_range(-.12,.65),sin(leaf_angle))+direction*.25).normalized()
					var leaf_scale: float = leaf_size*leaf_rng.randf_range(.82,1.2)
					var leaf_material: Dictionary = palette[leaf_rng.randi_range(0,palette.size()-1)]
					if p.has("_spray_component") and bool(p.get("terminal_sprays",true)) and ((l%3==0) if form=="willow" else (l%8!=0)):
						var twig_tangent: Vector3=(shoot[mini(si+1,shoot.size()-1)]-shoot[maxi(0,si-1)]).normalized()
						var sprig_direction: Vector3=(twig_tangent*.42+leaf_direction*.58).normalized()
						var standard_leaf: float = .055 if p.get("species_key","") in ["birch","acacia"] else (.13 if form=="willow" else .11)
						var sprig_scale: float=.90*size*float(p.get("leaf_size",standard_leaf))/standard_leaf*leaf_rng.randf_range(.82,1.18)
						if form=="willow":sprig_direction=(twig_tangent*.95+leaf_direction*.05).normalized();sprig_scale*=.68
						G.component(components,str(p._spray_component),leaf_base,sprig_direction,Vector3.ONE*sprig_scale,leaf_rng.randf_range(-PI,PI),spray_palette[leaf_rng.randi_range(0,spray_palette.size()-1)])
					elif form=="willow":
						# Real narrow alternate blades break up the curtain's silhouette;
						# do not stack a whole crossed branch atlas at every leaf node.
						var pendent: Vector3=(leaf_direction*Vector3(1,.25,1)+Vector3.DOWN*.65).normalized()
						G.component(components,leaf_id,leaf_base,pendent,Vector3(leaf_scale*.55,leaf_scale,leaf_scale),leaf_rng.randf_range(-.85,.85),leaf_material)
					else:
						G.attached_leaf(wood,components,leaf_id,leaf_base,leaf_direction,Vector3(leaf_scale*leaf_rng.randf_range(.86,1.08),leaf_scale,leaf_scale),leaf_rng.randf_range(-.85,.85),leaf_material,woody_graph.petioles)
						woody_graph.petioles[-1]["component_index"]=components.size()-1

static func _healthy_crown_infill(components: Array, graph: Dictionary, p: Dictionary, size: float, count: int, rng: RandomNumberGenerator) -> int:
	if count<=0 or not p.has("_spray_component"):return 0
	var candidates: Array=[]
	var cumulative: Array[float]=[]
	var total_length:=0.0
	for path in graph.paths:
		var parent: int=path.parent
		if parent<=0:continue # never clothe the trunk or primary structural arms
		var length:=0.0
		for i in range(1,path.points.size()):length+=path.points[i].distance_to(path.points[i-1])
		if length<.1*size:continue
		candidates.append(path);total_length+=length;cumulative.append(total_length)
	if candidates.is_empty():return 0
	var scale: float=.90*size*float(p.get("leaf_size",.11))/.11
	for i in count:
		# Length-weighted stratification distributes foliage across all surviving
		# crown leaders rather than adding another dense tuft to the first shoot.
		var pick: float=(float(i)+.5)/count*total_length
		var selected:=0
		while selected<cumulative.size()-1 and pick>cumulative[selected]:selected+=1
		var path: Dictionary=candidates[selected]
		var t:=rng.randf_range(.28,.98)
		var anchor: Vector3=W._point(path,t)
		var tangent: Vector3=(W._point(path,minf(1,t+.02))-W._point(path,maxf(0,t-.02))).normalized()
		var angle:=float(i)*2.399963+rng.randf_range(-.2,.2)
		var outward:=Vector3(cos(angle),rng.randf_range(.12,.85),sin(angle))
		var direction: Vector3=(tangent*.30+outward*.70).normalized()
		G.component(components,str(p._spray_component),anchor,direction,Vector3.ONE*scale*rng.randf_range(.82,1.18),rng.randf_range(-PI,PI),p._spray_material)
	return count

static func _bamboo(wood: Dictionary, components: Array, height: float, radius: float, size: float, q: int, rng: RandomNumberGenerator, foliage: Dictionary) -> void:
	for c in range(3+q):
		var base := Vector3(rng.randf_range(-0.5,0.5),0,rng.randf_range(-0.5,0.5))*size
		var h := height*rng.randf_range(0.65,1.0)
		var points := G.curved_path(base,Vector3.UP,h,Vector3(rng.randf_range(-0.4,0.4),0,rng.randf_range(-0.4,0.4))*size,9,0)
		G.tube(wood,points,G.tapered_radii(radius*0.34,10,0.48),6+q*2,0,0.015)
		for i in range(2,9):
			var start: Vector3 = points[i]
			G.tube(wood,PackedVector3Array([start-Vector3.UP*0.015*size,start+Vector3.UP*0.025*size]),PackedFloat32Array([radius*0.36,radius*0.36]),8,0,0)
			var dir := Vector3(cos(i*2.4+c),0.5,sin(i*2.4+c)).normalized()
			for j in range(2+q):
				G.component(components,"leaf_lance",start+dir*float(j)*0.17*size,dir.rotated(Vector3.UP,j*0.7),Vector3.ONE*size*0.6,0,foliage)

static func _growing_branch(parent: Dictionary, at: float, end: Vector3, segments: int, phase: float) -> PackedVector3Array:
	var start:=W._point(parent,at)
	var tangent: Vector3=(W._point(parent,minf(at+.02,1.0))-W._point(parent,maxf(at-.02,0.0))).normalized()
	var delta:=end-start;var length:=delta.length();var forward:=delta.normalized()
	var across: Vector3=(forward-tangent*forward.dot(tangent)).normalized()
	if across.length_squared()<.5:across=G.basis_y(tangent,phase).x
	# A lateral grows out of its parent before turning toward crown light. This
	# also gives its actual union an anatomically sensible, open crotch angle.
	var departure: Vector3=(across*.94+tangent*.34).normalized()
	if forward.dot(tangent)<.34:departure=forward
	var c1:=start+departure*length*.27
	var c2:=end-forward*length*.27
	var points:=PackedVector3Array()
	for i in range(segments+1):
		var t:=float(i)/segments;var u:=1-t
		points.append(start*u*u*u+c1*3*u*u*t+c2*3*u*t*t+end*t*t*t)
	return points

static func _oak_upper_axis(graph: Dictionary, original_trunk: PackedVector3Array, height: float, radius: float, quality: int) -> void:
	# Continue the real central axis through the crown instead of terminating it
	# as an exposed cone at the first leafy leaders. Existing branch positions
	# are preserved by remapping their normalized attachment coordinates.
	var path: Dictionary=graph.paths[0]
	graph.hollow_reference_path={"points":path.points.duplicate(),"radii":path.radii.duplicate()}
	var old_segments: int=path.points.size()-1
	var start: Vector3=path.points[-1]
	var extra:=4+quality
	var rise:=height*.32
	var sway:=Vector3(start.x*.23+height*.025,0,start.z*.23-height*.018)
	for i in range(1,extra+1):
		var t:=float(i)/extra
		path.points.append(start+Vector3.UP*rise*t+sway*sin(t*PI*.7))
		path.radii.append(radius*lerpf(.12,.009,pow(t,.85)))
	var fraction:=float(old_segments)/(old_segments+extra)
	for child in path.children:graph.paths[child].at*=fraction
	path.bounds=W._path_bounds(path.points,path.radii)
	path.max_radius=W._maximum_radius(path.radii)
	# A pair of subordinate upper branches makes the continuation anatomical;
	# these are wood, not extra leaves masking the transition.
	for i in 2:
		var at:=lerpf(fraction,1.0,.34+i*.31)
		var base: Vector3=W._point(path,at)
		var angle:=1.1+i*2.65+start.x*.3
		var end:=base+Vector3(cos(angle)*height*.10,height*.075,sin(angle)*height*.10)
		var branch:=_growing_branch(path,at,end,4+quality,angle)
		W.add_path(graph,branch,G.tapered_radii(W._radius(path,at)*.46,branch.size(),.08,.75),0,at,true)
