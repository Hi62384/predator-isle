extends RefCounted
## Seeded profile families, not random mesh noise. Saved dimensions are nominal
## design envelopes; this post-pass changes coherent section shapes inside them.
## One smooth map is used by every surface, fitting and root-space contact/socket.
## Fixed authored equipment, armor, firearms and bespoke axe construction bypass it.
const PROFILE_VERSION := 4
const BLADES := ["knife","dagger","machete","sword"]
const SHAFTS := ["mace","hammer_weapon","spear","staff","pickaxe","mining_hammer","shovel","hoe","sickle","scythe","excavation_brush","throwing_spear","fishing_spear","harpoon","oar","paddle"]
const STORAGE := ["small_pouch","satchel","small_backpack","expedition_backpack","heavy_cargo_pack","medical_bag","medical_pouch","first_aid_kit","bait_container","waterskin","quiver","weapon_sheath","holster"]
const CLOTH := ["bedroll","hammock"]

# Only static exterior shapes with coherent attachment transforms are eligible.
# Exact authored assets and articulated equipment retain their authored profiles.
static func decorative_options(public_family:String,profile_id:String)->Array:
	match public_family:
		"axe","pickaxe","hammer_club","digging_tool":
			return ["classic","flared","slender","sculpted"]
		"backpack_bag":
			return ["classic","rounded","tapered","sculpted"]
		"water_container","cooking_vessel":
			return ["classic","rounded","waisted","tapered"]
		"storage_container":
			if profile_id in ["basket","barrel"]:return ["classic","rounded","waisted","tapered"]
		"bedroll":
			return ["classic","rounded","tapered"]
		"shield":
			return ["classic","flared","slender","sculpted"]
		"torch":
			if profile_id!="wall":return ["classic","flared","slender","sculpted"]
	return []

static func apply_decorative(root:Node3D,bp:Dictionary,cfg:Dictionary)->Dictionary:
	var form:String=str(cfg.get("visual_form","classic"))
	var family:String=str(cfg.get("public_family_id",""))
	var options:=decorative_options(family,str(cfg.get("profile_id","")))
	if form=="classic" or not form in options:return {"applied":false,"form":form}
	if root.has_meta("decorative_form"):return root.get_meta("decorative_form")
	if str(bp.get("method",""))=="premade" or not root.find_children("*","Skeleton3D",true,false).is_empty():
		return {"applied":false,"reason":"Exact authored or skeletal geometry retains its design.","form":form}
	var box:=_bounds(root)
	if box.size.length()<.0001:return {"applied":false,"reason":"Empty geometry.","form":form}
	var style:Dictionary={"family":"decorative_form","public_family":family,"form":form,"style":0,"strength":1.0}
	var state:Dictionary={"style":style,"bounds":box,"nodes":0,"vertices":0,"max_displacement_m":0.0,"minimum_jacobian":INF,"preserve_volume":true,"pending":[],"errors":[]}
	_warp_nodes(root,Transform3D.IDENTITY,state,true)
	if not state.errors.is_empty() or state.nodes==0:return {"applied":false,"form":form,"errors":state.errors,"reason":"Decorative geometry could not be applied to every eligible mesh."}
	_commit_warp(state)
	_warp_annotations(root,state)
	var meta:Dictionary={"applied":true,"form":form,"max_displacement_m":state.max_displacement_m,"minimum_jacobian":state.minimum_jacobian,"mesh_nodes":state.nodes,"stats_basis":"Nominal gameplay design before exterior decoration."}
	root.set_meta("decorative_form",meta)
	return meta

