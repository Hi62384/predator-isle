extends RefCounted
## Nest architecture only. Recognizable insect anatomy must come from authored
## component assets and is never replaced by an invented procedural insect.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")
const O = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/OrganicGeometry.gd")

static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var ctx: Dictionary = O.context(definition,dna)
	var name: String = str(ctx.label).strip_edges()
	if name.is_empty(): name = str(ctx.params.get("growth_form","biomass"))
	name = name.to_lower().replace("_"," ").replace("-"," ")
	for anatomy: String in ["molted","exoskeleton","mandible","wing fragment","shed skin","body shell","chitin plate","insect shell fragment"]:
		if str(definition.get("generation_method","")).to_lower()=="hybrid" or anatomy in name:
			var components: Array = []
			for id in definition.get("required_components",[]): components.append({"component_id": str(id), "transform": Transform3D(Basis.IDENTITY.scaled(Vector3.ONE*float(ctx.size)),Vector3.ZERO)})
			if not components.is_empty():
				return {"parts":[],"components":components,"metadata":{"requires_authored_anatomy":true,"anatomy_generated":false,"asset_resolution":"required","source":"authored_component_assembly"}}
			return {"parts": [], "components":[],"metadata":{"requires_authored_anatomy":true,"complete":false},"error":"Recognizable insect remains require their assigned authored component; no procedural substitute."}
	var mud: Dictionary = O.part("Earthen colony architecture","mud",ctx)
	var cavity: Dictionary = O.part("Open cavity lining","mud_inner",ctx)
	var resin: Dictionary = O.part("Resin seams and deposits","resin",ctx)
	var silk: Dictionary = O.part("Connected silk filaments","silk",ctx)
	var eggs: Dictionary = O.part("Egg or cocoon outer wall","egg",ctx)
	var metadata: Dictionary = {"family":"insect_nest","growth_form":name,"anatomy_generated":false,"local_effects":[]}
	if "fragment" in name and not "shell" in name:
		if "chitin" in name: mud.material = O.tissue("armor",ctx)
		_debris(mud,resin,silk,ctx,name)
	elif "web" in name or "silk" in name:
		_web(silk,resin,ctx,name)
		metadata["attachment"] = "ceiling_or_wall" if "hanging" in name or "curtain" in name else "surface_anchors"
	elif "egg" in name or "cocoon" in name:
		_eggs(eggs,cavity,silk,resin,ctx,name)
	elif "resin" in name and not ("wall" in name or "mud" in name):
		_resin(resin,ctx,name)
		metadata.local_effects.append({"type":"resin_drip","rate":0.25,"local_only":true})
	elif "fungal garden" in name:
		_garden(mud,eggs,silk,ctx)
	elif "wall" in name or "lining" in name or "chamber" in name or "barrier" in name:
		_wall(mud,cavity,resin,ctx,name)
	elif "rim" in name:
		_rim(mud,cavity,resin,ctx)
	elif "pellet" in name or "frass" in name or "debris" in name or "fragment" in name or "patch" in name:
		_debris(mud,resin,silk,ctx,name)
	else:
		_mound(mud,cavity,resin,ctx,name)
	return O.finish([mud,cavity,resin,silk,eggs],ctx,metadata)

