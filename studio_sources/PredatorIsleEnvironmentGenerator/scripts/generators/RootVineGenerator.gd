extends RefCounted
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var p: Dictionary = G.params(definition,dna)
	var name: String = G.label(definition)
	var rng: RandomNumberGenerator = G.rng_for(dna,4177)
	var q: int = G.quality(dna)
	var size := clampf(float(dna.get("size",1)),.1,10)
	var form := str(p.get("growth_form",""))
	if form.is_empty():
		form = "root_network"
		if G.has_any(name,["log","deadwood","driftwood","branch","twig","stick"]): form = "log"
		if "stump" in name: form = "stump"
		if G.has_any(name,["hanging","curtain"]): form = "root_curtain"
		if G.has_any(name,["vine","liana","ivy"]): form = "ivy" if "ivy" in name else "vine"
	var bark := G.part("weathered_bark",G.biological_material(Color(.27,.17,.085),"bark"))
	var wood := G.part("exposed_wood",G.biological_material(Color(.61,.42,.22),"rings"))
	var dark := G.part("rotted_inner_wood",G.biological_material(Color(.16,.12,.065),"bark"))
	var moss := G.part("moss_fibers",G.biological_material(Color(.17,.26,.065),"fiber"))
	var components: Array = []
	var length := float(p.get("length",p.get("height",3.4)))*size
	var radius := float(p.get("radius",p.get("trunk_radius",.24)))*size
	if G.has_any(name,["twig","small stick","fine","hair"]): radius *= .14; length *= .43
	if "large stick" in name or "branch" in name: radius *= .35
	if G.has_any(name,["giant","pillar","bridge"]): radius *= 1.8; length *= 1.4
	var weathering := clampf(maxf(float(dna.get("weathering",0)),float(p.get("decay",0))),0,1)
	var damage := clampf(float(dna.get("damage",0)),0,1)
	length *= (.8+clampf(float(dna.get("variation",.5)),0,1)*.4)*(1-damage*.25)
	for part in [bark,wood,dark,moss]: part.material["scale"] = 3.0+float(dna.get("detail",.5))*9.0
	if form == "log":
		# New bark maps contain several fissures already: avoid double overtiling.
		var detail := clampf(float(dna.get("detail",.5)),0,1)
		bark.material.scale = 1.65+detail*.5
		dark.material.scale = 1.4+detail*.4
		wood.material.scale = 1.65+detail*.5
	if "rotten" in name: weathering = maxf(weathering,.7)
	if bool(p.get("hollow",false)) and not "hollow" in name: name += " hollow"
	if bool(p.get("split",false)) and not "split" in name: name += " split"
	bark.material.color = (bark.material.color as Color).lerp(Color(.35,.31,.23),weathering*.65)
	match form:
		"log":
			_log(bark,wood,dark,moss,name,length,radius,size,q,rng,weathering,damage)
		"stump":
			_stump(bark,wood,dark,name,length*.26,radius*1.8,size,q,rng)
		"root_curtain":
			_curtain(bark,name,length,radius*.22,size,q,rng)
		"vine", "ivy":
			_vine(bark,components,name,form,length,radius*.23,size,q,rng,dna)
		_:
			_network(bark,wood,name,length,radius,size,q,rng)
	return {"parts":G.clean_parts([bark,wood,dark,moss]),"components":components,"metadata":{"growth_form":form,"attachment":"ceiling" if form == "root_curtain" else "surface","material_regions":["bark","exposed wood","decay","moss"],"lod_quality":q,"generator_version":"botanical-2.0"}}

