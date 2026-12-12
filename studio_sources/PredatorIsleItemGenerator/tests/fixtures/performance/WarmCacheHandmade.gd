extends RefCounted
## Hybrid exterior-only game assets: authored mesh foundations with bounded cosmetic
## profile deformation. No mechanical simulation or construction specification.
const Premade = preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/WarmCachePremadeLoader.gd")
const Materials = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const G = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const SOURCES = {
	"pipe_pistol":"PipePistol", "scrap_revolver":"ScrapRevolver",
	"single_shot_survival_rifle":"SingleShotSurvivalRifle", "scrap_shotgun":"ScrapShotgun",
	"musket":"Musket", "blunderbuss":"Blunderbuss"
}

static func supports(id: String) -> bool:
	return SOURCES.has(id)

static func generate(bp: Dictionary, cfg: Dictionary) -> Node3D:
	var id: String = str(bp.get("id", ""))
	if not supports(id): return null
	var source_bp: Dictionary = bp.duplicate(true)
	source_bp.asset_path = "res://studio_sources/PredatorIsleItemGenerator/assets/manufactured/" + str(SOURCES[id]) + ".glb"
	var root: Node3D = Premade.generate(source_bp, cfg)
	if root == null: return null
	var options: Dictionary = cfg.get("parameters", {})
	var settings: Dictionary = {
		"short":id in ["pipe_pistol","scrap_revolver"],
		"length":clampf(float(options.get("exterior_length",1.0)),.85,1.15),
		"grip":clampf(float(options.get("grip_size",1.0)),.9,1.15),
		"drop":clampf(float(options.get("stock_drop",0.0)),-.015,.015),
		"width":clampf(float(options.get("housing_width",1.0)),.95,1.08),
		"seed":int(cfg.get("seed",42))
	}
	var furniture_triangles: Array = []
	var ids: Array = []
	_transform(root, Transform3D.IDENTITY, settings, cfg, furniture_triangles, ids)
	var selections: Dictionary = cfg.get("attachments",{})
	if bool(selections.get("grip_wrap",false)) and not furniture_triangles.is_empty():
		_add_wrap(root, furniture_triangles, settings, cfg)
		ids.append("grip_wrap")
	if bool(selections.get("carrying_sling",false)):
		_add_sling(root, furniture_triangles, settings, cfg)
		ids.append("carrying_sling")
	root.set_meta("component_ids",ids)
	root.set_meta("complete",true)
	root.set_meta("generation_method","hybrid_authored_exterior_deformation")
	root.set_meta("warnings",["Fictional visual equipment only. Exterior parameters are cosmetic; gameplay ratings are abstract balancing values.","Authored fixed foundations retain source polygon counts; runtime exterior deformation does not create internal mechanisms."])
	var grip_at: Vector3=_section_center(furniture_triangles,1,-.0385) if bool(settings.short) else _section_center(furniture_triangles,2,-.1135)
	var sling_at: Vector3=_section_center(furniture_triangles,1,-.056) if bool(settings.short) else _section_center(furniture_triangles,2,-.29)
	root.set_meta("sockets",[
		{"id":"grip_wrap","category":"grip","position":[grip_at.x,grip_at.y,grip_at.z],"rotation":[0,0,0],"max_size":.12,"max_weight":.15},
		{"id":"carrying_sling","category":"strap","position":[sling_at.x,sling_at.y,sling_at.z],"rotation":[0,0,0],"max_size":1.8,"max_weight":.5}
	])
	return root