static func family_for(bp:Dictionary)->String:
	if str(bp.get("method",""))=="premade":return ""
	var id:=str(bp.get("id",""))
	# Utility profiles own their seeded structure; a second global warp bent straight hammers.
	if id in ["knife","machete","pickaxe","hammer_weapon","shovel","hoe","sickle","hand_saw","chisel"]:return ""
	if id in BLADES:return "blade_profile"
	if id in SHAFTS:return "shaft_profile"
	if id in STORAGE:return "storage_profile"
	if id in CLOTH:return "cloth_profile"
	if id=="container_storage_backend":return "round_container_profile"
	if id in ["container_water_backend","container_cooking_backend"]:return "vessel_profile"
	if id=="bedroll_profile_backend":return "bedding_profile"
	if id=="shelter_profile_backend":return "shelter_profile"
	if id=="rope_cordage_backend":return "coil_profile"
	return ""

static func descriptor(bp:Dictionary,cfg:Dictionary)->Dictionary:
	var family:=family_for(bp)
	# Rectilinear joinery has its own board-count construction variation;
	# never distort explicit box, crate, chest or equipment-case corners.
	if family=="round_container_profile" and not str(cfg.get("profile_id","")) in ["basket","barrel"]:family=""
	if family.is_empty():return {"version":PROFILE_VERSION,"supported":false,"reason":"Fixed or separately authored construction.","max_displacement_m":0.0,"minimum_jacobian":1.0,"mesh_nodes":0,"vertices":0}
	var rng:=RandomNumberGenerator.new()
	# Stable independent stream. Cosmetic seed consumers never affect construction.
	rng.seed=int(cfg.get("seed",0))*1664525+1013904223
	var style:=posmod(int(cfg.get("seed",0)),4)
	# A continuous response, rather than saturating at 60% workmanship.
	var strength:=pow(clampf(1.0-float(cfg.get("quality",.8)),0.0,1.0),.65)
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
	var state:Dictionary={"style":style,"bounds":box,"nodes":0,"vertices":0,"max_displacement_m":0.0,"minimum_jacobian":INF,"pending":[],"errors":[]}
	_warp_nodes(root,Transform3D.IDENTITY,state,true)
	if not state.errors.is_empty() or state.nodes==0:return {"supported":true,"applied":false,"errors":state.errors,"reason":"Seed geometry could not be applied to every eligible mesh."}
	_commit_warp(state)
	_warp_annotations(root,state)
	style["max_displacement_m"]=state.max_displacement_m
	style["mesh_nodes"]=state.nodes
	style["vertices"]=state.vertices
	style["minimum_jacobian"]=state.minimum_jacobian
	style["scope"]="Coherent bounded section profiles; fixed authored designs are excluded."
	style["applied"]=true
	root.set_meta("seed_structure",style)
	return style.duplicate(true)

static func _warp_annotations(root:Node3D,state:Dictionary)->void:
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

