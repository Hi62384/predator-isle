class_name PredatorLabGroomBuilder
extends RefCounted
static var authored_proxy_cache={}
const Guides=preload('res://character_lab/scripts/grooming/groom_guides.gd')
const BodyHair=preload("res://character_lab/scripts/grooming/body_hair_regions.gd")
# Removed from the product at the user's request. Keep legacy settings and
# authoring code readable; only these two generated domains are disabled.
const SCALP_HAIR_ENABLED=false
const FACIAL_HAIR_ENABLED=false
const REMOVED_GROUPS=["Hair","Hair regions","Hair Edit","Facial Hair","Facial Hair regions"]

static func removed_category(group:String)->bool:
	return group in REMOVED_GROUPS

static func removed_control(id:String)->bool:
	return id.begins_with("hair.") or id.begins_with("facial_hair.")

## Original deterministic surface-rooted grooming. All dimensions are metres.
## Supply current CPU-morphed surface arrays for correct customized attachment.
static var _brow_anchor_cache:Dictionary={}
const STYLES = ["Photo crop (fixed)", "Bald", "Buzz", "Crop", "Side part", "Slick back", "Messy", "Undercut", "Mohawk", "Long", "Wavy", "Curly", "Coily", "Afro", "Ponytail", "Bun", "Braids", "Locs", "Receding", "Blunt bob + fringe", "Twin pigtails", "Flat-top", "Topknot"]
const BeardDesigns=preload("res://character_lab/scripts/grooming/beard_designs.gd")
static var BEARDS = ["None", "Stubble", "Short beard", "Full beard", "Long beard", "Goatee", "Van Dyke", "Mustache", "Handlebar", "Chinstrap", "Mutton chops", "Soul patch"]+BeardDesigns.RECIPES.keys()
const BEARD_REGIONS = ["mustache","chin","jawline","sideburns","cheeks","neck","soul_patch"]
const ZONES = ["front", "temples", "top", "crown", "sides", "back", "nape"]

static func defaults() -> Dictionary:
	return {"style": "Crop", "seed": 1234, "length": 0.055, "density": 0.85, "thickness": 1.0, "volume": 0.45, "curl": 0.0, "wave": 0.15, "frizz": 0.05, "part": 0.0, "gray": 0.0, "color": Color(0.055, 0.027, 0.014), "tip_color": Color(0.10, 0.05, 0.025), "roughness": 0.65, "beard": "None", "beard_length": 0.025, "beard_density": 0.75, "beard_color": Color(0.055, 0.027, 0.014), "brow_density": 0.8, "brow_thickness": 1.0, "brow_arch": 0.3, "body_density": 0.0, "quality": 1, "zones": {}}

static func build(body: MeshInstance3D, config: Dictionary = {}) -> Node3D:
	var cfg = defaults()
	cfg.merge(_normalize(config), true)
	cfg.only_beard_region=str(config.get("_beard_region",""))
	var only_target=str(config.get("_guide_target",""))
	if only_target=="beard":cfg.style="Bald"
	if only_target=="scalp":cfg.beard="None"
	if only_target!="":cfg.brow_density=0.
	var root = Node3D.new()
	root.name = "ProceduralGroom"
	if body == null or body.mesh == null: return root
	var surface = _surface(body, cfg)
	if surface.vertices.is_empty(): return root
	var bounds: AABB = surface.bounds
	var height = bounds.size.y
	var head_bounds: AABB = AABB(Vector3(0,bounds.end.y,0),Vector3.ZERO)
	var started=false
	for v in surface.vertices:
		if v.y < bounds.end.y-height*0.149:continue
		if not started:head_bounds=AABB(v,Vector3.ZERO);started=true
		else:head_bounds=head_bounds.expand(v)
	head_bounds=cfg.get("head_bounds",head_bounds)
	var h = {"bounds":head_bounds, "center":head_bounds.get_center(), "top":head_bounds.end.y, "chin":head_bounds.position.y, "eye":cfg.get("eye_height", head_bounds.position.y + head_bounds.size.y * 0.53), "brow":cfg.get("brow_height", head_bounds.position.y + head_bounds.size.y * 0.60), "scale":head_bounds.size.y / 0.25}
	if cfg.get("landmarks",{}).has("oris05"):h.upper_lip=cfg.landmarks["oris05"]
	var rng = RandomNumberGenerator.new()
	rng.seed = int(cfg.seed)
	var quality = clampi(int(cfg.quality), 0, 2)
	var scalp = _triangles(surface, h, "scalp") if SCALP_HAIR_ENABLED else {}
	var face = _triangles(surface, h, "face")
	var head = Node3D.new()
	head.name = "HeadGroom"
	head.set_meta("attachment_bone", cfg.get("head_bone", "head"))
	root.add_child(head)
	if SCALP_HAIR_ENABLED:
		if cfg.get("mesh_layers",{}).get("enabled",false) and only_target!="beard":
			load("res://character_lab/scripts/grooming/hair_mesh_layers.gd").build(head,cfg.get("source_positions",PackedVector3Array()),cfg)
		elif str(cfg.style) == "Photo crop (fixed)" and not bool(cfg.get("helmet", false)):
			_authored(head,"crop",cfg.get("source_positions",PackedVector3Array()),cfg)
		elif str(cfg.style)=="Long" and not bool(cfg.get("helmet",false)):
			if float(cfg.density)>.001:_authored(head,"long",cfg.get("source_positions",PackedVector3Array()),cfg)
		elif str(cfg.style) != "Bald" and not bool(cfg.get("helmet", false)):
			_undercoat(head,scalp,h,cfg)
			_add_root_coverage(head,scalp,h,cfg,rng,quality)
			var budgets=[600,1200,3000]
			if str(cfg.style) in ["Braids","Locs","Ponytail","Bun","Topknot","Twin pigtails"]:budgets=[600,1200,1800]
			if str(cfg.style) in ["Long","Wavy","Curly"]:budgets=[300,600,1500]
			if str(cfg.style)=="Blunt bob + fringe":budgets=[700,1400,2400]
			if str(cfg.style)=="Flat-top":budgets=[1200,2200,3600]
			if str(cfg.style) in ["Coily","Afro"]:budgets=[350,700,1400]
			var count = int(budgets[quality] * clampf(float(cfg.density), 0.0, 1.5))
			var builder = _buffers();builder.guides=Guides.prepare({},surface.vertices,surface.normals,h.scale,"scalp")
			for i in count:
				var sample = _sample(scalp, rng)
				if sample.is_empty(): break
				var p: Vector3 = sample.p
				var n: Vector3 = sample.n
				var zone = _zone(p, h)
				var zcfg: Dictionary = cfg.zones.get(zone, {})
				if rng.randf() > clampf(float(zcfg.get("density", 1.0)), 0.0, 1.0): continue
				if not _style_region(str(cfg.style), p, h, zone, rng): continue
				var length = float(cfg.length) * float(zcfg.get("length", 1.0))
				var path = _hair_path(p, n, h, cfg, length, rng)
				var col = _hair_color(cfg, rng)
				var radius = clampf(float(cfg.thickness), 0.3, 2.0) * h.scale * rng.randf_range(0.00022, 0.00046)
				if str(cfg.style) in ["Coily","Afro"]:radius=maxf(radius*1.3,0.0006*h.scale)
				elif str(cfg.style) in ["Long","Wavy","Curly","Blunt bob + fringe"]:radius*=1.8
				else:radius*=1.3
				if str(cfg.style) in ["Braids","Locs","Ponytail","Bun","Topknot","Twin pigtails"]:radius*=0.30
				_ribbon(builder,path,radius*8.0,col,n)
			_add_mesh(head, "ScalpHairCards", builder, cfg)
			if str(cfg.style) in ["Braids", "Locs", "Ponytail", "Bun", "Topknot", "Twin pigtails"]:
				_add_gathered(head, scalp, h, cfg, rng, quality)
	if only_target=="":
		if not _authored(head,"brows",cfg.get("source_positions",PackedVector3Array()),cfg):
			_add_brows(head, face, h, cfg, rng, quality)
	if only_target=="":load("res://character_lab/scripts/grooming/eyelashes.gd").build(head,surface,cfg.get("eyelashes",{}))
	_add_beard(head, face, h, cfg, rng, quality)
	for region in (BodyHair.REGIONS if only_target=="" else []):
		BodyHair.replace_region(root,body,null,cfg.get('body_settings',{}),region,quality,int(cfg.seed))
	root.set_meta("guide_head_scale",h.scale)
	root.set_meta("groom_seed", cfg.seed)
	root.set_meta("groom_style", cfg.style)
	root.set_meta("surface_rooted", true)
	root.set_meta("material_base_color",cfg.color)
	root.set_meta("material_base_beard",cfg.beard_color)
	return root

static func _surface(body: MeshInstance3D, cfg: Dictionary) -> Dictionary:
	var vertices: PackedVector3Array = cfg.get("surface_vertices", PackedVector3Array())
	var normals: PackedVector3Array = cfg.get("surface_normals", PackedVector3Array())
	var indices: PackedInt32Array = cfg.get("surface_indices", PackedInt32Array())
	if vertices.is_empty():
		for s in body.mesh.get_surface_count():
			var a = body.mesh.surface_get_arrays(s)
			var offset = vertices.size()
			vertices.append_array(a[Mesh.ARRAY_VERTEX])
			if a[Mesh.ARRAY_NORMAL] != null: normals.append_array(a[Mesh.ARRAY_NORMAL])
			if a[Mesh.ARRAY_INDEX] != null and not a[Mesh.ARRAY_INDEX].is_empty():
				for id in a[Mesh.ARRAY_INDEX]: indices.append(id + offset)
			else:
				for id in a[Mesh.ARRAY_VERTEX].size(): indices.append(id + offset)
	if indices.is_empty():
		for i in vertices.size(): indices.append(i)
	var bounds = AABB(vertices[0], Vector3.ZERO) if not vertices.is_empty() else AABB()
	for v in vertices: bounds = bounds.expand(v)
	return {"vertices":vertices, "normals":normals, "indices":indices, "bounds":bounds}

static func _hairline_distance(p: Vector3, h: Dictionary) -> float:
	var b: AABB=h.bounds
	var front=smoothstep(h.center.z+b.size.z*0.12,h.center.z+b.size.z*0.33,p.z)
	front=maxf(front,(1.0-smoothstep(b.size.x*0.30,b.size.x*0.45,absf(p.x-h.center.x)))*smoothstep(h.center.z-0.01,h.center.z+0.015,p.z))
	var boundary=lerpf(h.eye-b.size.y*0.09,h.brow+b.size.y*0.13,front)
	boundary+=front*(sin(p.x*92.0)*0.0012+sin(p.x*257.0)*0.0006)
	return p.y-boundary

static func _clip_scalp(points: Array, h: Dictionary) -> Array:
	var result: Array=[]
	for i in points.size():
		var a: Vector3=points[i]
		var b: Vector3=points[(i+1)%points.size()]
		var da=_hairline_distance(a,h)
		var db=_hairline_distance(b,h)
		if da>=0:result.append(a)
		if (da>=0)!=(db>=0):result.append(a.lerp(b,da/(da-db)))
	return result