static func _mound(mud: Dictionary, cavity: Dictionary, resin: Dictionary, ctx: Dictionary, name: String) -> void:
	var random: RandomNumberGenerator = ctx.rng
	var is_low: bool = "anthill" in name or "entrance" in name
	var is_chimney: bool = "chimney" in name or "pillar" in name
	if not is_low and not is_chimney:
		_earthen_mass(mud,cavity,ctx)
		return
	var h: float = clampf(float(ctx.params.get("height",0.7 if is_low else (2.2 if is_chimney else 2.8))),0.2,6.0)*random.randf_range(0.86,1.12)
	var r: float = 1.05 if is_low else 0.78
	if is_chimney: r = 0.55
	O.chimney(mud,cavity,Vector3.ZERO,r,h,ctx,Vector2(random.randf_range(-0.17,0.17),random.randf_range(-0.12,0.12)),0.06 if is_low else 0.13,0.64 if is_chimney else 0.40)
	var buttress_count: int = 3 if is_chimney else random.randi_range(4,7)
	# Keep the main anthill opening intact; only smaller secondary openings
	# use the distant-LOD surface budget. Count, placement and RNG stay stable.
	var buttress_ctx:Dictionary=ctx
	if is_low and int(ctx.quality)==0:
		buttress_ctx=ctx.duplicate()
		buttress_ctx["chimney_resolution_scale"]=.60
	elif is_low and buttress_count>5:
		# Dense seeded colonies keep every opening. Spend fewer subdivisions
		# on secondary mouths rather than dropping whole structural features.
		buttress_ctx=ctx.duplicate()
		buttress_ctx["chimney_sides"]=24 if int(ctx.quality)==1 else 32
		buttress_ctx["chimney_rows"]=13 if int(ctx.quality)==1 else 21
	for i in range(buttress_count):
		var a: float = TAU*float(i)/float(buttress_count)+random.randf_range(-0.36,0.36)
		var reach: float = r*random.randf_range(0.53,0.77)
		var base: Vector3 = Vector3(cos(a)*reach,0.0,sin(a)*reach)
		var bh: float = h*random.randf_range(0.26,0.69)
		if is_low: bh = h*0.38
		O.chimney(mud,cavity,base,r*random.randf_range(0.38,0.51),bh,buttress_ctx,Vector2(cos(a)*0.08,sin(a)*0.08),0.03,0.36)
		# Fluted buttresses run continuously from the base into the main tower.
		var foot: Vector3 = Vector3(cos(a)*r*1.34,0.03,sin(a)*r*1.34)
		var top: Vector3 = Vector3(cos(a)*r*0.32,h*0.71,sin(a)*r*0.32)
		O.cable(mud,O.curve(foot,base+Vector3.UP*h*0.23,top,10+int(ctx.quality)*3),r*random.randf_range(0.06,0.10),8+int(ctx.quality)*2,0.30)
		if i%2==0:
			O.cable(resin,O.curve(foot*0.9,base+Vector3.UP*0.15,top*0.81,9),r*0.024,6,0.35)

static func _rim(mud: Dictionary,cavity: Dictionary,resin: Dictionary,ctx: Dictionary) -> void:
	var points: Array[Vector3] = []
	var radii: Array[float] = []
	var steps: int = 20+int(ctx.quality)*8
	for i in range(steps+1):
		var t: float = float(i)/float(steps)
		var a: float = PI*t
		points.append(Vector3(-cos(a)*0.94,sin(a)*1.18+0.08,0.11*sin(a*3.0)))
		radii.append(0.24+0.045*sin(a*4.0))
	G.tube(mud,points,radii,10+int(ctx.quality)*3,true)
	for side: float in [-1.0,1.0]:
		O.chimney(mud,cavity,Vector3(side*0.94,0.0,0.0),0.36,0.35,ctx)
		O.cable(resin,O.curve(Vector3(side*1.1,0.08,0.22),Vector3(side*1.0,0.68,0.2),Vector3(side*0.5,1.14,0.2),10),0.04,7,0.5)

static func _wall(mud: Dictionary,cavity: Dictionary,resin: Dictionary,ctx: Dictionary,name: String) -> void:
	var rotation: Basis = Basis(Vector3.RIGHT,PI*0.5)
	var transform: Transform3D = Transform3D(rotation,Vector3(0,1.1,0))
	O.cellular_patch(mud,cavity,ctx,2 if int(ctx.quality)==0 else 3,transform)
	for side: float in [-1.0,1.0]:
		O.cable(resin if "resin" in name else mud,O.curve(Vector3(side*1.15,0.03,0.12),Vector3(side*1.02,1.0,-0.05),Vector3(side*0.7,2.0,0.06),14),0.16,9+int(ctx.quality)*2,0.38)
	for i in range(5):
		var y: float = 0.4+float(i)*0.3
		O.cable(resin,O.curve(Vector3(-0.82,y,0.2),Vector3(0,y+0.17,0.14),Vector3(0.82,y+0.06,0.16),10),0.023,6,0.6)