static func _point(p:Vector3,s:Dictionary)->Vector3:
	var box:AABB=s.bounds
	var t:=clampf((p.y-box.position.y)/maxf(box.size.y,.0001),0.0,1.0)
	var u:=clampf((p.x-box.position.x)/maxf(box.size.x,.0001),0.0,1.0)
	var v:=clampf((p.z-box.position.z)/maxf(box.size.z,.0001),0.0,1.0)
	var d:Dictionary=s.style
	var style:=int(d.style)
	var center:=box.get_center()
	var out:=p
	if d.family=="decorative_form":
		var form:String=d.form
		var family:String=d.public_family
		var envelope:float=pow(sin(t*PI),2)
		if family in ["axe","pickaxe","hammer_club","digging_tool","torch"]:
			# Only the lower visual grip is contoured; the existing head and upper
			# attachment geometry keep their positions and dimensions.
			var q:float=clampf(t/.68,0.0,1.0)
			var band:float=pow(sin(q*PI),2)
			var scale:float=1.0
			match form:
				"flared":scale+=.28*band*(1.0-q)
				"slender":scale-=.24*band
				"sculpted":scale+=.23*band*cos(q*TAU)
			out.x=p.x*scale;out.z=p.z*scale
		elif family=="shield":
			var k:float=.18 if form=="flared" else -.18 if form=="slender" else .16*cos(t*TAU)
			out.x=center.x+(p.x-center.x)*(1.0+k*envelope)
		elif family=="backpack_bag":
			var k:float=.22 if form=="rounded" else -.20 if form=="tapered" else .18*cos(t*TAU)
			out.x=center.x+(p.x-center.x)*(1.0+k*envelope)
			out.z=center.z+(p.z-center.z)*(1.0+k*.65*envelope)
		elif family=="bedroll":
			var along:float=u if box.size.x>=box.size.z else v
			var k:float=(.20 if form=="rounded" else -.23)*pow(sin(along*PI),2)
			if box.size.x>=box.size.z:out.z=center.z+(p.z-center.z)*(1.0+k)
			else:out.x=center.x+(p.x-center.x)*(1.0+k)
			out.y=box.position.y+(p.y-box.position.y)*(1.0+k*.45)
		else:
			# Vessel silhouettes remain continuous through rims, seams and fittings.
			var k:float=.24 if form=="rounded" else -.22 if form=="waisted" else .23*(1.0-2.0*t)
			out.x=center.x+(p.x-center.x)*(1.0+k*envelope)
			out.z=center.z+(p.z-center.z)*(1.0+k*envelope)
	elif d.family=="blade_profile":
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
	elif d.family in ["round_container_profile","vessel_profile"]:
		# Vary belly and shoulder proportions continuously through all attached
		# parts, while preserving the base, lip and nominal height.
		var envelope:=pow(sin(t*PI),2)
		var k:float=[.16,-.14,.18*sin(t*TAU),-.18*sin(t*TAU)][style]*(.85+.12*float(d.variation))
		out.x=center.x+(p.x-center.x)*(1.0+k*envelope)
		out.z=center.z+(p.z-center.z)*(1.0+k*.85*envelope)
	elif d.family=="bedding_profile":
		# Taper/soften the cross-section along the long axis, without lifting
		# a flat mat off the ground or detaching its perimeter and seams.
		var along:float=u if box.size.x>=box.size.z else v
		var envelope:=pow(sin(along*PI),2)
		var k:float=[.14,-.13,.16*cos(along*TAU),-.16*cos(along*TAU)][style]*(.85+.12*float(d.variation))
		if box.size.x>=box.size.z:out.z=center.z+(p.z-center.z)*(1.0+k*envelope)
		else:out.x=center.x+(p.x-center.x)*(1.0+k*envelope)
		out.y=box.position.y+(p.y-box.position.y)*(1.0+k*.35*envelope)
	elif d.family=="shelter_profile":
		# Broad panel fullness with the ground plane and footprint unchanged.
		var envelope:=pow(sin(u*PI)*sin(v*PI),2)
		var k:float=[.11,-.09,.12*cos(u*TAU),-.12*cos(v*TAU)][style]
		out.y=box.position.y+(p.y-box.position.y)*(1.0+k*envelope)
	elif d.family=="coil_profile":
		# A low-quality loose coil has a different silhouette but the same
		# continuous strands. One positive-determinant planar map keeps
		# neighbouring strand geometry and its fittings coherent.
		var k:float=[.13,-.11,.08,-.08][style]*(.85+.12*float(d.variation))
		out.x=center.x+(p.x-center.x)*(1.0+k)
		out.z=center.z+(p.z-center.z)*(1.0-k*.80)
	else:
		# Gentle broad cloth loft; edge anchor coordinates remain fixed.
		var envelope:=pow(sin(u*PI)*sin(v*PI),2)
		out.y+=minf(box.size.x,box.size.z)*(.018+.020*float(style)/3.0)*envelope*(1.0+.25*float(d.variation)*cos(u*TAU))
	return p.lerp(out,float(d.get("strength",1.0)))

