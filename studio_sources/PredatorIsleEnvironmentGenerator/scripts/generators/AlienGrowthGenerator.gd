extends RefCounted
## Environmental hive tissue. This is not a creature generator or cave mesher.
## Seeded growth grammars create connected support, vascular and tissue regions.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")
const O = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/OrganicGeometry.gd")

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var ctx: Dictionary = O.context(definition,dna)
	var name: String = str(ctx.label).strip_edges()
	if name.is_empty(): name = str(ctx.params.get("growth_form","biomass"))
	name = name.to_lower().replace("_"," ").replace("-"," ")
	if str(ctx.params.get("growth_form",""))=="infection" or ctx.params.has("host_prop_id"):
		return {"parts":[],"components":[],"metadata":{"requires_host":true,"preserves_host":true},"error":"Infection is an overlay: generate the assigned host, then call infection_overlay with its real geometry."}
	var flesh: Dictionary = O.part("Swollen hive tissue","flesh",ctx)
	var nerve: Dictionary = O.part("Connected vascular fibers","root",ctx)
	var neural: Dictionary = O.part("Neural folds","neural",ctx)
	var armor: Dictionary = O.part("Hardened organic ridges","armor",ctx)
	var membrane: Dictionary = O.part("Stretched membrane","membrane",ctx)
	var slime: Dictionary = O.part("Wet secretion","slime",ctx)
	var sensory: Dictionary = O.part("Protected sensory tissue","sensory",ctx)
	var metadata: Dictionary = {"family":"alien_growth","growth_form":name,"organism_palette":"predator_isle_hive_beige_v1","anatomy_generated":false,"light_sensitive":true,"protected_by_shade":bool(ctx.params.get("protected_by_shade",false)),"underground_cover":bool(ctx.params.get("underground_cover",false)),"membrane_shielding":false,"organic_armor_shielding":false,"recommended_shielding":str(ctx.params.get("shielding","shade_or_underground")),"local_effects":[]}
	if "brain" in name or "neural mass" in name or "junction" in name or "biomass" in name or "neural tissue" in name or name=="neural" or "specialized hive" in name:
		_neural_mass(flesh,neural,nerve,ctx,name)
	elif "membrane" in name or "wall" in name or "lining" in name or "surface module" in name or "chamber" in name:
		_membrane_structure(membrane,nerve,armor,ctx,name)
		metadata.membrane_shielding = true
	elif "arch" in name or "bridge" in name:
		_arch(flesh,nerve,membrane,ctx,"bridge" in name)
		metadata.membrane_shielding = "bridge" in name
	elif "pore" in name or "porous" in name or "holey" in name or "sponge" in name or "cavit" in name:
		_porous(flesh,nerve,armor,ctx,name)
	elif "hollow" in name:
		O.chimney(flesh,nerve,Vector3.ZERO,1.0,1.6,ctx,Vector2(0.15,-0.08),0.55)
		_roots(nerve,ctx,0.9,8)
	elif "column" in name or "tower" in name or "support" in name:
		_column(flesh,nerve,armor,ctx)
	elif "sac" in name or "bulb" in name or "pod" in name or "incubat" in name or "nodule" in name:
		_sacs(flesh,nerve,membrane,sensory,ctx,name)
		metadata.membrane_shielding = "pod" in name or "incubat" in name
		metadata.local_effects.append({"type":"organic_fluid_drip","rate":0.1,"local_only":true})
	elif "sensory" in name or "communication" in name or "light" in name:
		_sensory(flesh,nerve,armor,sensory,ctx,name)
		metadata.organic_armor_shielding = true
	elif "slime" in name or "resin" in name or "secretion" in name:
		_secretions(slime,flesh,nerve,ctx,name)
		metadata.local_effects.append({"type":"organic_fluid_drip","rate":0.35,"local_only":true})
	elif "plate" in name or "ridge" in name:
		_plates(armor,nerve,membrane,ctx,name)
	else:
		_network(nerve,flesh,ctx,name)
	return O.finish([flesh,nerve,neural,armor,membrane,slime,sensory],ctx,metadata)