static func _log(bark: Dictionary, wood: Dictionary, dark: Dictionary, moss: Dictionary, name: String, length: float, radius: float, size: float, q: int, rng: RandomNumberGenerator, weather: float, damage: float) -> void:
	# A shared deformed shell, not two independently capped circular tubes.
	# End break positions, inner cavity and bark use matching ring vertices.
	wood.material.pattern = "fiber"
	wood.material.color = Color(.49,.35,.20).lerp(Color(.31,.27,.19),weather*.65)
	var hollow: bool = "hollow" in name or "rotten" in name
	var decay := maxf(weather,.28 if hollow else .08)
	var phase := rng.randf()*TAU
	var sides: int = [12,20,30][q]
	var segments: int = [8,13,20][q]
	var branches: Array = []
	for i in range(2+q):
		branches.append({"t":rng.randf_range(.18,.84),"a":rng.randf_range(-1.45,1.45),"radius":radius*rng.randf_range(.23,.43),"length":radius*rng.randf_range(.65,1.75),"lean":rng.randf_range(-.55,.75),"phase":rng.randf()*TAU})
	var centers := PackedVector3Array()
	var distances := PackedFloat32Array()
	var outer: Array = []
	var inner: Array = []
	var end_breaks: Array = [PackedFloat32Array(),PackedFloat32Array()]
	# Most of the missing wood is in two broad tears, with smaller broken teeth.
	for end in 2:
		var tear := phase+end*2.13
		for j in sides:
			var a := float(j)/sides*TAU
			var notch := pow(maxf(0,cos(a-tear)),8)*radius*(.75+decay*.6)
			var ragged := radius*(.13+.11*sin(a*3+phase)+.08*sin(a*7-end+phase))
			end_breaks[end].append(maxf(.01*radius,notch+ragged))
	for i in range(segments+1):
		var t := float(i)/segments
		# Denser stations near snapped ends retain their silhouette at each LOD.
		t = .5-.5*cos(t*PI)
		var center := _log_center(t,length,radius,phase)
		centers.append(center)
		distances.append(0.0 if i==0 else distances[-1]+center.distance_to(centers[-2]))
		var tangent := (_log_center(minf(t+.01,1),length,radius,phase)-_log_center(maxf(0,t-.01),length,radius,phase)).normalized()
		var vertical := (Vector3.UP-tangent*tangent.y).normalized()
		var lateral := tangent.cross(vertical).normalized()
		var ro := PackedVector3Array()
		var ri := PackedVector3Array()
		var taper := lerpf(1.08,.72,t)*(1+.06*sin(t*11+phase))
		for j in range(sides+1):
			var a := float(j%sides)/sides*TAU
			var radial := vertical*cos(a)+lateral*sin(a)
			var shape := 1+.15*sin(a*2+phase)+.085*sin(a*3-phase+t*.8)+.035*sin(a*9+phase+t*2)
			var swelling := 0.0
			for b in branches:
				var da := absf(wrapf(a-float(b.a),-PI,PI))
				swelling += .22*exp(-pow((t-float(b.t))*length/(radius*.75),2)-pow(da/.48,2))
			var r := radius*taper*(shape+swelling)
			var broken_shift: float = end_breaks[0][j%sides]*pow(1-t,7)-end_breaks[1][j%sides]*pow(t,7)
			var point := center+radial*r+tangent*broken_shift
			ro.append(point)
			# Eccentric, locally eroded cavity; shell remains positive thickness.
			var wall_ratio := clampf(.52+decay*.12+.14*sin(a*2-phase+t*2.7)+.065*sin(a*5+phase-t*4),.32,.82)
			var cavity := center+radial*r*wall_ratio+vertical*radius*.055*sin(t*5+phase)+lateral*radius*.055*cos(t*3-phase)
			# The inner edge is recessed differently, making a sloped broken lip.
			var lip := radius*(.035+.07*(.5+.5*sin(a*4+phase)))
			cavity += tangent*(broken_shift+lip*(pow(1-t,9)-pow(t,9)))
			ri.append(cavity)
		outer.append(ro)
		inner.append(ri)
	_shell_surface(bark,outer,centers,distances,sides,false)
	if hollow: _shell_surface(dark,inner,centers,distances,sides,true)
	for end in [0,segments]:
		var outward := (centers[0]-centers[1]).normalized() if end==0 else (centers[-1]-centers[-2]).normalized()
		_broken_end(wood,outer[end],inner[end] if hollow else PackedVector3Array(),centers[end],outward,sides,radius)
		# Broken fibers occur in unequal bundles, rather than a radial comb.
		var cluster_count := 1 if end==0 else 2
		for cluster in cluster_count:
			var cluster_angle: float = phase+cluster*2.1+end*.37
			for k in range(2+q):
				var a := cluster_angle+rng.randf_range(-.28,.28)
				var j := posmod(int(a/TAU*sides),sides)
				var origin: Vector3 = outer[end][j].lerp(inner[end][j] if hollow else centers[end],rng.randf_range(.12,.48))
				var radial: Vector3 = (outer[end][j]-centers[end]).normalized()
				var direction := (outward+radial*rng.randf_range(-.13,.28)+Vector3.UP*rng.randf_range(-.14,.12)).normalized()
				var fiber_length := radius*rng.randf_range(.23,1.1)*(1.45 if k==0 else .72)
				var width := radius*rng.randf_range(.055,.13)
				var path := PackedVector3Array([origin-outward*radius*.16,origin+direction*fiber_length*.35,origin+direction*fiber_length+radial*width*.35])
				G.tube(wood,path,PackedFloat32Array([width,width*.6,width*.025]),3+q,phase+k,.14,true)
	# Broad, asymmetric shoulders grow out of the trunk into short broken stubs.
	for b in branches:
		var t: float = b.t
		var center := _log_center(t,length,radius,phase)
		var radial := Vector3(0,cos(float(b.a)),sin(float(b.a)))
		var direction := (radial+Vector3.RIGHT*float(b.lean)).normalized()
		var origin := center+radial*radius*.25
		var reach: float = float(b.length)+radius*.45
		var stub_path := PackedVector3Array([origin,origin+radial*radius*.52,origin+direction*reach*.72,origin+direction*reach+Vector3.RIGHT*radius*.18])
		var stub_radii := PackedFloat32Array([float(b.radius)*.65,float(b.radius)*1.45,float(b.radius)*.72,float(b.radius)*.61])
		_broken_stub(bark,wood,stub_path,stub_radii,6+q*3,float(b.phase))
	if weather > .3 or "moss" in name:
		for i in range(int((7+q*7)*weather)):
			var row := rng.randi_range(1,segments-1)
			var j := rng.randi_range(0,maxi(1,sides/7))
			var origin: Vector3 = outer[row][j]
			var direction := Vector3(rng.randf_range(-.2,.2),1,rng.randf_range(-.2,.2))
			G.tube(moss,G.curved_path(origin,direction,size*.06,Vector3.ZERO,2,0),PackedFloat32Array([size*.025,size*.014,size*.001]),4,0,.15)