static func _eggs(eggs: Dictionary,cavity: Dictionary,silk: Dictionary,resin: Dictionary,ctx: Dictionary,name: String) -> void:
	var random: RandomNumberGenerator = ctx.rng
	var count: int = clampi(int(ctx.params.get("count",6 if "cluster" in name else 1)),1,12)
	# Cluster members occupy a fraction of the complete prop on screen.
	# Spend hero-level surface tessellation on a single capsule, not all twelve.
	var capsule_ctx: Dictionary = ctx.duplicate()
	if count>6: capsule_ctx.quality=maxi(0,int(ctx.quality)-1)
	var cocoon: bool = "cocoon" in name
	if count>1 and int(ctx.quality)==0: capsule_ctx["surface_resolution_scale"]=.65
	if cocoon:
		eggs.material = O.tissue("silk",ctx)
		eggs.material["roughness"] = .98
		eggs.material["normal_strength"] = .60
		eggs.material["color"] = Color(.68,.65,.55)
	else:
		eggs.material["roughness"] = .64
		eggs.material["normal_strength"] = .18
	var broken: bool = "casing" in name or "broken" in name or "fragment" in name or float(ctx.damage)>0.70
	for i in range(count):
		var angle: float = float(i)*2.399963
		var dist: float = 0.0 if count==1 else sqrt(float(i))*0.34
		var radius: float = random.randf_range(0.27,0.38) if count>1 else 0.60
		var height: float = radius*(2.3 if cocoon else 1.43)*(0.85+float(ctx.variation)*0.30)
		if "giant" in name: height *= 1.25
		var center: Vector3 = Vector3(cos(angle)*dist,height,sin(angle)*dist)
		var extent: Vector3 = Vector3(radius,height,radius*0.88)
		if broken: O.casing(eggs,cavity,center,extent,capsule_ctx)
		else: O.bulb(eggs,center,extent,capsule_ctx,3.0,true)
		# Catenary wrap follows the capsule's actual parameterization, not floating rings.
		for strand in range(6 if cocoon else 3):
			if broken: continue
			var path: Array[Vector3] = []
			var winding: float = (1.0 if strand%3 else -1.0)*random.randf_range(1.25,2.8)
			var phase: float = random.randf()*TAU
			# Always consume all strand seeds, including omitted distant LOD detail,
			# so capsule size and position stay stable when quality changes.
			if cocoon and count>1 and strand>=([1,2,3][int(ctx.quality)] if count>6 else [2,3,4][int(ctx.quality)]): continue
			# A single fine seam reads at distance; consume all seam seeds above
			# so omitted detail never shifts later egg sizes or resin anchors.
			if not cocoon and count>1 and int(ctx.quality)==0 and strand>0: continue
			var steps: int = (16+int(ctx.quality)*8) if cocoon and count>6 else 24+int(ctx.quality)*(8 if count>1 else 12)
			for k in range(steps+1):
				var t: float = float(k)/float(steps)
				var a: float = t*TAU*(winding if cocoon else 0.18)+phase+sin(t*TAU*1.6+phase)*0.12
				path.append(O.bulb_point(center,extent*1.015,lerpf(0.12,PI-0.12,t),a,float(ctx.seed%1237)*0.07+float(ctx.variation)*2.8,3.0,true))
			O.cable(silk,path,(0.006 if count>1 else 0.010) if cocoon else 0.0027,5,0.85)
		if not broken:
			for foot in range(3):
				var a: float = TAU*float(foot)/3.0+random.randf_range(-0.3,0.3)
				var root: Vector3 = center+Vector3(cos(a)*radius*0.45,-height*0.91,sin(a)*radius*0.45)
				var end: Vector3 = center*Vector3(1,0,1)+Vector3(cos(a)*radius*1.12,0.012,sin(a)*radius*1.12)
				O.cable(silk if cocoon else resin,O.curve(root,root.lerp(end,0.65),end,6),0.010 if cocoon else 0.018,5,0.25)