static func _roots(nerve: Dictionary,ctx: Dictionary,radius: float,count: int,origin: Vector3 = Vector3.ZERO) -> void:
	var random: RandomNumberGenerator = ctx.rng
	# Several growth fronts, not an evenly spaced ornamental radial star.
	var fronts: Array[float] = [random.randf()*TAU,random.randf()*TAU,random.randf()*TAU]
	for i in range(count):
		var a: float = fronts[i%fronts.size()]+random.randf_range(-0.42,0.42)
		var reach: float = radius*random.randf_range(0.76,1.85)
		var start: Vector3 = origin+Vector3(cos(a)*radius*0.20,radius*random.randf_range(0.28,0.48),sin(a)*radius*0.20)
		var bend: float = random.randf_range(-0.38,0.38)
		var elbow: Vector3 = origin+Vector3(cos(a+bend)*reach*0.50,0.028,sin(a+bend)*reach*0.50)
		var end: Vector3 = origin+Vector3(cos(a+bend*0.5)*reach,0.018,sin(a+bend*0.5)*reach)
		var path: Array[Vector3] = O.curve(start,start.lerp(elbow,0.65)+Vector3.DOWN*radius*0.08,elbow,7)
		var tail: Array[Vector3] = O.curve(elbow,elbow.lerp(end,0.52)+Vector3(-sin(a),0,cos(a))*radius*bend,end,8)
		for j in range(1,tail.size()): path.append(tail[j])
		var thickness: float = radius*random.randf_range(0.065,0.13)
		O.cable(nerve,path,thickness,8+int(ctx.quality),random.randf_range(0.13,0.25))
		if i%2==0:
			var parent: Vector3 = path[8]
			var tip: Vector3 = end+Vector3(-sin(a),0,cos(a))*radius*random.randf_range(-0.42,0.42)
			O.cable(nerve,O.curve(parent,parent.lerp(tip,0.55)+Vector3.UP*0.012,tip,7),thickness*0.42,5+int(ctx.quality),0.20)

static func _neural_mass(flesh: Dictionary,_neural: Dictionary,_nerve: Dictionary,ctx: Dictionary,name: String) -> void:
	# One radial skin, not overlapping balls clad in intersecting tube gyri.
	# Broad, band-limited folded relief is part of the skin itself; radial
	# positivity guarantees no buried/backtracking fold-shell intersections.
	var q:int=int(ctx.quality)
	var sides:int=[48,72,96][q]
	var rows:int=[28,42,56][q]
	var phase:float=float(posmod(int(ctx.seed),10007))*.017
	var extent:=Vector3(1.05+.10*sin(phase),.68+.06*cos(phase*.7),.73+.08*sin(phase*.8))
	if "junction" in name: extent.x*=1.12
	extent.x*=1+(float(ctx.variation)-.55)*.35
	flesh.name="Neural folds continuous skin"
	flesh.material=O.tissue("neural",ctx)
	flesh.material["roughness"]=.74
	flesh.material["normal_strength"]=.30
	flesh.material["scale"]=2.0
	flesh["_prepared_normals"]=true
	var rings:Array=[]
	var min_y:=INF
	for row in range(rows+1):
		var ring:Array[int]=[]
		var theta:=PI*float(row)/rows
		for col in range(sides+1):
			var angle:=TAU*float(col%sides)/sides
			var unit:=Vector3(sin(theta)*cos(angle),cos(theta),sin(theta)*sin(angle))
			if row==0: unit=Vector3.UP
			elif row==rows: unit=Vector3.DOWN
			var point:=_biomass_skin_point(unit,extent,phase,ctx)
			var tangent:=unit.cross(Vector3.UP).normalized()
			if tangent.length_squared()<.5: tangent=unit.cross(Vector3.RIGHT).normalized()
			var bitangent:=unit.cross(tangent).normalized()
			var e:=.001
			var du:=_biomass_skin_point((unit+tangent*e).normalized(),extent,phase,ctx)-_biomass_skin_point((unit-tangent*e).normalized(),extent,phase,ctx)
			var dv:=_biomass_skin_point((unit+bitangent*e).normalized(),extent,phase,ctx)-_biomass_skin_point((unit-bitangent*e).normalized(),extent,phase,ctx)
			var normal:=du.cross(dv).normalized()
			if normal.dot(unit)<0: normal=-normal
			var idx:int=flesh.vertices.size();ring.append(idx)
			flesh.vertices.append(point);flesh.normals.append(normal)
			flesh.uvs.append(Vector2(float(col)/sides,float(row)/rows))
			var tint:=.93+.07*sin(unit.x*3+unit.z*4+phase)
			flesh.colors.append(Color(tint,tint,tint,1))
			min_y=minf(min_y,point.y)
		rings.append(ring)
	for row in rows:
		for col in sides:
			var a:int=rings[row][col];var b:int=rings[row][col+1]
			var c:int=rings[row+1][col+1];var d:int=rings[row+1][col]
			if row>0: _skin_face(flesh,a,b,c)
			if row<rows-1: _skin_face(flesh,a,c,d)
	# A soft grounded basal cushion, without decorative woody twig roots.
	for i in flesh.vertices.size(): flesh.vertices[i].y-=min_y