static func _log_center(t: float, length: float, radius: float, phase: float) -> Vector3:
	return Vector3((t-.5)*length,radius*(1.08+.24*sin(t*PI)+.1*sin(t*5+phase)),radius*(.48*sin(t*PI+phase)-.48*sin(phase)+.35*t*t))

static func _shell_surface(target: Dictionary, rings: Array, centers: PackedVector3Array, distances: PackedFloat32Array, sides: int, inward: bool) -> void:
	var base: int = target.vertices.size()
	for row in rings.size():
		for j in range(sides+1):
			var around: Vector3 = rings[row][(j+1)%sides]-rings[row][posmod(j-1,sides)]
			var along: Vector3 = rings[mini(row+1,rings.size()-1)][j]-rings[maxi(row-1,0)][j]
			var radial: Vector3 = rings[row][j]-centers[row]
			var normal := around.cross(along).normalized()
			if normal.dot(radial)<0: normal = -normal
			if inward: normal = -normal
			G.vertex(target,rings[row][j],normal,Vector2(float(j)/sides,distances[row]))
	for row in range(rings.size()-1):
		for j in sides:
			var a := base+row*(sides+1)+j
			G.quad(target,a,a+1,a+sides+2,a+sides+1)

static func _broken_end(target: Dictionary, outside: PackedVector3Array, inside: PackedVector3Array, center: Vector3, direction: Vector3, sides: int, radius: float) -> void:
	# Flat-shaded uneven fracture facets, each meeting the actual shell boundary.
	var frame := G.basis_y(direction)
	for j in sides:
		var a := outside[j]
		var b := outside[j+1]
		var c := inside[j+1] if not inside.is_empty() else center
		var d := inside[j] if not inside.is_empty() else center
		var normal := (b-a).cross(c-a).normalized()
		if normal.dot(direction)<0: normal = -normal
		var base: int = target.vertices.size()
		for v in [a,b,c,d]:
			var delta: Vector3 = v-center
			G.vertex(target,v,normal,Vector2(.5+delta.dot(frame.x)/(radius*2.8),.5+delta.dot(frame.z)/(radius*2.8)))
		G.quad(target,base,base+1,base+2,base+3)