static func _jacobian(p:Vector3,s:Dictionary)->Basis:
	var e:=maxf((s.bounds as AABB).size.length()*.00005,.000001)
	return Basis((_point(p+Vector3.RIGHT*e,s)-_point(p-Vector3.RIGHT*e,s))/(2*e),(_point(p+Vector3.UP*e,s)-_point(p-Vector3.UP*e,s))/(2*e),(_point(p+Vector3.BACK*e,s)-_point(p-Vector3.BACK*e,s))/(2*e))

static func _warp_nodes(node:Node,transform:Transform3D,s:Dictionary,is_root:bool=false)->void:
	if not s.errors.is_empty() or bool(node.get_meta("preview_only",false)):return
	if node is Node3D and not is_root:transform=transform*node.transform
	if node is MeshInstance3D and node.mesh:
		var source:Mesh=node.mesh
		if not (source is ArrayMesh or source is PrimitiveMesh):
			s.errors.append(str(node.name)+": unsupported deformation mesh "+source.get_class());return
		if absf(transform.basis.determinant())<1e-10:
			s.errors.append(str(node.name)+": singular mesh transform");return
		if source.get_surface_count()==0:return
		var fresh:=ArrayMesh.new()
		fresh.resource_name=source.resource_name
		for key in source.get_meta_list():fresh.set_meta(key,source.get_meta(key))
		var overrides:Array=[]
		for index in source.get_surface_count():overrides.append(node.get_surface_override_material(index))
		var inv:=transform.affine_inverse()
		var volume_factor:=0.0
		var count:=0
		for index in source.get_surface_count():
			var arrays:=source.surface_get_arrays(index).duplicate(true)
			if arrays.size()!=Mesh.ARRAY_MAX or not arrays[Mesh.ARRAY_VERTEX] is PackedVector3Array:
				s.errors.append(str(node.name)+": missing vertex arrays");return
			var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
			var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL] if arrays[Mesh.ARRAY_NORMAL]!=null else PackedVector3Array()
			var tangents:PackedFloat32Array=arrays[Mesh.ARRAY_TANGENT] if arrays[Mesh.ARRAY_TANGENT]!=null else PackedFloat32Array()
			for i in vertices.size():
				var p:=transform*vertices[i]
				var q:=_point(p,s)
				var j:=_jacobian(p,s)
				var local_j:=inv.basis*j*transform.basis
				var det:=j.determinant()
				if not q.is_finite() or not is_finite(det) or det<=.05:
					s.errors.append(str(node.name)+": invalid local deformation");return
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
			arrays[Mesh.ARRAY_VERTEX]=vertices
			if not normals.is_empty():arrays[Mesh.ARRAY_NORMAL]=normals
			if not tangents.is_empty():arrays[Mesh.ARRAY_TANGENT]=tangents
			# PrimitiveMesh exposes triangle arrays but not the ArrayMesh topology API.
			var topology:=Mesh.PRIMITIVE_TRIANGLES
			if source is ArrayMesh:topology=source.surface_get_primitive_type(index)
			fresh.add_surface_from_arrays(topology,arrays)
			if fresh.get_surface_count()!=index+1:
				s.errors.append(str(node.name)+": surface reconstruction failed");return
			fresh.surface_set_material(index,source.surface_get_material(index))
			if source is ArrayMesh:fresh.surface_set_name(index,source.surface_get_name(index))
			s.vertices+=vertices.size()
		# Commit only once every eligible mesh can be reconstructed successfully.
		s.pending.append({"node":node,"mesh":fresh,"overrides":overrides,"volume_factor":volume_factor/maxi(count,1)})
		s.nodes+=1
	for child in node.get_children():_warp_nodes(child,transform,s)

static func _commit_warp(state:Dictionary)->void:
	for entry in state.pending:
		var node:MeshInstance3D=entry.node
		node.mesh=entry.mesh
		for index in entry.overrides.size():node.set_surface_override_material(index,entry.overrides[index])
		if node.has_meta("volume_m3") and not bool(state.get("preserve_volume",false)):
			node.set_meta("volume_m3",float(node.get_meta("volume_m3"))*float(entry.volume_factor))
	state.pending.clear()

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