static func _biomass_skin_point(unit:Vector3,extent:Vector3,phase:float,ctx:Dictionary) -> Vector3:
	var lobulation:=1.0+.105*cos(unit.x*5.2+phase*.18)+.045*sin(unit.z*3.1+phase)
	var winding:=unit.x*10.5+1.35*sin(unit.y*3.8+phase)+.9*sin(unit.z*4.2-phase*.3)
	var crossed:=unit.z*8.7+.9*sin(unit.x*4.1+phase*.5)+unit.y*2.0
	var fold:=sin(winding)*.095+sin(winding*2.0)*.020+sin(crossed)*.035
	# Preserve calm tissue on the underside; dense folds belong to exposed crown.
	fold*=smoothstep(-.85,-.2,unit.y)*(.65+.45*float(ctx.detail))
	var point:=unit*extent*(lobulation+fold)
	# Compression creates a broad, weight-bearing underside while keeping a
	# strictly monotonic radial surface and a closed manifold.
	if point.y<-.25: point.y=-.25+(point.y+.25)*.48
	return point

static func _skin_face(part:Dictionary,a:int,b:int,c:int) -> void:
	var cross:Vector3=(part.vertices[b]-part.vertices[a]).cross(part.vertices[c]-part.vertices[a])
	if cross.dot(part.normals[a]+part.normals[b]+part.normals[c])>0:
		part.indices.append_array(PackedInt32Array([a,c,b]))
	else:part.indices.append_array(PackedInt32Array([a,b,c]))

static func _column(flesh: Dictionary,nerve: Dictionary,armor: Dictionary,ctx: Dictionary) -> void:
	var h: float = float(ctx.params.get("height",2.9))
	h = clampf(h,0.6,6.0)
	var random: RandomNumberGenerator = ctx.rng
	var core: Array[Vector3] = []
	var core_radii: Array[float] = []
	var steps: int = 18+int(ctx.quality)*6
	for i in range(steps+1):
		var t: float = float(i)/float(steps)
		core.append(Vector3(sin(t*2.3)*0.17,h*t,sin(t*3.4)*0.12))
		core_radii.append(0.32*(1.0-t*0.52)+0.13*pow(sin(PI*t),3.0))
	O.profile_cable(flesh,core,core_radii,14+int(ctx.quality)*4)
	for i in range(9):
		var a: float = float(i)*TAU/9.0
		var path: Array[Vector3] = []
		for k in range(steps+1):
			var t: float = float(k)/float(steps)
			var rad: float = core_radii[k]*(1.0+0.07*sin(t*8.0+a))
			path.append(core[k]+Vector3(cos(a+t*1.3)*rad,0,sin(a+t*1.3)*rad))
		O.cable(nerve if i%3 else armor,path,0.075+random.randf()*0.035,7+int(ctx.quality)*2,0.45)
		if i%3==0:
			var end: Vector3 = core[int(steps*0.76)]+Vector3(cos(a)*0.7,h*0.08,sin(a)*0.7)
			O.cable(nerve,O.curve(path[int(steps*0.48)],path[int(steps*0.7)]+Vector3(cos(a)*0.65,0.0,sin(a)*0.65),end,12),0.10,9,0.07)
	_roots(nerve,ctx,0.75,9)
	O.bulb(flesh,core[-1]+Vector3.UP*0.14,Vector3(0.26,0.37,0.25),ctx,6.0)