static func _broken_stub(bark: Dictionary, wood: Dictionary, path: PackedVector3Array, radii: PackedFloat32Array, sides: int, phase: float) -> void:
	var rings: Array = []
	var distances := PackedFloat32Array()
	for i in path.size():
		var tangent := (path[mini(i+1,path.size()-1)]-path[maxi(0,i-1)]).normalized()
		var frame := G.basis_y(tangent)
		var ring := PackedVector3Array()
		distances.append(0.0 if i==0 else distances[-1]+path[i].distance_to(path[i-1]))
		for j in range(sides+1):
			var a := TAU*float(j%sides)/sides
			var radial := frame.x*cos(a)+frame.z*sin(a)
			var shape := 1+.14*sin(a*2+phase)+.09*sin(a*3-phase)
			# Fracture teeth must not fold backwards through the preceding ring.
			# The final stub span can be shorter than its radius at some seeds.
			var fracture_scale := minf(radii[i],path[i].distance_to(path[i-1])*.28) if i==path.size()-1 else 0.0
			var jagged := tangent*fracture_scale*(.45*sin(a*3+phase)+.23*sin(a*5-phase)) if i==path.size()-1 else Vector3.ZERO
			ring.append(path[i]+radial*radii[i]*shape+jagged)
		rings.append(ring)
	_shell_surface(bark,rings,path,distances,sides,false)
	_broken_end(wood,rings[-1],PackedVector3Array(),path[-1],(path[-1]-path[-2]).normalized(),sides,radii[-1])

static func _stump(bark: Dictionary, wood: Dictionary, dark: Dictionary, name: String, height: float, radius: float, size: float, q: int, rng: RandomNumberGenerator) -> void:
	height = maxf(height,.05*size) if is_finite(height) else .8*size
	radius = maxf(radius,.01*size) if is_finite(radius) else .25*size
	# The cut face copies the EXACT deformed outer-shell boundary. It is never
	# a separate circular lid above a fluted, leaning trunk.
	var sides: int = [24,40,56][q]
	var rows: int = [8,12,16][q]
	var phase := rng.randf()*TAU
	var root_angles: Array = []
	var root_strengths: Array = []
	for root in 5:
		root_angles.append(phase+float(root)*TAU/5+rng.randf_range(-.24,.24))
		root_strengths.append(rng.randf_range(.55,1.15))
	var broken := "broken" in name
	var hollow := "hollow" in name
	var rim := PackedVector3Array()
	var centers := PackedVector3Array()
	wood.material.color = Color(.38,.29,.19)
	wood.material.scale = 1.0
	bark.material.scale = 1.6
	dark.material.color = Color(.10,.085,.065)
	dark.material.scale = 1.6
	var start: int = bark.vertices.size()
	for row in range(rows+1):
		var t := float(row)/rows
		var center := Vector3(radius*.10*t*t,height*t,0)
		centers.append(center)
		for j in range(sides+1):
			var a := TAU*float(j)/sides
			var radial := Vector3(cos(a),0,sin(a))
			var roots := 0.0
			var root_derivative := 0.0
			for root in root_angles.size():
				var delta := angle_difference(float(root_angles[root]),a)
				var lobe := float(root_strengths[root])*exp(-delta*delta/.20)
				roots += lobe
				root_derivative += lobe*(-2*delta/.20)
			var r := radius*(.71+.33*pow(1-t,3))*(1+.055*sin(a*5+phase)+.024*sin(a*9-phase))
			r += radius*(.18+roots*1.05)*pow(1-t,6)
			var peak := height*(.025*sin(a*3+phase)+(.085*pow(maxf(0,sin(a*3+phase)),10)*(.35+.65*maxf(0,sin(a*7-phase))) if broken else 0.0))*pow(t,9)
			var position := center+radial*r+Vector3.UP*peak
			var ripple := 1+.055*sin(a*5+phase)+.024*sin(a*9-phase)
			var dr_dt := -radius*.99*pow(1-t,2)*ripple-radius*6*(.18+roots*1.05)*pow(1-t,5)
			var dr_da := radius*(.71+.33*pow(1-t,3))*(.275*cos(a*5+phase)+.216*cos(a*9-phase))+radius*root_derivative*1.05*pow(1-t,6)
			var tangent := Vector3(-sin(a),0,cos(a))
			var normal := (radial-Vector3.UP*dr_dt/height-tangent*dr_da/maxf(r,.001)).normalized()
			G.vertex(bark,position,normal,Vector2(float(j)/sides,position.y))
			if row==rows: rim.append(position)
	for row in rows:
		for j in sides:
			var a := start+row*(sides+1)+j
			G.quad(bark,a,a+1,a+sides+2,a+sides+1)
	# Seal base at ground. Material seam duplicates positions, not geometry gaps.
	var bottom := G.vertex(bark,Vector3.ZERO,Vector3.DOWN,Vector2(.5,.5))
	# Separate cap normals: flared shell normals point mostly upward and must
	# not override the downward cap orientation during face construction.
	var bottom_ring := PackedInt32Array()
	for j in range(sides+1):
		bottom_ring.append(G.vertex(bark,bark.vertices[start+j],Vector3.DOWN,Vector2.ZERO))
	for j in sides: G.face(bark,bottom,bottom_ring[j],bottom_ring[j+1])
	var inner := PackedVector3Array()
	for j in range(sides+1):
		var p: Vector3 = rim[j]
		var relative := p-centers[-1]
		inner.append(centers[-1]+Vector3(relative.x*.66,-height*(.035 if broken else .012),relative.z*.66))
	var wstart: int = wood.vertices.size()
	for j in range(sides+1):
		for p in [rim[j],inner[j]]:
			G.vertex(wood,p,Vector3.UP,Vector2(.5+p.x/(radius*1.6),.5+p.z/(radius*1.6)))
	for j in sides:
		var a := wstart+j*2
		G.quad(wood,a,a+2,a+3,a+1)
	if not hollow:
		var c := G.vertex(wood,centers[-1]-Vector3.UP*height*(.045 if broken else .012),Vector3.UP,Vector2(.5,.5))
		for j in sides: G.face(wood,c,wstart+j*2+1,wstart+(j+1)*2+1)
	else:
		var dstart: int = dark.vertices.size()
		for j in range(sides+1):
			var radial := Vector3(inner[j].x-centers[-1].x,0,inner[j].z).normalized()
			G.vertex(dark,inner[j],-radial,Vector2(float(j)/sides,1))
			G.vertex(dark,Vector3(inner[j].x*.82,height*.12,inner[j].z*.82),(-radial+Vector3.UP*.3).normalized(),Vector2(float(j)/sides,0))
		for j in sides:
			var a := dstart+j*2
			G.quad(dark,a,a+2,a+3,a+1)
		var c := G.vertex(dark,Vector3(0,height*.12,0),Vector3.UP,Vector2(.5,.5))
		for j in sides: G.face(dark,c,dstart+j*2+1,dstart+(j+1)*2+1)

