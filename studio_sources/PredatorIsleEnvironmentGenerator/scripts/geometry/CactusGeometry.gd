extends RefCounted
## Grounded Opuntia pad graph and volumetric ribbed cacti. All spine roots are
## sampled on the same parametric skin used by the body; no free-floating needles.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const W = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/WoodyJunctionGeometry.gd")

static func build(body: Dictionary, spines: Dictionary, name: String, height: float, size: float, quality: int, rng: RandomNumberGenerator) -> Dictionary:
	body.material = {"color":Color.WHITE,"roughness":.78,"pattern":"none","atlas":false,"scale":1.0,"albedo_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/plant_surfaces/cactus_albedo.png","normal_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/plant_surfaces/cactus_normal.png","roughness_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/plant_surfaces/cactus_roughness.png","normal_strength":.08}
	spines.material = {"color":Color(.50,.43,.32),"roughness":.86,"pattern":"none","scale":1.0}
	if "prickly" in name: return _opuntia(body,spines,height,size,quality,rng)
	var barrel = "barrel" in name
	var h = height * (.58 if barrel else 1.35) * rng.randf_range(.90,1.10)
	var r = size * (.40 if barrel else .19) * rng.randf_range(.90,1.12)
	var ribs = 12 if barrel else 9
	var phase = rng.randf()*TAU
	if barrel:
		_column(body,spines,Vector3.ZERO,Vector3.UP,h,r,ribs,quality,phase,true)
		return {"cactus_form":"ribbed_barrel","pad_count":0,"ground_contact_y":0.0,"arms":0}
	var columns: Array = [{"base":Vector3.ZERO,"h":h,"r":r,"bend":Vector3.ZERO,"phase":phase}]
	var main_path = _column_path(columns[0],quality)
	var graph = W.graph(main_path.points,main_path.radii,quality)
	graph.ring_sides = ribs*[2,4,6][quality]
	graph.conserve_pipe_area = false
	var joints: Array = []
	var arms = rng.randi_range(0,2)
	for i in arms:
		var a = rng.randf()*TAU
		var radial = Vector3(cos(a),0,sin(a))
		# Two forks need room for the circular ports between them at every LOD.
		# Retain both arms and azimuths; separate only their attachment heights.
		# Single-arm and unbranched near-field geometry remains unchanged.
		var attach_fraction = (.28+i*.32) if arms==2 else (.34+i*.19)
		var attach_y = h*(attach_fraction+rng.randf_range(-.025,.025))
		var rows = main_path.points.size()-1
		var at = 0.0
		for k in range(rows):
			if attach_y >= main_path.points[k].y and attach_y <= main_path.points[k+1].y:
				at = (float(k)+inverse_lerp(main_path.points[k].y,main_path.points[k+1].y,attach_y))/rows
				break
		var root: Vector3 = W._point(graph.paths[0],at)
		var column = {"base":root,"h":h*rng.randf_range(.32,.46),"r":r*.57,"bend":radial*r*2.5,"phase":a}
		var arm_path = _column_path(column,quality)
		W.add_path(graph,arm_path.points,arm_path.radii,0,at)
		columns.append(column)
		joints.append({"point":root,"radius":r*1.35})
	var column_paths: Array = []
	for c in columns:column_paths.append(_column_path(c,quality))
	var topology = W.build(graph,body)
	body["colors"] = PackedColorArray()
	body.colors.resize(body.vertices.size())
	# Blend the rib deformation continuously across the joined shoulder. Selecting
	# only the nearest centerline creates a visible Voronoi crease at the fork.
	for vi in body.vertices.size():
		var p: Vector3 = body.vertices[vi]
		var offset = Vector3.ZERO
		var total_weight = 0.0
		for ci in columns.size():
			var path: Dictionary = column_paths[ci]
			var best = INF
			var center = Vector3.ZERO
			var frame = Basis.IDENTITY
			var local_radius = float(columns[ci].r)
			for k in range(path.points.size()-1):
				var a: Vector3 = path.points[k]
				var b: Vector3 = path.points[k+1]
				var t = clampf((p-a).dot(b-a)/maxf(a.distance_squared_to(b),.000001),0,1)
				var c = a.lerp(b,t)
				var distance = p.distance_squared_to(c)
				if distance<best:
					best=distance;center=c
					local_radius=lerpf(path.radii[k],path.radii[k+1],t)
					var tangent = (b-a).normalized()
					frame=G.basis_y(tangent)
					if columns[ci].bend.length_squared()>.000001:
						var axis: Vector3 = columns[ci].bend.cross(Vector3.UP).normalized()
						frame=Basis(axis,tangent,axis.cross(tangent).normalized())
			var radial = p-center
			var weight = 1.0/pow(maxf(radial.length()/maxf(local_radius,.00001),.3),8)
			var angle = atan2(radial.dot(frame.z),radial.dot(frame.x))
			offset+=radial*(-.14+.14*cos(angle*ribs))*weight
			total_weight+=weight
		body.vertices[vi]=p+offset/maxf(total_weight,.000001)
		# Rib blending must not introduce sub-picometre tilt into the basal cap.
		# Exact Low ground contact also keeps its shared-center fan coplanar.
		if (quality==0 or arms==2) and absf(p.y)<h*.00000001:body.vertices[vi].y=0.0
		var basal = 1.0-smoothstep(0.0,h*.24,p.y)
		var mottling = .5+.5*sin(p.x*11.0+sin(p.y*4.1))*sin(p.z*8.0+p.y*3.7)
		var wax = Color(.94,.98,1.0).lerp(Color(1,1,1),mottling)
		body.colors[vi]=wax.lerp(Color(.88,.83,.72),basal*.38)
	W._recompute_normals(body)
	var normal_groups: Dictionary = {}
	for vi in body.vertices.size():
		var key: Vector3 = body.vertices[vi].snapped(Vector3.ONE*.000001)
		normal_groups[key]=normal_groups.get(key,Vector3.ZERO)+body.normals[vi]
	for vi in body.vertices.size():
		var key: Vector3 = body.vertices[vi].snapped(Vector3.ONE*.000001)
		body.normals[vi]=normal_groups[key].normalized()
	# At far-field Low the cactus maps carry the areoles; subpixel needles
	# are omitted before touching the connected body, ribs or arm silhouette.
	if quality > 0:
		var ignored = G.part("temporary_sampling",{})
		# Additional arms spend the near-field budget on body curvature, not
		# repeated tiny spine clusters. One-arm and barrel density is unchanged.
		var spine_rows: int = [0,4,7][quality] if arms==2 else -1
		for c in columns:
			_column(ignored,spines,c.base,Vector3.UP,c.h,c.r,ribs,quality,c.phase,false,c.bend,joints,spine_rows)
	return {"cactus_form":"ribbed_column","pad_count":0,"ground_contact_y":0.0,"arms":arms,"junction_topology":topology}