static func _sacs(flesh: Dictionary,nerve: Dictionary,membrane: Dictionary,sensory: Dictionary,ctx: Dictionary,name: String) -> void:
	var random: RandomNumberGenerator = ctx.rng
	var cluster: bool = "incubat" in name or "growth pods" in name or "nodul" in name
	var count: int = clampi(int(ctx.params.get("count",5 if cluster else 1)),1,12)
	# Distant clustered nodules retain their full vascular silhouettes while
	# sharing a coarser capsule skin; single sacs and higher LODs stay exact.
	if cluster and int(ctx.quality)==0:
		ctx=ctx.duplicate()
		ctx["surface_resolution_scale"]=.75
	if count>6:
		ctx=ctx.duplicate()
		ctx.quality=maxi(0,int(ctx.quality)-1)
	for i in range(count):
		var a: float = float(i)*2.399963
		var r: float = sqrt(float(i))*0.40
		var height: float = random.randf_range(0.49,0.76) if cluster else 1.03
		var center: Vector3 = Vector3(cos(a)*r,height+0.14,sin(a)*r)
		var extent: Vector3 = Vector3(height*(0.55+float(ctx.variation)*0.22),height,height*(0.54+float(ctx.variation)*0.16))
		if float(ctx.damage)>0.65: O.casing(flesh,nerve,center,extent,ctx)
		else: O.bulb(flesh,center,extent,ctx,5.0,true)
		for vein in range(8):
			var va: float = float(vein)*TAU/8.0+random.randf_range(-0.23,0.23)
			var phase: float = random.randf()*TAU
			var tip_theta: float = random.randf_range(0.35,1.7)
			var path: Array[Vector3] = []
			var steps: int = 16+int(ctx.quality)*5
			for k in range(steps+1):
				var t: float = float(k)/float(steps)
				var theta: float = lerpf(PI-0.08,maxf(1.0,tip_theta) if float(ctx.damage)>0.65 else tip_theta,t)
				path.append(O.bulb_point(center,extent*1.013,theta,va+0.28*sin(theta*2.3+phase),float(ctx.seed%1237)*0.07+float(ctx.variation)*2.8,5.0,true))
			O.cable(nerve,path,0.023 if cluster else 0.035,6+int(ctx.quality),0.15)
			if vein%2==0:
				var branch: Array[Vector3] = [path[steps/2]]
				var mid_theta: float = lerpf(PI-0.08,tip_theta,0.5)
				for k in range(1,9):
					var t: float = float(k)/8.0
					var theta: float = mid_theta-t*0.5
					var angle: float = va+0.28*sin(mid_theta*2.3+phase)+t*(0.42 if vein%4==0 else -0.42)
					branch.append(O.bulb_point(center,extent*1.012,theta,angle,float(ctx.seed%1237)*0.07+float(ctx.variation)*2.8,5.0,true))
				O.cable(nerve,branch,0.016 if cluster else 0.022,6,0.10)
		_roots(nerve,ctx,height*0.58,3 if cluster else 5,center*Vector3(1,0,1))
		if "pod" in name or "incubat" in name:
			for panel in range(3):
				var pa: float = float(panel)*TAU/3.0
				var low: Vector3 = center-Vector3.UP*height*0.92
				var tip: Vector3 = center+Vector3.UP*height*1.02
				var left: Vector3 = center+Vector3(cos(pa)*height*0.83,0.0,sin(pa)*height*0.83)
				var right: Vector3 = center+Vector3(cos(pa+0.55)*height*0.83,0.0,sin(pa+0.55)*height*0.83)
				O.membrane(membrane,low,left,tip,right,ctx,0.06)
		if "biolum" in name: O.bulb(sensory,center+Vector3(0,height*0.15,-height*0.60),Vector3(0.11,0.2,0.06),ctx,4.0)

static func _membrane_tri_point(center: Vector3,a: Vector3,b: Vector3,u: float,v: float) -> Vector3:
	var w: float = 1.0-u-v
	return center*w+a*u+b*v+(center-(a+b)*0.5)*0.72*u*v+Vector3(0,0,0.24)*27.0*u*v*w

static func _bay_point(a: Vector3,b: Vector3,c: Vector3,d: Vector3,u: float,v: float,phase: float) -> Vector3:
	var point: Vector3 = a.lerp(b,u).lerp(d.lerp(c,u),v)
	var stretch: float = sin(PI*u)*sin(PI*v)
	return point+Vector3(0,-0.06*stretch,stretch*(0.14*sin(phase)+0.018*sin(u*26.0+v*7.0+phase)))