static func _web(silk: Dictionary,resin: Dictionary,ctx: Dictionary,name: String) -> void:
	var sides: int = 12+int(ctx.quality)*4
	var rings: int = 7+int(ctx.quality)*3
	var tunnel: bool = "tunnel" in name
	if "curtain" in name or "hanging" in name or "strand" in name:
		for i in range(sides+1):
			var x: float = (float(i)/float(sides)-0.5)*2.4
			var h: float = 1.5+0.5*sin(float(i)*2.31+float(ctx.seed))
			O.cable(silk,O.curve(Vector3(x,2.3,0),Vector3(x+0.10,1.5,0.14),Vector3(x+0.18,2.3-h,0.12),10),0.010,5,0.35)
			if i<sides:
				for j in range(4):
					var y: float = 1.1+float(j)*0.26
					O.cable(silk,O.curve(Vector3(x,y,0.08),Vector3(x+0.08,y-0.07,0.1),Vector3(x+2.4/float(sides),y+0.04,0.08),4),0.005,4,1.0)
		return
	if "bridge" in name:
		var rails: int = 5+int(ctx.quality)*2
		var segments: int = 12+int(ctx.quality)*12
		var ties: int = 12+int(ctx.quality)*8
		for row in range(rails):
			var z: float = (float(row)/float(rails-1)-0.5)*0.9
			var path: Array[Vector3] = []
			for i in range(segments+1):
				var t: float = float(i)/float(segments)
				path.append(Vector3(lerpf(-1.6,1.6,t),0.9-0.55*sin(PI*t),z))
			O.cable(silk,path,0.018 if row in [0,rails-1] else 0.009,4+int(ctx.quality),1.0)
		for i in range(ties):
			var t: float = float(i)/float(ties-1)
			O.cable(silk,[Vector3(lerpf(-1.6,1.6,t),0.9-0.55*sin(PI*t),-0.45),Vector3(lerpf(-1.6,1.6,t),0.9-0.55*sin(PI*t),0.45)],0.008,3+int(ctx.quality),1.0)
		return
	for i in range(sides):
		var a: float = TAU*float(i)/float(sides)
		var path: Array[Vector3] = []
		for j in range(rings+1):
			var t: float = float(j)/float(rings)
			if tunnel: path.append(_web_tunnel_point(a,t))
			else: path.append(Vector3(cos(a)*t*1.25,sin(a)*t*1.25+1.27,-sin(t*PI)*0.11))
		O.cable(silk,path,0.010,5,0.8)
		if i%3==0: O.bulb(resin,path[-1],Vector3(0.033,0.045,0.03),ctx)
	for ring in range(1,rings+1):
		if float(ctx.damage)>0.4 and ring%3==1: continue
		var path: Array[Vector3] = []
		var t: float = float(ring)/float(rings)
		for j in range(sides*3+1):
			var a: float = TAU*float(j)/float(sides*3)
			var radius: float = t*1.25*(1.0-0.024*sin(a*float(sides)))
			if tunnel: path.append(_web_tunnel_point(a,t))
			else: path.append(Vector3(cos(a)*radius,sin(a)*radius+1.27,-sin(t*PI)*0.11))
		O.cable(silk,path,0.0065,5,1.0)
	if tunnel:
		for i in range(14):
			var a: float = TAU*float(i)/14.0
			var t: float = 0.18+0.63*(sin(float(i)*2.31+float(ctx.seed))*0.5+0.5)
			var start: Vector3 = _web_tunnel_point(a,t)
			var end: Vector3 = _web_tunnel_point(a+TAU/float(sides),minf(t+0.11,0.95))
			O.cable(silk,O.curve(start,start.lerp(end,0.5)+Vector3.DOWN*0.024,end,4),0.0045,4,0.6)

static func _web_tunnel_point(angle: float,t: float) -> Vector3:
	var radius: float = (0.49+0.44*pow(absf(t-0.5)*2.0,0.8))*(1.0+0.075*sin(t*7.0+angle*2.0))
	return Vector3(cos(angle)*radius,sin(angle)*radius+1.0,(t-0.5)*2.5+0.085*sin(angle*3.0+t*4.0))