static func _row_height(row: int, rows: int, h: float, r: float, barrel: bool) -> float:
	var cap_start = .78 if barrel else 1.0-minf(.28,r/h)
	if row<=rows-5:return float(row)/maxf(rows-5,1)*cap_start
	return lerpf(cap_start,1.0,[.35,.65,.85,.97,1.0][row-(rows-5)-1])

static func _column_path(column: Dictionary, q: int) -> Dictionary:
	var points = PackedVector3Array()
	var radii = PackedFloat32Array()
	var rows: int = [9,14,20][q]
	for row in range(rows+1):
		var t = _row_height(row,rows,column.h,column.r,false)
		points.append(column.base+Vector3.UP*column.h*t+column.bend*sin(minf(t/.48,1.0)*PI*.5))
		var profile = .80+.20*sin(PI*t*.85)
		var cap_start = 1.0-minf(.28,column.r/column.h)
		if t>cap_start:profile*=sqrt(maxf(0,1-pow((t-cap_start)/(1.0-cap_start),2)))
		radii.append(column.r*maxf(profile,.025))
	return {"points":points,"radii":radii}

static func _opuntia(body: Dictionary, spines: Dictionary, height: float, size: float, q: int, rng: RandomNumberGenerator) -> Dictionary:
	body["colors"] = PackedColorArray()
	body.material = body.material.duplicate(true)
	for kind in ["albedo","normal","roughness"]:
		body.material[kind+"_texture_path"] = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/plant_surfaces/opuntia_"+kind+".png"
	body.material.normal_strength = .18
	body.material.roughness = .90
	var scale = height / 1.8
	var pad_h = clampf(scale*.55,.15*size,1.3*size)
	var pads: Array = []
	var contacts: Array = []
	var count = rng.randi_range(6,9)
	for i in count:
		var base = Vector3.ZERO
		var direction = Vector3.UP
		var rotation = rng.randf_range(-.20,.20)
		var length = pad_h*rng.randf_range(.86,1.12)
		var depth = 0
		if i > 0:
			var parent_id = int((i-1)/2)
			var parent: Dictionary = pads[parent_id]
			depth = int(parent.depth)+1
			var side = -1.0 if i%2 == 0 else 1.0
			var t = rng.randf_range(.78,.90)
			var cross_width = parent.width*_pad_profile(t)
			base = parent.base + parent.basis.y*parent.length*t + parent.basis.x*side*cross_width*.72
			direction = (parent.basis.y*.35+Vector3.UP*.65+parent.basis.x*side*rng.randf_range(.65,.90)+parent.basis.z*rng.randf_range(-.12,.12)).normalized()
			rotation += float(parent.rotation)+side*.36
			length *= pow(.84,float(depth))
			var local: Vector3 = parent.basis.inverse()*(base-parent.base)
			var surface_scale = _pad_profile(local.y/parent.length)
			var inside = pow(local.x/(parent.width*surface_scale),2)+pow(local.z/(parent.thick*surface_scale),2)
			contacts.append({"parent":parent_id,"child":i,"parent_surface_fraction_squared":inside,"child_base":base})
			# The narrow living pad base starts inside the parent flesh; no cuff tube.
		var basis = G.basis_y(direction,rotation)
		var width = length*rng.randf_range(.31,.39)
		var thick = length*rng.randf_range(.085,.105)
		var pad = {"base":base,"basis":basis,"length":length,"width":width,"thick":thick,"rotation":rotation,"depth":depth,"shape_phase":float(i)*1.618+rotation}
		pads.append(pad)
		_pad(body,spines,pad,q,i)
	return {"cactus_form":"jointed_opuntia","pad_count":count,"ground_contact_y":0.0,"attachment":"child narrow base inside parent flesh","joint_contacts":contacts}