static func _membrane_structure(membrane: Dictionary,nerve: Dictionary,armor: Dictionary,ctx: Dictionary,name: String) -> void:
	var random: RandomNumberGenerator = ctx.rng
	# Several independently rooted junctions support unequal tissue bays. There
	# is no hub, radial umbrella, closed rectangular frame or manufactured bars.
	var points: Array[Vector3] = [Vector3(-1.22,0.08,0),Vector3(-1.01,0.86,-0.03),Vector3(-1.09,1.57,0.04),Vector3(-0.57,2.35,-0.06),Vector3(0.15,2.05,0.12),Vector3(0.94,2.24,0.02),Vector3(1.27,1.40,0.08),Vector3(0.80,0.57,-0.03),Vector3(0.94,0.10,0),Vector3(-0.42,0.74,0.12),Vector3(-0.26,1.48,0.03),Vector3(0.52,1.36,-0.07),Vector3(0.28,0.35,0.09)]
	var scale_value: float = 0.7 if "flap" in name else 1.0
	for i in range(points.size()):
		points[i] *= scale_value
		points[i].x *= 1.0+(float(ctx.variation)-0.55)*0.25
		points[i] += Vector3(random.randf_range(-0.07,0.07),random.randf_range(-0.05,0.05),random.randf_range(-0.045,0.045))*scale_value
	var bays: Array = [[0,1,10,9],[1,2,3,10],[10,3,4,11],[4,5,6,11],[11,6,7,12],[9,10,11,12],[0,9,12,8]]
	var steps: int = 9+int(ctx.quality)*5
	for bay in range(bays.size()):
		var ids: Array = bays[bay]
		var a: Vector3 = points[ids[0]]
		var b: Vector3 = points[ids[1]]
		var c: Vector3 = points[ids[2]]
		var d: Vector3 = points[ids[3]]
		var phase: float = float(bay)*1.73+float(ctx.seed%31)
		for row in range(steps):
			for col in range(steps):
				var u: float = float(row)/float(steps)
				var v: float = float(col)/float(steps)
				var du: float = 1.0/float(steps)
				var tear: Vector2 = (Vector2(u,v)-Vector2(0.61,0.67))/Vector2(0.16+float(ctx.damage)*0.16,0.23+float(ctx.damage)*0.2)
				if bay in [2,5] and tear.length()<1.0+0.11*sin(u*41.0+v*33.0): continue
				if bay==4 and float(ctx.damage)>0.65 and u>0.7 and v>0.6: continue
				var p0: Vector3 = _bay_point(a,b,c,d,u,v,phase)
				var p1: Vector3 = _bay_point(a,b,c,d,u+du,v,phase)
				var p2: Vector3 = _bay_point(a,b,c,d,u+du,v+du,phase)
				var p3: Vector3 = _bay_point(a,b,c,d,u,v+du,phase)
				var tint: Color = Color(0.91+0.06*sin(u*3.0+phase),0.88+0.06*sin(v*4.0+phase),0.85+0.06*sin(u*2.0+v*2.0+phase))
				G.tri(membrane,p0,p1,p2,Vector2(p0.x,p0.y),Vector2(p1.x,p1.y),Vector2(p2.x,p2.y),Vector3.BACK,tint)
				G.tri(membrane,p0,p2,p3,Vector2(p0.x,p0.y),Vector2(p2.x,p2.y),Vector2(p3.x,p3.y),Vector3.BACK,tint)
		for vein in range(3):
			var u0: float = 0.14+float(vein)*0.24
			var path: Array[Vector3] = []
			for k in range(15):
				var v: float = float(k)/14.0
				var u: float = u0+0.11*sin(v*3.1+phase)
				path.append(_bay_point(a,b,c,d,u,v,phase)+Vector3(0,0,0.006))
			if bay in [2,5]:
				# Do not bridge a tear with a magically floating fine vein.
				path.resize(7)
			O.cable(nerve,path,0.007+float(vein%2)*0.004,4+int(ctx.quality),0.18)
	var edges: Array = [[0,9,0.10],[9,10,0.085],[10,3,0.07],[8,12,0.085],[12,11,0.075],[11,5,0.055],[10,2,0.045],[10,4,0.033],[11,6,0.040],[12,7,0.033],[9,12,0.036]]
	for edge: Array in edges:
		var a: Vector3 = points[edge[0]]
		var b: Vector3 = points[edge[1]]
		O.cable(nerve,O.curve(a,a.lerp(b,0.52)+Vector3(0.018,0.012,0),b,10+int(ctx.quality)*3),float(edge[2])*scale_value,8+int(ctx.quality),0.68)
	# Small curled connective edges, deliberately not a perimeter frame.
	O.cable(armor,O.curve(points[2],points[2].lerp(points[3],0.5)+Vector3(0.06,-0.08,0.02),points[3],12),0.012*scale_value,5,0.3)
	O.cable(armor,O.curve(points[5],points[5].lerp(points[6],0.5)+Vector3(-0.04,0.02,0.02),points[6],12),0.010*scale_value,5,0.25)

static func _arch(flesh: Dictionary,nerve: Dictionary,membrane: Dictionary,ctx: Dictionary,bridge: bool) -> void:
	var steps: int = 24+int(ctx.quality)*8
	for side: float in [-1.0,1.0]:
		var path: Array[Vector3] = []
		var radii: Array[float] = []
		for i in range(steps+1):
			var t: float = float(i)/float(steps)
			path.append(Vector3(lerpf(-1.6,1.6,t),0.06+sin(t*PI)*(0.65 if bridge else 2.25),side*(0.38 if bridge else 0.22)+0.08*sin(t*TAU)))
			radii.append((0.15 if bridge else 0.20)*(1.0+0.23*cos(t*TAU)))
		O.profile_cable(flesh,path,radii,12+int(ctx.quality)*3)
		for k in range(3):
			var vascular: Array[Vector3] = []
			for i in range(steps+1): vascular.append(path[i]+Vector3(0,0.05+float(k)*0.04,side*(0.07+float(k)*0.06)))
			O.cable(nerve,vascular,0.035,7,0.7)
	for i in range(8):
		var t: float = (float(i)+0.5)/8.0
		var x: float = lerpf(-1.6,1.6,t)
		var y: float = 0.06+sin(t*PI)*(0.65 if bridge else 2.25)
		O.cable(nerve,O.curve(Vector3(x,y,-0.46 if bridge else -0.29),Vector3(x,y+0.08,0),Vector3(x,y,0.46 if bridge else 0.29),6),0.055,7,0.8)
	if bridge:
		for i in range(10):
			var t0: float = float(i)/10.0
			var t1: float = float(i+1)/10.0
			var a: Vector3 = Vector3(lerpf(-1.6,1.6,t0),0.08+sin(t0*PI)*0.65,-0.38)
			var b: Vector3 = Vector3(lerpf(-1.6,1.6,t1),0.08+sin(t1*PI)*0.65,-0.38)
			O.membrane(membrane,a,b,b+Vector3(0,0,0.76),a+Vector3(0,0,0.76),ctx,0.035)
	for side: float in [-1.0,1.0]:
		for k in range(4):
			var a: float = float(k)*TAU/4.0
			var start: Vector3 = Vector3(side*1.52,0.25,0)
			var end: Vector3 = Vector3(side*1.62+cos(a)*0.5,0.02,sin(a)*0.55)
			O.cable(nerve,O.curve(start,start.lerp(end,0.6),end,8),0.09,8,0.05)