static func _warp(p: Vector3, s: Dictionary) -> Vector3:
	var q: Vector3 = p
	var start: float = .055 if s.short else .15
	# A C1 front transition prevents a hard step at the receiver/fore-end boundary.
	var distance: float = maxf(p.z-start,0.0)
	q.z += (float(s.length)-1.0) * distance * smoothstep(0.0,.045,distance)
	var front: float = smoothstep(start,start+.08,p.z)
	q.x *= lerpf(1.0,float(s.width),front)
	if bool(s.short):
		var lower: float = 1.0-smoothstep(-.04,.005,p.y)
		q.x *= lerpf(1.0,float(s.grip),lower)
		q.y += minf(p.y,0.0)*(float(s.grip)-1.0)*.5
	else:
		var back: float = 1.0-smoothstep(-.26,-.055,p.z)
		q.x *= lerpf(1.0,float(s.grip),back)
		q.y += float(s.drop)*back
	# Seed changes only subtle noncritical furniture silhouette, never functional detail.
	var age: float = sin(float(s.seed)*.71)*.00035
	if p.z < -.07 and not bool(s.short): q.y += age*sin((p.z+.07)*10.0)
	if bool(s.short): q.x += age*(1.0-smoothstep(-.04,.005,p.y))*sin(p.y*45.0)
	return q

static func _jacobian(p: Vector3, s: Dictionary) -> Basis:
	const E = .0001
	return Basis((_warp(p+Vector3(E,0,0),s)-_warp(p-Vector3(E,0,0),s))/(2.0*E),(_warp(p+Vector3(0,E,0),s)-_warp(p-Vector3(0,E,0),s))/(2.0*E),(_warp(p+Vector3(0,0,E),s)-_warp(p-Vector3(0,0,E),s))/(2.0*E))

static func _transform(node: Node3D, parent_transform: Transform3D, settings: Dictionary, cfg: Dictionary, wood_triangles: Array, ids: Array) -> void:
	var original_children: Array = node.get_children()
	var original: Transform3D = parent_transform * node.transform
	var new_origin: Vector3 = _warp(original.origin,settings)
	# Preserve authored pivot bases while moving their origins with the continuous warp.
	var new_global: Transform3D = Transform3D(original.basis,new_origin)
	var warped_parent: Transform3D = Transform3D(parent_transform.basis,_warp(parent_transform.origin,settings))
	node.transform = warped_parent.affine_inverse()*new_global
	if node is MeshInstance3D and node.mesh:
		var mesh: ArrayMesh = ArrayMesh.new()
		var furniture_mesh: ArrayMesh = ArrayMesh.new()
		var role: String = str(node.get_meta("component_id",str(node.name)))
		ids.append(role)
		for surface in node.mesh.get_surface_count():
			var arrays: Array = node.mesh.surface_get_arrays(surface).duplicate(true)
			var points: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
			var normals: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
			var tangents: PackedFloat32Array = arrays[Mesh.ARRAY_TANGENT] if arrays[Mesh.ARRAY_TANGENT] != null else PackedFloat32Array()
			var source: Material = node.get_active_material(surface)
			var material_name: String = source.resource_name.to_lower() if source else ""
			var is_wood: bool = "wood" in material_name or "walnut" in material_name
			for i in points.size():
				var world: Vector3 = original*points[i]
				var j: Basis = _jacobian(world,settings)
				points[i] = new_global.affine_inverse()*_warp(world,settings)
				if i < normals.size():
					var normal: Vector3 = (original.basis.inverse().transposed()*normals[i]).normalized()
					normals[i] = (new_global.basis.transposed()*j.inverse().transposed()*normal).normalized()
				if tangents.size() >= i*4+4:
					var tangent: Vector3 = Vector3(tangents[i*4],tangents[i*4+1],tangents[i*4+2])
					tangent = (new_global.basis.inverse()*j*original.basis*tangent).normalized()
					if i < normals.size(): tangent=(tangent-normals[i]*tangent.dot(normals[i])).normalized()
					tangents[i*4]=tangent.x; tangents[i*4+1]=tangent.y; tangents[i*4+2]=tangent.z
			arrays[Mesh.ARRAY_VERTEX]=points; arrays[Mesh.ARRAY_NORMAL]=normals
			if not tangents.is_empty(): arrays[Mesh.ARRAY_TANGENT]=tangents
			var target: ArrayMesh = furniture_mesh if is_wood else mesh
			target.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
			target.surface_set_material(target.get_surface_count()-1,_material(source,is_wood,cfg,settings))
			if is_wood:
				var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
				if indices.is_empty():
					for i in range(0,points.size()-2,3): wood_triangles.append([new_global*points[i],new_global*points[i+1],new_global*points[i+2]])
				else:
					for i in range(0,indices.size()-2,3): wood_triangles.append([new_global*points[indices[i]],new_global*points[indices[i+1]],new_global*points[indices[i+2]]])
		node.mesh=mesh
		for surface in mesh.get_surface_count(): node.set_surface_override_material(surface,null)
		if furniture_mesh.get_surface_count()>0:
			var furniture := MeshInstance3D.new()
			furniture.name="AuthoredFurniture"
			furniture.mesh=furniture_mesh
			furniture.set_meta("component_id","furniture")
			furniture.set_meta("material_id",str(cfg.get("materials",{}).get("furniture","hardwood")))
			furniture.set_meta("moving",false)
			node.add_child(furniture)
			if not ids.has("furniture"): ids.append("furniture")
		if role in ["body","barrel_assembly"]: node.set_meta("material_id",str(cfg.get("materials",{}).get("body","steel")))
	for child in original_children:
		if child is Node3D: _transform(child,original,settings,cfg,wood_triangles,ids)

