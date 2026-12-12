extends RefCounted
## Worker-safe tissue surfaces. These are explicit hollow/ruled/folded meshes,
## not Godot primitives. Output remains raw buffers until the main-thread upload.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")

static func context(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var params: Dictionary = G.params(definition, dna)
	return {"rng": G.rng(dna, 6187), "seed": int(dna.get("seed", 1)), "quality": clampi(int(dna.get("quality", 1)), 0, 2), "size": clampf(float(dna.get("size", 1.0)), 0.05, 100.0), "detail": clampf(float(dna.get("detail", 0.65)), 0.0, 1.0), "variation": clampf(float(dna.get("variation", 0.55)), 0.0, 1.0), "damage": clampf(float(dna.get("damage", 0.0)), 0.0, 1.0), "weathering": clampf(float(dna.get("weathering", 0.15)), 0.0, 1.0), "params": params, "label": G.label(definition), "noise": G.noise(int(dna.get("seed", 1)), 3.8)}

static func tissue(region: String, ctx: Dictionary) -> Dictionary:
	# Palette shared with alien_generator_v2/scripts/rendering/MaterialGenerator.gd.
	# Region response differs: translucent stretched membrane, dry armor, wet sacs.
	var colors: Dictionary = {"flesh": Color(0.59,0.51,0.42), "root": Color(0.31,0.23,0.18), "neural": Color(0.67,0.56,0.47), "armor": Color(0.75,0.68,0.56), "membrane": Color(0.56,0.43,0.33,0.79), "slime": Color(0.39,0.36,0.22), "sensory": Color(0.37,0.54,0.43), "mud": Color(0.42,0.285,0.16), "mud_inner": Color(0.20,0.12,0.065), "resin": Color(0.52,0.29,0.075), "silk": Color(0.78,0.77,0.64), "egg": Color(0.76,0.70,0.51), "fungal": Color(0.68,0.61,0.38)}
	var roughness: Dictionary = {"flesh": 0.42, "root": 0.69, "neural": 0.39, "armor": 0.81, "membrane": 0.49, "slime": 0.13, "sensory": 0.28, "mud": 0.95, "mud_inner": 0.98, "resin": 0.24, "silk": 0.68, "egg": 0.31, "fungal": 0.85}
	var c: Color = colors.get(region, colors.flesh)
	var bias: float = sin(float(ctx.seed % 8191) * 0.177) * 0.045
	c = c.lightened(maxf(bias, 0.0)).darkened(maxf(-bias, 0.0) + float(ctx.weathering) * 0.07)
	var material := {"color": c, "roughness": clampf(float(roughness.get(region,0.6)) + float(ctx.weathering)*0.08,0.08,1.0), "metallic": 0.0, "pattern": "fibrous" if region in ["root","silk"] else ("porous" if region in ["mud","armor","fungal"] else "organic"), "scale": 3.3, "region": region, "double_sided": region == "membrane", "transparent": region == "membrane"}
	if region == "sensory":
		material["emission"] = Color(0.10,0.28,0.15)
		material["emission_energy"] = 0.32
	return material

static func part(name: String, region: String, ctx: Dictionary) -> Dictionary:
	var result: Dictionary = G.make_part(name, tissue(region, ctx))
	result["_organic_quality"] = int(ctx.quality)
	return result

static func finish(parts: Array, ctx: Dictionary, metadata: Dictionary = {}) -> Dictionary:
	var result: Array = G.nonempty(parts)
	var continuous_parts: Array = []
	for p: Dictionary in result:
		if p.get("_continuous_volume_normals",false): continuous_parts.append(p)
	if not continuous_parts.is_empty():
		# Material boundaries in one continuous SDF are not geometric creases.
		var joined: Dictionary = G.make_part("shared volume normals")
		for p: Dictionary in continuous_parts:
			joined.vertices.append_array(p.vertices)
			joined.normals.append_array(p.normals)
		_smooth_crease_normals(joined)
		var offset: int = 0
		for p: Dictionary in continuous_parts:
			p.normals = joined.normals.slice(offset,offset+p.vertices.size())
			offset += p.vertices.size()
	for p: Dictionary in result:
		if not p.get("_continuous_volume_normals",false) and not p.get("_prepared_normals",false): _smooth_crease_normals(p)
		p.erase("_prepared_normals")
		p.erase("_organic_quality")
		p.erase("_continuous_volume_normals")
		if not is_equal_approx(float(ctx.size),1.0):
			G.transform_part(p,Transform3D(Basis.IDENTITY.scaled(Vector3.ONE*float(ctx.size)),Vector3.ZERO))
	metadata["generator_version"] = "organic_environment_1.1"
	metadata["surface_only"] = true
	metadata["terrain_geometry_modified"] = false
	metadata["region_count"] = result.size()
	metadata["seed"] = ctx.seed
	return {"parts": result, "components": [], "metadata": metadata}

static func curve(a: Vector3, b: Vector3, c: Vector3, steps: int) -> Array[Vector3]:
	var result: Array[Vector3] = []
	for i in range(steps+1):
		var t: float = float(i)/float(steps)
		result.append(a*(1.0-t)*(1.0-t)+b*2.0*t*(1.0-t)+c*t*t)
	return result

static func cable(part_value: Dictionary, points: Array[Vector3], radius: float, sides: int = 7, taper: float = 0.72) -> void:
	var radii: Array[float] = []
	for i in range(points.size()):
		var t: float = float(i)/float(maxi(points.size()-1,1))
		radii.append(maxf(0.0025,radius*lerpf(1.0,taper,t)))
	profile_cable(part_value,points,radii,sides)

static func profile_cable(part_value: Dictionary,points: Array[Vector3],radii: Array[float],sides: int = 7,attachment_normals: Array[Vector3] = []) -> void:
	if points.size()<2 or points.size()!=radii.size(): return
	var quality: int = int(part_value.get("_organic_quality",1))
	var radius: float = 0.0
	for value: float in radii: radius=maxf(radius,value)
	# Thin vascular fibres should not cost as much as the supporting trunk.
	var radial_budget: int = [3,4,5][quality] if radius<=0.018 else ([4,5,6][quality] if radius<=0.05 else ([5,6,8][quality] if radius<=0.12 else [6,8,10][quality]))
	var tolerance: float = maxf([0.0025,0.0015,0.00075][quality],radius*[0.45,0.28,0.18][quality])
	var selected: Array[int] = _cable_sample_indices(points,tolerance,radii)
	var path: Array[Vector3] = []
	var widths: Array[float] = []
	var normals: Array[Vector3] = []
	for i: int in selected:
		if not path.is_empty() and path[-1].distance_squared_to(points[i])<1.0e-14: continue
		path.append(points[i])
		widths.append(maxf(.0005,radii[i]))
		if attachment_normals.size()==points.size(): normals.append(attachment_normals[i])
	_closed_cable_sweep(part_value,path,widths,mini(sides,radial_budget),normals)

static func _closed_cable_sweep(part_value: Dictionary,points: Array[Vector3],widths: Array[float],sides: int,attachment_normals: Array[Vector3]) -> void:
	# Topology has one fixed orientation throughout the sweep. Never flip each
	# face against a guessed radial vector: tight bends can put that guess on
	# the wrong side, creating hundreds of winding seams on an otherwise closed
	# tube. Bound caliber by local curvature before constructing its rings.
	if points.size()<2: return
	var limits: Array[float] = []
	for i in points.size(): limits.append(INF)
	for i in range(1,points.size()-1):
		var incoming: Vector3=points[i]-points[i-1]
		var outgoing: Vector3=points[i+1]-points[i]
		var cosine:=clampf(incoming.normalized().dot(outgoing.normalized()),-1.0,1.0)
		if cosine<.9995:
			var half_tan:=sqrt((1.0-cosine)/maxf(1.0+cosine,.00001))
			limits[i]=maxf(.0005,minf(incoming.length(),outgoing.length())*.32/maxf(half_tan,.0001))
	# Spread sharp caliber limits one neighboring ring, avoiding an abrupt cuff.
	var original_limits:=limits.duplicate()
	for i in points.size():
		if i>0: limits[i]=minf(limits[i],original_limits[i-1]*1.5)
		if i+1<points.size(): limits[i]=minf(limits[i],original_limits[i+1]*1.5)
	var path: Array[Vector3]=[]
	var radii: Array[float]=[]
	for i in points.size():
		var radius:=minf(widths[i],limits[i])
		var point: Vector3=points[i]
		# Keep a narrowed attached gyrus on its host surface instead of burying
		# it completely under the cortex and leaving isolated visible chips.
		if attachment_normals.size()==points.size(): point+=attachment_normals[i].normalized()*(widths[i]-radius)*.55
		path.append(point);radii.append(radius)
	var rings: Array=[]
	var lengths: Array[float]=[0.0]
	var previous_tangent: Vector3=(path[1]-path[0]).normalized()
	var axis: Vector3=previous_tangent.cross(Vector3.UP).normalized()
	if axis.length_squared()<.5: axis=previous_tangent.cross(Vector3.RIGHT).normalized()
	for i in path.size():
		var tangent: Vector3
		if i==0: tangent=(path[1]-path[0]).normalized()
		elif i==path.size()-1: tangent=(path[-1]-path[-2]).normalized()
		else:
			tangent=((path[i]-path[i-1]).normalized()+(path[i+1]-path[i]).normalized()).normalized()
			if tangent.length_squared()<.5: tangent=(path[i+1]-path[i]).normalized()
		var rotation_axis:=previous_tangent.cross(tangent)
		if rotation_axis.length_squared()>1.0e-12:
			axis=axis.rotated(rotation_axis.normalized(),acos(clampf(previous_tangent.dot(tangent),-1,1)))
		axis=(axis-tangent*axis.dot(tangent)).normalized()
		if axis.length_squared()<.5:
			axis=tangent.cross(Vector3.UP).normalized()
			if axis.length_squared()<.5: axis=tangent.cross(Vector3.RIGHT).normalized()
		var other:=tangent.cross(axis).normalized()
		var ring: Array[Vector3]=[]
		for j in sides:
			var angle:=TAU*float(j)/sides
			ring.append(path[i]+(axis*cos(angle)+other*sin(angle))*radii[i])
		ring.append(ring[0]);rings.append(ring)
		if i>0: lengths.append(lengths[-1]+path[i].distance_to(path[i-1]))
		previous_tangent=tangent
	for i in range(path.size()-1):
		for j in sides:
			var a: Vector3=rings[i][j];var b: Vector3=rings[i][j+1]
			var c: Vector3=rings[i+1][j+1];var d: Vector3=rings[i+1][j]
			var u0:=float(j)/sides;var u1:=float(j+1)/sides
			G.tri(part_value,a,c,b,Vector2(u0,lengths[i]),Vector2(u1,lengths[i+1]),Vector2(u1,lengths[i]))
			G.tri(part_value,a,d,c,Vector2(u0,lengths[i]),Vector2(u0,lengths[i+1]),Vector2(u1,lengths[i+1]))
	var end:=path.size()-1
	for j in sides:
		G.tri(part_value,path[0],rings[0][j],rings[0][j+1],Vector2(.5,.5),Vector2(0,0),Vector2(1,0))
		G.tri(part_value,path[end],rings[end][j+1],rings[end][j],Vector2(.5,.5),Vector2(0,0),Vector2(1,0))

static func _cable_sample_indices(points: Array[Vector3],tolerance: float,radii: Array[float]) -> Array[int]:
	# Error-bounded polyline simplification keeps every endpoint / sharp bend,
	# instead of discarding every Nth point and changing the grown silhouette.
	var keep: Array[int] = [0,points.size()-1]
	var work: Array[Vector2i] = [Vector2i(0,points.size()-1)]
	var threshold: float = tolerance*tolerance
	while not work.is_empty():
		var interval: Vector2i = work.pop_back()
		var start: Vector3 = points[interval.x]
		var segment: Vector3 = points[interval.y]-start
		var denominator: float = maxf(segment.length_squared(),1.0e-12)
		var farthest: int = -1
		var max_error: float = threshold
		for i in range(interval.x+1,interval.y):
			var t: float = clampf((points[i]-start).dot(segment)/denominator,0.0,1.0)
			var error: float = points[i].distance_squared_to(start+segment*t)
			var index_t: float = float(i-interval.x)/float(interval.y-interval.x)
			error += pow(radii[i]-lerpf(radii[interval.x],radii[interval.y],index_t),2.0)
			if error>max_error: max_error=error;farthest=i
		if farthest>=0:
			keep.append(farthest)
			work.append(Vector2i(interval.x,farthest))
			work.append(Vector2i(farthest,interval.y))
	keep.sort()
	return keep


static func bulb_point(center: Vector3, extent: Vector3, theta: float, angle: float, seed_value: float, folds: float = 3.0, egg: bool = false) -> Vector3:
	var s: float = sin(theta)
	var c: float = cos(theta)
	var taper: float = 1.0 - c*0.18 if egg else 1.0
	var ridge: float = 1.0 + 0.055*sin(angle*folds+0.7*sin(theta*3.0)+seed_value)*s + 0.025*sin(angle*11.0+theta*6.0+seed_value)*s
	return center + Vector3(cos(angle)*s*extent.x*taper*ridge, c*extent.y, sin(angle)*s*extent.z*taper*ridge) + Vector3(0.09*extent.x*sin(theta)*sin(theta*1.7+seed_value),0.0,0.0)

static func bulb(part_value: Dictionary, center: Vector3, extent: Vector3, ctx: Dictionary, folds: float = 3.0, egg: bool = false, opening: float = 0.0) -> void:
	var around: int = maxi(8,int(round(float(14+int(ctx.quality)*8+int(float(ctx.detail)*3.0)*2)*sqrt(minf(1.0,maxf(extent.x,extent.z)/0.60)))))
	var rows: int = maxi(4,int(round(float(9+int(ctx.quality)*5+int(float(ctx.detail)*3.0))*sqrt(minf(1.0,extent.y/0.75)))))
	var resolution_scale:=clampf(float(ctx.get("surface_resolution_scale",1.0)),.5,1.0)
	around=maxi(8,int(round(around*resolution_scale)))
	rows=maxi(4,int(round(rows*resolution_scale)))
	var offset: float = float(ctx.seed % 1237)*0.07+float(ctx.variation)*2.8
	for row in range(rows):
		var t0: float = lerpf(opening,PI,float(row)/float(rows))
		var t1: float = lerpf(opening,PI,float(row+1)/float(rows))
		for col in range(around):
			var a0: float = TAU*float(col)/float(around)
			var a1: float = TAU*float(col+1)/float(around)
			var v0: Vector3 = bulb_point(center,extent,t0,a0,offset,folds,egg)
			var v1: Vector3 = bulb_point(center,extent,t0,a1,offset,folds,egg)
			var v2: Vector3 = bulb_point(center,extent,t1,a1,offset,folds,egg)
			var v3: Vector3 = bulb_point(center,extent,t1,a0,offset,folds,egg)
			quad_uv(part_value,v0,v1,v2,v3,(v0+v1+v2+v3)*0.25-center,Vector2(a0/TAU,t0/PI),Vector2(a1/TAU,t0/PI),Vector2(a1/TAU,t1/PI),Vector2(a0/TAU,t1/PI))

static func casing(outer: Dictionary, inner: Dictionary, center: Vector3, extent: Vector3, ctx: Dictionary) -> void:
	var around: int = 18+int(ctx.quality)*6
	var rows: int = 8+int(ctx.quality)*4
	var seed_value: float = float(ctx.seed%1237)*0.07+float(ctx.variation)*2.8
	var wall: float = 0.04
	for row in range(rows):
		for col in range(around):
			var a0: float = TAU*float(col)/float(around)
			var a1: float = TAU*float(col+1)/float(around)
			var edge0: float = 0.69+0.23*sin(a0*2.0+seed_value)+0.11*sin(a0*5.0+seed_value*0.7)+0.07*sin(a0*11.0)
			var edge1: float = 0.69+0.23*sin(a1*2.0+seed_value)+0.11*sin(a1*5.0+seed_value*0.7)+0.07*sin(a1*11.0)
			var t00: float = lerpf(edge0,PI,float(row)/float(rows))
			var t01: float = lerpf(edge1,PI,float(row)/float(rows))
			var t10: float = lerpf(edge0,PI,float(row+1)/float(rows))
			var t11: float = lerpf(edge1,PI,float(row+1)/float(rows))
			var o0: Vector3 = bulb_point(center,extent,t00,a0,seed_value,4.0,true)
			var o1: Vector3 = bulb_point(center,extent,t01,a1,seed_value,4.0,true)
			var o2: Vector3 = bulb_point(center,extent,t11,a1,seed_value,4.0,true)
			var o3: Vector3 = bulb_point(center,extent,t10,a0,seed_value,4.0,true)
			var i0: Vector3 = bulb_point(center,extent*(1.0-wall),t00,a0,seed_value,4.0,true)
			var i1: Vector3 = bulb_point(center,extent*(1.0-wall),t01,a1,seed_value,4.0,true)
			var i2: Vector3 = bulb_point(center,extent*(1.0-wall),t11,a1,seed_value,4.0,true)
			var i3: Vector3 = bulb_point(center,extent*(1.0-wall),t10,a0,seed_value,4.0,true)
			quad_uv(outer,o0,o1,o2,o3,(o0+o1+o2+o3)*0.25-center,Vector2(a0/TAU,t00/PI),Vector2(a1/TAU,t01/PI),Vector2(a1/TAU,t11/PI),Vector2(a0/TAU,t10/PI))
			quad_uv(inner,i0,i1,i2,i3,center-(i0+i1+i2+i3)*0.25,Vector2(a0/TAU,t00/PI),Vector2(a1/TAU,t01/PI),Vector2(a1/TAU,t11/PI),Vector2(a0/TAU,t10/PI))
			if row==0: G.quad(outer,o0,i0,i1,o1,Vector3.UP)

static func chimney(outer: Dictionary, inner: Dictionary, base: Vector3, radius: float, height: float, ctx: Dictionary, bend: Vector2 = Vector2.ZERO, flare: float = 0.18, lumen: float = 0.64) -> void:
	var sides: int = 18+int(ctx.quality)*8
	var rows: int = 11+int(ctx.quality)*5
	# Optional secondary-opening reduction is exclusive to the far LOD.
	# Default sampling is unchanged; dense colonies may separately bound
	# secondary mouths without changing the main opening or their placement.
	if int(ctx.quality)==0 and ctx.has("chimney_resolution_scale"):
		var resolution_scale:=clampf(float(ctx.chimney_resolution_scale),.5,1.0)
		sides=maxi(8,int(round(sides*resolution_scale)))
		rows=maxi(4,int(round(rows*resolution_scale)))
	if ctx.has("chimney_sides"): sides=clampi(int(ctx.chimney_sides),8,sides)
	if ctx.has("chimney_rows"): rows=clampi(int(ctx.chimney_rows),4,rows)
	var shell: Array = []
	var inner_shell: Array = []
	for i in range(rows+1):
		var t: float = float(i)/float(rows)
		var cen: Vector3 = base + Vector3(bend.x*t*t,height*t,bend.y*t*t)
		var r: float = radius*(pow(1.0-t,1.7)*0.79+0.21+flare*pow(t,8.0))
		var ring: Array[Vector3] = []
		var lining: Array[Vector3] = []
		for j in range(sides+1):
			var a: float = TAU*float(j)/float(sides)
			var noise_value: float = ctx.noise.get_noise_3d(cos(a)*1.25+base.x*3.0,t*2.2+base.y,sin(a)*1.25+base.z*3.0)
			var fine: float = ctx.noise.get_noise_3d(cos(a)*4.1+base.x,t*8.3,sin(a)*4.1+base.z)
			var phase: float = base.x*7.3+base.z*4.1+float(ctx.seed%31)
			var earthy: bool = "mud" in str(ctx.label) or "mound" in str(ctx.label) or "termite" in str(ctx.label) or "anthill" in str(ctx.label)
			var fluting: float = (0.045 if earthy else 0.11)*sin(a*(5.0+float(ctx.seed%4))+sin(t*3.1+phase)*1.2+phase)
			fluting += noise_value*(0.36 if earthy else 0.13)*(0.5+float(ctx.variation)) + fine*(0.05+float(ctx.detail)*0.07)
			var offset: Vector3 = Vector3(cos(a),0.0,sin(a))
			var ragged: float = pow(t,12.0)*height*(0.025*sin(a*5.0)+float(ctx.damage)*0.045*sin(a*11.0))
			ring.append(cen+offset*r*(1.0+fluting)+Vector3.UP*ragged)
			lining.append(cen+offset*maxf(r*lumen,0.025)+Vector3.UP*ragged)
		shell.append(ring)
		inner_shell.append(lining)
	for i in range(rows):
		for j in range(sides):
			var direction: Vector3 = Vector3(cos(TAU*float(j)/float(sides)),0,sin(TAU*float(j)/float(sides)))
			quad_uv(outer,shell[i][j],shell[i][j+1],shell[i+1][j+1],shell[i+1][j],direction,Vector2(float(j)/sides,float(i)/rows),Vector2(float(j+1)/sides,float(i)/rows),Vector2(float(j+1)/sides,float(i+1)/rows),Vector2(float(j)/sides,float(i+1)/rows))
			quad_uv(inner,inner_shell[i][j],inner_shell[i][j+1],inner_shell[i+1][j+1],inner_shell[i+1][j],-direction,Vector2(float(j)/sides,float(i)/rows),Vector2(float(j+1)/sides,float(i)/rows),Vector2(float(j+1)/sides,float(i+1)/rows),Vector2(float(j)/sides,float(i+1)/rows))
	for j in range(sides):
		G.quad(outer,shell[rows][j],inner_shell[rows][j],inner_shell[rows][j+1],shell[rows][j+1],Vector3.UP)
		G.quad(outer,shell[0][j],shell[0][j+1],inner_shell[0][j+1],inner_shell[0][j],Vector3.DOWN)

static func membrane_point(a: Vector3,b: Vector3,c: Vector3,d: Vector3,u: float,v: float,sag: float) -> Vector3:
	var p: Vector3 = a.lerp(b,u).lerp(d.lerp(c,u),v)
	var normal: Vector3 = (b-a).cross(d-a).normalized()
	return p+normal*sin(PI*u)*sin(PI*v)*sag + Vector3.DOWN*sin(PI*u)*sin(PI*v)*absf(sag)*0.24

static func membrane(surface: Dictionary, a: Vector3,b: Vector3,c: Vector3,d: Vector3,ctx: Dictionary,sag: float = 0.2) -> void:
	var steps: int = 7+int(ctx.quality)*4+int(float(ctx.detail)*3.0)
	var normal: Vector3 = (b-a).cross(d-a).normalized()
	for row in range(steps):
		for col in range(steps):
			var u: float = float(col)/float(steps)
			var v: float = float(row)/float(steps)
			# Torn interior cells, never independent random flat cards.
			if row>1 and row<steps-2 and col>1 and col<steps-2 and sin(float(row*89+col*47+int(ctx.seed)))*0.5+0.5 < float(ctx.damage)*0.30: continue
			var du: float = 1.0/float(steps)
			quad_uv(surface,membrane_point(a,b,c,d,u,v,sag),membrane_point(a,b,c,d,u+du,v,sag),membrane_point(a,b,c,d,u+du,v+du,sag),membrane_point(a,b,c,d,u,v+du,sag),normal,Vector2(u,v),Vector2(u+du,v),Vector2(u+du,v+du),Vector2(u,v+du))

static func cellular_patch(outer: Dictionary, interior: Dictionary, ctx: Dictionary, radius: int = 2, transform: Transform3D = Transform3D.IDENTITY) -> void:
	# Contiguous hexagonal grown tissue with real open lumen surfaces.
	var organic: bool = "sponge" in str(ctx.label) or "holey" in str(ctx.label)
	var cell_size: float = 0.34
	var sides: int = 12+int(ctx.quality)*6
	for row in range(-radius,radius+1):
		for col in range(-radius,radius+1):
			if abs(row+col)>radius: continue
			var cx: float = sqrt(3.0)*cell_size*(float(col)+float(row)*0.5)
			var cz: float = 1.5*cell_size*float(row)
			var hole: float = cell_size*(0.32+(0.04+float(ctx.variation)*0.065)*sin(float(row*13+col*47)+float(ctx.seed)))
			var offset_x: float = sin(float(row*37+col*19)+float(ctx.seed))*cell_size*0.09
			var offset_z: float = cos(float(row*17+col*29)+float(ctx.seed))*cell_size*0.09
			var lip: float = (_cell_height(cx,cz)+0.07+0.08*sin(cx*4.1+cz*2.7)) if organic else 0.18+0.08*cos(cx*1.9+cz)
			for j in range(sides):
				var angles: Array[float] = [TAU*float(j)/float(sides), TAU*float(j+1)/float(sides)]
				var outer_points: Array[Vector3] = []
				var lips: Array[Vector3] = []
				var lows: Array[Vector3] = []
				for angle: float in angles:
					var rr: float = cell_size*cos(PI/6.0)/cos(fposmod(angle,PI/3.0)-PI/6.0)
					var x: float = cx+sin(angle)*rr
					var z: float = cz+cos(angle)*rr
					outer_points.append(transform*_cell_warp(Vector3(x,_cell_height(x,z) if organic else 0.12+0.035*sin(x*2.0+z),z),organic))
					lips.append(transform*_cell_warp(Vector3(cx+offset_x+sin(angle)*hole,lip+0.025*sin(angle*3.0+cx),cz+offset_z+cos(angle)*hole),organic))
					lows.append(transform*_cell_warp(Vector3(cx+offset_x+sin(angle)*hole*0.7,-0.16,cz+offset_z+cos(angle)*hole*0.7),organic))
				G.quad(outer,outer_points[0],outer_points[1],lips[1],lips[0],transform.basis*Vector3.UP)
				G.quad(interior,lips[0],lips[1],lows[1],lows[0],transform.basis*Vector3(-sin(angles[0]),0.0,-cos(angles[0])))
				# Back-side annulus keeps open pores visible from either side.
				var ob0: Vector3 = outer_points[0]-transform.basis*Vector3.UP*0.28
				var ob1: Vector3 = outer_points[1]-transform.basis*Vector3.UP*0.28
				G.quad(outer,ob0,lows[0],lows[1],ob1,transform.basis*Vector3.DOWN)
				G.quad(outer,outer_points[0],ob0,ob1,outer_points[1],transform.basis*Vector3(sin(angles[0]),0.0,cos(angles[0])))

static func tendril_network(part_value: Dictionary, ctx: Dictionary, count: int = 7, height: float = 2.1, spread: float = 1.2, hanging: bool = false) -> Array:
	var anchors: Array = []
	var random: RandomNumberGenerator = ctx.rng
	spread *= 0.80+float(ctx.variation)*0.40
	for i in range(count):
		var angle: float = TAU*float(i)/float(count)+random.randf_range(-0.18,0.18)
		var root: Vector3 = Vector3(cos(angle)*0.16,0.06,sin(angle)*0.16)
		var endpoint: Vector3 = Vector3(cos(angle)*spread,random.randf_range(0.65,1.0)*height,sin(angle)*spread)
		if hanging:
			root = Vector3(cos(angle)*spread,height,sin(angle)*spread)
			endpoint = Vector3(cos(angle)*spread*0.7,0.05,sin(angle)*spread*0.7)
		var control: Vector3 = root.lerp(endpoint,0.5)+Vector3(sin(angle)*0.24,height*0.16,cos(angle)*0.24)
		var path: Array[Vector3] = curve(root,control,endpoint,9+int(ctx.quality)*3)
		cable(part_value,path,0.07+random.randf()*0.025,7+int(ctx.quality)*2,0.10)
		anchors.append(endpoint)
		for k in range(2):
			var parent: Vector3 = path[4+k*2]
			var direction: Vector3 = Vector3(cos(angle+0.75*(1.0 if k==0 else -1.0)),-0.6 if hanging else 0.5,sin(angle+0.75*(1.0 if k==0 else -1.0)))
			var child_end: Vector3 = parent+direction*spread*0.45
			cable(part_value,curve(parent,parent.lerp(child_end,0.5)+Vector3.UP*0.18,child_end,6),0.028,5+int(ctx.quality),0.05)
	return anchors

static func _smooth_crease_normals(part_value: Dictionary) -> void:
	# Preserve hard rims and opposing sides of cellular sheets. Averaging every
	# coincident normal incorrectly blends the outer skin with its back face.
	var groups: Dictionary = {}
	for i in range(part_value.vertices.size()):
		var key: Vector3 = part_value.vertices[i].snapped(Vector3.ONE*0.00001)
		if not groups.has(key): groups[key] = []
		groups[key].append(part_value.normals[i])
	for i in range(part_value.vertices.size()):
		var key: Vector3 = part_value.vertices[i].snapped(Vector3.ONE*0.00001)
		var original: Vector3 = part_value.normals[i]
		var accumulated: Vector3 = Vector3.ZERO
		for adjacent: Vector3 in groups[key]:
			if original.dot(adjacent)>0.30: accumulated += adjacent
		part_value.normals[i] = accumulated.normalized() if accumulated.length_squared()>0.00001 else original

static func _cell_height(x: float,z: float) -> float:
	return 0.13+0.32*exp(-(x*x+z*z)*0.72)+0.085*sin(x*3.1+z*1.9)+0.035*cos(z*5.1-x*1.3)

static func _cell_warp(point: Vector3,organic: bool) -> Vector3:
	if not organic: return point
	return point+Vector3(0.15*sin(point.z*2.7+point.x*0.9),0.0,0.14*sin(point.x*2.3-point.z*0.7))

static func _smooth_min(a: float,b: float,k: float) -> float:
	var h: float = maxf(k-absf(a-b),0.0)/k
	return minf(a,b)-h*h*h*k/6.0

static func _sponge_outer(point: Vector3,ctx: Dictionary) -> float:
	var aspect: float = 1.0+(float(ctx.variation)-0.55)*0.20
	var shaped: Vector3 = Vector3(point.x/aspect,point.y,point.z*aspect)
	var a: float = ((shaped-Vector3(-0.18,0.72,0.0))/Vector3(0.91,0.73,0.81)).length()-1.0
	var b: float = ((shaped-Vector3(0.49,0.87,0.13))/Vector3(0.62,0.70,0.67)).length()-1.0
	var c: float = ((shaped-Vector3(-0.35,1.16,-0.16))/Vector3(0.56,0.59,0.58)).length()-1.0
	var d: float = _smooth_min(_smooth_min(a*0.73,b*0.62,0.24),c*0.56,0.21)
	d += ctx.noise.get_noise_3d(point.x*1.05,point.y*1.05,point.z*1.05)*(0.035+float(ctx.detail)*0.020)
	return maxf(d,-point.y+0.015)

static func _sponge_field(point: Vector3,ctx: Dictionary,pores: PackedVector4Array,channel_starts: PackedVector4Array,channel_deltas: PackedVector4Array,channel_minimums: PackedVector3Array,channel_maximums: PackedVector3Array) -> float:
	var outer: float = _sponge_outer(point,ctx)
	if outer>0.20: return outer
	# Distances above this bound cannot influence smooth_max(outer,-void).
	# Culling therefore leaves the scalar field identical, not approximated.
	var void_distance: float = maxf(0.0,-outer)+0.045
	for pore: Vector4 in pores:
		var squared: float = point.distance_squared_to(Vector3(pore.x,pore.y,pore.z))
		if squared<pow(void_distance+pore.w,2.0): void_distance=minf(void_distance,sqrt(squared)-pore.w)
	for i in range(channel_starts.size()):
		var lower: Vector3 = channel_minimums[i]-Vector3.ONE*maxf(0.0,void_distance)
		var upper: Vector3 = channel_maximums[i]+Vector3.ONE*maxf(0.0,void_distance)
		if point.x<lower.x or point.y<lower.y or point.z<lower.z or point.x>upper.x or point.y>upper.y or point.z>upper.z: continue
		var start: Vector4 = channel_starts[i]
		var packed_delta: Vector4 = channel_deltas[i]
		var a: Vector3 = Vector3(start.x,start.y,start.z)
		var delta: Vector3 = Vector3(packed_delta.x,packed_delta.y,packed_delta.z)
		var t: float = clampf((point-a).dot(delta)*packed_delta.w,0.0,1.0)
		void_distance = minf(void_distance,point.distance_to(a+delta*t)-start.w)
	return -_smooth_min(-outer,void_distance,0.045)

# Cube-edge contouring retains the original scalar-field resolution, unlike
# lowering the voxel grid. Shared faces use the same asymptotic sign decision,
# so neighbouring cells agree on ambiguous pore connections. Intersections are
# cached globally; only UV seams / material boundaries duplicate GPU vertices.
const _CUBE_EDGES: Array = [[0,1],[1,2],[2,3],[3,0],[4,5],[5,6],[6,7],[7,4],[0,4],[1,5],[2,6],[3,7]]
const _CUBE_FACES: Array = [[0,1,2,3,0,1,2,3],[4,5,6,7,4,5,6,7],[0,1,5,4,0,9,4,8],[1,2,6,5,1,10,5,9],[3,2,6,7,2,10,6,11],[0,3,7,4,3,11,7,8]]

static func _contour_link(successors: Array[int],a: int,b: int,edge_keys: Array[int],crossings: Dictionary,origin: Vector3,axis_u: Vector3,axis_v: Vector3,samples: Vector4,face_outward: Vector3) -> void:
	var pa: Vector3 = crossings[edge_keys[a]][0]
	var pb: Vector3 = crossings[edge_keys[b]][0]
	var midpoint: Vector3 = (pa+pb)*0.5-origin
	var u: float = clampf(midpoint.dot(axis_u)/axis_u.length_squared(),0.0,1.0)
	var v: float = clampf(midpoint.dot(axis_v)/axis_v.length_squared(),0.0,1.0)
	var gradient: Vector3 = axis_u/axis_u.length_squared()*lerpf(samples.y-samples.x,samples.z-samples.w,v)+axis_v/axis_v.length_squared()*lerpf(samples.w-samples.x,samples.z-samples.y,u)
	# The directed boundary follows negative tissue consistently. Per-triangle
	# gradient flips can otherwise turn small saddle faces inside out.
	if face_outward.cross(gradient).dot(pb-pa)>=0.0: successors[a]=b
	else: successors[b]=a

static func _contour_triangle(part_value: Dictionary,keys: Array[int],crossings: Dictionary,vertex_cache: Dictionary) -> void:
	var a: Vector3 = crossings[keys[0]][0]
	var b: Vector3 = crossings[keys[1]][0]
	var c: Vector3 = crossings[keys[2]][0]
	var face: Vector3 = (c-a).cross(b-a)
	var edge_product: float = (b-a).length_squared()*(c-a).length_squared()
	if edge_product<1.0e-24 or face.length_squared()<edge_product*1.0e-10: return
	for key: int in keys: crossings[key][1] += face
	var uv0: Vector2 = _volume_uv(a)
	var uv1: Vector2 = _volume_uv(b)
	var uv2: Vector2 = _volume_uv(c)
	var seam: bool = maxf(uv0.x,maxf(uv1.x,uv2.x))-minf(uv0.x,minf(uv1.x,uv2.x))>0.5
	for key: int in keys:
		var point: Vector3 = crossings[key][0]
		var uv: Vector2 = _volume_uv(point)
		var shift: bool = seam and uv.x<0.5
		var cache_key: int = key*2+int(shift)
		if not vertex_cache.has(cache_key):
			vertex_cache[cache_key] = part_value.vertices.size()
			part_value.vertices.append(point)
			part_value.normals.append(Vector3.UP)
			part_value.uvs.append(uv+Vector2(1.0 if shift else 0.0,0.0))
			part_value.colors.append(Color.WHITE)
		part_value.indices.append(vertex_cache[cache_key])

static func _contour_polygon(part_value: Dictionary,polygon: Array[int],crossings: Dictionary,vertex_cache: Dictionary,extra_key_base: int) -> void:
	# Choose the shortest fan, avoiding the long skinny tetrahedral diagonals.
	# Cube contours are tiny (at most twelve edge intersections).
	var best: int = 0
	var best_cost: float = INF
	for candidate in range(polygon.size()):
		var cost: float = 0.0
		var point: Vector3 = crossings[polygon[candidate]][0]
		for i in range(2,polygon.size()-1):
			var other: Vector3 = crossings[polygon[(candidate+i)%polygon.size()]][0]
			# A non-boundary diagonal on a cube face can overlap the next
			# cell's fan and become a four-face nonmanifold edge.
			if absf(point.x-other.x)<1.0e-7 or absf(point.y-other.y)<1.0e-7 or absf(point.z-other.z)<1.0e-7: cost=INF;break
			cost += point.distance_squared_to(other)
		if cost<best_cost: best_cost=cost;best=candidate
	if is_inf(best_cost):
		var center: Vector3 = Vector3.ZERO
		for key: int in polygon:
			center += crossings[key][0]
		var center_key: int = extra_key_base+crossings.size()
		crossings[center_key] = [center/float(polygon.size()),Vector3.ZERO]
		for i in range(polygon.size()):
			_contour_triangle(part_value,[center_key,polygon[i],polygon[(i+1)%polygon.size()]],crossings,vertex_cache)
		return
	for i in range(1,polygon.size()-1):
		_contour_triangle(part_value,[polygon[best],polygon[(best+i)%polygon.size()],polygon[(best+i+1)%polygon.size()]],crossings,vertex_cache)

static func volumetric_sponge(outer: Dictionary,interior: Dictionary,ctx: Dictionary) -> void:
	# A true connected 3D void field inside lobulated tissue; no flat perforated
	# tile, repeated hexagons, opaque dots, or independent torus/cylinder cells.
	var random: RandomNumberGenerator = ctx.rng
	outer["_prepared_normals"] = true
	interior["_prepared_normals"] = true
	# Keep physical interior roughness, but avoid visibly voxel-shaped color
	# partitions. Occlusion provides real cavity darkness, not painted squares.
	interior.material["color"] = outer.material.color
	interior.material["roughness"] = 0.86
	var pores: Array = []
	for attempt in range(600):
		if pores.size()>=35: break
		var point: Vector3 = Vector3(random.randf_range(-1.05,1.05),random.randf_range(0.07,1.73),random.randf_range(-0.86,0.91))
		if _sponge_outer(point,ctx)>0.055: continue
		var separated: bool = true
		for pore: Dictionary in pores:
			if point.distance_squared_to(pore.center)<0.055: separated=false;break
		if not separated: continue
		var radius: float = random.randf_range(0.13,0.25)
		if pores.size()%7==0: radius = random.randf_range(0.26,0.33)
		pores.append({"center":point,"radius":radius})
	var channels: Array = []
	# Each new cavity connects to an earlier one, forming one irregular canal
	# network rather than isolated spherical pits. Exposed pores face all axes.
	for i in range(1,pores.size()):
		var nearest: int = 0
		var distance: float = INF
		for j in range(i):
			var candidate: float = pores[i].center.distance_squared_to(pores[j].center)
			if candidate<distance: distance=candidate;nearest=j
		var delta: Vector3 = pores[i].center-pores[nearest].center
		channels.append({"a":pores[nearest].center,"delta":delta,"inverse_length_squared":1.0/maxf(delta.length_squared(),0.0001),"radius":random.randf_range(0.075,0.12)})
	var pore_samples: PackedVector4Array = PackedVector4Array()
	for pore: Dictionary in pores: pore_samples.append(Vector4(pore.center.x,pore.center.y,pore.center.z,pore.radius))
	var channel_starts: PackedVector4Array = PackedVector4Array()
	var channel_deltas: PackedVector4Array = PackedVector4Array()
	var channel_minimums: PackedVector3Array = PackedVector3Array()
	var channel_maximums: PackedVector3Array = PackedVector3Array()
	for channel: Dictionary in channels:
		channel_starts.append(Vector4(channel.a.x,channel.a.y,channel.a.z,channel.radius))
		channel_deltas.append(Vector4(channel.delta.x,channel.delta.y,channel.delta.z,channel.inverse_length_squared))
		channel_minimums.append(channel.a.min(channel.a+channel.delta)-Vector3.ONE*float(channel.radius))
		channel_maximums.append(channel.a.max(channel.a+channel.delta)+Vector3.ONE*float(channel.radius))
	var n: int = 18+int(ctx.quality)*8
	var side: int = n+1
	var minimum: Vector3 = Vector3(-1.30,-0.08,-1.10)
	var extent: Vector3 = Vector3(2.58,2.04,2.23)
	var values: PackedFloat32Array = PackedFloat32Array()
	var points: PackedVector3Array = PackedVector3Array()
	values.resize(side*side*side)
	points.resize(side*side*side)
	for z in range(side):
		for y in range(side):
			for x in range(side):
				var index: int = x+side*(y+side*z)
				var point: Vector3 = minimum+extent*Vector3(float(x),float(y),float(z))/float(n)
				points[index] = point
				values[index] = _sponge_field(point,ctx,pore_samples,channel_starts,channel_deltas,channel_minimums,channel_maximums)
	var crossings: Dictionary = {}
	var outer_vertices: Dictionary = {}
	var inner_vertices: Dictionary = {}
	for z in range(n):
		for y in range(n):
			for x in range(n):
				var index: int = x+side*(y+side*z)
				var ids: Array[int] = [index,index+1,index+1+side,index+side,index+side*side,index+1+side*side,index+1+side+side*side,index+side+side*side]
				var negative: int = 0
				for id: int in ids:
					if values[id]<0.0: negative+=1
				if negative==0 or negative==8: continue
				var edge_keys: Array[int] = []
				var adjacency: Array[int] = []
				for edge: Array in _CUBE_EDGES:
					adjacency.append(-1)
					var ia: int = ids[edge[0]]
					var ib: int = ids[edge[1]]
					if (values[ia]<0.0)==(values[ib]<0.0): edge_keys.append(-1);continue
					var delta: int = absi(ib-ia)
					var key: int = mini(ia,ib)*3+(0 if delta==1 else (1 if delta==side else 2))
					edge_keys.append(key)
					if not crossings.has(key):
						var t: float = clampf(values[ia]/(values[ia]-values[ib]),0.0,1.0)
						crossings[key] = [points[ia].lerp(points[ib],t),Vector3.ZERO]
				var center: Vector3 = (points[ids[0]]+points[ids[6]])*0.5
				for face: Array in _CUBE_FACES:
					var active: Array[int] = []
					for i in range(4):
						if edge_keys[face[4+i]]>=0: active.append(face[4+i])
					if active.is_empty(): continue
					var origin: Vector3 = points[ids[face[0]]]
					var axis_u: Vector3 = points[ids[face[1]]]-origin
					var axis_v: Vector3 = points[ids[face[3]]]-origin
					var face_outward: Vector3 = axis_u.cross(axis_v).normalized()
					if face_outward.dot(origin-center)<0.0: face_outward=-face_outward
					var samples: Vector4 = Vector4(values[ids[face[0]]],values[ids[face[1]]],values[ids[face[2]]],values[ids[face[3]]])
					var pairs: Array[Vector2i] = []
					if active.size()==2: pairs.append(Vector2i(active[0],active[1]))
					elif active.size()==4:
						# Bilinear asymptotic decider, shared by both adjacent cubes.
						if samples.x*samples.z-samples.y*samples.w>=0.0:
							pairs.append(Vector2i(active[0],active[1]))
							pairs.append(Vector2i(active[2],active[3]))
						else:
							pairs.append(Vector2i(active[3],active[0]))
							pairs.append(Vector2i(active[1],active[2]))
					for pair: Vector2i in pairs: _contour_link(adjacency,pair.x,pair.y,edge_keys,crossings,origin,axis_u,axis_v,samples,face_outward)
				var is_outer: bool = absf(_sponge_outer(center,ctx))<0.075
				var part_value: Dictionary = outer if is_outer else interior
				var vertex_cache: Dictionary = outer_vertices if is_outer else inner_vertices
				var visited: int = 0
				for start in range(12):
					if edge_keys[start]<0 or visited&(1<<start): continue
					var polygon: Array[int] = []
					var current: int = start
					while not (visited&(1<<current)):
						visited |= 1<<current
						polygon.append(edge_keys[current])
						current = adjacency[current]
						if current<0: break
					if polygon.size()>=3: _contour_polygon(part_value,polygon,crossings,vertex_cache,side*side*side*3)
	for pair: Array in [[outer,outer_vertices],[interior,inner_vertices]]:
		var part_value: Dictionary = pair[0]
		var cache: Dictionary = pair[1]
		for key: int in cache:
			var normal: Vector3 = crossings[key/2][1]
			part_value.normals[cache[key]] = normal.normalized() if normal.length_squared()>1.0e-20 else Vector3.UP
		# Only the occasional very sharp, sub-grid tissue crease needs a normal
		# split. Its position remains welded and topology stays consistently wound.
		for i in range(0,part_value.indices.size(),3):
			var ia: int = part_value.indices[i]
			var ib: int = part_value.indices[i+1]
			var ic: int = part_value.indices[i+2]
			var normal: Vector3 = (part_value.vertices[ic]-part_value.vertices[ia]).cross(part_value.vertices[ib]-part_value.vertices[ia]).normalized()
			if normal.dot(part_value.normals[ia]+part_value.normals[ib]+part_value.normals[ic])>=0.0: continue
			for j in range(3):
				var source: int = part_value.indices[i+j]
				part_value.indices[i+j]=part_value.vertices.size()
				part_value.vertices.append(part_value.vertices[source])
				part_value.normals.append(normal)
				part_value.uvs.append(part_value.uvs[source])
				part_value.colors.append(Color.WHITE)

static func quad_uv(part_value: Dictionary,a: Vector3,b: Vector3,c: Vector3,d: Vector3,outward: Vector3,ua: Vector2,ub: Vector2,uc: Vector2,ud: Vector2,color: Color = Color.WHITE) -> void:
	G.tri(part_value,a,b,c,ua,ub,uc,outward,color)
	G.tri(part_value,a,c,d,ua,uc,ud,outward,color)

static func _volume_uv(point: Vector3) -> Vector2:
	return Vector2((atan2(point.z,point.x)+PI)/TAU,point.y*0.6)