static func _pad(body: Dictionary, spines: Dictionary, pad: Dictionary, q: int, phase: int) -> void:
	# Keep the full pad graph at Low; simplify its closed skin and areoles.
	var rows: int = [5,11,12][q]
	var sides: int = [8,14,20][q]
	var start: int = body.vertices.size()
	for row in range(rows+1):
		var t = (1.0-cos(PI*float(row)/rows))*.5
		for j in range(sides+1):
			var a = TAU*float(j)/sides
			var surface = _pad_surface(pad,t,a)
			var index = G.vertex(body,surface.p,surface.n,Vector2(float(j)/sides,t))
			if body.colors.size()<=index:body.colors.resize(index+1)
			var maturity = clampf(float(pad.depth)*.22,0.0,1.0)
			body.colors[index] = Color(.93,.94,.85).lerp(Color(1.04,1.06,.99),maturity)
	for row in rows:
		for j in sides:
			var a: int = start+row*(sides+1)+j
			G.quad(body,a,a+1,a+sides+2,a+sides+1)
	for end in [0,rows]:
		var n: Vector3 = pad.basis.y*(-1 if end==0 else 1)
		var c = G.vertex(body,pad.base+pad.basis.y*pad.length*float(end)/rows,n,Vector2(.5,float(end)/rows))
		body.colors.resize(body.vertices.size());body.colors[c]=Color(.93,.94,.85).lerp(Color(1.04,1.06,.99),clampf(float(pad.depth)*.22,0.0,1.0))
		for j in sides: _pad_cap_face(body,c,start+end*(sides+1)+j,start+end*(sides+1)+j+1)
	# Small staggered areoles follow both fleshy faces. Shorter spines read as
	# prickly-pear needles instead of a few oversized star-shaped attachments.
	for side in [-1.0,1.0]:
		var areole_rows: int = [1,3,4][q]
		for row in range(areole_rows):
			var t = .26+float(row)/maxf(areole_rows-1,1)*.54
			for col in range(3):
				var across = -.57+col*.57+(.10 if row%2==1 else -.04)
				var a = acos(clampf(across,-.85,.85))*side
				var sample = _pad_surface(pad,t,a)
				_pad_areole(spines,sample.p,sample.n,pad.length*.0035,pad.length*.032,q,phase+row)