static func _triangles(surface: Dictionary, h: Dictionary, mode: String) -> Dictionary:
	var list: Array=[]
	var total=0.0
	var v: PackedVector3Array=surface.vertices
	var ids: PackedInt32Array=surface.indices
	var b: AABB=h.bounds
	for i in range(0,ids.size()-2,3):
		var a=v[ids[i]];var c=v[ids[i+1]];var d=v[ids[i+2]]
		var p=(a+c+d)/3.0
		var n=(a-c).cross(d-a).normalized()
		if surface.normals.size()==v.size():n=(surface.normals[ids[i]]+surface.normals[ids[i+1]]+surface.normals[ids[i+2]]).normalized()
		if not b.grow(0.008).has_point(p):continue
		var polygon: Array=[a,c,d]
		if mode=="scalp":
			if n.y < -0.35:continue
			polygon=_clip_scalp(polygon,h)
		else:
			if p.z<h.center.z or n.z<0.1:continue
		for j in range(1,polygon.size()-1):
			var aa: Vector3=polygon[0];var bb: Vector3=polygon[j];var cc: Vector3=polygon[j+1]
			var area=(bb-aa).cross(cc-aa).length()*0.5
			if area<0.00000001:continue
			total+=area
			list.append({"a":aa,"b":bb,"c":cc,"n":n,"sum":total,"refs":[ids[i],ids[i+1],ids[i+2]]})
	return {"list":list,"area":total}

static func _sample(tris: Dictionary, rng: RandomNumberGenerator) -> Dictionary:
	if tris.list.is_empty(): return {}
	var r = rng.randf() * tris.area
	var lo = 0
	var hi = tris.list.size() - 1
	while lo < hi:
		var mid = (lo+hi)/2
		if tris.list[mid].sum < r: lo = mid+1
		else: hi = mid
	var t: Dictionary = tris.list[lo]
	var u = sqrt(rng.randf())
	var w = rng.randf()
	return {"p":t.a*(1.0-u) + t.b*u*(1.0-w) + t.c*u*w, "n":t.n,"refs":t.refs,"bary":[1.0-u,u*(1.0-w),u*w]}

static func _zone(p: Vector3, h: Dictionary) -> String:
	var b: AABB = h.bounds
	var q = (p-b.position)/b.size
	if q.y < 0.4: return "nape"
	if q.z < 0.25: return "back"
	if absf(q.x-0.5) > 0.36: return "temples" if q.z > 0.55 else "sides"
	if q.z > 0.65: return "front"
	return "top" if q.z > 0.45 else "crown"

static func _style_region(style: String, p: Vector3, h: Dictionary, zone: String, rng: RandomNumberGenerator) -> bool:
	if style == "Mohawk": return absf(p.x-h.center.x) < h.bounds.size.x*0.15
	if style == "Receding": return _style_distance(p,h,style)>=0
	return true

static func _hair_path(p: Vector3, n: Vector3, h: Dictionary, cfg: Dictionary, length: float, rng: RandomNumberGenerator) -> PackedVector3Array:
	var style = str(cfg.style)
	if style=="Blunt bob + fringe":return _bob_path(p,n,h,cfg)
	if style=="Flat-top":
		if p.y<h.top-0.055*h.scale:return PackedVector3Array([p+n*0.001*h.scale,p+n*0.009*h.scale])
		var top=float(h.top)+(0.015+float(cfg.length)*0.25)*h.scale
		return PackedVector3Array([p+n*0.002*h.scale,p+Vector3(n.x*0.005, (top-p.y)*0.5,n.z*0.005),Vector3(p.x+n.x*(0.008+float(cfg.volume)*0.015)*h.scale,top,p.z+n.z*(0.008+float(cfg.volume)*0.015)*h.scale)])
	if style in ["Ponytail","Bun","Braids","Locs","Topknot","Twin pigtails"]:
		var target:Vector3=h.center+Vector3(0,0.045,-h.bounds.size.z*0.6)
		if style in ["Braids","Locs"]:target.x=h.center.x+signf(p.x-h.center.x)*h.bounds.size.x*0.43
		var flow=(target-p).normalized()
		flow=(flow-n*flow.dot(n)).normalized()
		return PackedVector3Array([p+n*0.002*h.scale,p+n*0.0025*h.scale+flow*0.005*h.scale,p+n*0.003*h.scale+flow*0.010*h.scale])
	if style in ["Long","Wavy","Curly"]:return _long_path(p,n,h,cfg,length,rng)
	if style in ["Coily","Afro"]:return _coil_path(p,n,h,cfg,length,rng)
	var zone = _zone(p, h)
	var scale: float = h.scale
	var is_side = zone in ["sides", "temples", "nape", "back"]
	if style == "Buzz": length = minf(length, 0.007 * scale)
	if style == "Crop": length=minf(length,0.075*scale)
	if style == "Crop" and is_side: length *= 0.52
	if style == "Undercut" and is_side: length = minf(length, 0.005 * scale)
	if style in ["Long", "Wavy", "Ponytail", "Braids", "Locs"]: length = maxf(length, 0.23 * scale)
	if style == "Bun": length = 0.12 * scale
	if style in ["Afro", "Coily"]: length = maxf(length, 0.09 * scale)
	if style in ["Braids", "Locs", "Ponytail", "Bun", "Topknot", "Twin pigtails"]: length = minf(length, 0.09 * scale)
	length *= rng.randf_range(0.78,1.15)
	var direction = Vector3(0.25, 0.0, -0.65)
	if is_side: direction = Vector3(n.x * 0.12, -0.75, -0.35)
	if style == "Side part": direction = Vector3(signf(p.x - float(cfg.part)*h.bounds.size.x*0.4) * 0.9, 0.05, -0.35)
	if style in ["Long", "Wavy", "Curly"]: direction = Vector3(n.x*0.2,-0.8,-0.12)
	if style == "Slick back": direction = Vector3(0,-0.05,-1)
	if style in ["Afro", "Coily", "Mohawk"]: direction = n
	if style == "Messy": direction += Vector3(rng.randf_range(-0.8,0.8), rng.randf_range(0.0,0.65),rng.randf_range(-0.4,0.4))
	direction = (direction - n * direction.dot(n) * 0.45).normalized()
	var curl = float(cfg.curl)
	if style == "Curly": curl = maxf(curl, 0.65)
	if style in ["Coily", "Afro"]: curl = maxf(curl, 0.95)
	var wave = float(cfg.wave)
	if style == "Wavy": wave = maxf(wave, 0.7)
	var segments = 5 if curl < 0.5 else 10
	if int(cfg.quality) == 0: segments = 3 if curl < 0.5 else 6
	var path = PackedVector3Array()
	var side = n.cross(direction).normalized()
	if side.length_squared() < 0.1: side = Vector3.RIGHT
	var phase = rng.randf() * TAU
	for i in segments+1:
		var t = float(i)/segments
		var lift = n * (0.001 + sin(t*PI*0.65)*length*(0.3+float(cfg.volume)*0.35))
		var flow = direction * length*t
		if style in ["Afro", "Coily"]: flow = n * length*t*0.7
		var bend = Vector3.DOWN * length*t*t*0.3
		if style in ["Buzz", "Mohawk", "Afro", "Coily"]: bend *= 0.1
		var coil = (side*sin(t*TAU*(1.5+curl*3.0)+phase) + n*cos(t*TAU*(1.5+curl*3.0)+phase))*length*curl*0.10*t
		var ripple = side*sin(t*TAU*1.1+phase)*length*wave*0.13*t
		var fuzz = side*rng.randf_range(-1,1)*float(cfg.frizz)*length*0.08*t
		path.append(p + lift + flow + bend + coil + ripple + fuzz)
	return path

static func _hair_color(cfg: Dictionary, rng: RandomNumberGenerator) -> Color:
	var base: Color = cfg.color
	if rng.randf() < float(cfg.gray): base = base.lerp(Color(0.62,0.60,0.57),0.9)
	return base * rng.randf_range(0.80,1.20)

static func _buffers() -> Dictionary:
	return {"v":PackedVector3Array(),"n":PackedVector3Array(),"uv":PackedVector2Array(),"c":PackedColorArray(),"i":PackedInt32Array()}

static func _tube(buf: Dictionary, path: PackedVector3Array, radius: float, color: Color, quality: int, taper: float = 0.9) -> void:
	if path.size() < 2: return
	path=Guides.edit_path(path,buf.get("guides",[]))
	var sides = 12 if radius > 0.003 else (3 if quality < 2 else 4)
	var start: int = buf.v.size()
	for j in path.size():
		var tangent = (path[mini(j+1,path.size()-1)]-path[maxi(j-1,0)]).normalized()
		var binormal = tangent.cross(Vector3.FORWARD).normalized()
		if binormal.length_squared() < 0.1: binormal = tangent.cross(Vector3.RIGHT).normalized()
		var normal = binormal.cross(tangent).normalized()
		var t = float(j)/(path.size()-1)
		var r = radius * (1.0-taper*pow(t,1.6))
		for k in sides:
			var a = TAU*k/sides
			var outward = normal*cos(a)+binormal*sin(a)
			buf.v.append(path[j]+outward*r)
			buf.n.append(outward)
			buf.uv.append(Vector2(float(k)/sides,t))
			buf.c.append(color.lerp(color*1.15,t))
	for j in path.size()-1:
		for k in sides:
			var a = start+j*sides+k
			var b = start+j*sides+(k+1)%sides
			buf.i.append_array(PackedInt32Array([a,b,a+sides,b,b+sides,a+sides]))