static func _material(source: Material, wood: bool, cfg: Dictionary, settings: Dictionary) -> Material:
	var chosen: Dictionary = cfg.get("materials",{})
	var key: String = str(chosen.get("furniture","hardwood") if wood else chosen.get("body","steel"))
	var keep_original: bool = (wood and key=="hardwood") or (not wood and key=="steel")
	if source is StandardMaterial3D and keep_original:
		var result: StandardMaterial3D=source.duplicate()
		# Premade loader already applies subtle condition, retain source maps and accents.
		return result
	if not wood and source is StandardMaterial3D:
		var n: String=source.resource_name.to_lower()
		if "rubber" in n or "oxide" in n or "cloth" in n: return source.duplicate()
	return Materials.make(key,float(cfg.get("condition",1.0)),int(settings.seed))

static func _section(triangles: Array, axis: int, at: float) -> PackedVector2Array:
	var points:=PackedVector2Array()
	for tri in triangles:
		for e in 3:
			var a: Vector3=tri[e]; var b: Vector3=tri[(e+1)%3]
			var da: float=a[axis]-at; var db: float=b[axis]-at
			if da*db>=0.0 or absf(da-db)<.0000001: continue
			var p: Vector3=a.lerp(b,da/(da-db))
			points.append(Vector2(p.x,p.z if axis==1 else p.y))
	if points.size()<3: return PackedVector2Array()
	return Geometry2D.convex_hull(points)

static func _resample(poly: PackedVector2Array, count: int) -> PackedVector2Array:
	var out:=PackedVector2Array()
	var perimeter: float=0.0
	for i in poly.size()-1: perimeter+=poly[i].distance_to(poly[i+1])
	if perimeter<.001: return out
	var center:=Vector2.ZERO
	for p in poly: center+=p
	center/=poly.size()
	for i in count:
		var target: float=perimeter*float(i)/count
		for j in poly.size()-1:
			var length: float=poly[j].distance_to(poly[j+1])
			if target<=length or j==poly.size()-2:
				var p: Vector2=poly[j].lerp(poly[j+1],target/maxf(length,.000001))
				out.append(p+(p-center).normalized()*.00065)
				break
			target-=length
	return out