static func _network(bark: Dictionary, wood: Dictionary, name: String, length: float, radius: float, size: float, q: int, rng: RandomNumberGenerator) -> void:
	var root_ball: bool = G.has_any(name,["ball","uprooted"])
	var bridge: bool = "bridge" in name
	var count := 6+q*3
	if "fine" in name or "hair" in name: count *= 2
	for i in count:
		var a := i*2.399963
		var radial := Vector3(cos(a),0,sin(a))
		var start := Vector3.ZERO
		if root_ball: start = Vector3(0,radius*1.7,0)
		var extent := length*rng.randf_range(.35,.72)
		var path := PackedVector3Array()
		for j in range(6+q*2):
			var t := float(j)/(5+q*2)
			var y := radius*.1
			if root_ball: y += radius*1.7*pow(1-t,2)
			if bridge: y += sin(t*PI)*length*.30
			path.append(start.lerp(radial*extent,t)+Vector3(sin(t*7+a)*radius*.3,y,sin(t*5-a)*radius*.3)*sin(t*PI))
		G.tube(bark,path,G.tapered_radii(radius*rng.randf_range(.5,.9),path.size(),.025),6+q*2,a,.10)
		for j in range(2,path.size()-1,2):
			var dir := radial.rotated(Vector3.UP,rng.randf_range(-1.3,1.3))
			var lateral := G.curved_path(path[j],dir,extent*.4,Vector3.DOWN*radius*.15,4,a+j)
			G.tube(bark,lateral,G.tapered_radii(radius*.20,5,.02),4+q,a,.06)
	if root_ball:
		G.tube(wood,G.curved_path(Vector3.ZERO,Vector3.UP,radius*3,Vector3(radius*.5,0,0),4,0),G.tapered_radii(radius,5,.7),9+q*3,0,.1)

