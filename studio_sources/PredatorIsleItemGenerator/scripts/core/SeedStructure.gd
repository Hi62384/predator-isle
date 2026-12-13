extends RefCounted
## Seeded profile families, not random mesh noise. Saved dimensions are nominal
## design envelopes; this post-pass changes coherent section shapes inside them.
## One smooth map is used by every surface, fitting and root-space contact/socket.
## Fixed authored equipment, armor, firearms and bespoke axe construction bypass it.
const PROFILE_VERSION := 2
const BLADES := ["knife","dagger","machete","sword"]
const SHAFTS := ["mace","hammer_weapon","spear","staff","pickaxe","mining_hammer","shovel","hoe","sickle","scythe","excavation_brush","throwing_spear","fishing_spear","harpoon","oar","paddle"]
const STORAGE := ["small_pouch","satchel","small_backpack","expedition_backpack","heavy_cargo_pack","medical_bag","medical_pouch","first_aid_kit","bait_container","waterskin","quiver","weapon_sheath","holster"]
const CLOTH := ["bedroll","hammock"]

static func family_for(bp:Dictionary)->String:
	if str(bp.get("method",""))=="premade":return ""
	var id:=str(bp.get("id",""))
	# Utility profiles own their seeded structure; a second global warp bent straight hammers.
	if id in ["knife","machete","pickaxe","hammer_weapon","shovel","hoe","sickle","hand_saw","chisel"]:return ""
	if id in BLADES:return "blade_profile"
	if id in SHAFTS:return "shaft_profile"
	if id in STORAGE:return "storage_profile"
	if id in CLOTH:return "cloth_profile"
	return ""

static func descriptor(bp:Dictionary,cfg:Dictionary)->Dictionary:
	var family:=family_for(bp)
	if family.is_empty():return {"version":PROFILE_VERSION,"supported":false,"reason":"Fixed or separately authored construction.","max_displacement_m":0.0,"minimum_jacobian":1.0,"mesh_nodes":0,"vertices":0}
	var rng:=RandomNumberGenerator.new()
	# Stable independent stream. Cosmetic seed consumers never affect construction.
	rng.seed=int(cfg.get("seed",0))*1664525+1013904223
	var style:=posmod(int(cfg.get("seed",0)),4)
	var strength:=clampf((1.0-float(cfg.get("quality",.8)))*2.5,0.0,1.0)
	var handle:=str(cfg.get("materials",{}).get("handle","hardwood"))
	var bend:=rng.randf_range(-1.0,1.0)
	if handle in ["bamboo","steel","stainless_steel","iron","aluminum","titanium"]:bend*=.12
	return {"version":PROFILE_VERSION,"supported":true,"family":family,"style":style,"strength":strength,"bend":bend,"variation":rng.randf_range(-1.0,1.0),"style_label":["full_belly","tapered","high_shoulder","low_shoulder"][style]}

static func apply(root:Node3D,bp:Dictionary,cfg:Dictionary)->Dictionary:
	var style:=descriptor(bp,cfg)
	if not bool(style.get("supported",false)):return style
	# Reapplying the pass must not accumulate geometry distortion.
	if root.has_meta("seed_structure"):
		return root.get_meta("seed_structure").duplicate(true)
	if float(style.strength)<=0.0:
		style.merge({"style":0,"style_label":"canonical","bend":0.0,"variation":0.0,"max_displacement_m":0.0,"mesh_nodes":0,"vertices":0,"minimum_jacobian":1.0},true)
		root.set_meta("seed_structure",style)
		return style.duplicate(true)
	var box:=_bounds(root)
	if box.size.length()<.00001:return {"version":PROFILE_VERSION,"supported":false,"reason":"Empty geometry.","max_displacement_m":0.0,"minimum_jacobian":1.0,"mesh_nodes":0,"vertices":0}
	var state:Dictionary={"style":style,"bounds":box,"nodes":0,"vertices":0,"max_displacement_m":0.0,"minimum_jacobian":INF}
	_warp_nodes(root,Transform3D.IDENTITY,state,true)
	for key in ["intended_contacts","sockets"]:
		if not root.has_meta(key):continue
		var entries:Variant=root.get_meta(key).duplicate(true)
		if not entries is Array:continue
		for entry in entries:
			if not entry is Dictionary:continue
			var position_key:="point" if key=="intended_contacts" else "position"
			var value:Variant=entry.get(position_key,[])
			if value is Array and value.size()==3:
				var p:=_point(Vector3(float(value[0]),float(value[1]),float(value[2])),state)
				entry[position_key]=[p.x,p.y,p.z]
		root.set_meta(key,entries)
	style["max_displacement_m"]=state.max_displacement_m
	style["mesh_nodes"]=state.nodes
	style["vertices"]=state.vertices
	style["minimum_jacobian"]=state.minimum_jacobian
	style["scope"]="Coherent bounded section profiles; fixed authored designs are excluded."
	root.set_meta("seed_structure",style)
	return style.duplicate(true)