static func _add_mesh(parent: Node3D, name_: String, buf: Dictionary, cfg: Dictionary) -> void:
	if buf.v.is_empty(): return
	if name_.begins_with('FacialHair_'):
		var region=name_.trim_prefix('FacialHair_').trim_suffix('_Undercoat')
		if not name_.ends_with('_Undercoat'):buf.n=load('res://character_lab/scripts/grooming/hair_mesh_layers.gd').normals(buf.v,buf.i)
	var a = []
	a.resize(Mesh.ARRAY_MAX)
	a[Mesh.ARRAY_VERTEX]=buf.v
	a[Mesh.ARRAY_NORMAL]=buf.n
	a[Mesh.ARRAY_TEX_UV]=buf.uv
	a[Mesh.ARRAY_COLOR]=buf.c
	if name_.begins_with('FacialHair_'):
		var sides=PackedVector2Array();var points:PackedVector3Array=cfg.get('surface_vertices',PackedVector3Array())
		for i in buf.v.size():
			var root_x=float(buf.v[i].x)
			if buf.has('anchors') and buf.anchors.size()>i*3+2 and not points.is_empty():
				root_x=0.
				for k in 3:root_x+=points[int(buf.anchors[i*3+k])].x*float(buf.anchor_weights[i*3+k])
			sides.append(Vector2(1. if root_x>=0. else 0.,0.))
		a[Mesh.ARRAY_TEX_UV2]=sides
	a[Mesh.ARRAY_INDEX]=buf.i
	if buf.has("bones"):
		a[Mesh.ARRAY_BONES]=buf.bones
		a[Mesh.ARRAY_WEIGHTS]=buf.weights
	var mesh = ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a,[],{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE)
	var mat = StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.roughness = clampf(float(cfg.roughness),0.25,1.0)
	mat.metallic_specular = 0.12
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	if name_.begins_with("Gathered") or (name_=="ScalpUndercoat" and str(cfg.style) in ["Braids","Locs","Ponytail","Bun","Topknot","Twin pigtails"]):
		mat.albedo_texture=load("res://character_lab/assets/grooming/strand_albedo.png")
		mat.normal_enabled=true
		mat.normal_texture=load("res://character_lab/assets/grooming/strand_normal.png")
		mat.normal_scale=0.16
		mat.roughness_texture=load("res://character_lab/assets/grooming/strand_roughness.png")
		mat.uv1_scale=Vector3(1,2,1)
		mat.roughness=0.88
		mat.metallic_specular=0.12
	if name_=="ScalpUndercoat" and str(cfg.style) not in ["Braids","Locs","Ponytail","Bun","Topknot","Twin pigtails"]:
		mat.albedo_texture=load("res://character_lab/assets/grooming/procedural_strands.png")
		mat.roughness=0.85
		mat.metallic_specular=0.10
	if name_ in ["ScalpHairCards","RootCoverageCards","UpperFacialHair","LowerFacialHair"] or name_.begins_with("FacialHair_"):
		mat.albedo_texture=load("res://character_lab/assets/grooming/procedural_strands.png")
		mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
		mat.alpha_scissor_threshold=0.20
	if name_.begins_with("FacialHair_"):
		var texture_style=str(cfg.get('beard_zones',{}).get(name_.trim_prefix('FacialHair_').trim_suffix('_Undercoat'),{}).get('texture','Fine'))
		var texture_path='res://character_lab/assets/grooming/beard_clumps'+('_'+texture_style.to_lower() if texture_style!='Fine' else '')+'.png'
		var surface_path='res://character_lab/assets/grooming/beard_undercoat' if name_.ends_with('_Undercoat') else texture_path.trim_suffix('.png')
		mat.albedo_texture=load(surface_path+'.png')
		mat.normal_enabled=true;mat.normal_texture=load(surface_path+'_normal.png');mat.normal_scale=.65
		mat.roughness_texture=load(surface_path+'_roughness.png');mat.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
		mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.roughness=clampf(float(cfg.get('beard_roughness',.72)),.3,1.);mat.metallic_specular=.24
	mesh.surface_set_material(0,mat)
	if name_.begins_with("FacialHair_") or name_.begins_with("Gathered") or (name_=="ScalpUndercoat" and str(cfg.style) in ["Braids","Locs","Ponytail","Bun","Topknot","Twin pigtails"]):
		var surface_tool=SurfaceTool.new()
		surface_tool.create_from(mesh,0)
		surface_tool.generate_tangents()
		mesh=surface_tool.commit()
	var instance = MeshInstance3D.new()
	instance.name = name_
	if name_.begins_with("FacialHair_"):
		instance.set_meta("beard_vertex_base",cfg.beard_color);mat.set_meta("untinted_albedo",mat.albedo_color);mat.albedo_color*=Color(str(cfg.get("beard_zones",{}).get(name_.trim_prefix("FacialHair_").trim_suffix("_Undercoat"),{}).get("color","#ffffff")))
	if name_.begins_with('FacialHair_'):
		var config={'facial_hair':{'color':'#'+cfg.beard_color.to_html(false),'roughness':cfg.get('beard_roughness',.72),'zones':cfg.get('beard_zones',{})},'side_overrides':cfg.get('beard_material_overrides',{})}
		mesh.surface_set_material(0,load('res://character_lab/scripts/grooming/beard_surface.gd').create(name_.trim_prefix('FacialHair_').trim_suffix('_Undercoat'),name_.ends_with('_Undercoat'),cfg.beard_color,config))
	instance.mesh = mesh
	if name_.begins_with("FacialHair_"):instance.set_meta("beard_sculpt_arrays",mesh.surface_get_arrays(0))
	if buf.has("anchors"):
		instance.set_meta("root_vertex_indices",buf.anchors)
		instance.set_meta("root_vertex_weights",buf.anchor_weights)
	parent.add_child(instance)

static func _add_brows(head: Node3D, face: Dictionary, h: Dictionary, cfg: Dictionary, rng: RandomNumberGenerator, quality: int) -> void:
	var buf = _buffers()
	var scale: float = h.scale
	var wanted = int([350,750,1200][quality]*float(cfg.brow_density))
	var accepted = 0
	for attempt in wanted*80:
		if accepted >= wanted: break
		var s = _sample(face,rng)
		if s.is_empty(): break
		var p: Vector3 = s.p
		var x = absf(p.x-h.center.x)/scale
		var inner=lerpf(.012,-.002,clampf(float(cfg.get('brow_inner_length',0.)),0.,1.))
		if x < inner or x > 0.064: continue
		var arch = sin(clampf((x-maxf(0.,inner))/(.064-maxf(0.,inner)),0.,1.)*PI)*float(cfg.brow_arch)*0.013*scale
		var y = h.brow + arch
		var width = 0.0045*scale*float(cfg.brow_thickness)*sin(clampf((x-inner+.004)/(.072-inner),0.,1.)*PI)
		if absf(p.y-y) > width: continue
		var n: Vector3=s.n
		var length = rng.randf_range(0.004,0.010)*scale
		var direction = Vector3(signf(p.x-h.center.x)*0.8,0.35,-0.03)
		var path = PackedVector3Array([p+n*0.0008,p+n*0.0012+direction*length*0.5,p+n*0.0009+direction*length])
		_tube(buf,path,0.00023*scale,_hair_color(cfg,rng),quality)
		accepted+=1
	_add_mesh(head,"Eyebrows",buf,cfg)

static func _beard_region(p: Vector3, h: Dictionary, cfg:Dictionary={}) -> String:
	if not cfg.is_empty():
		var custom=BeardDesigns.region_override(p,h,cfg)
		if not custom.is_empty():return custom
	var s: float=h.scale
	var x=absf(p.x-h.center.x)/s
	var y=(p.y-h.chin)/s
	if y>0.123 or y<0.018:return "none"
	if x<.033*(BeardDesigns.value(cfg,'mustache_width') if not cfg.is_empty() else 1.):
		var lip_y=(float(h.upper_lip.y)-h.chin)/s if h.has("upper_lip") else .083
		var lip_arch=lip_y-.12*x
		if y>lip_arch+.002 and y<lip_arch+.012:return "none" if x<0.0012 else "mustache"
		if y>lip_arch-.007 and y<lip_arch+.002:return "none"
	if y>0.049 and y<0.061 and x<0.010:return "soul_patch"
	if x<0.033 and y>0.061 and y<0.084:return "none"
	if pow(x/0.029,2)+pow((y-0.047)/0.024,2)<1.0:return "chin"
	if x>0.060 and y>0.073:return "sideburns"
	if x>0.033 and y>0.050 and y<0.090+(x-0.033)*0.70:return "cheeks"
	if y<0.032 and x<0.062:return "neck"
	if x>0.027 and y<0.060:return "jawline"
	return "none"

static func _add_beard(head: Node3D, face: Dictionary, h: Dictionary, cfg: Dictionary, rng: RandomNumberGenerator, quality: int) -> void:
	if not FACIAL_HAIR_ENABLED:return
	var style = BeardDesigns.base(cfg)
	if style == "None" and cfg.get("beard_sides",{}).is_empty(): return
	rng=RandomNumberGenerator.new();rng.seed=int(cfg.seed)+410087
	var allowed=BeardDesigns.allowed(cfg)
	for side_cfg in cfg.get('beard_sides',{}).values():
		for region in BeardDesigns.allowed(side_cfg):
			if not region in allowed:allowed.append(region)
	if allowed.is_empty():return
	var guides=Guides.prepare({},cfg.get("surface_vertices",PackedVector3Array()),cfg.get("surface_normals",PackedVector3Array()),h.scale,"beard")
	var buffers={}
	for region in BEARD_REGIONS:
		var buffer=_buffers();buffer.guides=[];buffer.single_ribbon=true;buffer.clump_atlas=true;buffer.anchors=PackedInt32Array();buffer.anchor_weights=PackedFloat32Array();buffers[region]=buffer
	var scale:float=h.scale
	var sample_density=clampf(float(cfg.beard_density),0.,1.5)
	for side_cfg in cfg.get('beard_sides',{}).values():sample_density=maxf(sample_density,clampf(float(side_cfg.beard_density),0.,1.5))
	var count=int([260,650,1100][quality]*sample_density)
	if style in ["Goatee","Van Dyke"]:count=int(count*(.25 if style=="Goatee" else .38))
	if style in ["Mustache","Handlebar"]:count=int(count*.22)
	if style=="Soul patch":count=int(count*.10)
	if style in ["Chinstrap","Mutton chops"]:count=int(count*.65)
	var candidates=0;var fibre_rng=RandomNumberGenerator.new()
	# Roots use their own stream; changing one region cannot reseed another.
	for attempt in count*50:
		if candidates>=count:break
		var sample=_sample(face,rng)
		if sample.is_empty():break
		var p:Vector3=sample.p;var active:Dictionary=cfg.get("beard_sides",{}).get("left" if p.x>h.center.x else "right",cfg);var region=_beard_region(p,h,active)
		if not region in BeardDesigns.allowed(active):continue
		candidates+=1;fibre_rng.seed=int(cfg.seed)+candidates*7919
		if cfg.get("only_beard_region","")!="" and cfg.only_beard_region!=region:continue
		var region_cfg:Dictionary=active.get("beard_zones",{}).get(region,{})
		var edge=1.;var edge_step=.003*scale
		for delta in [Vector3(edge_step,0,0),Vector3(-edge_step,0,0),Vector3(0,edge_step,0),Vector3(0,-edge_step,0)]:
			if _beard_region(p+delta,h,active)=="none":edge-=.18
		if fibre_rng.randf()>float(region_cfg.get("density",1.))*edge*BeardDesigns.coverage(p,h,active,region)*float(active.beard_density)/maxf(sample_density,.001):continue
		var n:Vector3=sample.n
		var length=float(active.beard_length)
		if region=="mustache":length*=.85 if BeardDesigns.base(active)=="Handlebar" else .5
		if region in ["cheeks","sideburns"]:length*=.65
		length*=float(region_cfg.get("length",1.))*fibre_rng.randf_range(.7,1.2)*BeardDesigns.length_factor(p,h,active,region)
		var direction=deg_to_rad(float(region_cfg.get("direction",0.)))
		var dir=Vector3(signf(p.x-h.center.x)*.12,-.9,.3)
		if region=="mustache":dir=Vector3(signf(p.x-h.center.x)*.52,-.85,.06)
		dir=dir.rotated(n,direction*signf(p.x-h.center.x))
		var tangent=n.cross(dir).normalized();var curl=float(region_cfg.get("curl",0.));var lift=float(region_cfg.get("volume",0.))
		var phase=fibre_rng.randf()*TAU;var path=PackedVector3Array()
		var segments=6 if curl>.1 else 4
		for j in segments:
			var t=float(j)/(segments-1);var q=p+n*(.0007+sin(t*PI*.6)*length*(.25+lift*.8))+dir*length*t
			if str(active.beard)=="Handlebar" and region=="mustache":q.y+=t*t*length*1.2
			q+=BeardDesigns.path_offset(p,h,active,region,length,t)
			q+=tangent*sin(t*TAU*(.5+curl)+phase)*length*curl*.18*t
			if region!="mustache":q.x+=sin(t*TAU+phase)*length*.04*t
			path.append(q)
		var col:Color=cfg.beard_color
		var dest:Dictionary=buffers[region];var first:int=dest.v.size();dest.atlas_column=fibre_rng.randi_range(0,7);var thickness=float(region_cfg.get("thickness",1.))
		if fibre_rng.randf()<float(cfg.gray):col=col.lerp(Color(.6,.58,.54),.8)
		_ribbon(dest,path,(.0038 if region=="mustache" else .006)*scale*sqrt(thickness),col*fibre_rng.randf_range(.8,1.2),n)
		for vertex in range(first,dest.v.size()):
			for k in 3:dest.anchors.append(int(sample.refs[k]));dest.anchor_weights.append(float(sample.bary[k]))
	_add_beard_undercoat(head,face,h,cfg,allowed)
	var jaw_node=Node3D.new();jaw_node.name="JawGroom";jaw_node.set_meta("attachment_bone",cfg.get("jaw_bone","jaw"));head.add_child(jaw_node)
	for region in BEARD_REGIONS:
		var parent=jaw_node if region in ["chin","jawline","soul_patch","neck"] else head
		_add_mesh(parent,"FacialHair_"+region,buffers[region],cfg)

