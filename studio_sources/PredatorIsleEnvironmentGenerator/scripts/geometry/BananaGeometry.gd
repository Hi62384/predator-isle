extends RefCounted
## A clump of giant herbs: overlapping leaf-sheath pseudostems, attached petioles,
## arching broad lamina halves with central midrib and occasional edge tears.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")

static func default_parameters() -> Dictionary:
	return {"height":3.4,"growth_form":"banana_clump","species":"banana_plant","age":.65,"leaf_size":1.0}

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var p: Dictionary = G.bounded_params(G.params(definition,dna),{"height":Vector3(.2,12,3.4),"age":Vector3(0,1,.65),"leaf_size":Vector3(.1,2.5,1.0)})
	var q := G.quality(dna)
	var rng := G.rng_for(dna,88103)
	var size := clampf(float(dna.get("size",1)),.1,10)
	var h := 3.4*size*rng.randf_range(.82,1.20)
	if dna.get("params",{}).has("height"): h=clampf(float(p.height),.2,12)*size
	var blade_scale := float(p.leaf_size) if dna.get("params",{}).has("leaf_size") else 1.0
	var damage := clampf(float(dna.get("damage",0)),0,1)
	var stem := G.part("banana_pseudostems",{"color":Color(.32,.40,.20),"roughness":.75,"pattern":"fiber","scale":1.5})
	var leaf := G.part("banana_arching_leaves",{"color":Color.WHITE,"roughness":.78,"double_sided":true,"pattern":"smooth","scale":1.0,"albedo_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/plant_surfaces/banana_albedo.png","normal_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/plant_surfaces/banana_normal.png","roughness_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/plant_surfaces/banana_roughness.png","normal_strength":.25})
	var dry := G.part("banana_dry_leaf_sheaths",{"color":Color(.30,.23,.14),"roughness":.90,"double_sided":true,"pattern":"fiber","scale":1.5})
	var count := rng.randi_range(3,5)
	for plant in count:
		var a := plant*2.399963+rng.randf_range(-.2,.2)
		var base := Vector3.ZERO if plant==0 else Vector3(cos(a),0,sin(a))*h*rng.randf_range(.11,.20)
		var ph := h*(1.0 if plant==0 else rng.randf_range(.40,.82))
		var radius := ph*rng.randf_range(.035,.049)
		var tip := base+Vector3.UP*ph*.70+Vector3(cos(a),0,sin(a))*ph*.035
		var path := G.curved_path(base,Vector3.UP,ph*.70,tip-base-Vector3.UP*ph*.70,5+q,a)
		G.tube(stem,path,G.tapered_radii(radius,path.size(),.50,.8),8+q*4,a,.025,true)
		var leaves := rng.randi_range(6,9)
		for li in leaves:
			var az := li*2.399963+a+rng.randf_range(-.12,.12)
			var radial := Vector3(cos(az),0,sin(az))
			var anchor: Vector3 = path[-1]-Vector3.UP*ph*(.13*float(li)/leaves)
			var length := ph*rng.randf_range(.55,.78)*blade_scale
			var width := length*rng.randf_range(.16,.21)
			var young := li<2
			var leaf_root := anchor+radial*ph*.10+Vector3.UP*ph*.12
			G.tube(stem,PackedVector3Array([anchor,leaf_root]),PackedFloat32Array([radius*.20,radius*.11]),5+q,az,0,true)
			_blade(leaf,stem,leaf_root,radial,length,width,young,q,damage,li+plant*13)
		# One emerging tightly rolled spear; older brown sheath adheres to lower stem.
		G.tube(stem,PackedVector3Array([tip,tip+Vector3.UP*ph*.25+Vector3(cos(a),0,sin(a))*ph*.035]),PackedFloat32Array([radius*.15,radius*.015]),5+q,a,0,true)
		for sheath in 2:
			var az := a+sheath*2.2
			var radial := Vector3(cos(az),0,sin(az))
			var c := base+radial*radius*.97+Vector3.UP*ph*.20
			var tangent := Vector3(-sin(az),0,cos(az))*radius*.5
			var v0:=G.vertex(dry,c-tangent,radial,Vector2.ZERO)
			var v1:=G.vertex(dry,c+tangent,radial,Vector2.RIGHT)
			var v2:=G.vertex(dry,c+tangent*.6+Vector3.UP*ph*.25,radial,Vector2.ONE)
			var v3:=G.vertex(dry,c-tangent*.5+Vector3.UP*ph*.29,radial,Vector2.UP)
			G.quad(dry,v0,v1,v2,v3)
	# Flatten only the basal contact ring against the ground plane.
	for i in stem.vertices.size():
		if stem.vertices[i].y < 0.0: stem.vertices[i].y = 0.0
	return {"parts":G.clean_parts([stem,leaf,dry]),"components":[],"metadata":{"growth_form":"banana_clump","pseudostems":count,"placement":"ground","ground_contact_y":0.0,"generator_version":"banana-herb-1","lod_quality":q}}

static func _blade(leaf: Dictionary, stem: Dictionary, anchor: Vector3, radial: Vector3, length: float, width: float, young: bool, q: int, damage: float, phase: int) -> void:
	var side := Vector3(-radial.z,0,radial.x)
	# Low retains the fold, arch and every leaf; redundant transverse strips
	# and longitudinal samples are reserved for the near-field tiers.
	var rows: int = [6,13,19][q]
	var columns: int = 2 if q == 0 else 4
	var stride := columns+1
	var midrib := PackedVector3Array()
	var up := .75 if young else .40
	var down := .40 if young else .70
	var start: int = leaf.vertices.size()
	for row in range(rows+1):
		var t := float(row)/rows
		var center := anchor+radial*length*t+Vector3.UP*length*(up*t-down*t*t)
		midrib.append(center)
		var span := width*pow(maxf(sin(PI*t),.0001),.42)
		for col in range(columns+1):
			var u := float(col)/columns
			var w := (u-.5)*2
			var curl := -absf(w)*span*(.12+.10*sin(t*PI*2+phase))
			var torn := 1.0
			if not young and absf(w)>.9 and row>2 and row<rows-1 and (row+phase)%9==0: torn=.86-damage*.35
			var pos := center+side*w*span*torn+Vector3.UP*curl
			var normal := (Vector3.UP-radial*(up-2*down*t)+side*w*.15).normalized()
			G.vertex(leaf,pos,normal,Vector2(u,t))
	for row in rows:
		for col in columns:
			var a := start+row*stride+col
			G.quad(leaf,a,a+1,a+stride+1,a+stride)
	G.tube(stem,midrib,G.tapered_radii(width*.027,midrib.size(),.025),4+q,phase,0,true)