static func _resin(resin: Dictionary,ctx: Dictionary,name: String) -> void:
	var random: RandomNumberGenerator = ctx.rng
	var hanging: bool = "drip" in name
	for i in range(5 if hanging else 9):
		var x: float = random.randf_range(-0.65,0.65)
		var z: float = random.randf_range(-0.4,0.4)
		if hanging:
			var bottom: float = random.randf_range(0.05,0.8)
			O.cable(resin,O.curve(Vector3(x,1.5,z),Vector3(x*0.98,1.0,z+0.02),Vector3(x*0.92,bottom,z+0.06),12),0.065,9,0.2)
			O.bulb(resin,Vector3(x*0.92,bottom,z+0.06),Vector3(0.073,0.12,0.073),ctx,3.0,true)
		elif "droplet" in name: O.bulb(resin,Vector3(x,0.09,z),Vector3(0.08,0.10,0.08),ctx,3.0,true)
		else: O.bulb(resin,Vector3(x,0.13,z),Vector3(random.randf_range(0.2,0.4),random.randf_range(0.12,0.3),random.randf_range(0.18,0.35)),ctx,5.0)

static func _garden(mud: Dictionary,eggs: Dictionary,silk: Dictionary,ctx: Dictionary) -> void:
	var random: RandomNumberGenerator = ctx.rng
	O.chimney(mud,mud,Vector3.ZERO,1.0,0.22,ctx,Vector2.ZERO,1.0)
	for i in range(18):
		var a: float = float(i)*2.399963
		var r: float = sqrt(float(i)/18.0)*0.81
		var base: Vector3 = Vector3(cos(a)*r,0.06,sin(a)*r)
		var h: float = random.randf_range(0.16,0.48)
		O.cable(silk,O.curve(base,base+Vector3(0.03,h*0.6,0),base+Vector3(0.06,h,0),6),0.025,6,0.6)
		O.bulb(eggs,base+Vector3(0.06,h,0),Vector3(0.12,0.055,0.12),ctx,5.0)

static func _debris(mud: Dictionary,resin: Dictionary,silk: Dictionary,ctx: Dictionary,name: String) -> void:
	var random: RandomNumberGenerator = ctx.rng
	for i in range(16):
		var a: float = random.randf()*TAU
		var r: float = sqrt(random.randf())*0.75
		var p: Vector3 = Vector3(cos(a)*r,0.045,sin(a)*r)
		if "chitin" in name:
			var width: float = random.randf_range(0.08,0.18)
			O.membrane(mud,p+Vector3(-width,0,0),p+Vector3(-width*0.8,0.01,width),p+Vector3(width*0.6,0.015,width*1.5),p+Vector3(width,0,0.03),ctx,0.05)
		elif "patch" in name:
			O.bulb(resin,p,Vector3(0.14,0.019,0.12),ctx,4.0)
		elif "silk" in name:
			O.cable(silk,O.curve(p,p+Vector3(0.12,0.08,0.08),p+Vector3(0.23,0.02,0.17),4+int(ctx.quality)*3),0.006,3+int(ctx.quality),0.3)
		elif "root" in name or ("debris" in name and i%2==0):
			O.cable(mud,O.curve(p,p+Vector3(0.1,0.09,0.1),p+Vector3(0.26,0.04,0.18),3+int(ctx.quality)*2),0.025,4+int(ctx.quality)*2,0.25)
		else: O.bulb(mud,p,Vector3(0.055,0.045,0.082),ctx,4.0)