static func _pad_cap_face(part: Dictionary, a: int, b: int, c: int) -> void:
	# Tiny living pad crowns are valid closed faces, not discarded micro-detail.
	var cross: Vector3 = (part.vertices[b]-part.vertices[a]).cross(part.vertices[c]-part.vertices[a])
	if cross.length_squared()<=1e-24:return
	if cross.dot(part.normals[a]+part.normals[b]+part.normals[c])>0.0:
		part.indices.append_array(PackedInt32Array([a,c,b]))
	else:part.indices.append_array(PackedInt32Array([a,b,c]))

static func _pad_areole(part: Dictionary, p: Vector3, n: Vector3, width: float, length: float, q: int, phase: int) -> void:
	if q != 1:
		_areole(part,p,n,width,length,q,phase)
		return
	# Near-field geometry goes to the fleshy silhouette, not repeated tiny stars.
	# The authored map carries fuzzy glochids; one small thorn retains depth.
	var basis = G.basis_y(n)
	var start = part.vertices.size()
	for corner in [Vector2(-1,-1),Vector2(1,-1),Vector2(1,1),Vector2(-1,1)]:
		G.vertex(part,p+n*width*.1+(basis.x*corner.x+basis.z*corner.y)*width,n,(corner+Vector2.ONE)*.5)
	G.quad(part,start,start+1,start+2,start+3)
	var dir = (n*.9+basis.x*sin(phase)*.22+basis.z*cos(phase)*.22).normalized()
	var b = G.basis_y(dir)
	var root = p-n*width*.15
	var v0 = G.vertex(part,root+b.x*width,(b.x+dir*width/length).normalized(),Vector2.ZERO)
	var v1 = G.vertex(part,root-b.x*width*.5+b.z*width*.866,(-b.x*.5+b.z*.866+dir*width/length).normalized(),Vector2.RIGHT)
	var v2 = G.vertex(part,root-b.x*width*.5-b.z*width*.866,(-b.x*.5-b.z*.866+dir*width/length).normalized(),Vector2.UP)
	var tip = G.vertex(part,p+dir*length,dir,Vector2.ONE)
	G.face(part,v0,v1,tip);G.face(part,v1,v2,tip);G.face(part,v2,v0,tip)

static func _pad_profile(t: float) -> float:
	# Obovate paddle: narrow living neck, broad upper half, circular shoulder.
	# The old symmetric spindle narrowed every side-on pad into a leaf point.
	var u = pow(clampf(t,0.0,1.0),1.18)
	var outline = sqrt(maxf(sin(PI*u),0.0))
	outline *= lerpf(.48,1.0,smoothstep(.02,.34,t))
	return maxf(outline,.065 if t<.1 else .025)

static func _pad_point(pad: Dictionary, t: float, a: float) -> Vector3:
	var s = _pad_profile(t)
	var phase = float(pad.get("shape_phase",0.0))
	var asymmetry = 1.0+.045*sin(phase+a)*sin(PI*t)
	var center_offset = pad.basis.x*(pad.length*.024*sin(phase)*sin(PI*t))
	# A convex, thicker succulent cross-section; no planar leaf cards.
	return pad.base+pad.basis.y*(pad.length*t)+center_offset+pad.basis.x*cos(a)*pad.width*s*asymmetry+pad.basis.z*sin(a)*pad.thick*s

static func _pad_surface(pad: Dictionary, t: float, a: float) -> Dictionary:
	var p = _pad_point(pad,t,a)
	var dt = _pad_point(pad,minf(t+.0001,1.0),a)-_pad_point(pad,maxf(t-.0001,0.0),a)
	var da = _pad_point(pad,t,a+.0001)-_pad_point(pad,t,a-.0001)
	var n = dt.cross(da).normalized()
	return {"p":p,"n":n}

