extends RefCounted
## Surface-attached ecological detail. Geometry is sampled from the completed
## woody skin, never positioned against a guessed cylinder or detached bounds.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
static func append_details(parts: Array, definition: Dictionary, dna: Dictionary, p: Dictionary, _graph: Dictionary = {}) -> Dictionary:
	var name := (str(definition.get("display_name",""))+" "+str(definition.get("prop_id",""))).to_lower()
	var moss := "moss" in name or _coverage(p.get("moss_coverage",0),0.0) > 0
	var fungal_density := _coverage(p.get("fungal_coverage",.8 if "fungal" in name or "fungus" in name else 0.0),0.0)
	var fungi := fungal_density > 0
	if not moss and not fungi: return {"moss_patches":0,"fungal_brackets":0}
	var wood: Dictionary = {}
	for part in parts:
		if str(part.get("name","")) == "trunk_and_branches": wood = part; break
	if wood.is_empty() or wood.indices.is_empty(): return {"error":"Tree variant requires completed woody surface"}
	var q := clampi(int(dna.get("quality",1)),0,2)
	var scale := clampf(float(dna.get("size",1)),.1,10)
	var rng := RandomNumberGenerator.new()
	rng.seed = int(dna.get("seed",785122)) ^ 0x71CC92
	var height := 0.0
	for vertex in wood.vertices: height = maxf(height,vertex.y)
	var result := {"moss_patches":0,"moss_tufts":0,"fungal_brackets":0,"attachment_method":"actual woody triangle barycentric surface"}
	if moss:
		var patches := G.part("attached_moss_cushions",{"color":Color.WHITE,"roughness":1.0,"normal_strength":.75,"alpha_scissor":.35,"albedo_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/tree_moss_feathered.png","normal_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/tree_moss_normal.png","roughness_texture_path":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures/tree_moss_roughness.png"})
		var tips := G.part("attached_moss_frond_tips",{"color":Color(.30,.37,.13),"roughness":1.0,"pattern":"none","double_sided":true})
		patches["colors"] = PackedColorArray()
		var coverage := _coverage(p.get("moss_coverage",.74),.74)
		var budget: int = [450,900,1600][q]
		var tuft_budget: int = [45,100,180][q]
		var face_order: Array = []
		for i in range(0,wood.indices.size(),3):
			var center:Vector3=(wood.vertices[wood.indices[i]]+wood.vertices[wood.indices[i+1]]+wood.vertices[wood.indices[i+2]])/3.0
			# Spend the bounded overlay on contiguous lower trunk/bough skin,
			# not random isolated triangles spread over the whole tree.
			face_order.append({"index":i,"priority":center.y+.22*Vector2(center.x,center.z).length()})
		face_order.sort_custom(func(a,b):return a.priority<b.priority)
		for entry in face_order:
			var i:int=entry.index
			if patches.indices.size()/3 >= budget: break
			var triangle: Array = []
			var centroid := Vector3.ZERO
			var normal := Vector3.ZERO
			for k in 3:
				var idx: int = wood.indices[i+k]
				triangle.append({"p":wood.vertices[idx],"n":wood.normals[idx],"uv":wood.uvs[idx]})
				centroid += wood.vertices[idx]/3.0; normal += wood.normals[idx]/3.0
			if centroid.y > height*.56 or centroid.y < .015*scale or absf(normal.normalized().y) > .80: continue
			# One subdivision breaks large trunk triangles into softly bounded
			# contour cells without creating a heavy per-tree texture or SDF.
			var a: Dictionary=triangle[0]; var b: Dictionary=triangle[1]; var c: Dictionary=triangle[2]
			var ab:=_mix(a,b,.5); var bc:=_mix(b,c,.5); var ca:=_mix(c,a,.5)
			var cells: Array = [[a,ab,ca],[ab,b,bc],[ca,bc,c],[ab,bc,ca]]
			# Entire interior triangles need no extra tessellation. Reserve
			# fine cells for feathered patch contours only.
			var phase:=float(rng.seed%101)*.07
			if minf(_moss_field(a,height,scale,coverage,phase),minf(_moss_field(b,height,scale,coverage,phase),_moss_field(c,height,scale,coverage,phase)))>.15:
				cells=[triangle]
			for cell in cells:
				if patches.indices.size()/3 >= budget: break
				var clipped := _clip_moss(cell,height,scale,coverage,float(rng.seed%101)*.07)
				if clipped.size()<3: continue
				var ids: Array[int] = []
				var anchor := Vector3.ZERO; var out := Vector3.ZERO
				for v in clipped:
					var n: Vector3 = v.n.normalized()
					ids.append(G.vertex(patches,v.p+n*.0008*scale,n,v.uv*5.0))
					var shade: float = clampf(.88+.20*sin(v.p.y*15/scale+v.p.x*9/scale),0,1)
					var edge_alpha:=clampf(_moss_field(v,height,scale,coverage,float(rng.seed%101)*.07)/.13,0,1)
					patches.colors.append(Color(shade,shade,shade,edge_alpha))
					anchor += v.p/clipped.size(); out += n/clipped.size()
				# Clipping preserves the source woody triangle's clockwise order.
				# Do not independently flip tiny boundary triangles by averaged
				# normals: that previously tore six directed edges at concavities.
				for j in range(1,ids.size()-1):
					var va:Vector3=patches.vertices[ids[0]];var vb:Vector3=patches.vertices[ids[j]];var vc:Vector3=patches.vertices[ids[j+1]]
					if (vb-va).cross(vc-va).length_squared()>1e-12: patches.indices.append_array(PackedInt32Array([ids[0],ids[j],ids[j+1]]))
				result.moss_patches += 1
				if result.moss_tufts < tuft_budget and rng.randf()<.38:
					_moss_tuft(tips,anchor+out.normalized()*.004*scale,out.normalized(),scale,rng)
					result.moss_tufts += 1
		parts.append_array(G.clean_parts([patches,tips]))
	if fungi:
		var core := G.part("attached_bracket_fungi_umber",{"color":Color(.29,.18,.095),"roughness":.94,"pattern":"porous","scale":3.0})
		var band := G.part("attached_bracket_fungi_ochre",{"color":Color(.43,.31,.18),"roughness":.96,"pattern":"porous","scale":4.0})
		var edge := G.part("attached_bracket_fungi_pale_rims",{"color":Color(.61,.54,.39),"roughness":1.0,"pattern":"porous","scale":5.0})
		var candidates: Array = []
		for i in range(0,wood.indices.size(),3):
			var center:=Vector3.ZERO; var normal:=Vector3.ZERO
			var root_u:=sqrt(rng.randf()); var v:=rng.randf()
			var weights: Array=[1-root_u,root_u*(1-v),root_u*v]
			for k in 3:
				var idx: int=wood.indices[i+k]
				center+=wood.vertices[idx]*weights[k]; normal+=wood.normals[idx]*weights[k]
			normal=normal.normalized()
			if center.y > .12*scale and center.y < height*.58 and absf(normal.y)<.48: candidates.append({"p":center,"n":normal})
		var placements: Array[Vector3] = []
		var clusters: int = maxi(1,int(round([5,9,13][q]*fungal_density)))
		for attempt in clusters*8:
			if candidates.is_empty() or placements.size()>=clusters: break
			var sample: Dictionary=candidates[rng.randi_range(0,candidates.size()-1)]
			var separated:=true
			for old in placements:
				if old.distance_to(sample.p)<.32*scale: separated=false;break
			if not separated: continue
			placements.append(sample.p)
			var radius:=rng.randf_range(.13,.28)*scale
			_bracket([core,band,edge],sample.p,sample.n,radius,12+q*6,rng.randf()*TAU)
			result.fungal_brackets += 1
		parts.append(_merge_fungal_bands([core,band,edge]))
	return result

static func _merge_fungal_bands(bands:Array) -> Dictionary:
	# One reusable porous material, with anatomical band reflectance in COLOR_0.
	# Keep all cached boundary coordinates intact; this is not remeshing.
	var merged:=G.part("attached_bracket_fungi",{"color":Color.WHITE,"roughness":.96,"pattern":"porous","scale":4.0,"vertex_color_is_srgb":false})
	merged["colors"]=PackedColorArray()
	for band:Dictionary in bands:
		var offset:int=merged.vertices.size()
		merged.vertices.append_array(band.vertices)
		merged.normals.append_array(band.normals)
		merged.uvs.append_array(band.uvs)
		var reflectance:Color=band.material.color.srgb_to_linear()
		for i in band.vertices.size():merged.colors.append(reflectance)
		for index:int in band.indices:merged.indices.append(index+offset)
	return merged

static func _mix(a: Dictionary,b: Dictionary,t: float) -> Dictionary:
	return {"p":a.p.lerp(b.p,t),"n":a.n.lerp(b.n,t).normalized(),"uv":a.get("uv",Vector2.ZERO).lerp(b.get("uv",Vector2.ZERO),t)}
static func _moss_field(v: Dictionary,height: float,scale: float,coverage: float,phase: float) -> float:
	var x: Vector3=v.p/scale
	# Decimetre-to-metre coherent damp patches with fine edge variation,
	# rather than high-frequency islands on individual bark triangles.
	var mottling:=sin(x.y*1.6+x.x*2.3+phase)*.16+sin(x.y*3.1-x.z*3.7)*.08+sin(x.x*17+x.z*13+x.y*7)*.025
	var damp:float=.30*(1-clampf(v.p.y/maxf(height*.48,.001),0,1))+.11*(-v.n.z)
	return mottling+damp+coverage-.64

static func _clip_moss(cell: Array,height: float,scale: float,coverage: float,phase: float) -> Array:
	var out: Array=[]
	for i in cell.size():
		var a: Dictionary=cell[i]; var b: Dictionary=cell[(i+1)%cell.size()]
		var fa:=_moss_field(a,height,scale,coverage,phase); var fb:=_moss_field(b,height,scale,coverage,phase)
		if fa>=0: out.append(a)
		if (fa>=0)!=(fb>=0): out.append(_mix(a,b,fa/(fa-fb)))
	return out
static func _moss_tuft(part: Dictionary,anchor: Vector3,normal: Vector3,scale: float,rng: RandomNumberGenerator) -> void:
	var basis:=G.basis_y(normal,rng.randf()*TAU)
	for i in 5:
		var a:=rng.randf()*TAU
		var tangent:=basis.x*cos(a)+basis.z*sin(a)
		var width:=rng.randf_range(.0025,.005)*scale
		var length:=rng.randf_range(.007,.018)*scale
		var base:=anchor+tangent*width*.35
		var side:=normal.cross(tangent).normalized()*width
		var tip:=base+normal*length*.65+tangent*length*.55
		var center:=base.lerp(tip,.58)+normal*length*.12
		var n:Vector3=(side.cross(tip-base)).normalized()
		var ids:=PackedInt32Array([G.vertex(part,base-side,n,Vector2(0,0)),G.vertex(part,base+side,n,Vector2(1,0)),G.vertex(part,center+side*.45,n,Vector2(1,.6)),G.vertex(part,tip,n,Vector2(.5,1)),G.vertex(part,center-side*.45,n,Vector2(0,.6))])
		G.face(part,ids[0],ids[1],ids[2]);G.face(part,ids[0],ids[2],ids[4]);G.face(part,ids[4],ids[2],ids[3])
static func _bracket(material_parts: Array,anchor: Vector3,normal: Vector3,radius: float,sides: int,phase: float) -> void:
	var outward:=Vector3(normal.x,0,normal.z).normalized()
	var tangent:=Vector3.UP.cross(outward).normalized()
	var origin:=anchor-normal*radius*.12
	# Every material band and closure uses the same cached boundary positions.
	# A single center avoids the old angle-dependent zero-radius vertical seam.
	var rings: Array=[]
	var center_top:=origin+Vector3.UP*radius*.32
	var center_bottom:=origin-Vector3.UP*radius*.045
	for ring in range(1,7):
		var positions: Array[Vector3]=[]
		var t:=float(ring)/6.0
		for j in range(sides+1):
			var angle:=lerpf(-1.42,1.42,float(j)/sides)
			var radial:Vector3=(outward*cos(angle)+tangent*sin(angle))*radius*t*(1+.055*sin(angle*7+phase))
			# Edge ripple vanishes at the shared center.
			var dome:=radius*(.32*(1-t*t)+.018*t*sin(angle*5+phase))
			positions.append(origin+radial+Vector3.UP*dome)
		rings.append(positions)
	for ring in 6:
		var part:Dictionary=material_parts[mini(ring/2,2)]
		for j in sides:
			var c:Vector3=rings[ring][j+1];var b:Vector3=rings[ring][j]
			if ring==0:
				_bracket_face(part,center_top,b,c,Vector3.UP,origin,radius)
			else:
				var a:Vector3=rings[ring-1][j];var d:Vector3=rings[ring-1][j+1]
				_bracket_face(part,a,b,c,Vector3.UP,origin,radius)
				_bracket_face(part,a,c,d,Vector3.UP,origin,radius)
	var closure:Dictionary=material_parts[2]
	var lower: Array[Vector3]=[]
	for point:Vector3 in rings[5]: lower.append(Vector3(point.x,center_bottom.y,point.z))
	for j in sides:
		_bracket_face(closure,center_bottom,lower[j],lower[j+1],Vector3.DOWN,origin,radius)
		var radial:Vector3=((lower[j]+lower[j+1])*.5-center_bottom).normalized()
		_bracket_face(closure,lower[j],rings[5][j],rings[5][j+1],radial,origin,radius)
		_bracket_face(closure,lower[j],rings[5][j+1],lower[j+1],radial,origin,radius)
	# Close the curved rear profile segment-by-segment, not a single flat quad
	# across six rings (which left an open crescent and unmatched T-junctions).
	for side in [0,sides]:
		var angle:=lerpf(-1.42,1.42,float(side)/sides)
		var side_normal:Vector3=(-outward*sin(angle)+tangent*cos(angle))*(-1.0 if side==0 else 1.0)
		var previous:=center_top
		for ring in 6:
			var point:Vector3=rings[ring][side]
			_bracket_face(closure,center_bottom,previous,point,side_normal,origin,radius)
			previous=point
		_bracket_face(closure,center_bottom,previous,lower[side],side_normal,origin,radius)

static func _bracket_face(part:Dictionary,a:Vector3,b:Vector3,c:Vector3,outward:Vector3,origin:Vector3,radius:float) -> void:
	var face_normal:Vector3=(b-a).cross(c-a).normalized()
	if face_normal.dot(outward)<0: face_normal=-face_normal
	var indices:Array[int]=[]
	for point:Vector3 in [a,b,c]:
		indices.append(G.vertex(part,point,face_normal,Vector2((point.x-origin.x)/radius,(point.z-origin.z)/radius)))
	G.face(part,indices[0],indices[1],indices[2])

static func _coverage(value: Variant, fallback: float) -> float:
	return clampf(float(value),0,1) if (value is int or value is float) and is_finite(float(value)) else fallback