static func _curtain(bark: Dictionary, name: String, length: float, radius: float, size: float, q: int, rng: RandomNumberGenerator) -> void:
	var count := 8+q*6
	for i in count:
		var x := (float(i)/maxi(count-1,1)-.5)*length*.7
		# Canonical attachment origin is at the ceiling; +Y is its outward normal.
		var start := Vector3(x,0,rng.randf_range(-.15,.15)*size)
		var extent := length*rng.randf_range(.55,1.0)
		var path := G.curved_path(start,Vector3.UP,extent,Vector3(sin(i)*size*.2,0,cos(i)*size*.2),7+q*2,float(i))
		G.tube(bark,path,G.tapered_radii(radius*rng.randf_range(.4,1),path.size(),.02),5+q,i,.07)
		if q > 0:
			for j in range(2,path.size()-1,3):
				var dir := Vector3(rng.randf_range(-.6,.6),1,rng.randf_range(-.4,.4)).normalized()
				G.tube(bark,G.curved_path(path[j],dir,length*.19,Vector3.ZERO,3,i+j),G.tapered_radii(radius*.25,4,.02),4,i,0)

static func _vine(bark: Dictionary, components: Array, name: String, form: String, length: float, radius: float, size: float, q: int, rng: RandomNumberGenerator, dna: Dictionary) -> void:
	var hanging: bool = "hanging" in name
	var count := 3+q*2
	var foliage: Dictionary = G.foliage_material(dna,Color(.16,.32,.065))
	for i in count:
		var phase := i*2.399963+rng.randf_range(-.45,.45)
		var vine_length := length*rng.randf_range(.85,1.12)
		var path := PackedVector3Array()
		var segments := 12+q*5
		for j in range(segments+1):
			var t := float(j)/segments
			var angle := t*TAU*(1.4+i*.21)+phase
			var r := size*(.20+.10*sin(t*PI)+.035*sin(t*7+phase))
			path.append(Vector3(cos(angle)*r,t*vine_length,sin(angle)*r))
		G.tube(bark,path,G.tapered_radii(radius,path.size(),.14),5+q*2,phase,.08)
		for j in range(2,path.size()-1,2):
			var origin: Vector3 = path[j]
			var dir := Vector3(cos(j*1.7+phase),.15,sin(j*1.7+phase))
			if form == "ivy" or "cluster" in name:
				G.component(components,"leaf_lobed",origin,dir,Vector3.ONE*size*.25,0,foliage)
			if "thorn" in name:
				G.tube(bark,PackedVector3Array([origin,origin+dir*size*.1+Vector3.UP*size*.03]),PackedFloat32Array([radius*.25,size*.0005]),4,0,0)

static func _inner_tube(target: Dictionary, path: PackedVector3Array, outer_radii: PackedFloat32Array, sides: int, ratio: float) -> void:
	var inner := G.part("inner",target.material)
	var radii := outer_radii.duplicate()
	for i in radii.size(): radii[i] *= ratio
	G.tube(inner,path,radii,sides,1,.07,false)
	for i in inner.normals.size(): inner.normals[i] = -inner.normals[i]
	for i in range(0,inner.indices.size(),3):
		var temp: int = inner.indices[i+1]
		inner.indices[i+1] = inner.indices[i+2]
		inner.indices[i+2] = temp
	var offset: int = target.vertices.size()
	target.vertices.append_array(inner.vertices)
	target.normals.append_array(inner.normals)
	target.uvs.append_array(inner.uvs)
	for i in inner.indices: target.indices.append(i+offset)

static func _end_ring(target: Dictionary, center: Vector3, normal: Vector3, outer: float, inner: float, sides: int, phase: float) -> void:
	var frame := G.basis_y(normal)
	var base: int = target.vertices.size()
	for j in range(sides+1):
		var a := TAU*float(j)/sides
		var radial := frame.x*cos(a)+frame.z*sin(a)
		var noise := 1+.08*sin(a*5+phase)
		G.vertex(target,center+radial*outer*noise,normal,Vector2(.5,.5)+Vector2(cos(a),sin(a))*.5)
		G.vertex(target,center+radial*inner*noise,normal,Vector2(.5,.5)+Vector2(cos(a),sin(a))*.5*inner/outer)
	for j in sides:
		G.quad(target,base+j*2,base+j*2+1,base+j*2+3,base+j*2+2)