# Substantial continuous bundles, not hidden micro-fibres behind loose crop hair.
# Attachment root is selected from the current morphed scalp, never a fixed world point.
static func _scalp_near(scalp:Dictionary,target:Vector3)->Vector3:
	var best=target;var distance=INF
	for tri in scalp.list:
		for p in [tri.a,tri.b,tri.c]:
			var d:float=p.distance_squared_to(target)
			if d<distance:distance=d;best=p
	return best

static func _add_gathered(head: Node3D, scalp: Dictionary, h: Dictionary, cfg: Dictionary, rng: RandomNumberGenerator, quality: int) -> void:
	var buf=_buffers();buf.guides=Guides.prepare({},cfg.get("surface_vertices",PackedVector3Array()),cfg.get("surface_normals",PackedVector3Array()),h.scale,"scalp");var ties=_buffers()
	var style=str(cfg.style);var scale:float=h.scale
	var volume=clampf(float(cfg.volume),0,1)
	var length=(0.13+clampf(float(cfg.length),0,0.6)*1.1)*scale
	if style=="Twin pigtails":
		for side in [-1.0,1.0]:
			var twin=cfg.duplicate();twin.style="Ponytail";twin._gather_side=side
			twin._gather_anchor=_scalp_near(scalp,h.center+Vector3(side*h.bounds.size.x*0.65,0.065*scale,0))
			_add_gathered(head,scalp,h,twin,rng,quality)
		return
	var anchor:Vector3=cfg.get("_gather_anchor",_scalp_near(scalp,h.center+Vector3(0,0.055*scale,-h.bounds.size.z)))
	if style=="Topknot":anchor=_scalp_near(scalp,Vector3(h.center.x,h.top+0.05,h.center.z-0.025*scale))
	var steps=[64,96,144][quality]
	if style=="Ponytail":steps=[24,40,64][quality]
	if style in ["Bun","Topknot"]:
		var radius=(0.035+volume*0.035)*scale
		if style=="Topknot":radius*=0.62
		var center=anchor+Vector3(0,0.020,-radius*0.65)*scale
		if style=="Topknot":center=anchor+Vector3(0,radius*0.75,0)
		# Crossing tilted loops fill a rounded knot; no common-axis disk spiral.
		for lock in [28,36,44][quality]:
			var path=PackedVector3Array()
			var phase=float(lock)*2.39996
			var axis=Vector3(sin(phase),cos(phase),sin(phase*0.71)).normalized()
			var rotation=Basis(axis,float(lock)*0.53)
			for j in steps+1:
				var t=float(j)/steps
				var angle=t*TAU*1.25+phase
				var latitude=0.48*sin(t*TAU+phase*0.7)
				var r=radius*(0.84+0.10*sin(t*TAU*2+phase))
				if lock<12:r*=0.68
				var wound=rotation*Vector3(cos(angle)*cos(latitude),sin(angle)*cos(latitude),sin(latitude))*r
				if style=="Topknot":wound=Vector3(wound.x,wound.z,wound.y)
				path.append(center+wound)
			_tube(buf,path,(0.006 if lock<12 else 0.0037)*scale,_hair_color(cfg,rng),quality,0.18)
	elif style=="Ponytail":
		var tie=anchor+Vector3(0,0.002,-0.003)*scale
		var radius=(0.018+volume*0.017)*scale
		for lock in [30,44,64][quality]:
			var phase=float(lock)*2.39996
			var lock_length=length*(0.78+0.34*(0.5+0.5*sin(phase*1.7)))
			var spread=sqrt(float(lock+1)/[30,44,64][quality])
			var path=PackedVector3Array()
			for j in steps+1:
				var t=float(j)/steps
				var w=radius*spread*(0.45+sin(t*PI)*0.95)*(1-t*0.50)
				var center=tie+Vector3(float(cfg.get("_gather_side",0))*lock_length*0.45*sin(t*PI*0.8)+sin(phase)*0.008*scale*t*t,-lock_length*t*t,-lock_length*(0.30+0.10*sin(phase))*sin(t*PI*0.7))
				path.append(center+Vector3(cos(phase+t*float(cfg.curl)*TAU)*w,sin(phase)*w*0.65,sin(phase)*w))
			_tube(buf,path,0.0027*scale,_hair_color(cfg,rng),quality,0.995)
		var ring=PackedVector3Array()
		for j in 25:
			var angle=float(j)/24*TAU
			ring.append(tie+Vector3(cos(angle)*radius*0.62,sin(angle)*radius*0.62,0))
		_tube(ties,ring,0.0035*scale,Color(0.025,0.018,0.014),quality,0)
	else:
		var groups=2 if style=="Braids" else 9
		for group in groups:
			var x=(float(group)/maxi(1,groups-1)-0.5)*h.bounds.size.x*0.95
			var start=_scalp_near(scalp,h.center+Vector3(x,0.012*scale,-h.bounds.size.z*0.36))
			start+=Vector3(signf(x)*0.009,0,-0.006)*scale
			var locks=3 if style=="Braids" else 1
			for lock in locks:
				var path=PackedVector3Array()
				for j in steps+1:
					var t=float(j)/steps;var phase=t*TAU*(3.5+length*4)+float(lock)*TAU/3
					var weave=(0.005+volume*0.003)*scale*(1-t*0.65)
					var center=start+Vector3(signf(x)*0.018*sin(t*PI),-length*t,-0.028*sin(t*PI))*scale
					if style=="Braids":center+=Vector3(sin(phase)*weave,0,cos(phase*2)*weave*0.48)
					else:center+=Vector3(sin(t*TAU)*0.003,0,cos(t*TAU)*0.003)*scale
					path.append(center)
				_tube(buf,path,(0.0045 if style=="Braids" else 0.007)*scale,_hair_color(cfg,rng),quality,0.72)
	# Fine flyaways break the perfectly solid bundle edge. They follow the same
	# gathered volume and taper; no new style-independent normal-hair curtain.
	var wisps=_buffers();wisps.guides=buf.guides
	if style=="Ponytail":
		for fibre in [28,48,72][quality]:
			var phase=rng.randf()*TAU;var path=PackedVector3Array()
			var fibre_length=length*rng.randf_range(0.80,1.16)
			for j in 17:
				var t=float(j)/16
				var r=(0.020+volume*0.018)*scale*(0.4+sin(t*PI)*0.65)*(1-t*0.65)
				path.append(anchor+Vector3(float(cfg.get("_gather_side",0))*length*0.45*sin(t*PI*0.8)+cos(phase)*r,-fibre_length*t*t+sin(phase)*r*0.3,-0.003*scale-fibre_length*0.40*sin(t*PI*0.7)+sin(phase)*r))
			_tube(wisps,path,0.00019*scale,_hair_color(cfg,rng),quality,0.98)
	_add_mesh(head,"GatheredFlyaways",wisps,cfg)
	_add_mesh(head,"Gathered"+style,buf,cfg)
	_add_mesh(head,"HairTie",ties,cfg)

static func _add_body(root: Node3D, surface: Dictionary, h: Dictionary, cfg: Dictionary, rng: RandomNumberGenerator, quality: int) -> void:
	var buf=_buffers()
	var vertices: PackedVector3Array=surface.vertices
	var normals: PackedVector3Array=surface.normals
	var scale: float=h.scale
	var count=int([1200,3000,5500][quality]*float(cfg.body_density))
	buf.bones=PackedInt32Array()
	buf.weights=PackedFloat32Array()
	var source_bones=cfg.get("surface_bones",PackedInt32Array())
	var source_weights=cfg.get("surface_weights",PackedFloat32Array())
	for i in count:
		var id=rng.randi_range(0,vertices.size()-1)
		var p=vertices[id]
		if p.y>h.chin-0.03*scale or p.y<0.1*scale: continue
		var zone="legs"
		if p.y > h.chin*0.42:
			if absf(p.x) > 0.20*scale: zone="arms"
			elif p.z < 0.0: zone="back"
			elif p.y > h.chin*0.70: zone="chest"
			else: zone="abdomen"
		if rng.randf() > float(cfg.get("body_zones",{}).get(zone,1.0)): continue
		var n=normals[id] if normals.size()==vertices.size() else Vector3.FORWARD
		var path=PackedVector3Array([p+n*0.0005,p+n*0.001+Vector3.DOWN*0.003*scale,p+n*0.0007+Vector3.DOWN*0.006*scale])
		var first: int=buf.v.size()
		_tube(buf,path,0.00014*scale,cfg.color,0)
		for vertex in range(first,buf.v.size()):
			for k in 4:
				buf.bones.append(int(source_bones[id*4+k]) if source_bones.size()>=vertices.size()*4 else 0)
				buf.weights.append(float(source_weights[id*4+k]) if source_weights.size()>=vertices.size()*4 else (1.0 if k==0 else 0.0))
	_add_mesh(root,"BodyHair",buf,cfg)

static func _normalize(config: Dictionary) -> Dictionary:
	if not config.has("hair") and not config.has("_anatomy"): return config
	var c = {}
	var hair: Dictionary = config.get("hair",{})
	c.merge(hair,true)
	var facial: Dictionary = config.get("facial_hair",{})
	for key in facial:
		if key=="style": c.beard=facial[key]
		elif key=="zones": c.beard_zones=facial[key]
		else: c["beard_"+key]=facial[key]
	c.beard_material_overrides=config.get("side_overrides",{}).duplicate(true)
	c.beard_sides={}
	for side in ['left','right']:
		var local=c.duplicate(true);local.erase('beard_sides')
		for key in config.get('side_overrides',{}):
			if not str(key).begins_with('facial_hair.') or not config.side_overrides[key].has(side):continue
			var property=str(key).trim_prefix('facial_hair.');var v=config.side_overrides[key][side]
			if property=='style':local.beard=v
			elif property.begins_with('zones.'):
				if not local.has('beard_zones'):local.beard_zones={}
				var region=property.get_slice('.',1)
				if not local.beard_zones.has(region):local.beard_zones[region]={}
				local.beard_zones[region][property.get_slice('.',2)]=v
			else:local['beard_'+property]=v
		# Defaults are applied by prepare/build after normalization, and must also
		# exist in each independent side snapshot.
		var merged=defaults();merged.merge(local,true);c.beard_sides[side]=merged
	var brows: Dictionary=config.get("eyebrows",{})
	for key in brows: c["brow_"+key]=brows[key]
	var brow_sides={};var lash_sides={}
	for side in ['left','right']:
		brow_sides[side]={};lash_sides[side]=config.get('eyelashes',{}).duplicate(true)
		for key in c:
			if str(key).begins_with('brow_'):brow_sides[side][key]=c[key]
		for key in config.get('side_overrides',{}):
			var pair:Dictionary=config.side_overrides[key]
			if not pair.has(side):continue
			if str(key).begins_with('eyebrows.'):brow_sides[side]['brow_'+str(key).trim_prefix('eyebrows.')]=pair[side]
			elif str(key).begins_with('eyelashes.'):lash_sides[side][str(key).trim_prefix('eyelashes.')]=pair[side]
	c.brow_sides=brow_sides
	c.eyelashes=config.get("eyelashes",{}).duplicate(true);c.eyelashes['sides']=lash_sides
	c.body_density=config.get("body_hair",{}).get("density",0.0)
	c.body_zones=config.get("body_hair",{}).get("zones",{})
	c.body_settings=BodyHair.normalized_settings(config)
	c.beard_sculpt=config.get("beard_sculpt",{})
	c.groom_edit=config.get("groom_edit",{});c.mesh_layers=config.get("hair_mesh_layers",{})
	c.seed=config.get("seed",1234)
	c.quality=["Gameplay","Balanced","Creator"].find(str(hair.get("quality","Balanced")))
	if c.quality<0:c.quality=1
	c.merge(config.get("_anatomy",{}),true)
	for key in ["color","tip_color","beard_color"]:
		if c.has(key) and c[key] is String: c[key]=Color(c[key])
	return c