static func _point(p:Vector3,s:Dictionary)->Vector3:
	var box:AABB=s.bounds
	var t:=clampf((p.y-box.position.y)/maxf(box.size.y,.0001),0.0,1.0)
	var u:=clampf((p.x-box.position.x)/maxf(box.size.x,.0001),0.0,1.0)
	var v:=clampf((p.z-box.position.z)/maxf(box.size.z,.0001),0.0,1.0)
	var d:Dictionary=s.style
	var style:=int(d.style)
	var center:=box.get_center()
	var out:=p
	if d.family=="blade_profile":
		# Keep the hilt and tang fixed. Shoulder/belly bands change independently.
		var blade_t:=clampf((t-.22)/.78,0.0,1.0)
		var envelope:=sin(blade_t*PI)
		var shape:float=[.26*sin(blade_t*PI),-.25*sin(blade_t*PI),.27*sin(blade_t*PI*2),-.27*sin(blade_t*PI*2)][style]
		var factor:=1.0+shape*envelope*(.85+.20*float(d.variation))
		out.x=center.x+(p.x-center.x)*factor
	elif d.family=="shaft_profile":
		# End 20% containing the fixed socket/head stays unchanged. Deformation
		# is a broad ergonomic sweep, never a zigzag or per-ring perturbation.
		var q:=clampf(t/.80,0.0,1.0)
		var envelope:=pow(sin(q*PI),2)
		var factor:=1.0+float([.14,-.12,.08,-.06][style])*envelope
		out.x=center.x+(p.x-center.x)*factor+box.size.y*.020*float(d.bend)*envelope
		out.z=center.z+(p.z-center.z)*(1.0+float([-.05,.10,.04,-.08][style])*envelope)
	elif d.family=="storage_profile":
		# Differently shouldered/full soft construction, not overall item scale.
		var envelope:=pow(sin(t*PI),2)
		var shoulder:=sin(t*TAU)
		var sx:=1.0+float([.12,-.14,.16,-.16][style])*envelope*(shoulder if style>1 else 1.0)*(.85+.20*float(d.variation))
		var sz:=1.0+float([.14,-.10,-.10,.12][style])*envelope*(.85+.20*float(d.variation))
		out.x=center.x+(p.x-center.x)*sx
		out.z=center.z+(p.z-center.z)*sz
	else:
		# Gentle broad cloth loft; edge anchor coordinates remain fixed.
		var envelope:=pow(sin(u*PI)*sin(v*PI),2)
		out.y+=minf(box.size.x,box.size.z)*(.018+.020*float(style)/3.0)*envelope*(1.0+.25*float(d.variation)*cos(u*TAU))
	return p.lerp(out,float(d.get("strength",1.0)))

static func _jacobian(p:Vector3,s:Dictionary)->Basis:
	var e:=maxf((s.bounds as AABB).size.length()*.00005,.000001)
	return Basis((_point(p+Vector3.RIGHT*e,s)-_point(p-Vector3.RIGHT*e,s))/(2*e),(_point(p+Vector3.UP*e,s)-_point(p-Vector3.UP*e,s))/(2*e),(_point(p+Vector3.BACK*e,s)-_point(p-Vector3.BACK*e,s))/(2*e))

static func _warp_nodes(node:Node,transform:Transform3D,s:Dictionary,is_root:bool=false)->void:
	if bool(node.get_meta("preview_only",false)):return
	if node is Node3D and not is_root:transform=transform*node.transform
	if node is MeshInstance3D and node.mesh:
		var source:Mesh=node.mesh
		var fresh:=ArrayMesh.new()
		var inv:=transform.affine_inverse()
		var volume_factor:=0.0
		var count:=0
		for index in source.get_surface_count():
			var arrays:=source.surface_get_arrays(index).duplicate(true)
			var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
			var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
			var tangents:PackedFloat32Array=arrays[Mesh.ARRAY_TANGENT] if arrays[Mesh.ARRAY_TANGENT]!=null else PackedFloat32Array()
			for i in vertices.size():
				var p:=transform*vertices[i]
				var q:=_point(p,s)
				var j:=_jacobian(p,s)
				var local_j:=inv.basis*j*transform.basis
				var det:=j.determinant()
				s.minimum_jacobian=minf(float(s.minimum_jacobian),det)
				vertices[i]=inv*q
				if normals.size()>i:normals[i]=(local_j.inverse().transposed()*normals[i]).normalized()
				if tangents.size()>i*4+3:
					var tangent:=local_j*Vector3(tangents[i*4],tangents[i*4+1],tangents[i*4+2])
					if normals.size()>i:tangent-=normals[i]*tangent.dot(normals[i])
					tangent=tangent.normalized()
					tangents[i*4]=tangent.x;tangents[i*4+1]=tangent.y;tangents[i*4+2]=tangent.z
				volume_factor+=det;count+=1
				s.max_displacement_m=maxf(float(s.max_displacement_m),p.distance_to(q))
			arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals
			if not tangents.is_empty():arrays[Mesh.ARRAY_TANGENT]=tangents
			fresh.add_surface_from_arrays(source.surface_get_primitive_type(index),arrays)
			fresh.surface_set_material(index,source.surface_get_material(index))
			s.vertices+=vertices.size()
		node.mesh=fresh
		if count>0 and node.has_meta("volume_m3"):node.set_meta("volume_m3",float(node.get_meta("volume_m3"))*volume_factor/count)
		s.nodes+=1
	for child in node.get_children():_warp_nodes(child,transform,s)

static func _bounds(root:Node3D)->AABB:
	var s:Dictionary={"found":false,"box":AABB()}
	_bounds_walk(root,Transform3D.IDENTITY,s,true)
	return s.box
static func _bounds_walk(node:Node,t:Transform3D,s:Dictionary,is_root:bool=false)->void:
	if bool(node.get_meta("preview_only",false)):return
	# Adding an accessory must not change the base design envelope/profile.
	if str(node.name).begins_with("Attached") or str(node.name) in ["GripWrap","Lanyard","CarryLoop","CarryingLoop"]:return
	if node is Node3D and not is_root:t=t*node.transform
	if node is MeshInstance3D and node.mesh:
		var box:AABB=t*node.mesh.get_aabb()
		s.box=s.box.merge(box) if s.found else box;s.found=true
	for child in node.get_children():_bounds_walk(child,t,s)