static func _column(body: Dictionary, spines: Dictionary, base: Vector3, direction: Vector3, h: float, r: float, ribs: int, q: int, phase: float, barrel: bool, bend: Vector3 = Vector3.ZERO, exclude_junctions: Array = [], spine_rows: int = -1) -> void:
	var basis = G.basis_y(direction)
	var sides = ribs*[2,4,6][q]
	var rows: int = [9,14,20][q]
	var start: int = body.vertices.size()
	for row in range(rows+1):
		var t = _row_height(row,rows,h,r,barrel)
		for j in range(sides+1):
			var a = TAU*float(j)/sides
			var s = _column_surface(base,basis,h,r,ribs,t,a,barrel,bend)
			G.vertex(body,s.p,s.n,Vector2(float(j)/sides,t*h))
	for row in rows:
		for j in sides:
			var a: int = start+row*(sides+1)+j
			G.quad(body,a,a+1,a+sides+2,a+sides+1)
	for end in [0,rows]:
		var c = G.vertex(body,base+basis.y*h*float(end)/rows+bend*float(end)/rows,basis.y*(-1 if end==0 else 1),Vector2(.5,float(end)/rows))
		for j in sides: G.face(body,c,start+end*(sides+1)+j,start+end*(sides+1)+j+1)
	for rib in ribs:
		var a = TAU*float(rib)/ribs
		var areole_rows: int = 7+q*2 if spine_rows<0 else spine_rows
		for row in range(1,areole_rows+1):
			var t = float(row)/(9+q*2 if spine_rows<0 else spine_rows+2)
			var s = _column_surface(base,basis,h,r,ribs,t,a,barrel,bend)
			var near_junction = false
			for joint in exclude_junctions:
				if s.p.distance_to(joint.point)<joint.radius*1.45:near_junction=true
			if not near_junction: _areole(spines,s.p,s.n,r*.012,r*(.28 if barrel else .23),q,rib+row)

static func _column_surface(base: Vector3, basis: Basis, h: float, r: float, ribs: int, t: float, a: float, barrel: bool, bend: Vector3) -> Dictionary:
	var profile = .80+.20*sin(PI*t*.85)
	if barrel: profile=.62+.38*pow(sin(PI*t),.55)
	var cap_start = .78 if barrel else 1.0-minf(.28,r/h)
	if t>cap_start: profile *= sqrt(maxf(0,1-pow((t-cap_start)/(1.0-cap_start),2)))
	profile=maxf(profile,.025)
	var rib = .86+.14*cos(a*ribs)
	var bend_t = minf(t/.48,1.0)
	var tangent = (basis.y*h+bend*(PI/.96*cos(bend_t*PI*.5) if t<.48 else 0.0)).normalized()
	var frame = G.basis_y(tangent)
	if bend.length_squared()>.000001:
		var fixed_axis = bend.cross(basis.y).normalized()
		frame = Basis(fixed_axis,tangent,fixed_axis.cross(tangent).normalized())
	var radial: Vector3 = frame.x*cos(a)+frame.z*sin(a)
	var circumferential: Vector3 = -frame.x*sin(a)+frame.z*cos(a)
	var slope = 0.0
	if t>cap_start:
		var z=(t-cap_start)/(1.0-cap_start)
		slope=-r*profile*z/((1.0-cap_start)*h*maxf(1-z*z,.0001))
	var n = radial-circumferential*(-.14*ribs*sin(a*ribs)/rib)-tangent*slope
	var center = base+basis.y*t*h+bend*sin(bend_t*PI*.5)
	return {"p":center+radial*r*profile*rib,"n":n.normalized()}

static func _areole(part: Dictionary, p: Vector3, n: Vector3, width: float, length: float, q: int, phase: int) -> void:
	var basis = G.basis_y(n)
	# Tiny flattened areole disc touches the flesh; spines begin within it.
	var root = p-n*width*.15
	var center = G.vertex(part,p+n*width*.1,n,Vector2(.5,.5))
	var disk = PackedInt32Array()
	for j in 5:
		var a = TAU*float(j)/5
		disk.append(G.vertex(part,p+(basis.x*cos(a)+basis.z*sin(a))*width*2,n,Vector2(.5+.5*cos(a),.5+.5*sin(a))))
	for j in 5: G.face(part,center,disk[j],disk[(j+1)%5])
	for i in range(1+q):
		var a = float(i)*TAU/(1+q)+phase*.7
		var dir = (n*.75+basis.x*cos(a)*.38+basis.z*sin(a)*.38).normalized()
		var b = G.basis_y(dir)
		var v0 = G.vertex(part,root+b.x*width,(b.x+dir*width/length).normalized(),Vector2.ZERO)
		var v1 = G.vertex(part,root-b.x*width*.5+b.z*width*.866,(-b.x*.5+b.z*.866+dir*width/length).normalized(),Vector2.RIGHT)
		var v2 = G.vertex(part,root-b.x*width*.5-b.z*width*.866,(-b.x*.5-b.z*.866+dir*width/length).normalized(),Vector2.UP)
		var tip = G.vertex(part,p+dir*length,dir,Vector2.ONE)
		G.face(part,v0,v1,tip);G.face(part,v1,v2,tip);G.face(part,v2,v0,tip)