static func get_controls() -> Array[Dictionary]:
	var controls: Array[Dictionary]=[]
	controls.append({"id":"eyelashes.profile","label":"Eyelashes profile","group":"Face","type":"enum","options":["Natural","Fanned","Cat eye","Doll","Straight","Curled"],"default":"Natural"})
	controls.append({"id":"eyelashes.length_mm","label":"Eyelash length (mm)","group":"Face","type":"float","min":0.,"max":15.,"step":.25,"default":6.})
	controls.append({"id":"eyelashes.angle","label":"Eyelash angle","group":"Face","type":"float","min":-50.,"max":65.,"step":1.,"default":0.,"description":"Initial upward/downward lash direction in degrees; separate from tip curl and sideways sweep."})
	controls.append({"id":"eyelashes.side_sweep","label":"Eyelash side sweep","group":"Face","type":"float","min":0.,"max":2.5,"step":.05,"default":0.,"description":"Sweeps lashes laterally toward the outer corners, mirrored on each eye; independent of length and upward curl."})
	controls.append({"id":"eyelashes.bottom_length","label":"Bottom lash length multiplier","group":"Face","type":"float","min":0.,"max":2.5,"step":.05,"default":.5,"description":"0 removes lower lashes; 1 uses the same base length as upper lashes; above 1 makes lower lashes longer. Existing characters default to the previous half-length ratio."})
	controls.append({"id":"eyelashes.density","label":"Eyelash density","group":"Face","type":"float","min":0.,"max":6.,"step":.05,"default":.7})
	controls.append({"id":"hair.quality","label":"Geometry quality","group":"Hair","type":"enum","default":"Balanced","options":["Gameplay","Balanced","Creator"]})
	controls.append({"id":"hair.style","label":"Style structure","group":"Hair","type":"enum","default":"Photo crop (fixed)","options":STYLES})
	for a in [["length","Length",0.002,0.40,0.001,0.055],["density","Density",0.0,1.5,0.01,0.85],["thickness","Fibre thickness",0.3,2.0,0.01,1.0],["volume","Root lift / volume",0.0,1.0,0.01,0.45],["curl","Curl",0.0,1.0,0.01,0.0],["wave","Wave",0.0,1.0,0.01,0.15],["frizz","Frizz",0.0,1.0,0.01,0.05],["part","Part position",-1.0,1.0,0.01,0.0],["gray","Gray fraction",0.0,1.0,0.01,0.0],["roughness","Roughness",0.25,1.0,0.01,0.65]]:
		controls.append({"id":"hair."+a[0],"label":a[1],"group":"Hair","type":"float","min":a[2],"max":a[3],"step":a[4],"default":a[5]})
	controls.append({"id":"hair.color","label":"Hair color","group":"Hair","type":"color","default":"#39291b"})
	for zone in ZONES:
		for prop in ["length","density"]:
			controls.append({"id":"hair.zones."+zone+"."+prop,"label":zone.capitalize()+" "+prop,"group":"Hair regions","type":"float","min":0.0,"max":2.0 if prop=="length" else 1.0,"step":0.02,"default":1.0})
	controls.append({"id":"facial_hair.style","label":"Facial hair structure","group":"Facial Hair","type":"enum","default":"None","options":BEARDS})
	controls.append({"id":"facial_hair.length","label":"Beard length","group":"Facial Hair","type":"float","min":0.001,"max":0.18,"step":0.001,"default":0.025})
	controls.append({"id":"facial_hair.density","label":"Beard density","group":"Facial Hair","type":"float","min":0.0,"max":1.5,"step":0.01,"default":0.75})
	controls.append({"id":"facial_hair.roughness","label":"Beard roughness","group":"Facial Hair","type":"float","min":.3,"max":1.,"step":.01,"default":.72,"description":"Smooth reflective fibers to dry matte fibers. Updates material only, not strand count."})
	controls.append({"id":"facial_hair.color","label":"Beard color","group":"Facial Hair","type":"color","default":"#39291b"})
	var names={'cheek_line':'Cheek line trim','outline':'Beard outline: rounded to pointed','jaw_band':'Jawline coverage height','chin_width':'Chin coverage width','connection':'Mouth-corner connection','mustache_width':'Mustache coverage width','mustache_band':'Mustache band height','mustache_shape':'Mustache lower edge','tail_length':'Mustache tail extension','tail_curl':'Mustache tail curl','side_height':'Sideburn reach','side_flare':'Sideburn flare','edge_fade':'Coverage edge fade'}
	for key in BeardDesigns.FIELDS:
		var f=BeardDesigns.FIELDS[key];controls.append({'id':'facial_hair.'+key,'label':names[key],'group':'Facial Hair regions','type':'float','min':f[0],'max':f[1],'step':.01,'default':f[2],'hidden':true})
	for zone in BEARD_REGIONS:
		for a in [["length","Length factor",.05,8.,.05,1.],["density","Density",0.,1.,.02,1.],["direction","Comb direction (degrees)",-180.,180.,1.,0.],["curl","Curl",0.,1.,.02,0.],["volume","Root lift",0.,1.,.02,0.],["thickness","Fibre thickness",.3,2.,.02,1.]]:
			controls.append({"id":"facial_hair.zones."+zone+"."+a[0],"label":a[1],"group":"Facial Hair regions","type":"float","min":a[2],"max":a[3],"step":a[4],"default":a[5]})
		controls.append({"id":"facial_hair.zones."+zone+".texture","label":"Clump texture","group":"Facial Hair regions","type":"enum","options":["Fine","Coarse","Wavy"],"default":"Fine"})
		controls.append({"id":"facial_hair.zones."+zone+".color","label":"Region color tint","group":"Facial Hair regions","type":"color","default":"#ffffff"})
	for a in [["inner_length","Eyebrow inner length",0.0,1.0,0.0],["density","Brow density",0.0,1.5,0.8],["thickness","Brow thickness",0.3,2.0,1.0],["arch","Brow arch",0.0,1.0,0.3],["angle","Brow angle (degrees)",-18.0,18.0,0.0],["height_mm","Brow height (mm)",-8.0,12.0,0.0]]:
		controls.append({"id":"eyebrows."+a[0],"label":a[1],"group":"Eyebrows","type":"float","min":a[2],"max":a[3],"step":0.01,"default":a[4]})
	controls.append({"id":"body_hair.density","hidden":true,"label":"Body hair density","group":"Body Hair","type":"float","min":0.0,"max":1.0,"step":0.01,"default":0.0})
	for zone in ["arms","chest","abdomen","back","legs"]:
		controls.append({"id":"body_hair.zones."+zone,"hidden":true,"label":zone.capitalize()+" density","group":"Body Hair","type":"float","min":0.0,"max":1.0,"step":0.01,"default":1.0})
	controls.append({"id":"hair.lod_mode","label":"Groom LOD mode","group":"Hair","type":"enum","default":"Manual","options":["Manual","Automatic distance"]})
	controls.append_array(BodyHair.controls())
	# Retain schemas for validation/save compatibility, but never expose options.
	for control in controls:
		if removed_control(str(control.id)):control.hidden=true
	return controls

static func control_applicable(id: String, config: Dictionary) -> bool:
	if removed_control(id):return false
	if id.begins_with("body_hair.regions."):return true
	var hair: Dictionary=config.get("hair",{})
	var style: String=str(hair.get("style","Photo crop (fixed)"))
	var beard: String=str(load('res://character_lab/scripts/character_config.gd').get_value(config,'facial_hair.style','None'))
	if style=="Long" and id in ["hair.lod_mode","hair.quality"] and beard=="None" and not BodyHair.any_enabled(config.get("body_hair",{})):return false
	if id in ["hair.style","hair.lod_mode","facial_hair.style","body_hair.density"]:return true
	if id=="hair.quality":return hair.get("lod_mode","Manual")=="Manual"
	if id=="hair.gray":return beard!="None" or style not in ["Bald","Photo crop (fixed)","Long"]
	if id in ["hair.color","hair.roughness"]:return true # Also tint/shade authored brows.
	if id.begins_with("hair."):
		if style in ["Bald","Photo crop (fixed)"]:return false
		if style=="Long":return id in ["hair.length","hair.volume","hair.density"]
		if config.get("equipment",{}).get("headwear","none") in ["helmet","beanie"]:return false
		if id=="hair.part":return style in ["Side part","Long","Wavy","Curly"]
		if id=="hair.curl" and style in ["Bun","Topknot","Braids","Locs","Flat-top","Blunt bob + fringe"]:return false
		if style in ["Bun","Topknot"] and (id=="hair.length" or (id.begins_with("hair.zones.") and id.ends_with("length"))):return false
	if id.begins_with("facial_hair."):
		if beard in ["None","Clean shaven"]:return false
		if id.begins_with("facial_hair.zones."):
			var zone=id.split(".")[2]
			var regions={"Goatee":["chin","soul_patch"],"Van Dyke":["chin","soul_patch","mustache"],"Mustache":["mustache"],"Handlebar":["mustache"],"Chinstrap":["chin","jawline","sideburns"],"Mutton chops":["sideburns","cheeks","jawline"],"Soul patch":["soul_patch"]}
			if regions.has(beard):return zone in regions[beard]
	if id.begins_with("body_hair.zones."):return float(config.get("body_hair",{}).get("density",0))>0.0
	return true

static func _undercoat(head: Node3D, scalp: Dictionary, h: Dictionary, cfg: Dictionary) -> void:
	if float(cfg.density)<0.20: return
	var buf=_buffers()
	var inset=h.duplicate();inset.brow+=0.003*h.scale;inset.eye+=0.003*h.scale
	for tri in scalp.list:
		var center: Vector3=(tri.a+tri.b+tri.c)/3.0
		var zone=_zone(center,h)
		
		if float(cfg.zones.get(zone,{}).get("density",1.0))<0.20:continue
		var polygon=_clip_scalp([tri.a,tri.b,tri.c],inset)
		polygon=_clip_style(polygon,h,str(cfg.style))
		for j in range(1,polygon.size()-1):
			var base: int=buf.v.size()
			for p in [polygon[0],polygon[j],polygon[j+1]]:
				var radial=(p-h.center).normalized()
				buf.v.append(p+radial*0.0012*h.scale)
				buf.n.append(radial)
				if str(cfg.style) in ["Braids","Locs","Ponytail","Bun","Topknot","Twin pigtails"]:
					buf.uv.append(Vector2(atan2(p.x-h.center.x,p.y-h.center.y-0.035*h.scale)*1.8,(p.z-h.center.z)/h.bounds.size.z))
				else:buf.uv.append(Vector2(atan2(p.x-h.center.x,p.z-h.center.z)*1.8,(p.y-h.chin)/h.bounds.size.y))
				buf.c.append(cfg.color*0.75)
			buf.i.append_array(PackedInt32Array([base,base+1,base+2]))
	_add_mesh(head,"ScalpUndercoat",buf,cfg)