static func _add_wrap(root: Node3D, triangles: Array, settings: Dictionary, cfg: Dictionary) -> void:
	var axis: int=1 if bool(settings.short) else 2
	var base: float=-.052 if bool(settings.short) else -.13
	var spacing: float=.009 if bool(settings.short) else .011
	var v: Array=[]; var uv: Array=[]
	for band in 4:
		var bottom: float=base+band*spacing
		var top: float=bottom+spacing*.78
		var a: PackedVector2Array=_resample(_section(triangles,axis,bottom),32)
		var b: PackedVector2Array=_resample(_section(triangles,axis,top),32)
		if a.size()!=32 or b.size()!=32: continue
		for i in 32:
			var j: int=(i+1)%32
			var p0:=Vector3(a[i].x,bottom,a[i].y) if axis==1 else Vector3(a[i].x,a[i].y,bottom)
			var p1:=Vector3(b[i].x,top,b[i].y) if axis==1 else Vector3(b[i].x,b[i].y,top)
			var p2:=Vector3(b[j].x,top,b[j].y) if axis==1 else Vector3(b[j].x,b[j].y,top)
			var p3:=Vector3(a[j].x,bottom,a[j].y) if axis==1 else Vector3(a[j].x,a[j].y,bottom)
			G._quad(v,uv,p0,p1,p2,p3,Vector2(float(i)/32,0),Vector2(float(i)/32,.2),Vector2(float(i+1)/32,.2),Vector2(float(i+1)/32,0))
	if v.is_empty(): return
	var mat_id: String=str(cfg.get("materials",{}).get("wrap","leather"))
	var mat: StandardMaterial3D=Materials.make(mat_id,float(cfg.get("condition",1.0)),int(settings.seed)).duplicate()
	mat.cull_mode=BaseMaterial3D.CULL_DISABLED
	G.mesh_node(root,G._mesh(v,uv,true),"GripWrap",mat,mat_id,.00001)

static func _add_sling(root: Node3D, triangles: Array, settings: Dictionary, cfg: Dictionary) -> void:
	if bool(settings.short):
		var point: Vector3=_warp(Vector3(.011,-.056,-.031),settings)
		var section: PackedVector2Array=_section(triangles,1,-.056)
		if not section.is_empty():
			var edge: Vector2=section[0]
			for candidate in section:
				if candidate.x>edge.x: edge=candidate
			point=Vector3(edge.x,-.056,edge.y)
		var path: Array=[]
		for i in 33:
			var t: float=float(i)/32
			path.append(point+Vector3(sin(t*TAU)*.017,-sin(t*PI)*.055,0))
		G.mesh_node(root,G.tube(path,.0018,6),"CarryingLoop",Materials.make("leather"),"leather",.000004)
		return
	var back: float=-.29
	var front: float=.22
	var a_section: PackedVector2Array=_section(triangles,2,back)
	var b_section: PackedVector2Array=_section(triangles,2,front)
	var a_y: float=.0; var b_y: float=.0
	if a_section.size()>0:
		a_y=INF
		for p in a_section: a_y=minf(a_y,p.y)
	if b_section.size()>0:
		b_y=INF
		for p in b_section: b_y=minf(b_y,p.y)
	var path: Array=[]
	for i in 25:
		var t: float=float(i)/24
		path.append(Vector3(.0,lerpf(a_y,b_y,t)-sin(t*PI)*.17,lerpf(back,front,t)))
	var v: Array=[]; var uv: Array=[]
	for i in path.size()-1:
		var a: Vector3=path[i]; var b: Vector3=path[i+1]
		G._quad(v,uv,a+Vector3(-.012,0,0),b+Vector3(-.012,0,0),b+Vector3(.012,0,0),a+Vector3(.012,0,0),Vector2(0,float(i)/24*3),Vector2(0,float(i+1)/24*3),Vector2(1,float(i+1)/24*3),Vector2(1,float(i)/24*3))
	var mat: StandardMaterial3D=Materials.make("leather",float(cfg.get("condition",1.0)),int(settings.seed)).duplicate()
	mat.cull_mode=BaseMaterial3D.CULL_DISABLED
	G.mesh_node(root,G._mesh(v,uv,true),"CarryingSling",mat,"leather",.00005)

static func _section_center(triangles: Array, axis: int, at: float) -> Vector3:
	var section: PackedVector2Array=_section(triangles,axis,at)
	var center:=Vector2.ZERO
	for point in section: center+=point
	if not section.is_empty(): center/=section.size()
	return Vector3(center.x,at,center.y) if axis==1 else Vector3(center.x,center.y,at)