static func _porous(flesh: Dictionary,nerve: Dictionary,armor: Dictionary,ctx: Dictionary,name: String) -> void:
	if "pore" in name or "cavit" in name:
		O.chimney(flesh,nerve,Vector3.ZERO,0.72,0.44,ctx,Vector2.ZERO,0.52)
		_roots(nerve,ctx,0.45,6)
	else:
		flesh.material = O.tissue("armor",ctx)
		flesh.material["roughness"] = 0.78
		flesh.material["pattern"] = "porous"
		flesh.material["region"] = "porous_tissue"
		nerve.material = O.tissue("flesh",ctx)
		nerve.material["color"] = Color(0.47,0.39,0.29)
		nerve.material["roughness"] = 0.80
		nerve.material["pattern"] = "porous"
		nerve.material["region"] = "porous_tissue"
		O.volumetric_sponge(flesh,nerve,ctx)

static func _sensory(flesh: Dictionary,nerve: Dictionary,armor: Dictionary,sensory: Dictionary,ctx: Dictionary,name: String) -> void:
	var retracted: bool = "retract" in name or "light" in name
	O.chimney(armor,nerve,Vector3.ZERO,0.77,0.83 if retracted else 1.27,ctx,Vector2(0.12,0.0),0.5)
	var center: Vector3 = Vector3(0.12,0.57 if retracted else 1.12,0)
	O.bulb(sensory,center,Vector3(0.24,0.19 if retracted else 0.30,0.23),ctx,7.0)
	_roots(nerve,ctx,0.6,7)
	if "communication" in name:
		for i in range(5):
			var a: float = float(i)*TAU/5.0
			var end: Vector3 = center+Vector3(cos(a)*0.65,0.56,sin(a)*0.65)
			O.cable(flesh,O.curve(center,center+Vector3(cos(a)*0.52,0.1,sin(a)*0.52),end,12),0.075,8,0.15)
	if "face" in name:
		# Paired protected environmental receptors, not a creature face/head.
		for side: float in [-1.0,1.0]: O.bulb(sensory,Vector3(side*0.28,0.87,-0.35),Vector3(0.14,0.12,0.07),ctx,5.0)

static func _network(nerve: Dictionary,flesh: Dictionary,ctx: Dictionary,name: String) -> void:
	var hanging: bool = "hanging" in name or "curtain" in name or "strand" in name
	var flat: bool = "vein" in name or "network" in name or "root bundle" in name
	var count: int = 9 if "bundle" in name or "network" in name else 6
	if "thin" in name or "small" in name: count = 5
	count = clampi(int(ctx.params.get("count",count)),2,14)
	var ends: Array = []
	if not "conduit" in name: ends = O.tendril_network(nerve,ctx,count,0.28 if flat else clampf(float(ctx.params.get("height",2.2)),0.3,6.0),1.3,hanging)
	if "conduit" in name:
		var points: Array[Vector3] = O.curve(Vector3(-1.3,0.15,0),Vector3(-0.2,0.72,0.23),Vector3(1.3,0.38,0),22)
		O.cable(flesh,points,0.22,14+int(ctx.quality)*3,0.8)
		for row in range(5):
			var side_path: Array[Vector3] = []
			var angle: float = float(row)*TAU/5.0
			for point: Vector3 in points: side_path.append(point+Vector3(0,cos(angle)*0.21,sin(angle)*0.21))
			O.cable(nerve,side_path,0.042,7,0.7)
		for branch in range(4):
			var parent: Vector3 = points[4+branch*4]
			var side: float = -1.0 if branch%2==0 else 1.0
			var tip: Vector3 = parent+Vector3(0.28,0.08,side*0.72)
			O.cable(nerve,O.curve(parent,parent.lerp(tip,0.5)+Vector3.UP*0.12,tip,10),0.085,8,0.12)
	else:
		for i in range(ends.size()):
			if i%3==0: O.bulb(flesh,ends[i],Vector3(0.065,0.095,0.066),ctx,4.0)