static func authored_proxy(name_:String)->Dictionary:
	if not authored_proxy_cache.has(name_):
		var path="res://character_lab/assets/grooming/"+name_+"_proxy.json"
		if not FileAccess.file_exists(path):return {}
		authored_proxy_cache[name_]=JSON.parse_string(FileAccess.get_file_as_string(path))
	return authored_proxy_cache[name_]

static func _authored_geometry(name_: String, source: PackedVector3Array, cfg: Dictionary) -> Dictionary:
	if source.is_empty():return {}
	var d:Dictionary=cfg.get('_authored_proxy',{})
	if d.is_empty():d=authored_proxy(name_)
	if d.is_empty():return {}
	var scales=Vector3.ONE
	for axis in d.scales:
		var idx=int(axis[0]);scales[idx]=absf(source[int(axis[1])][idx]-source[int(axis[2])][idx])/float(axis[3])
	var v=PackedVector3Array();var roots=PackedVector3Array();var uv=PackedVector2Array();var ids=PackedInt32Array(d.indices)
	for i in d.refs.size():
		var r=d.refs[i];var w=d.weights[i];var o=d.offsets[i]
		var root_point=source[int(r[0])]*float(w[0])+source[int(r[1])]*float(w[1])+source[int(r[2])]*float(w[2]);roots.append(root_point);v.append(root_point+Vector3(o[0],o[1],o[2])*scales)
		uv.append(Vector2(d.uv[i][0],d.uv[i][1]))
	if name_=="long":
		var top=-INF;var bottom=INF
		for p in v:top=maxf(top,p.y);bottom=minf(bottom,p.y)
		var anchor=top-.16*scales.y
		var ratio=(.08+float(cfg.length))*scales.y/maxf(anchor-bottom,.01)
		for i in v.size():
			var below=maxf(0.,anchor-v[i].y)
			v[i].y=anchor+(v[i].y-anchor)*(ratio if below>0 else 1.)
			if below>0:
				var wave_scale=lerpf(1.,clampf(ratio,.2,1.5),smoothstep(0.,.12*scales.y,below))
				var line_x=clampf(v[i].x,-.09*scales.x,.09*scales.x)
				var line_z=clampf(v[i].z,-.075*scales.z,.09*scales.z)
				v[i].x=line_x+(v[i].x-line_x)*wave_scale
				v[i].z=line_z+(v[i].z-line_z)*wave_scale
			var volume_support=smoothstep(0.,.08*scales.y,below)
			v[i].x*=1.+(float(cfg.volume)-.45)*.20*volume_support
			v[i].z-=(float(cfg.volume)-.45)*.025*scales.z*volume_support
	if name_=="brows":
		var averages={'left':0.,'right':0.};var counts={'left':0,'right':0};var inner={'left':INF,'right':INF};var colors=PackedColorArray()
		for point in v:
			var side='left' if point.x>=0. else 'right';averages[side]+=point.y;counts[side]+=1;inner[side]=minf(float(inner[side]),absf(point.x))
		for side in averages:averages[side]/=maxi(1,int(counts[side]))
		for i in v.size():
			var side='left' if v[i].x>=0. else 'right';var settings:Dictionary=cfg.get('brow_sides',{}).get(side,cfg);var average:float=averages[side]
			v[i].y=average+(v[i].y-average)*float(settings.get('brow_thickness',1.))+sin(clampf((absf(v[i].x)-0.01)/0.06,0.,1.)*PI)*(float(settings.get('brow_arch',.3))-.3)*.008+(absf(v[i].x)-.035*scales.x)*tan(deg_to_rad(float(settings.get('brow_angle',0.))))+float(settings.get('brow_height_mm',0.))*.001*scales.y
			var extension=clampf(float(settings.get('brow_inner_length',0.)),0.,1.);var start:float=inner[side]
			if extension>0.:
				var support=1.-smoothstep(start,start+.028*scales.x,absf(v[i].x))
				v[i].x-=(-1. if side=='right' else 1.)*(start+.003*scales.x)*extension*support
			colors.append(Color(1.,1.,1.,clampf(float(settings.get('brow_density',.8))/1.5,0.,1.)))
		cfg['_brow_vertex_colors']=colors

	var norms=PackedVector3Array();norms.resize(v.size())
	# OBJ is counterclockwise; convert winding for Godot arrays.
	for i in range(0,ids.size(),3):
		var n=(v[ids[i+1]]-v[ids[i]]).cross(v[ids[i+2]]-v[ids[i]])
		for j in 3:norms[ids[i+j]]+=n
		var tmp=ids[i+1];ids[i+1]=ids[i+2];ids[i+2]=tmp
	for i in v.size():
		norms[i]=norms[i].normalized()
		v[i]+=norms[i]*0.0006
	var arrays=[];arrays.resize(Mesh.ARRAY_MAX);arrays[Mesh.ARRAY_VERTEX]=v;arrays[Mesh.ARRAY_NORMAL]=norms;arrays[Mesh.ARRAY_TEX_UV]=uv;arrays[Mesh.ARRAY_INDEX]=ids
	if name_=="brows":arrays[Mesh.ARRAY_COLOR]=cfg.get("_brow_vertex_colors",PackedColorArray())
	return {"arrays":arrays,"roots":roots}

static func authored_tint(color:Color)->Color:
	# Compensate the brown reference independently per channel. A gain cap of
	# three clipped green/blue first, so pale/gray selections remained brown.
	return Color(clampf(color.r/.2235,0.,16.),clampf(color.g/.1608,0.,16.),clampf(color.b/.1059,0.,16.))

static func _authored_material(name_:String,cfg:Dictionary)->StandardMaterial3D:
	var mat=StandardMaterial3D.new();mat.albedo_texture=load("res://character_lab/assets/grooming/"+name_+"_texture.png");mat.albedo_color=authored_tint(cfg.color)
	mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR;mat.alpha_scissor_threshold=clampf(0.6-float(cfg.brow_density)*0.35,0.1,0.8) if name_=="brows" else 0.3;mat.cull_mode=BaseMaterial3D.CULL_DISABLED;mat.roughness=float(cfg.roughness);mat.metallic_specular=0.12
	# Existing 4x MSAA resolves subpixel alpha edges without transparent-card sorting.
	mat.alpha_antialiasing_mode=BaseMaterial3D.ALPHA_ANTIALIASING_ALPHA_TO_COVERAGE
	mat.alpha_antialiasing_edge=minf(.15,mat.alpha_scissor_threshold*.65)
	if name_=="brows":
		mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA;mat.albedo_color.a=1.;mat.vertex_color_use_as_albedo=true
		mat.alpha_antialiasing_mode=BaseMaterial3D.ALPHA_ANTIALIASING_OFF
	if name_=="long":
		mat.alpha_scissor_threshold=clampf(.72-float(cfg.density)*.5,.05,.7)
		mat.albedo_texture=load('res://character_lab/assets/grooming/long_surface_color.png')
		mat.roughness_texture=load('res://character_lab/assets/grooming/long_surface_roughness.png');mat.roughness_texture_channel=BaseMaterial3D.TEXTURE_CHANNEL_RED
		mat.roughness=clampf(float(cfg.roughness),.25,1.);mat.metallic_specular=.35
	return mat

static func _authored(head: Node3D, name_: String, source: PackedVector3Array, cfg: Dictionary) -> bool:
	var geometry=_authored_geometry(name_,cfg.get("brow_source_positions",source) if name_=="brows" else source,cfg)
	if geometry.is_empty():return false
	if name_=="brows":geometry=load("res://character_lab/scripts/grooming/brow_surface.gd").subdivide(geometry)
	var root_indices=PackedInt32Array();var root_weights=PackedFloat32Array();var stable_refs=[];var stable_weights=[]
	if name_=='brows' and cfg.has('surface_vertices'):
		var surface=[];surface.resize(Mesh.ARRAY_MAX);surface[Mesh.ARRAY_VERTEX]=cfg.surface_vertices;surface[Mesh.ARRAY_NORMAL]=cfg.surface_normals;surface[Mesh.ARRAY_INDEX]=cfg.surface_indices
		var query=load('res://character_lab/scripts/surface_query.gd').for_arrays(surface,hash(cfg.surface_vertices));var points:PackedVector3Array=geometry.arrays[Mesh.ARRAY_VERTEX]
		for i in points.size():
			var hit=load('res://character_lab/scripts/grooming/brow_surface.gd').project_root(query,points[i],.06)
			if hit.is_empty():root_indices.append_array(PackedInt32Array([0,0,0]));root_weights.append_array(PackedFloat32Array([0.,0.,0.]));stable_refs.append(PackedInt32Array());stable_weights.append(PackedFloat32Array());continue
			points[i]=hit.position+hit.normal*.0012;geometry.roots[i]=hit.position
			var stable=load("res://character_lab/scripts/grooming/brow_surface.gd").project_root(query,hit.position+Vector3(0,.014,0),.06)
			var fixed=load("res://character_lab/scripts/markings/paint_layers.gd").anchor(surface,stable if not stable.is_empty() else hit);stable_refs.append(PackedInt32Array(fixed.refs));stable_weights.append(PackedFloat32Array(fixed.weights))
			var anchor=load('res://character_lab/scripts/markings/paint_layers.gd').anchor(surface,hit);root_indices.append_array(PackedInt32Array(anchor.refs));root_weights.append_array(PackedFloat32Array(anchor.weights))
		geometry.arrays[Mesh.ARRAY_VERTEX]=points;geometry.arrays[Mesh.ARRAY_NORMAL]=load('res://character_lab/scripts/grooming/hair_mesh_layers.gd').normals(points,geometry.arrays[Mesh.ARRAY_INDEX])
	var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,geometry.arrays);mesh.surface_set_material(0,_authored_material(name_,cfg))
	var instance=MeshInstance3D.new();instance.name="Authored"+name_.capitalize();instance.mesh=mesh;instance.set_meta("skin_anchor_positions",geometry.roots)
	if not root_indices.is_empty():instance.set_meta('root_vertex_indices',root_indices);instance.set_meta('root_vertex_weights',root_weights);instance.set_meta('follow_all_expressions',true)
	else:load("res://character_lab/scripts/grooming/hair_mesh_layers.gd").apply_skin_anchors(instance,name_,"base")
	if name_=="brows":
		instance.set_meta("brow_stable_refs",stable_refs);instance.set_meta("brow_stable_weights",stable_weights)
		if cfg.has("brow_display_arrays"):instance.set_meta("brow_fitted_support",load("res://character_lab/scripts/grooming/brow_surface.gd").fit(cfg.brow_display_arrays,geometry.roots))
	head.add_child(instance)
	return true

static func bind_to_skeleton(groom: Node3D, body: MeshInstance3D, skeleton: Skeleton3D) -> void:
	if skeleton==null or body.skin==null:return
	_bind_recursive(groom,body,skeleton,"head")