static func _mound_height(point: Vector2,peaks: Array,ctx: Dictionary,radius: float) -> float:
	var basal: float = 0.53*pow(maxf(0.0,1.0-point.length_squared()/(radius*radius)),1.2)
	var upper: float = 0.0
	for peak: Dictionary in peaks:
		var delta: Vector2 = (point-peak.center)/peak.width
		var contribution: float = float(peak.height)*exp(-pow(delta.length(),2.25))
		# Weathered summits are broad unequal broken tops, not needle points.
		var cap_height: float = float(peak.height)*float(peak.get("cap",0.80))
		contribution = minf(contribution,cap_height)
		var pit_delta: Vector2 = (point-peak.center-peak.width*Vector2(0.17,-0.23))/(peak.width*0.38)
		contribution -= float(peak.height)*0.22*exp(-pit_delta.length_squared())
		upper = maxf(upper,contribution)
	var broad: float = ctx.noise.get_noise_2d(point.x*0.63,point.y*0.63)
	var fine: float = ctx.noise.get_noise_2d(point.x*2.7+41.0,point.y*2.7-18.0)
	return maxf(0.0,(basal+upper)*(1.0+broad*0.13+fine*(0.025+float(ctx.detail)*0.025)))

static func _earthen_mass(mud: Dictionary,cavity: Dictionary,ctx: Dictionary) -> void:
	# A single continuous eroded mass, not a cluster of tall hollow flutes.
	# Reference cues: unequal blunt spires, broad coalesced shoulders and
	# collapsed upper cavities in natural Macrotermes earthen construction.
	var random: RandomNumberGenerator = ctx.rng
	var height: float = clampf(float(ctx.params.get("height",2.8)),0.7,6.0)
	var radius: float = 1.48*(0.9+float(ctx.variation)*0.22)
	var peaks: Array = []
	peaks.append({"center":Vector2(random.randf_range(-0.24,0.20),random.randf_range(-0.20,0.20)),"width":Vector2(0.36,0.43),"height":height*0.83,"cap":0.76})
	for i in range(6):
		var a: float = random.randf()*TAU
		var distance: float = random.randf_range(0.35,1.08)
		peaks.append({"center":Vector2(cos(a),sin(a))*distance,"width":Vector2(random.randf_range(0.25,0.48),random.randf_range(0.28,0.53)),"height":height*random.randf_range(0.20,0.62),"cap":0.72+float(i%3)*0.065})
	mud.material["color"] = Color(0.46,0.30,0.17)
	mud.material["roughness"] = 0.98
	cavity.material["color"] = Color(0.35,0.22,0.12)
	var sides: int = 40+int(ctx.quality)*24
	var rows: int = 18+int(ctx.quality)*12
	var rings: Array = []
	for row in range(rows+1):
		var radial: float = float(row)/float(rows)
		var ring: Array[Vector3] = []
		for col in range(sides+1):
			var a: float = TAU*float(col)/float(sides)
			var boundary: float = radius*(1.0+0.08*sin(a*3.0+float(ctx.seed%19))+0.045*sin(a*5.0))
			var point: Vector2 = Vector2(cos(a),sin(a))*boundary*radial
			var height_value: float = _mound_height(point,peaks,ctx,radius)*pow(maxf(0.0,1.0-pow(radial,8.0)),0.6)
			ring.append(Vector3(point.x,height_value,point.y))
		rings.append(ring)
	for row in range(rows):
		for col in range(sides):
			var a: Vector3 = rings[row][col]
			var b: Vector3 = rings[row][col+1]
			var c: Vector3 = rings[row+1][col+1]
			var d: Vector3 = rings[row+1][col]
			O.quad_uv(mud,a,b,c,d,Vector3.UP,Vector2(a.x,a.z),Vector2(b.x,b.z),Vector2(c.x,c.z),Vector2(d.x,d.z))
	# Continuous per-position color, never hard per-quad material selection:
	# a threshold here creates visibly rectangular patches on the apron.
	for vertex_index in range(mud.vertices.size()):
		var point: Vector3 = mud.vertices[vertex_index]
		var tone: float = ctx.noise.get_noise_2d(point.x*1.8,point.z*1.8)
		mud.colors[vertex_index] = Color(0.90+tone*0.12,0.90+tone*0.10,0.88+tone*0.08)
	for col in range(sides): G.tri(cavity,Vector3.ZERO,rings[rows][col],rings[rows][col+1],Vector2.ZERO,Vector2.RIGHT,Vector2.ONE,Vector3.DOWN)