static func _secretions(slime: Dictionary,flesh: Dictionary,nerve: Dictionary,ctx: Dictionary,name: String) -> void:
	var random: RandomNumberGenerator = ctx.rng
	for i in range(8):
		var a: float = float(i)*2.399963
		var r: float = sqrt(float(i))*0.22
		O.bulb(slime,Vector3(cos(a)*r,0.11,sin(a)*r),Vector3(random.randf_range(0.25,0.44),random.randf_range(0.13,0.25),random.randf_range(0.23,0.4)),ctx,5.0)
	if "coated" in name or "growth" in name:
		O.tendril_network(nerve,ctx,5,1.2,0.55,false)
		for i in range(3):
			var x: float = float(i-1)*0.28
			O.bulb(flesh,Vector3(x,0.7,0),Vector3(0.22,0.56,0.24),ctx,5.0)
			O.cable(slime,O.curve(Vector3(x,1.15,-0.19),Vector3(x+0.04,0.65,-0.22),Vector3(x+0.04,0.15,-0.25),12),0.041,7,0.17)

static func _plates(armor: Dictionary,nerve: Dictionary,membrane: Dictionary,ctx: Dictionary,name: String) -> void:
	var count: int = 6
	for i in range(count):
		var z: float = (float(i)-float(count-1)*0.5)*0.24
		var width: float = 0.53+0.08*sin(float(i)*1.9)
		var a: Vector3 = Vector3(-width,0.05,z)
		var b: Vector3 = Vector3(width,0.07,z)
		var c: Vector3 = Vector3(width*0.6,0.18,z+0.38)
		var d: Vector3 = Vector3(-width*0.6,0.16,z+0.38)
		O.membrane(armor,a,d,c,b,ctx,0.25)
		O.cable(nerve,O.curve(a,Vector3(0,0.32,z+0.05),b,12),0.035,7,0.9)
		if "ridge" in name: O.cable(armor,O.curve(Vector3(0,0.24,z),Vector3(0,0.48,z+0.16),Vector3(0,0.26,z+0.35),10),0.06,8,0.35)
	O.membrane(membrane,Vector3(-0.42,0.03,-0.6),Vector3(0.42,0.03,-0.6),Vector3(0.42,0.03,0.95),Vector3(-0.42,0.03,0.95),ctx,0.0)

## Host-preserving growth. Main thread supplies raw host buffers (or arrays
## extracted from imported meshes). Nearest-surface projection prevents floating
## vines; arbitrary manufactured assets are never synthesized here.
static func infection_overlay(definition: Dictionary,dna: Dictionary,host_bounds: AABB,host_parts: Array = []) -> Dictionary:
	var ctx: Dictionary = O.context(definition,dna)
	var infection: float = clampf(float(ctx.params.get("infection",ctx.params.get("infection_intensity",0.3))),0.0,1.0)
	if infection<=0.0: return {"parts":[],"components":[],"metadata":{"preserves_host":true,"infection":0.0}}
	var triangles: Array = _host_triangles(host_parts)
	if triangles.is_empty(): return {"parts":[],"components":[],"metadata":{"preserves_host":true,"requires_host_surface":true},"error":"Infection attachment requires raw host mesh triangles, not a bounds-only proxy."}
	# Host geometry is already size-scaled; prevent a second scale transform.
	ctx.size = 1.0
	var nerve: Dictionary = O.part("Surface-attached hive vascular network","root",ctx)
	var flesh: Dictionary = O.part("Surface-attached infection nodules","flesh",ctx)
	var armor: Dictionary = O.part("Surface-attached infection sheath","armor",ctx)
	var random: RandomNumberGenerator = ctx.rng
	var radius: float = maxf(host_bounds.size.length()*0.012,0.006)
	var branches: int = 3+int(infection*14.0)
	var start_target: Vector3 = host_bounds.get_center()+Vector3(-host_bounds.size.x*0.35,-host_bounds.size.y*0.32,-host_bounds.size.z*0.51)
	var anchor: Vector3 = _surface_point(start_target,triangles)[0]
	for branch in range(branches):
		var extent: Vector3 = host_bounds.size
		var target: Vector3 = host_bounds.position+Vector3(random.randf_range(0.08,0.92)*extent.x,random.randf_range(0.12,0.98)*extent.y,random.randf_range(0.08,0.92)*extent.z)
		var path: Array[Vector3] = []
		var normals: Array[Vector3] = []
		var steps: int = 10+int(ctx.quality)*4
		for k in range(steps+1):
			var t: float = float(k)/float(steps)
			var query: Vector3 = anchor.lerp(target,t)+Vector3(sin(t*TAU+float(branch))*extent.x*0.07*sin(PI*t),0.0,cos(t*PI+float(branch))*extent.z*0.05*sin(PI*t))
			var hit: Array = _surface_point(query,triangles)
			path.append(hit[0]+hit[1]*radius*0.35)
			normals.append(hit[1])
		O.cable(nerve,path,radius*(0.8+infection),6+int(ctx.quality),0.18)
		if branch%2==0 or infection>0.7:
			var end: Vector3 = path[-1]
			var n: Vector3 = normals[-1]
			# Nodule seated within the host surface rather than hovering above it.
			O.bulb(flesh,end-n*radius*0.2,Vector3.ONE*radius*(1.8+infection*2.8),ctx,5.0)
		if infection>0.65 and branch%3==0:
			var wider: Array[Vector3] = []
			for k in range(path.size()): wider.append(path[k]-normals[k]*radius*0.4)
			O.cable(armor,wider,radius*2.2,8+int(ctx.quality),0.4)
	return O.finish([nerve,flesh,armor],ctx,{"family":"alien_infection_overlay","preserves_host":true,"infection":infection,"attachment":"nearest_host_triangle","sampled_host_triangles":triangles.size(),"light_sensitive":true,"complete_host_required":true})