static func _bind_recursive(node: Node, body: MeshInstance3D, skeleton: Skeleton3D, bone_name: String) -> void:
	if node.has_meta("attachment_bone"):bone_name=str(node.get_meta("attachment_bone"))
	if node is MeshInstance3D and node.mesh!=null:
		var binding=0
		for i in body.skin.get_bind_count():
			if str(body.skin.get_bind_name(i))==bone_name:binding=i;break
		var old: ArrayMesh=node.mesh
		var arrays=node.get_meta("hair_layer_arrays").duplicate() if node.has_meta("hair_layer_arrays") else old.surface_get_arrays(0)
		var count: int=arrays[Mesh.ARRAY_VERTEX].size()
		if node.name!="BodyHair" and not node.has_meta("body_hair_region"):
			var bones=PackedInt32Array();var weights=PackedFloat32Array()
			for i in count:
				bones.append_array(PackedInt32Array([binding,0,0,0]));weights.append_array(PackedFloat32Array([1,0,0,0]))
			arrays[Mesh.ARRAY_BONES]=bones;arrays[Mesh.ARRAY_WEIGHTS]=weights
		var mesh=ArrayMesh.new()
		var shapes: Array=[]
		if node.name=="AuthoredBrows" and not node.has_meta("root_vertex_indices"):
			shapes=_brow_expression_shapes(arrays,body.mesh)
			mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
			for i in body.mesh.get_blend_shape_count():mesh.add_blend_shape(body.mesh.get_blend_shape_name(i))
		elif node.has_meta("root_vertex_indices"):
			node.set_meta("expression_source_pending",body.mesh.get_blend_shape_count()==0)
			mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
			var data=_root_expression_shapes(arrays,body.mesh,node.get_meta("root_vertex_indices"),node.get_meta("root_vertex_weights"),node.get_meta("follow_all_expressions",false))
			shapes=data.shapes
			for name_ in data.names:mesh.add_blend_shape(name_)
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,shapes,node.get_meta('groom_lods',{}),Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,old.surface_get_material(0));node.mesh=mesh
		node.set_meta("groom_base_arrays",arrays)
		if str(node.name).begins_with("FacialHair_"):node.set_meta("beard_sculpt_arrays",arrays)
		if node.has_meta("hair_mesh_layer"):node.set_meta("hair_layer_arrays",arrays)
		if node.has_meta("skin_anchor_positions"):
			node.set_meta("skin_attachment_base_arrays",arrays);node.set_meta("skin_attachment_base_shapes",shapes)
		node.skin=body.skin
		node.skeleton=node.get_path_to(skeleton)
		if node.has_meta("body_hair_region"):node.get_parent().set_meta("body_hair_skeleton_path",node.skeleton)
	for child in node.get_children():_bind_recursive(child,body,skeleton,bone_name)

static func _long_path(p: Vector3, n: Vector3, h: Dictionary, cfg: Dictionary, length: float, rng: RandomNumberGenerator) -> PackedVector3Array:
	var path=PackedVector3Array()
	var b: AABB=h.bounds
	var scale: float=h.scale
	var direction=signf(p.x-h.center.x-float(cfg.part)*b.size.x*0.25)
	if direction==0:direction=1
	var target=Vector3(h.center.x+direction*b.size.x*0.51+rng.randf_range(-0.003,0.003)*scale,h.eye+0.010*scale,clampf(p.z,b.position.z-0.006*scale,h.center.z+0.012*scale))
	if p.z<h.center.z:
		target.x=p.x*1.08
		target.z=b.position.z-0.010*scale
	# Sweep away from the face before gravity takes the hair down.
	var control=p+n*0.026*scale*(0.5+float(cfg.volume))+Vector3(direction*0.035*scale,0,-0.020*scale)
	length=clampf(length,0.12*scale,0.38*scale)*rng.randf_range(0.85,1.12)
	var phase=rng.randf()*TAU
	for j in 17:
		var t=float(j)/16.0
		var q: Vector3
		if t<0.50:
			var u=t*2.0
			q=p*(1-u)*(1-u)+control*2*u*(1-u)+target*u*u
			q+=n*0.001*scale
		else:
			var u=(t-0.5)*2.0
			q=target+Vector3(direction*0.008*scale*sin(u*PI),-length*u,-0.015*scale*u)
			var wave=maxf(float(cfg.wave),0.8 if str(cfg.style) in ["Wavy","Curly"] else 0.0)+float(cfg.curl)*0.5
			q.x+=sin(u*TAU*(3.5 if str(cfg.style)=="Curly" else 1.5)+phase)*0.009*scale*wave*u
			q.z+=cos(u*TAU*(3.5 if str(cfg.style)=="Curly" else 1.5)+phase)*0.006*scale*wave*u
			q.x+=sin(u*TAU*6.0+phase)*float(cfg.frizz)*0.008*scale*u
		path.append(q)
	return path

static func _coil_path(p: Vector3, n: Vector3, h: Dictionary, cfg: Dictionary, length: float, rng: RandomNumberGenerator) -> PackedVector3Array:
	var path=PackedVector3Array()
	var scale: float=h.scale
	length=clampf(length,0.025*scale,0.10*scale if str(cfg.style)=="Afro" else 0.055*scale)
	var tangent=n.cross(Vector3.UP).normalized()
	if tangent.length_squared()<0.1:tangent=Vector3.RIGHT
	var bitangent=n.cross(tangent).normalized()
	var radius=rng.randf_range(0.0025,0.0045)*scale
	var phase=rng.randf()*TAU
	var turns=2.0+rng.randf()*0.75+float(cfg.curl)*1.5
	var segments=24 if int(cfg.quality)>0 else 16
	for j in segments+1:
		var t=float(j)/segments
		var a=phase+t*TAU*turns
		var spiral=(tangent*cos(a)+bitangent*sin(a))*radius*minf(t*8.0,1.0)
		path.append(p+n*(0.001+length*t*(0.40+float(cfg.volume)*0.5))+spiral+Vector3.DOWN*length*t*t*0.10+tangent*sin(t*TAU+phase)*float(cfg.wave)*0.003*scale+bitangent*rng.randf_range(-1,1)*float(cfg.frizz)*0.002*scale*t)
	return path

static func geometry_metrics(node: Node) -> Dictionary:
	var result={"vertices":0,"triangles":0,"meshes":0}
	if node is MeshInstance3D and node.mesh!=null:
		result.meshes+=1
		for s in node.mesh.get_surface_count():
			var a=node.mesh.surface_get_arrays(s)
			result.vertices+=a[Mesh.ARRAY_VERTEX].size()
			result.triangles+=a[Mesh.ARRAY_INDEX].size()/3
	for child in node.get_children():
		var m=geometry_metrics(child)
		for key in result:result[key]+=m[key]
	return result

static func _brow_expression_shapes(arrays: Array, body_mesh: ArrayMesh) -> Array:
	var bv: PackedVector3Array=body_mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	var brow: PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
	var anchor_key=str(bv.size())+':'+str(brow.size())+':'+str(hash(brow))
	var nearest:PackedInt32Array
	if _brow_anchor_cache.has(anchor_key):nearest=_brow_anchor_cache[anchor_key]
	else:
		nearest=PackedInt32Array()
		for v in brow:
			var best=0;var distance=INF
			for j in bv.size():
				if absf(bv[j].y-v.y)>.08 or absf(bv[j].x-v.x)>.08:continue
				var d=v.distance_squared_to(bv[j])
				if d<distance:distance=d;best=j
			nearest.append(best)
		if _brow_anchor_cache.size()>=8:_brow_anchor_cache.erase(_brow_anchor_cache.keys()[0])
		_brow_anchor_cache[anchor_key]=nearest
	var shapes: Array=[]
	for shape in body_mesh.surface_get_blend_shape_arrays(0):
		var sv: PackedVector3Array=shape[Mesh.ARRAY_VERTEX]
		var output=[];output.resize(Mesh.ARRAY_MAX)
		var positions=PackedVector3Array()
		for j in brow.size():positions.append(brow[j]+sv[nearest[j]]-(bv[nearest[j]] if body_mesh.blend_shape_mode==Mesh.BLEND_SHAPE_MODE_NORMALIZED else Vector3.ZERO))
		output[Mesh.ARRAY_VERTEX]=positions;output[Mesh.ARRAY_NORMAL]=arrays[Mesh.ARRAY_NORMAL]
		shapes.append(output)
	return shapes

static func set_expression(groom: Node, expression: String, amount: float) -> void:
	if groom is MeshInstance3D:
		var i=groom.find_blend_shape_by_name(expression)
		if i>=0:groom.set_blend_shape_value(i,clampf(amount,0,1))
	for child in groom.get_children():set_expression(child,expression,amount)

static func set_expressions(groom:Node,values:Dictionary,allowed:Array=[])->void:
	load('res://character_lab/scripts/appearance/expression_values.gd').apply_tree(groom,values,allowed)

static func _style_distance(p: Vector3,h:Dictionary,style:String)->float:
	if style=="Mohawk":return h.bounds.size.x*0.15-absf(p.x-h.center.x)
	if style=="Receding":
		var frontal=smoothstep(h.center.z-0.015,h.center.z+0.045,p.z)
		return p.y-lerpf(h.eye-h.bounds.size.y*0.09,h.brow+h.bounds.size.y*0.33,frontal)
	return 1.0

static func _clip_style(points:Array,h:Dictionary,style:String)->Array:
	if not style in ["Mohawk","Receding"]:return points
	var result:Array=[]
	for i in points.size():
		var a:Vector3=points[i];var b:Vector3=points[(i+1)%points.size()]
		var da=_style_distance(a,h,style);var db=_style_distance(b,h,style)
		if da>=0:result.append(a)
		if (da>=0)!=(db>=0):result.append(a.lerp(b,da/(da-db)))
	return result

static func _root_expression_shapes(arrays:Array,body_mesh:ArrayMesh,anchors:PackedInt32Array,weights:PackedFloat32Array,follow_all:bool=false)->Dictionary:
	var body_arrays=body_mesh.surface_get_arrays(0)
	var base:PackedVector3Array=body_arrays[Mesh.ARRAY_VERTEX];var base_normals:PackedVector3Array=body_arrays[Mesh.ARRAY_NORMAL]
	var verts:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
	var targets=body_mesh.surface_get_blend_shape_arrays(0);var absolute=body_mesh.blend_shape_mode==Mesh.BLEND_SHAPE_MODE_NORMALIZED
	var roots=PackedVector3Array();var root_normals=PackedVector3Array();var valid=PackedByteArray();var used_indices={};var groups={};var group_for=PackedInt32Array();var group_vertices=[]
	for j in verts.size():
		var anchor_key=str(Vector3i(anchors[j*3],anchors[j*3+1],anchors[j*3+2]))+':'+weights.slice(j*3,j*3+3).to_byte_array().hex_encode()
		if not groups.has(anchor_key):groups[anchor_key]=group_vertices.size();group_vertices.append(j)
		group_for.append(groups[anchor_key])
		var root=Vector3.ZERO;var normal=Vector3.ZERO;var total=0.
		for k in 3:
			var index=anchors[j*3+k];var weight=weights[j*3+k]
			root+=base[index]*weight;normal+=base_normals[index]*weight;total+=weight
			if weight>0.:used_indices[index]=true
		roots.append(root);root_normals.append(normal.normalized());valid.append(1 if total>.99 and normal.length_squared()>.1 else 0)
	var result={"shapes":[],"names":[]}
	for i in body_mesh.get_blend_shape_count():
		var name_=str(body_mesh.get_blend_shape_name(i));var shape=[];shape.resize(Mesh.ARRAY_MAX)
		var source:PackedVector3Array=targets[i][Mesh.ARRAY_VERTEX];var source_normals:PackedVector3Array=targets[i][Mesh.ARRAY_NORMAL]
		if not follow_all:
			var active=false
			for index in used_indices:
				var position_delta=source[index]-(base[index] if absolute else Vector3.ZERO)
				var normal_delta=source_normals[index]-(base_normals[index] if absolute else Vector3.ZERO)
				if position_delta.length_squared()>1.e-14 or normal_delta.length_squared()>1.e-10:active=true;break
			if not active:continue
		var positions=verts.duplicate();var target_normals=normals.duplicate();var influenced=false
		var rotated_roots=PackedVector3Array();var rotations=[]
		for j in group_vertices:
			var root=roots[j];var rotation=Basis.IDENTITY
			if valid[j]!=0:
				root=Vector3.ZERO;var normal=Vector3.ZERO
				for k in 3:
					var index=anchors[j*3+k];var weight=weights[j*3+k]
					root+=(source[index] if absolute else base[index]+source[index])*weight
					normal+=(source_normals[index] if absolute else base_normals[index]+source_normals[index])*weight
				normal=normal.normalized()
				if normal.length_squared()>.5 and root_normals[j].dot(normal)>-.7:rotation=Basis(Quaternion(root_normals[j],normal))
			rotated_roots.append(root);rotations.append(rotation)
		for j in verts.size():
			if valid[j]==0:continue
			var group=group_for[j];var rotation:Basis=rotations[group]
			positions[j]=rotated_roots[group]+rotation*(verts[j]-roots[j]);target_normals[j]=(rotation*normals[j]).normalized()
			if positions[j].distance_squared_to(verts[j])>1.e-14 or target_normals[j].distance_squared_to(normals[j])>1.e-10:influenced=true

		# Keep every genuinely affecting action, not a fixed eight-action mouth list.
		# Unaffected targets need no allocated attachment blendshape.
		if not influenced and not follow_all:continue
		shape[Mesh.ARRAY_VERTEX]=positions;shape[Mesh.ARRAY_NORMAL]=target_normals
		result.shapes.append(shape);result.names.append(name_)
	return result