static func _host_triangles(parts: Array) -> Array:
	var result: Array = []
	var candidates: Array = []
	for part_value: Dictionary in parts:
		var label: String = str(part_value.get("name","")).to_lower()
		if "foliage" in label or "leaf" in label or "leaves" in label or "grass" in label: continue
		var vertices: PackedVector3Array = part_value.get("vertices",PackedVector3Array())
		var indices: PackedInt32Array = part_value.get("indices",PackedInt32Array())
		if vertices.is_empty(): continue
		candidates.append([vertices,indices])
	var total: int = 0
	for candidate: Array in candidates: total += candidate[1].size()/3 if not candidate[1].is_empty() else candidate[0].size()/3
	var stride: int = maxi(1,int(ceil(float(total)/1536.0)))
	var ordinal: int = 0
	for candidate: Array in candidates:
		var vertices: PackedVector3Array = candidate[0]
		var indices: PackedInt32Array = candidate[1]
		var count: int = indices.size() if not indices.is_empty() else vertices.size()
		for i in range(0,count-2,3):
			ordinal += 1
			if ordinal%stride!=0: continue
			var a: Vector3 = vertices[indices[i] if not indices.is_empty() else i]
			var b: Vector3 = vertices[indices[i+1] if not indices.is_empty() else i+1]
			var c: Vector3 = vertices[indices[i+2] if not indices.is_empty() else i+2]
			var normal: Vector3 = (c-a).cross(b-a).normalized()
			if normal.length_squared()>0.1: result.append([a,b,c,normal])
	return result

static func _surface_point(point: Vector3,triangles: Array) -> Array:
	var nearest: Vector3 = Vector3.ZERO
	var normal: Vector3 = Vector3.UP
	var distance: float = INF
	for triangle: Array in triangles:
		var q: Vector3 = _closest_triangle(point,triangle[0],triangle[1],triangle[2])
		var d: float = q.distance_squared_to(point)
		if d<distance:
			distance = d
			nearest = q
			normal = triangle[3]
	return [nearest,normal]

static func _closest_triangle(p: Vector3,a: Vector3,b: Vector3,c: Vector3) -> Vector3:
	var ab: Vector3 = b-a
	var ac: Vector3 = c-a
	var ap: Vector3 = p-a
	var d1: float = ab.dot(ap)
	var d2: float = ac.dot(ap)
	if d1<=0.0 and d2<=0.0: return a
	var bp: Vector3 = p-b
	var d3: float = ab.dot(bp)
	var d4: float = ac.dot(bp)
	if d3>=0.0 and d4<=d3: return b
	var vc: float = d1*d4-d3*d2
	if vc<=0.0 and d1>=0.0 and d3<=0.0: return a+ab*(d1/(d1-d3))
	var cp: Vector3 = p-c
	var d5: float = ab.dot(cp)
	var d6: float = ac.dot(cp)
	if d6>=0.0 and d5<=d6: return c
	var vb: float = d5*d2-d1*d6
	if vb<=0.0 and d2>=0.0 and d6<=0.0: return a+ac*(d2/(d2-d6))
	var va: float = d3*d6-d5*d4
	if va<=0.0 and d4-d3>=0.0 and d5-d6>=0.0: return b+(c-b)*((d4-d3)/((d4-d3)+(d5-d6)))
	var denominator: float = 1.0/(va+vb+vc)
	return a+ab*(vb*denominator)+ac*(vc*denominator)