static func _ribbon(buf:Dictionary,path:PackedVector3Array,width:float,color:Color,outward:Vector3)->void:
	path=Guides.edit_path(path,buf.get("guides",[]))
	for ribbon in (1 if buf.get("single_ribbon",false) else 2):
		var start:int=buf.v.size()
		for j in path.size():
			var tangent=(path[mini(j+1,path.size()-1)]-path[maxi(j-1,0)]).normalized()
			var side=tangent.cross(outward).normalized()
			if side.length_squared()<0.1:side=tangent.cross(Vector3.RIGHT).normalized()
			if side.length_squared()<0.1:side=Vector3.FORWARD
			if ribbon==1:side=tangent.cross(side).normalized()
			var normal=side.cross(tangent).normalized()
			var t=float(j)/(path.size()-1)
			var half=width*0.5*pow(maxf(0.0,1.0-t),0.55)
			for k in 2:
				buf.v.append(path[j]+side*half*(-1 if k==0 else 1))
				buf.n.append(normal);buf.uv.append(Vector2((float(buf.get("atlas_column",0))+k)/8.,t) if buf.get("clump_atlas",false) else Vector2(k,t));buf.c.append(color)
		for j in path.size()-1:
			var a=start+j*2
			buf.i.append_array(PackedInt32Array([a,a+1,a+2,a+1,a+3,a+2]))

static func _add_root_coverage(head:Node3D,scalp:Dictionary,h:Dictionary,cfg:Dictionary,rng:RandomNumberGenerator,quality:int)->void:
	if str(cfg.style) in ["Braids","Locs","Ponytail","Bun","Topknot","Twin pigtails"]:return
	var buf=_buffers()
	var count=int([500,1000,1600][quality]*float(cfg.density))
	for i in count:
		var s=_sample(scalp,rng)
		if s.is_empty():break
		var p:Vector3=s.p;var n:Vector3=s.n
		var zone=_zone(p,h)
		if not _style_region(str(cfg.style),p,h,zone,rng):continue
		if rng.randf()>float(cfg.zones.get(zone,{}).get("density",1.0)):continue
		var direction=Vector3(0,0,-1)
		if str(cfg.style) in ["Long","Wavy","Curly"]:direction=Vector3(signf(p.x-h.center.x),0,-0.15)
		direction=(direction-n*direction.dot(n)).normalized()
		if direction.length_squared()<0.1:direction=Vector3.RIGHT
		var scale:float=h.scale
		var path=PackedVector3Array([p+n*0.0025*scale,p+n*0.004*scale+direction*0.007*scale,p+n*0.004*scale+direction*0.014*scale])
		_ribbon(buf,path,0.005*scale,_hair_color(cfg,rng),n)
	if str(cfg.style) in ["Long","Wavy","Curly","Coily","Afro"]:
		var accepted=0
		var needed=int([250,550,900][quality]*float(cfg.density))
		for attempt in needed*40:
			if accepted>=needed:break
			var s=_sample(scalp,rng)
			if s.is_empty():break
			var p:Vector3=s.p;var n:Vector3=s.n
			if absf(p.x-h.center.x)>h.bounds.size.x*0.24 or p.y<h.eye+0.035*h.scale:continue
			var across=Vector3(-signf(p.x-h.center.x),0,-0.15)
			across=(across-n*across.dot(n)).normalized()
			var path=PackedVector3Array([p+n*0.0025*h.scale,p+n*0.005*h.scale+across*0.012*h.scale,p+n*0.005*h.scale+across*0.025*h.scale])
			_ribbon(buf,path,0.008*h.scale,_hair_color(cfg,rng),n)
			accepted+=1
	_add_mesh(head,"RootCoverageCards",buf,cfg)

static func _bob_path(p:Vector3,n:Vector3,h:Dictionary,cfg:Dictionary)->PackedVector3Array:
	var path=PackedVector3Array()
	var delta=p-h.center
	var angle=atan2(delta.x,delta.z)
	var fringe=absf(angle)<1.0
	if not fringe and absf(angle)<1.15:angle=signf(angle)*1.15
	var end_y=h.chin+(0.050-float(cfg.length)*0.18)*h.scale
	if fringe:end_y=h.brow+0.005*h.scale
	var radius_x=h.bounds.size.x*(0.52+float(cfg.volume)*0.12)
	var radius_z=h.bounds.size.z*(0.52+float(cfg.volume)*0.07)
	for j in 10:
		var t=float(j)/9
		var target=Vector3(h.center.x+sin(angle)*radius_x,end_y,h.center.z+cos(angle)*radius_z)
		if fringe:target.x=p.x;target.z=h.bounds.end.z+0.008*h.scale
		var v=p.lerp(target,t)
		v+=n*(0.002+sin(t*PI)*0.012)*h.scale
		path.append(v)
	return path

# Tint existing material resources, including detached cached LODs. No mesh writes.
static func update_materials(groom:Node3D,config:Dictionary)->void:
	var hair:Dictionary=config.get('hair',{});var beard:Dictionary=config.get('facial_hair',{})
	var color=Color(str(hair.get('color','#39291b')));var beard_color=Color(str(beard.get('color','#39291b')))
	var base:Color=groom.get_meta('material_base_color',color);var beard_base:Color=groom.get_meta('material_base_beard',beard_color)
	for n in groom.find_children('*','MeshInstance3D',true,false):
		if n.name in ['HairTie','EyelidTearFilm']:continue
		var is_beard='FacialHair' in str(n.name)
		var previous=beard_base if is_beard else base;var next=beard_color if is_beard else color
		if str(n.name).begins_with('FacialHair_'):previous=n.get_meta('beard_vertex_base',beard_base);next*=Color(str(beard.get('zones',{}).get(str(n.name).trim_prefix('FacialHair_').trim_suffix('_Undercoat'),{}).get('color','#ffffff')))
		for i in n.mesh.get_surface_count():
			var mat=n.mesh.surface_get_material(i)
			if mat is ShaderMaterial and mat.has_meta('beard_surface'):load('res://character_lab/scripts/grooming/beard_surface.gd').update(mat,config);continue
			if not mat is StandardMaterial3D:continue
			if not mat.has_meta('untinted_albedo'):mat.set_meta('untinted_albedo',mat.albedo_color)
			var original:Color=mat.get_meta('untinted_albedo')
			mat.albedo_color=Color(original.r*next.r/maxf(previous.r,.0001),original.g*next.g/maxf(previous.g,.0001),original.b*next.b/maxf(previous.b,.0001),original.a)
			mat.roughness=clampf(float(beard.get('roughness',.72)),.3,1.) if is_beard else float(hair.get('roughness',.65))
			if n.name=='AuthoredBrows':mat.albedo_color.a=1.;mat.vertex_color_use_as_albedo=true
			if n.name=='AuthoredLong':mat.roughness=clampf(mat.roughness,.25,1.);mat.metallic_specular=.35

static func _beard_edge(p:Vector3,h:Dictionary,allowed:Array,cfg:Dictionary)->float:
	if not _beard_region(p,h,cfg) in allowed:return 0.
	var edge=1.;var step=.0045*float(h.scale)
	for offset in [Vector3(step,0,0),Vector3(-step,0,0),Vector3(0,step,0),Vector3(0,-step,0),Vector3(step,step,0),Vector3(-step,step,0)]:
		if not _beard_region(p+offset,h,cfg) in allowed:edge-=.155
	return clampf(edge,0.,1.)
static func _add_beard_undercoat(head:Node3D,face:Dictionary,h:Dictionary,cfg:Dictionary,allowed:Array)->void:
	var buffers={}
	for region in BEARD_REGIONS:
		var b=_buffers();b.anchors=PackedInt32Array();b.anchor_weights=PackedFloat32Array();buffers[region]=b
	for tri in face.list:
		var center:Vector3=(tri.a+tri.b+tri.c)/3.;var active:Dictionary=cfg.get("beard_sides",{}).get("left" if center.x>h.center.x else "right",cfg);var region=_beard_region(center,h,active)
		if not region in BeardDesigns.allowed(active):continue
		if cfg.get('only_beard_region','')!='' and cfg.only_beard_region!=region:continue
		var settings:Dictionary=active.get('beard_zones',{}).get(region,{})
		var density=clampf(float(active.beard_density)*float(settings.get('density',1.)),0.,1.5)
		if density<.001:continue
		var b:Dictionary=buffers[region];var start:int=b.v.size();var points=[tri.a,tri.b,tri.c]
		for j in 3:
			var p:Vector3=points[j];var color:Color=cfg.beard_color;color.a=_beard_edge(p,h,BeardDesigns.allowed(active),active)*BeardDesigns.coverage(p,h,active,region)*minf(1.,density)*.85
			var normals:PackedVector3Array=cfg.get('surface_normals',PackedVector3Array());var normal:Vector3=normals[int(tri.refs[j])] if int(tri.refs[j])<normals.size() else tri.n
			b.v.append(p+normal*.00055*float(h.scale));b.n.append(normal)
			var flow=Vector2(p.x-h.center.x,-p.y+h.chin)*75./float(h.scale)
			if region=='mustache':flow=flow.rotated(signf(p.x-h.center.x)*-.55)
			b.uv.append(flow);b.c.append(color)
			for k in 3:b.anchors.append(int(tri.refs[k]));b.anchor_weights.append(1. if k==j else 0.)
		b.i.append_array(PackedInt32Array([start,start+1,start+2]))
	for region in BEARD_REGIONS:_add_mesh(head,'FacialHair_'+region+'_Undercoat',buffers[region],cfg)
