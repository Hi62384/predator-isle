extends RefCounted
## Cohesive fitted garments and protective sets. All dimensions are visual metres.
## Original Blender fittings complement shared parametric tailoring geometry.
const Materials = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static var _fitting_cache: Dictionary = {}

static func supports(id: String) -> bool:
	return id in ["armor_cloth", "armor_padded", "armor_leather", "armor_bone_chitin", "armor_metal_plated", "armor_light_manufactured", "armor_heavy_manufactured", "armor_cold_weather", "armor_chemical", "armor_radiation", "armor_cave", "armor_diving", "armor_crystal_field", "armor_alien_contamination"]

static func generate(bp: Dictionary, cfg: Dictionary) -> Node3D:
	var id: String = str(bp.get("id", cfg.get("blueprint_id", "")))
	if not supports(id): return null
	var required_fittings:Array=["buckle","snap"]
	if id in ["armor_chemical","armor_radiation","armor_alien_contamination"]:required_fittings.append("respirator")
	for fitting in required_fittings:
		if not ResourceLoader.exists("res://studio_sources/PredatorIsleItemGenerator/assets/armor/fittings/"+fitting+".glb"):
			push_warning("Armor requires authored fitting: "+fitting)
			return null
	var root := Node3D.new()
	root.name = id.to_pascal_case()
	root.set_meta("armor_profile_id",str(cfg.get("profile_id","")))
	root.set_meta("armor_construction_options",cfg.get("optional_components",{}).duplicate(true))
	root.set_meta("armor_design_parameters",cfg.get("parameters",{}).duplicate(true))
	root.set_meta("armor_material_roles",cfg.get("materials",{}).duplicate(true))
	root.set_meta("armor_surface_condition",float(cfg.get("condition",1.0)))
	root.set_meta("armor_workmanship",float(cfg.get("quality",1.0)))
	root.set_meta("armor_seed",int(cfg.get("seed",0)))
	var profile:String=str(cfg.get("profile_id",""))
	var p: Dictionary = cfg.get("parameters", {})
	var height: float = clampf(float(p.get("body_height", 1.78)), 1.55, 2.05)
	var width: float = clampf(float(p.get("body_width", 1.0)), .85, 1.2)
	var thick: float = clampf(float(p.get("padding_thickness",p.get("thickness", .012))), .003, .04)
	var coverage: float = clampf(float(p.get("coverage", .95)), .7, 1.0)
	var seed_value: int = int(cfg.get("seed", 731))
	var lod: int = int(cfg.get("lod", 1))
	var seg: int = [12, 20, 28][clampi(lod,0,2)]
	var condition: float = float(cfg.get("condition", 1.0))
	var workmanship:float=float(cfg.get("quality",1.0))
	var materials: Dictionary = cfg.get("materials", {})
	var shell_id := _default_shell(id)
	shell_id = str(materials.get("shell", shell_id))
	var under_id: String = str(materials.get("underlayer", "heavy_fabric"))
	var trim_id: String = str(materials.get("trim", "leather"))
	var shell: Material = Materials.make(shell_id, condition, seed_value,workmanship)
	var under: Material = Materials.make(under_id, condition, seed_value,workmanship)
	var trim: Material = Materials.make(trim_id, condition, seed_value,workmanship)
	var hardware: Material = Materials.make("steel", condition, seed_value,workmanship)
	var rubber: Material = Materials.make("rubber", condition, seed_value,workmanship)
	var quilted: bool = _option(root,"quilting",id in ["armor_padded", "armor_cold_weather"])
	var plated: bool = id in ["armor_bone_chitin", "armor_metal_plated", "armor_light_manufactured", "armor_heavy_manufactured", "armor_crystal_field"]
	var sealed: bool = id in ["armor_chemical", "armor_radiation", "armor_diving", "armor_alien_contamination"]
	var heavy: bool = id == "armor_heavy_manufactured"
	var outer: float = thick + (.009 if plated else 0.0)
	if profile=="heavy_padded":outer+=.004
	if _option(root,"insulation",false):outer+=.006
	outer+=clampf(float(p.get("fit",1.0))-1.0,-.12,.18)*.05
	var base_mat: Material = under if plated else shell
	var base_id: String = under_id if plated else shell_id
	var mannequin := _mannequin(seg)
	root.add_child(mannequin)
	# Torso is a complete enclosing tailored volume, including back and side panels.
	var torso := Node3D.new(); torso.name = "TorsoAssembly"; root.add_child(torso)
	var torso_rows: Array = [
		[.865,.176+outer,.102+outer], [.895,.181+outer,.108+outer],
		[.955,.174+outer,.103+outer], [1.025,.158+outer,.101+outer],
		[1.09,.164+outer,.105+outer], [1.17,.185+outer,.122+outer],
		[1.26,.213+outer,.139+outer], [1.35,.225+outer,.14+outer],
		[1.425,.218+outer,.126+outer], [1.475,.211+outer,.107+outer],
		[1.51,.137+outer,.081+outer], [1.525,.079+outer,.073+outer]]
	var hem_y:float=lerpf(.905,.845,inverse_lerp(.7,1.0,coverage))-clampf(float(p.get("garment_length",1.0))-1.0,-.1,.25)*.3
	torso_rows[0][0]=hem_y;torso_rows[1][0]=hem_y+.027
	_add_loft(torso,"TailoredTorso",torso_rows,seg,base_mat,"torso",base_id,0.004,seed_value,quilted)
	# Defined hem, opening welt, side seams and double stitch rows are construction details.
	_ring(torso,"BoundHem",Vector3(0,hem_y+.022,0),.183+outer,.11+outer,.004,trim,"torso",trim_id,seg)
	_ring(torso,"NeckBinding",Vector3(0,1.521,0),.081+outer,.075+outer,.003,trim,"torso",trim_id,seg)
	_add_loft(torso,"UnderlayerCollar",[[1.512,.073+outer*.2,.068+outer*.2],[1.546,.075+outer*.2,.07+outer*.2],[1.553,.076+outer*.2,.072+outer*.2],[1.57,.076+outer*.2,.072+outer*.2]],seg,under,"torso",under_id,.0008,seed_value,false)
	if _option(root,"padding",quilted or plated):
		var padding_role:Dictionary=_role_material(root,"padding",under,under_id)
		_add_loft(torso,"PaddingLiningHem",[[hem_y-.006,.176+outer,.102+outer],[hem_y+.012,.18+outer,.108+outer]],seg,padding_role.material,"torso",padding_role.id,.001,seed_value,false)
	for side in [-1.0,1.0]:
		var seam := PackedVector3Array()
		for row in torso_rows.slice(1,10): seam.append(Vector3(side*(float(row[1])+.001),float(row[0]),.0))
		_curve(torso,"SideTailoringSeam",seam,.0017,trim,"torso",trim_id,5)
	var front := PackedVector3Array([Vector3(0,.904,-.113-outer),Vector3(0,1.03,-.107-outer),Vector3(0,1.18,-.126-outer),Vector3(0,1.35,-.144-outer),Vector3(0,1.47,-.11-outer)])
	_curve(torso,"FrontClosureWelt",front,.004 if sealed else .0026,base_mat if plated else trim,"torso",base_id if plated else trim_id,6)
	for yy in [1.02,1.16,1.3,1.43]:
		var z := -.112 - outer - (0.027 if yy > 1.13 and yy < 1.4 else 0.0)
		_fitting(torso,"snap",Vector3(.009,yy,z),Vector3.ONE*.7,hardware,"torso","steel")
	var quilting_role:Dictionary=_role_material(root,"quilting",base_mat,base_id)
	var quilt_spacing:float=clampf(float(p.get("quilt_spacing",.078)),.035,.16)
	if quilted:
		for i in range(12):
			var a: float = TAU*(float(i)+.5)/12.0
			var seam := PackedVector3Array()
			for row in torso_rows.slice(1,10):
				var seam_angle:float=a-((float(row[0])-.89)*TAU/quilt_spacing/12.0 if str(p.get("quilt_pattern","box"))=="diamond" else 0.0)
				seam.append(Vector3(cos(seam_angle)*(float(row[1])+.001),float(row[0]),sin(seam_angle)*(float(row[2])+.001)))
			_curve(torso,"QuiltChannel_%02d"%i,seam,.00045,quilting_role.material,"torso",quilting_role.id,4)
	if quilted:
		for qi in range(maxi(2,int(.54/quilt_spacing))):
			var yy:float=.89+float(qi+1)*quilt_spacing
			var qr:Vector2=_radii_at(torso_rows,yy)
			var quilt_line:=PackedVector3Array()
			for qj in range(49):
				var qa:float=TAU*float(qj)/48.0
				var puff:float=_quilt_lift(qa,yy,"torso",p)
				quilt_line.append(Vector3(cos(qa)*(qr.x+puff+.0007),yy,sin(qa)*(qr.y+puff+.0007)))
			_curve(torso,"HorizontalQuiltStitch",quilt_line,.00045,quilting_role.material,"torso",quilting_role.id,3)
	if plated:
		_build_torso_protection(torso,id,torso_rows,seg,shell,shell_id,trim,trim_id,coverage,outer)
	else:
		# Sewn storage pockets have fitted gussets, flaps and fastening hardware.
		if not sealed and id!="armor_cloth":
			for side in [-1.0,1.0]:
				_sewn_chest_pocket(torso,torso_rows,side,base_mat,base_id,trim,trim_id,hardware)
	# A continuous matching belt is fastened onto the garment, not suspended nearby.
	_ring(torso,"WaistBelt",Vector3(0,1.015,0),.169+outer,.112+outer,.0035 if sealed else .013,shell if sealed else trim,"torso",shell_id if sealed else trim_id,seg)
	if not sealed:_fitting(torso,"buckle",Vector3(0,1.015,-.13-outer),Vector3.ONE*1.2,hardware,"torso","steel")
	if sealed:
		var seal_rows:Array=[]
		for row in torso_rows.slice(2,10):seal_rows.append([row[0],float(row[1])+.002,float(row[2])+.002])
		_shell_patch(torso,"SealedClosurePlacket",seal_rows,8,PI*1.5-.085,PI*1.5+.085,.002,rubber,"torso","rubber")
		_curve(torso,"SealedDiagonalWeld",PackedVector3Array([Vector3(-.16,1.39,-.113-outer),Vector3(-.10,1.31,-.145-outer),Vector3(-.06,1.2,-.13-outer)]),.002,rubber,"torso","rubber",5)
	if id=="armor_leather" and _option(root,"hardened_panels",profile!="hunter"):
		for side_angle in [-1.0,1.0]:
			var panel_rows:Array=[]
			for row in torso_rows.slice(3,10):panel_rows.append([row[0],float(row[1])+.008,float(row[2])+.01])
			for ri in panel_rows.size():panel_rows[ri].append([.72,.86,1.0,1.0,.94,.78,.58][ri])
			var center_angle:float=PI*1.5+side_angle*.42
			_shell_patch(torso,"FittedLeatherChestPanel",panel_rows,12,center_angle-.35,center_angle+.35,.002,shell,"torso",shell_id)
			for edge in [-.35,.35]:
				var seam:=PackedVector3Array()
				for row in panel_rows:
					var a:float=center_angle+edge*float(row[3]);seam.append(Vector3(cos(a)*(float(row[1])+.001),float(row[0]),sin(a)*(float(row[2])+.001)))
				_curve(torso,"LeatherPanelSaddleStitch",seam,.00065,trim,"torso",trim_id,4)
	if id=="armor_leather" and profile=="layered":
		for band in range(4):
			var yy:float=.98+band*.09;var r:Vector2=_radii_at(torso_rows,yy)
			_shell_patch(torso,"LayeredLeatherOverlap",[[yy,r.x+.012,r.y+.016,.78],[yy+.024,r.x+.016,r.y+.020,1.0],[yy+.083,r.x+.008,r.y+.01,.96]],18,PI*1.08,PI*1.92,.003,shell,"torso",shell_id)
	if id=="armor_leather" and profile=="long_coat":
		_shell_patch(torso,"SplitLeatherCoatSkirt",[[.59,.245,.15],[.70,.225,.14],[.83,.2,.13],[.94,.19,.12]],28,PI*1.60,PI*3.40,.003,shell,"torso",shell_id)
	if _option(root,"neck_guard",_option(root,"neck_protection",false)):
		var neck_role:Dictionary=_role_material(root,"neck_guard",shell,shell_id)
		_add_loft(torso,"PaddedProtectiveCollar",[[1.47,.11+outer,.09+outer],[1.53,.096+outer,.081+outer],[1.58,.089+outer,.077+outer]],seg,neck_role.material,"torso",neck_role.id,.0005,seed_value,false)
	for side in [-1.0,1.0]:
		_build_arm(root,side,seg,outer,plated,heavy,quilted,sealed,base_mat,base_id,shell,shell_id,trim,trim_id,hardware,seed_value,id)
		_build_leg(root,side,seg,minf(outer,.023),plated,heavy,quilted,sealed,base_mat,base_id,shell,shell_id,trim,trim_id,rubber,seed_value,id)
	_build_head(root,id,seg,outer,shell,shell_id,trim,trim_id,hardware,rubber)
	if id in ["armor_cave","armor_light_manufactured","armor_heavy_manufactured","armor_crystal_field","armor_radiation","armor_alien_contamination","armor_diving"]:
		_carrier_details(root,id,outer,trim,trim_id,hardware,torso_rows)
	var attachments: Dictionary = cfg.get("attachments", {})
	if bool(attachments.get("belt_pouches",false)):
		for side in [-1.0,1.0]:
			_sewn_belt_pouch(torso,torso_rows,side,trim,trim_id,hardware)

	if id=="armor_cold_weather":
		_add_loft(torso,"InsulatedParkaSkirt",[[.73,.205+outer,.14+outer],[.78,.209+outer,.143+outer],[.88,.195+outer,.131+outer],[.97,.181+outer,.118+outer]],seg,shell,"torso",shell_id,.005,seed_value,true)
		_ring(torso,"ParkaDrawcordHem",Vector3(0,.75,0),.207+outer,.142+outer,.005,trim,"torso",trim_id,seg)
	if id=="armor_heavy_manufactured":
		for side in [-1.0,1.0]:
			_shell_patch(torso,"HipProtectionApron",[[.805,.195+outer,.132+outer],[.87,.201+outer,.136+outer],[.97,.177+outer,.119+outer]],maxi(seg/2,10),PI*1.5+side*.47-.28,PI*1.5+side*.47+.28,.006,shell,"torso",shell_id)
	_apply_shell_mass(root,thick)
	var coverage_records:Array=_coverage_sources(root)
	if not bool(cfg.get("_diagnostic_unbatched",false)):_batch_static_details(root)
	_build_coverage_preview(root,coverage_records)
	root.scale = Vector3(width*height/1.78,height/1.78,height/1.78)
	root.set_meta("assemblies",{
		"torso":["TorsoAssembly/TailoredTorso","TorsoAssembly/UnderlayerCollar","TorsoAssembly/FrontClosureWelt","TorsoAssembly/WaistBelt"],
		"arms":["LeftShoulder/UpperSleeve","LeftShoulder/LeftElbow/ForearmSleeve","RightShoulder/UpperSleeve","RightShoulder/RightElbow/ForearmSleeve"],
		"legs":["LeftHip/TrouserThigh","LeftHip/LeftKnee/TrouserShin","RightHip/TrouserThigh","RightHip/RightKnee/TrouserShin"],
		"hands":["LeftShoulder/LeftElbow/LeftGlove","RightShoulder/RightElbow/RightGlove"],
		"feet":["LeftHip/LeftKnee/LeftBoot","RightHip/RightKnee/RightBoot"],
		"head":["HeadAssembly"]})
	root.set_meta("component_ids",["torso","arms","legs","hands","feet","head"])
	root.set_meta("piece_names",["torso","arms","legs","hands","feet","head"])
	root.set_meta("complete",true)
	root.set_meta("warnings",["Static fitted set with articulated inspection pivots; not a skinned character rig."])
	root.set_meta("body_reference",{"height":height,"width_scale":width,"pose":"relaxed A"})
	root.set_meta("required_internal_assemblies",{"torso":["front","back","sides","closure","underlayer"],"arms":["left","right"],"legs":["left","right"],"hands":["left","right"],"feet":["left","right"],"head":["matching_headgear"]})
	root.set_meta("sockets",[{"id":"belt","category":"belt","position":[0,1.015,0],"rotation":[0,0,0],"max_size":.3,"max_weight":4.0},{"id":"back","category":"backpack","position":[0,1.28,.16+outer],"rotation":[0,0,0],"max_size":.65,"max_weight":25.0},{"id":"helmet","category":"helmet","position":[0,1.79,0],"rotation":[0,0,0],"max_size":.12,"max_weight":.6}])
	set_preview_pose(root,int(p.get("pose",0)))
	return root

static func _coverage_sources(root:Node3D)->Array:
	var records:Array=[]
	for mesh:MeshInstance3D in root.find_children("*","MeshInstance3D",true,false):
		var cursor:Node=mesh;var preview:=false
		while cursor!=root and cursor!=null:
			if cursor.get_meta("preview_only",false):preview=true
			cursor=cursor.get_parent()
		if preview:continue
		var label:String=str(mesh.name);var rigid:=false
		for token in ["Guard","Protection","Protective","Segment","Lamella","BonePanel","SplintPlate","SlabPlate","Insert","HelmetCap","HelmetShell"]:
			if token in label:rigid=true
		var garment:bool=bool(mesh.get_meta("garment_openings",false)) or label in ["TailoredHood","TailoredCloseCap","GlovePalm","FingerShell","ThumbShell"]
		if not rigid and not garment:continue
		var pivot:Node3D=mesh.get_parent();var local:Transform3D=mesh.transform
		while pivot!=root and not _is_articulated_boundary(pivot):local=pivot.transform*local;pivot=pivot.get_parent()
		records.append({"mesh":mesh.mesh,"pivot":str(root.get_path_to(pivot)),"local":local,"component_id":str(mesh.get_meta("component_id","torso")),"role":"rigid_panel" if rigid else "soft_layer","source":str(root.get_path_to(mesh))})
	return records

static func _build_coverage_preview(root:Node3D,records:Array)->void:
	var preview:=Node3D.new();preview.name="CoveragePreview";preview.visible=false;preview.set_meta("coverage_preview",true);preview.set_meta("preview_only",true);root.add_child(preview)
	var palette:Dictionary={};var regions:Array=[]
	for record in records:
		var role:String=record.role
		if not palette.has(role):
			var material:=StandardMaterial3D.new();material.albedo_color=Color(.95,.56,.13,.72) if role=="rigid_panel" else Color(.13,.55,.87,.60)
			material.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA;material.shading_mode=BaseMaterial3D.SHADING_MODE_UNSHADED
			palette[role]=material
		var mesh:=MeshInstance3D.new();mesh.name="Coverage_"+str(preview.get_child_count());mesh.mesh=_coverage_offset_mesh(record.mesh);mesh.material_override=palette[role];preview.add_child(mesh)
		mesh.set_meta("component_id",record.component_id);mesh.set_meta("coverage_role",role);mesh.set_meta("coverage_pivot",record.pivot);mesh.set_meta("coverage_local",record.local);mesh.set_meta("preview_only",true)
		regions.append({"source_geometry":record.source,"component_id":record.component_id,"role":role})
	root.set_meta("coverage_regions",regions);root.set_meta("coverage_semantics","Actual generated material extents; blue soft garment, amber rigid panel. Not hazard protection certification or percentage of body protected.")
	_update_coverage_preview(root)

static func _coverage_offset_mesh(source:Mesh)->ArrayMesh:
	var mesh:=ArrayMesh.new()
	for surface in source.get_surface_count():
		var arrays:Array=source.surface_get_arrays(surface).duplicate(true)
		var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
		for i in vertices.size():vertices[i]+=normals[i]*.001
		arrays[Mesh.ARRAY_VERTEX]=vertices;mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
	return mesh

static func _update_coverage_preview(root:Node3D)->void:
	var preview:Node3D=root.get_node_or_null("CoveragePreview")
	if preview==null:return
	for mesh:MeshInstance3D in preview.get_children():
		var pivot:Node3D=root.get_node_or_null(str(mesh.get_meta("coverage_pivot",".")))
		if pivot==null:continue
		var transform:Transform3D=Transform3D.IDENTITY;var cursor:Node3D=pivot
		while cursor!=root:transform=cursor.transform*transform;cursor=cursor.get_parent()
		mesh.transform=transform*mesh.get_meta("coverage_local")

static func _settings(node:Node)->Dictionary:
	while node!=null:
		if node.has_meta("armor_profile_id"):return {"profile_id":node.get_meta("armor_profile_id"),"parameters":node.get_meta("armor_design_parameters",{}),"options":node.get_meta("armor_construction_options",{}),"condition":node.get_meta("armor_surface_condition",1.0),"quality":node.get_meta("armor_workmanship",1.0),"seed":node.get_meta("armor_seed",0)}
		node=node.get_parent()
	return {}

static func _role_material(node:Node,key:String,fallback:Material,fallback_id:String)->Dictionary:
	while node!=null:
		if node.has_meta("armor_material_roles"):
			var roles:Dictionary=node.get_meta("armor_material_roles",{});var id:String=str(roles.get(key,fallback_id))
			if not roles.has(key):return {"material":fallback,"id":fallback_id}
			return {"material":Materials.make(id,float(node.get_meta("armor_surface_condition",1.0)),int(node.get_meta("armor_seed",0)),float(node.get_meta("armor_workmanship",1.0))),"id":id}
		node=node.get_parent()
	return {"material":fallback,"id":fallback_id}

static func _option(node:Node,id:String,fallback:bool)->bool:
	var options:Dictionary=_settings(node).get("options",{})
	var value=options.get(id,fallback)
	return bool(value.get("enabled",fallback)) if value is Dictionary else bool(value)

static func _default_shell(id: String) -> String:
	return {"armor_cloth":"cotton","armor_padded":"heavy_fabric","armor_leather":"leather","armor_bone_chitin":"chitin","armor_metal_plated":"steel","armor_light_manufactured":"composite","armor_heavy_manufactured":"composite","armor_cold_weather":"wool","armor_chemical":"rubber","armor_radiation":"heavy_fabric","armor_cave":"heavy_fabric","armor_diving":"rubber","armor_crystal_field":"composite","armor_alien_contamination":"rubber"}.get(id,"heavy_fabric")

static func _build_torso_protection(parent:Node3D,id:String,rows:Array,seg:int,material:Material,material_id:String,trim:Material,trim_id:String,coverage:float,outer:float) -> void:
	if id in ["armor_light_manufactured","armor_heavy_manufactured","armor_crystal_field"]:
		_build_modern_carrier(parent,id,rows,seg,material,material_id,outer)
		return
	var settings:Dictionary=_settings(parent)
	var profile:String=str(settings.get("profile_id",""))
	var params:Dictionary=settings.get("parameters",{})
	var layers: int = clampi(int(params.get("plate_count",6 if profile=="heavy_segmented" else 4)),2,8) if id in ["armor_bone_chitin","armor_metal_plated"] else 2
	var ymin: float = 1.01 + (1.0-coverage)*.18
	var ymax: float = 1.465 if profile=="heavy_segmented" else 1.435
	for back in [false,true]:
		for i in range(layers):
			var y0: float = lerpf(ymin,ymax,float(i)/layers)
			var y1: float = lerpf(ymin,ymax,float(i+1)/layers)+(.032 if profile=="heavy_segmented" else .014)
			var plate_rows: Array = []
			for j in range(5):
				var yy: float = lerpf(y0,y1,float(j)/4.0)
				var radii: Vector2 = _radii_at(rows,yy)
				plate_rows.append([yy,radii.x+.008,radii.y+.008+(.012*sin(float(j)*PI/4.0) if profile=="heavy_segmented" else 0.0)])
			var center: float = PI*.5 if back else PI*1.5
			var span: float = .97 if id == "armor_heavy_manufactured" else .88
			var name_prefix: String = "Back" if back else "Front"
			if id=="armor_metal_plated" and (profile in ["wood","stone"] or material_id in ["hardwood","softwood","dense_hardwood","flexible_wood","bamboo","stone","granite","basalt","slate","sandstone","limestone","quartzite"]):
				var columns:int=5 if profile=="wood" or material_id in ["hardwood","softwood","dense_hardwood","flexible_wood","bamboo"] else 3
				for column in columns:
					var mid:float=center+(float(column)-(columns-1)*.5)*(span*1.8/columns)
					_shell_patch(parent,name_prefix+("WoodenSplintPlate" if columns==5 else "StoneSlabPlate"),plate_rows,3 if columns==5 else 5,mid-span*.82/columns,mid+span*.82/columns,.006 if columns==5 else .011,material,"torso",material_id)
			elif id=="armor_bone_chitin" and (material_id in ["bone","horn","antler"] or profile=="bone" or (profile=="mixed_scavenger" and i%2==0)):
				for column in range(2):
					var mid:float=center+(float(column)-.5)*span*.91
					var bone_rows:Array=plate_rows.duplicate(true)
					for ri in bone_rows.size():
						var t:float=float(ri)/(bone_rows.size()-1);var relief:float=.002+.006*sin(t*PI)+.0015*sin(t*TAU+column+i)
						bone_rows[ri][1]+=relief;bone_rows[ri][2]+=relief
						bone_rows[ri].append(([.42,.78,.95,1.0,.66] if (column+i)%2==0 else [.57,.95,1.0,.82,.46])[ri])
					var bone_panel:MeshInstance3D=_shell_patch(parent,name_prefix+"CarvedBonePanel_%d_%d"%[i,column],bone_rows,12,mid-span*.43,mid+span*.43,.005,material,"torso",material_id)
					bone_panel.set_meta("material_construction","carved_bone_panel")
					if profile=="mixed_scavenger":bone_panel.material_override=Materials.make("bone",float(settings.get("condition",1.0)),int(settings.get("seed",0)),float(settings.get("quality",1.0)));bone_panel.set_meta("material_id","bone")
			elif id=="armor_bone_chitin":
				var lamella_columns:int=2 if profile=="alien_shell" else 3
				for column in range(lamella_columns):
					var mid:float=center+(float(column)-(lamella_columns-1)*.5)*(span*1.8/lamella_columns)
					var lamella_rows:Array=plate_rows.duplicate(true)
					for ri in range(lamella_rows.size()):
						var relief:float=.003*float(column%2)+(.010 if profile=="alien_shell" else .004)*(1.0-float(ri)/float(lamella_rows.size()-1))
						lamella_rows[ri][1]+=relief;lamella_rows[ri][2]+=relief
						lamella_rows[ri].append(([.3,.76,1.0,.92,.72] if profile=="alien_shell" else [.65,.9,1.0,.98,.86])[ri])
						lamella_rows[ri][2]+=(.018 if profile=="alien_shell" else .009)*sin(float(ri)*PI/4.0)
					_shell_patch(parent,name_prefix+"ChitinLamella_%d_%d"%[i,column],lamella_rows,10,mid-span*.84/lamella_columns,mid+span*.84/lamella_columns,.004,material,"torso",material_id)
			else:
				_shell_patch(parent,name_prefix+"ProtectiveSegment_%d"%i,plate_rows,maxi(seg/2,10),center-span,center+span,.004,material,"torso",material_id)
			for edge_angle in [center-span+.08,center+span-.08]:
				var rr:Vector2=_radii_at(rows,(y0+y1)*.5)
				_fitting(parent,"snap",Vector3(cos(edge_angle)*(rr.x+.01),(y0+y1)*.5,sin(edge_angle)*(rr.y+.01)),Vector3.ONE*.5,material,"torso",material_id,-edge_angle-PI*.5)
	# Wide fitted side straps join front and back panels over the actual underlayer.
	for yy in [1.13,1.29]:
		var r:Vector2=_radii_at(rows,yy)
		for side_angle in [0.0,PI]:
			_shell_patch(parent,"SideRetentionWebbing",[[yy-.017,r.x+.003,r.y+.003],[yy+.017,r.x+.003,r.y+.003]],10,side_angle-.74,side_angle+.74,.002,trim,"torso",trim_id)

static func _build_arm(root:Node3D,side:float,seg:int,outer:float,plated:bool,heavy:bool,quilt:bool,sealed:bool,base:Material,base_id:String,shell:Material,shell_id:String,trim:Material,trim_id:String,hardware:Material,seed_value:int,style:String) -> void:
	var name_side:String="Left" if side<0 else "Right"
	var shoulder:=Vector3(side*.208,1.445,0)
	var elbow:=Vector3(side*.365,1.16,.008)
	var wrist:=Vector3(side*.416,.941,-.006)
	var arm := _pivot(root,name_side+"Shoulder",shoulder,elbow)
	var upper_len:float=shoulder.distance_to(elbow)
	_add_loft(arm,"UpperSleeve",[[-.035,.014+outer*.15,.017+outer*.15],[-.015,.05+outer*.65,.055+outer*.65],[0,.068+outer,.072+outer],[upper_len*.14,.070+outer,.073+outer],[upper_len*.42,.063+outer*.8,.066+outer*.8],[upper_len*.76,.051+outer*.7,.054+outer*.7],[upper_len,.047+outer*.7,.051+outer*.7]],seg,base,"arms",base_id,.003,seed_value+13,quilt)
	# Sleeve root extends beneath the torso shoulder instead of exposing a cut-off ring.
	var shoulder_seam:=PackedVector3Array()
	for sj in range(17):
		var sa:float=PI*.12+float(sj)/16*PI*.76
		shoulder_seam.append(Vector3(cos(sa)*(.069+outer),.014+sin(sa)*.012,sin(sa)*(.073+outer)))
	_curve(arm,"ShoulderTailoringSeam",shoulder_seam,.00065,base,"arms",base_id,4)
	var forearm := _pivot(arm,name_side+"Elbow",Vector3(0,upper_len,0),Vector3(0,upper_len,0)+arm.basis.inverse()*(wrist-elbow))
	var lower_len:float=elbow.distance_to(wrist)
	var forearm_rows:Array=[[-.018,.047+outer*.7,.051+outer*.7],[0,.049+outer*.7,.053+outer*.7],[lower_len*.22,.050+outer*.7,.054+outer*.7],[lower_len*.5,.045+outer*.65,.049+outer*.65],[lower_len*.82,.036+outer*.6,.040+outer*.6],[lower_len,.034+outer*.6,.038+outer*.6]]
	if plated or sealed:forearm_rows=[[-.018,.051+outer,.055+outer],[0,.054+outer,.057+outer],[lower_len*.2,.055+outer,.058+outer],[lower_len*.5,.049+outer,.052+outer],[lower_len*.82,.039+outer,.042+outer],[lower_len,.037+outer,.039+outer]]
	_add_loft(forearm,"ForearmSleeve",forearm_rows,seg,base,"arms",base_id,.0025,seed_value+19,quilt)
	_add_loft(forearm,"FlexibleElbowGusset",[[-.045,.043+outer*.7,.048+outer*.7],[-.029,.050+outer*.7,.054+outer*.7],[-.008,.051+outer*.7,.055+outer*.7],[.016,.050+outer*.7,.054+outer*.7],[.037,.048+outer*.7,.052+outer*.7]],seg,base,"arms",base_id,.002,seed_value+7,false)
	if quilt:
		var stitch_spacing:float=clampf(float(_settings(root).get("parameters",{}).get("quilt_spacing",.078)),.035,.16)
		for qi in range(8):
			var yy:float=fposmod(.89,stitch_spacing)+float(qi)*stitch_spacing
			if yy<.025 or yy>upper_len*.9:continue
			var radius:float=lerpf(.070+outer,.047+outer*.7,yy/upper_len)+.0005
			_ring(arm,"SleeveQuiltStitch",Vector3(0,yy,0),radius,radius+.003,.0005,base,"arms",base_id,seg)
	_ring(forearm,"WristCuff",Vector3(0,lower_len-.013,0),.037+outer*.6,.041+outer*.6,.002,trim,"arms",trim_id,seg)
	if (plated and style!="armor_light_manufactured") or _option(root,"shoulder_guards",false) or _option(root,"extra_shoulder_plates",false):
		var outside:float=PI if side>0 else 0.0
		_add_loft(arm,"ShoulderCarrierPadding",[[-.02,.018+outer*.2,.022+outer*.2],[.005,.068+outer,.071+outer],[.03,.080+outer,.081+outer],[.073,.076+outer,.077+outer],[.125,.068+outer,.069+outer]],seg,base,"arms",base_id,0.0,0,false)
		_shell_patch(arm,"ShoulderGuard",[[-.008,.035+outer*.65,.04+outer*.65,.6],[.025,.086+outer,.087+outer,.92],[.075,.082+outer,.083+outer,1.0],[.13,.072+outer,.073+outer,.8]],maxi(seg,16),outside-1.9,outside+1.9,.003,shell,"arms",shell_id)
		_shell_patch(forearm,"ForearmGuard",[[.015,.058+outer,.061+outer,.7],[lower_len*.4,.055+outer,.058+outer,1.0],[lower_len*.85,.045+outer,.048+outer,.76]],maxi(seg/2,10),PI*.86,PI*1.98,.004,shell,"arms",shell_id)
		_shell_patch(forearm,"GuardRetentionWebbing",[[lower_len*.23,.058+outer,.061+outer],[lower_len*.32,.057+outer,.06+outer]],seg,0,TAU,.002,trim,"arms",trim_id)
	if _option(root,"extra_shoulder_plates",false):
		var outside:float=PI if side>0 else 0.0
		_shell_patch(arm,"ExtraOverlappingShoulderPlate",[[.08,.083+outer,.084+outer],[.13,.078+outer,.079+outer],[.19,.069+outer,.072+outer]],16,outside-1.75,outside+1.75,.004,shell,"arms",shell_id)
	if style=="armor_light_manufactured":
		_shell_patch(forearm,"LowProfileForearmInsert",[[.055,.058+outer,.061+outer],[.105,.054+outer,.058+outer],[.16,.048+outer,.052+outer]],10,PI*1.22,PI*1.78,.002,shell,"arms",shell_id)
	if heavy:
		for section in range(2):
			var y0:float=.115+float(section)*.065
			var rr:float=.077-float(section)*.008+outer
			_shell_patch(arm,"OverlappingUpperArmProtection",[[y0,rr+.006,rr+.008],[y0+.075,rr-.002,rr]],14,(PI if side>0 else 0.0)-1.85,(PI if side>0 else 0.0)+1.85,.004,shell,"arms",shell_id)
	if _option(root,"reinforced_joints",_option(root,"joint_reinforcement",false)):
		var reinforcement:Dictionary=_role_material(root,"reinforced_joints",trim,trim_id)
		_shell_patch(forearm,"ReinforcedElbowPanel",[[-.015,.064+outer,.067+outer],[.035,.067+outer,.071+outer],[.09,.058+outer,.063+outer]],12,PI*1.18,PI*1.82,.003,reinforcement.material,"arms",reinforcement.id)
	var glove_role:Dictionary=_role_material(root,"gloves",base if sealed else trim,base_id if sealed else trim_id);var glove_material:Material=glove_role.material;var glove_id:String=glove_role.id
	# Gloves include shaped palm, four distinct fingers and opposable thumb.
	var hand:=Node3D.new();hand.name=name_side+"Glove";hand.position=Vector3(0,lower_len-.004,0);hand.scale=Vector3(1.12,1.07,1.12);forearm.add_child(hand)
	_add_loft(hand,"GlovePalm",[[0,.038+outer*.3,.025],[.025,.04,.027],[.071,.037,.024],[.092,.032,.021]],maxi(seg,16),glove_material,"hands",glove_id,.0008,seed_value,false)
	if plated and style!="armor_light_manufactured":
		_shell_patch(hand,"GauntletBackplate",[[.008,.042,.03],[.049,.043,.031],[.086,.035,.025]],12,PI*1.16,PI*1.84,.002,shell,"hands",shell_id)
	for i in range(4):
		var x:float=(float(i)-1.5)*.0175
		var finger:=Node3D.new();finger.name="Finger_%d"%i;finger.position=Vector3(x,.079,0);hand.add_child(finger)
		var length:float=[.057,.07,.067,.052][i]
		_add_loft(finger,"FingerShell",[[0,.009,.018],[length*.4,.009,.015],[length*.8,.0075,.012],[length,.003,.006]],8,glove_material,"hands",glove_id,0.0,0,false)
		if plated and style!="armor_light_manufactured":
			_shell_patch(finger,"ArticulatedFingerGuard",[[.005,.011,.019],[length*.35,.011,.017],[length*.65,.009,.014]],6,PI*1.16,PI*1.84,.0015,shell,"hands",shell_id)
	var thumb:=Node3D.new();thumb.name="Thumb";thumb.position=Vector3(-side*.033,.027,-.002);thumb.rotation.z=side*.6;hand.add_child(thumb)
	_add_loft(thumb,"ThumbShell",[[0,.014,.02],[.035,.012,.016],[.057,.005,.008]],10,glove_material,"hands",glove_id,0.0,0,false)
	if sealed:
		_shell_patch(hand,"SealedGloveGaiter",[[-.022,.041+outer*.3,.03],[.008,.042+outer*.3,.031],[.026,.041,.03]],seg,0,TAU,.002,base,"hands",base_id)

static func _build_leg(root:Node3D,side:float,seg:int,outer:float,plated:bool,heavy:bool,quilt:bool,sealed:bool,base:Material,base_id:String,shell:Material,shell_id:String,trim:Material,trim_id:String,rubber:Material,seed_value:int,style:String) -> void:
	var name_side:String="Left" if side<0 else "Right"
	var hip:=Vector3(side*.098,.94,0)
	var knee:=Vector3(side*.105,.52,-.004)
	var ankle:=Vector3(side*.108,.115,.004)
	var leg:=_pivot(root,name_side+"Hip",hip,knee)
	var upper_len:float=hip.distance_to(knee)
	_add_loft(leg,"TrouserThigh",[[0,.071+outer*.5,.09+outer*.5],[upper_len*.12,.083+outer*.7,.102+outer*.7],[upper_len*.3,.092+outer,.104+outer],[upper_len*.55,.083+outer,.094+outer],[upper_len*.8,.067+outer,.077+outer],[upper_len,.06+outer,.069+outer]],seg,base,"legs",base_id,.004,seed_value+31,quilt)
	var shin:=_pivot(leg,name_side+"Knee",Vector3(0,upper_len,0),Vector3(0,upper_len,0)+leg.basis.inverse()*(ankle-knee))
	var lower_len:float=knee.distance_to(ankle)
	_add_loft(shin,"TrouserShin",[[0,.067+outer,.074+outer],[lower_len*.2,.073+outer,.079+outer],[lower_len*.43,.065+outer,.07+outer],[lower_len*.7,.049+outer,.053+outer],[lower_len,.041+outer,.044+outer]],seg,base,"legs",base_id,.003,seed_value+43,quilt)
	_add_loft(shin,"FlexibleKneeGusset",[[-.035,.058+outer,.066+outer],[-.015,.067+outer,.075+outer],[.018,.068+outer,.077+outer],[.043,.066+outer,.074+outer]],seg,base,"legs",base_id,.002,seed_value+9,false)
	_ring(shin,"AnkleCuff",Vector3(0,lower_len-.02,0),.045+outer,.048+outer,.0025,trim,"legs",trim_id,seg)
	if plated and style!="armor_light_manufactured":
		# Stable limb -Z points to the character front. of local downward limb corresponds to the front of the character.
		_shell_patch(leg,"ThighProtection",[[.08,.091+outer,.108+outer,.8],[.19,.093+outer,.105+outer,1.0],[.31,.079+outer,.09+outer,.68]],maxi(seg/2,10),PI*1.12,PI*1.88,.004,shell,"legs",shell_id)
		_shell_patch(shin,"KneeShinProtection",[[-.025,.072+outer,.08+outer,.5],[.04,.076+outer,.083+outer,1.0],[.18,.068+outer,.075+outer,.9],[.29,.055+outer,.061+outer,.64]],maxi(seg/2,10),PI*1.15,PI*1.85,.004,shell,"legs",shell_id)
		_shell_patch(shin,"ShinRetentionWebbing",[[.145,.07+outer,.077+outer],[.168,.068+outer,.075+outer]],seg,0,TAU,.002,trim,"legs",trim_id)
	if style=="armor_light_manufactured":
		_shell_patch(shin,"FlexibleKneeInsert",[[-.025,.071+outer,.079+outer],[.025,.075+outer,.083+outer],[.085,.072+outer,.079+outer]],12,PI*1.22,PI*1.78,.002,shell,"legs",shell_id)
	if _option(root,"reinforced_joints",_option(root,"joint_reinforcement",false)):
		var reinforcement:Dictionary=_role_material(root,"reinforced_joints",trim,trim_id)
		_shell_patch(shin,"ReinforcedKneePanel",[[-.02,.074+outer,.081+outer],[.03,.077+outer,.085+outer],[.095,.073+outer,.081+outer]],12,PI*1.18,PI*1.82,.003,reinforcement.material,"legs",reinforcement.id)
	var boot_role:Dictionary=_role_material(root,"boots",trim,trim_id);var boot_material:Material=boot_role.material;var boot_id:String=boot_role.id
	# Boots are shaped in body axes and then transformed into the ankle pivot.
	var boot:=Node3D.new();boot.name=name_side+"Boot";shin.add_child(boot)
	boot.transform=Transform3D((leg.basis*shin.basis).inverse(),Vector3(0,lower_len,0));boot.scale=Vector3(1.13,1.0,1.1)
	var boot_rows:Array=[[ -.095,.055,.126,-.047],[-.077,.06,.13,-.047],[-.035,.057,.125,-.05],[.0,.048,.085,-.018],[.055,.047,.055,.003],[.115,.052,.055,.006]]
	_add_loft(boot,"ShapedBootUpper",boot_rows,seg,boot_material,"feet",boot_id,.001,seed_value,false)
	_add_loft(boot,"RubberSole",[[-.112,.058,.129,-.047],[-.096,.061,.132,-.047],[-.079,.06,.13,-.047]],seg,rubber,"feet","rubber",0.0,0,false)
	if plated and style!="armor_light_manufactured":
		_add_loft(boot,"ArmoredToeCap",[[-.077,.059,.084,-.1],[-.044,.061,.087,-.1],[-.017,.052,.076,-.095]],seg,shell,"feet",shell_id,0.0,0,false)
	for j in range(4):
		var yy:float=.018+float(j)*.021
		_curve(boot,"BootLace",PackedVector3Array([Vector3(-.026,yy,-.055),Vector3(.026,yy+.01,-.055)]),.0015,rubber,"feet","rubber",5)
	if sealed:_ring(boot,"BootSeal",Vector3(0,.106,.006),.055,.059,.004,rubber,"feet","rubber",seg)

static func _build_head(root:Node3D,id:String,seg:int,outer:float,shell:Material,shell_id:String,trim:Material,trim_id:String,hardware:Material,rubber:Material) -> void:
	var head:=Node3D.new();head.name="HeadAssembly";root.add_child(head)
	var head_role:Dictionary=_role_material(root,"head",shell,shell_id);shell=head_role.material;shell_id=head_role.id
	var soft:bool=id in ["armor_cloth","armor_padded","armor_leather","armor_cold_weather","armor_chemical","armor_radiation","armor_alien_contamination","armor_diving"]
	var rr:float=.006+outer*.45
	var rows:Array=[[1.535,.071+rr,.072+rr],[1.58,.097+rr,.087+rr],[1.64,.108+rr,.098+rr],[1.705,.103+rr,.097+rr],[1.765,.076+rr,.079+rr],[1.793,.034,.038],[1.802,.004,.004]]
	if soft and not _option(root,"hood",true):
		_shell_patch(head,"TailoredCloseCap",[[1.655,.108+rr,.1+rr],[1.71,.106+rr,.1+rr],[1.76,.08+rr,.08+rr],[1.8,.008,.008]],maxi(seg,24),0,TAU,.002,shell,"head",shell_id)
		_ring(head,"CapBoundHem",Vector3(0,1.655,0),.108+rr,.1+rr,.002,trim,"head",trim_id,seg)
	elif soft:
		var hood_rows:Array=[[1.535,.071+rr,.072+rr],[1.56,.086+rr,.081+rr],[1.59,.1+rr,.092+rr],[1.635,.108+rr,.099+rr],[1.68,.107+rr,.1+rr],[1.715,.101+rr,.096+rr],[1.742,.092+rr,.09+rr],[1.763,.076+rr,.077+rr],[1.785,.052+rr,.056+rr],[1.801,.025,.029],[1.806,.004,.004]]
		var cuts:Array=[.19,.43,.64,.76,.72,.55,.29,.08,.015,.01,.01]
		_shell_patch(head,"TailoredHood",hood_rows,maxi(seg,28),PI*1.83,PI*3.17,.003,shell,"head",shell_id,cuts)
		var binding:=PackedVector3Array()
		for i in range(8):
			var a:float=PI*1.5+float(cuts[i]);var row:Array=hood_rows[i]
			binding.append(Vector3(cos(a)*float(row[1]),float(row[0]),sin(a)*float(row[2])))
		for i in range(7,-1,-1):
			var a:float=PI*1.5-float(cuts[i]);var row:Array=hood_rows[i]
			binding.append(Vector3(cos(a)*float(row[1]),float(row[0]),sin(a)*float(row[2])))
		binding.append(binding[0])
		_curve(head,"RoundedBoundFaceOpening",binding,.0045,trim,"head",trim_id,6)
	elif id in ["armor_light_manufactured","armor_heavy_manufactured","armor_crystal_field"]:
		var modern_rows:Array=[[1.69,.111+rr,.102+rr],[1.735,.105+rr,.1+rr],[1.776,.077+rr,.079+rr],[1.804,.036,.041],[1.812,.004,.004]]
		_shell_patch(head,"ModernHelmetCap",modern_rows,seg,0,TAU,.005,shell,"head",shell_id)
		_shell_patch(head,"HelmetTempleRearProtection",[[1.6,.099+rr,.089+rr],[1.645,.115+rr,.101+rr],[1.69,.111+rr,.102+rr]],seg,PI*1.84,PI*3.16,.005,shell,"head",shell_id)
		_curve(head,"HelmetRetentionWebbing",PackedVector3Array([Vector3(-.112-rr,1.68,0),Vector3(-.075,1.56,-.052),Vector3(0,1.535,-.075),Vector3(.075,1.56,-.052),Vector3(.112+rr,1.68,0)]),.004,trim,"head",trim_id,5)
		if id=="armor_heavy_manufactured":
			var visor:StandardMaterial3D=Materials.make("glass",1.0,0).duplicate();visor.albedo_color=Color(.15,.2,.21,.5);visor.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA;visor.roughness=.22
			_shell_patch(head,"HeavyFaceguard",[[1.57,.099,.11],[1.63,.119,.131],[1.699,.115,.125]],14,PI*1.24,PI*1.76,.003,visor,"head","glass")
	elif id=="armor_bone_chitin":
		var biological_profile:String=str(_settings(root).get("profile_id","bone"))
		_shell_patch(head,"BiologicalHelmetLining",rows.slice(2),seg,0,TAU,.003,trim,"head",trim_id)
		var count:int=5 if biological_profile=="alien_shell" else 6
		for panel in count:
			var a:float=TAU*float(panel)/count
			var panel_rows:Array=rows.slice(2).duplicate(true)
			for ri in panel_rows.size():
				panel_rows[ri][1]+=.004;panel_rows[ri][2]+=.006
				if biological_profile=="alien_shell":panel_rows[ri][2]+=.017*sin(float(ri)*PI/(panel_rows.size()-1));panel_rows[ri][0]+=.012*float(ri)/(panel_rows.size()-1)
				panel_rows[ri].append(.84 if ri<3 else .92)
			_shell_patch(head,"BiologicalCrownPlate_%d"%panel,panel_rows,8,a-PI/count,a+PI/count,.004,shell,"head",shell_id)
		for side in [-1.0,1.0]:
			var mid:float=PI if side<0 else 0.0
			_shell_patch(head,"BiologicalTempleGuard",[[1.565,.09+rr,.084+rr,.5],[1.61,.111+rr,.099+rr,1.0],[1.67,.116+rr,.104+rr,.9]],10,mid-.65,mid+.65,.004,shell,"head",shell_id)
		_curve(head,"HelmetChinStrap",PackedVector3Array([Vector3(-.107-rr,1.655,0),Vector3(-.081,1.55,-.055),Vector3(0,1.526,-.073),Vector3(.081,1.55,-.055),Vector3(.107+rr,1.655,0)]),.004,trim,"head",trim_id,6)
	else:
		_shell_patch(head,"ProtectiveHelmetShell",rows.slice(2),seg,0,TAU,.005,shell,"head",shell_id)
		_shell_patch(head,"HelmetRearGuard",rows.slice(0,3),seg,PI*1.92,PI*3.08,.004,shell,"head",shell_id)
		_ring(head,"HelmetRim",Vector3(0,1.64,0),.113+rr,.103+rr,.004,trim,"head",trim_id,seg)
		_curve(head,"HelmetChinStrap",PackedVector3Array([Vector3(-.107-rr,1.655,0),Vector3(-.081,1.55,-.055),Vector3(0,1.526,-.073),Vector3(.081,1.55,-.055),Vector3(.107+rr,1.655,0)]),.005,trim,"head",trim_id,6)
	if id in ["armor_chemical","armor_radiation","armor_alien_contamination","armor_diving"] and _option(root,"respiratory_interface",true):
		if id=="armor_diving":
			_patch(head,"DivingMouthpieceHousing",Vector3(0,1.585,-.104),Vector3(.047,.037,.032),rubber,"head","rubber")
			_curve(head,"BreathingInterfaceHose",PackedVector3Array([Vector3(.019,1.58,-.105),Vector3(.08,1.56,-.11),Vector3(.16,1.49,-.07),Vector3(.18,1.43,.06),Vector3(.12,1.34,.2)]),.007,rubber,"head","rubber",8)
		else:
			_fitting(head,"respirator",Vector3(0,1.588,-.088),Vector3.ONE,rubber,"head","rubber")
			var fitting:Node3D=head.get_node("Respirator")
			var right_socket:Vector3=_closest_fitting_vertex(fitting,Vector3(.065,1.602,-.075))
			var left_socket:Vector3=_closest_fitting_vertex(fitting,Vector3(-.065,1.602,-.075))
			_curve(head,"RespiratorRetentionStrap",PackedVector3Array([right_socket,Vector3(.11+rr,1.62,0),Vector3(.06,1.64,.085+rr),Vector3(0,1.64,.102+rr),Vector3(-.06,1.64,.085+rr),Vector3(-.11-rr,1.62,0),left_socket]),.004,rubber,"head","rubber",6)
		# Curved tinted face lens and seated surround. A visual mask, not equipment instructions.
		var glass:StandardMaterial3D=Materials.make("glass",1.0,0).duplicate()
		glass.albedo_color=Color(.12,.2,.21,.48);glass.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA;glass.roughness=.2
		# The visor meets the actual hood boundary; empty head preview must not create false seal gaps.
		var visor_rows:Array=[[1.535,.071+rr,.072+rr,.19/.8],[1.56,.086+rr,.081+rr,.43/.8],[1.59,.1+rr,.092+rr,.64/.8],[1.635,.108+rr,.099+rr,.76/.8],[1.68,.107+rr,.1+rr,.72/.8],[1.715,.101+rr,.096+rr,.55/.8],[1.742,.092+rr,.09+rr,.29/.8],[1.763,.076+rr,.077+rr,.08/.8]]
		_shell_patch(head,"FaceLens",visor_rows,maxi(seg/2,16),PI*1.5-.8,PI*1.5+.8,.002,glass,"head","glass")
		_curve(head,"MaskRetention",PackedVector3Array([Vector3(-.098,1.65,-.018),Vector3(-.07,1.65,-.097),Vector3(0,1.65,-.116),Vector3(.07,1.65,-.097),Vector3(.098,1.65,-.018)]),.004,rubber,"head","rubber",6)
	if id=="armor_cave":
		_patch(head,"HelmetLampHousing",Vector3(0,1.715,-.104),Vector3(.064,.042,.027),rubber,"head","rubber")
		_patch(head,"HelmetLampLens",Vector3(0,1.715,-.12),Vector3(.047,.027,.004),hardware,"head","steel")

static func _carrier_details(root:Node3D,id:String,outer:float,trim:Material,trim_id:String,hardware:Material,torso_rows:Array) -> void:
	var parent:Node3D=root.get_node("TorsoAssembly")
	for side in [-1.0,1.0]:
		var strap:=PackedVector3Array()
		var sx:float=side*.12
		var heights:Array=[1.055,1.18,1.3,1.42,1.47,1.49]
		for yy in heights:strap.append(_torso_surface(torso_rows,sx,yy,-1.0,.003))
		var top_y:float=1.51
		for ri in range(torso_rows.size()-1):
			if float(torso_rows[ri][1])>=absf(sx) and float(torso_rows[ri+1][1])<absf(sx):
				top_y=lerpf(float(torso_rows[ri][0]),float(torso_rows[ri+1][0]),inverse_lerp(float(torso_rows[ri][1]),float(torso_rows[ri+1][1]),absf(sx)))
		strap.append(Vector3(sx,top_y+.003,0))
		for hi in range(heights.size()-1,-1,-1):strap.append(_torso_surface(torso_rows,sx,heights[hi],1.0,.003))
		var webbing:Material=Materials.make("heavy_fabric",1.0,0) if id in ["armor_light_manufactured","armor_heavy_manufactured","armor_crystal_field"] else trim
		_ribbon(parent,"CarrierShoulderWebbing",strap,.044 if id in ["armor_light_manufactured","armor_heavy_manufactured","armor_crystal_field"] else .029,.003,webbing,"torso","heavy_fabric" if id in ["armor_light_manufactured","armor_heavy_manufactured","armor_crystal_field"] else trim_id)
		_fitting(parent,"buckle",_torso_surface(torso_rows,sx,1.35,-1.0,.008),Vector3.ONE*.75,hardware,"torso","steel")
	var bulk:float=.075 if id=="armor_heavy_manufactured" else .04
	_patch(parent,"BackCarrierPanel",Vector3(0,1.26,.14+outer+bulk*.5),Vector3(.27,.31,bulk),Materials.make("heavy_fabric",1.0,0) if id in ["armor_light_manufactured","armor_heavy_manufactured","armor_crystal_field"] else trim,"torso","heavy_fabric" if id in ["armor_light_manufactured","armor_heavy_manufactured","armor_crystal_field"] else trim_id)
	if id in ["armor_radiation","armor_alien_contamination","armor_crystal_field"]:
		var mount:Vector3=_torso_surface(torso_rows,.10,1.2,-1.0,0.0)
		_patch(parent,"MonitorCarrierClip",mount+Vector3(0,0,-.01),Vector3(.075,.11,.032),trim,"torso",trim_id)
		_patch(parent,"SealedMonitoringHousing",mount+Vector3(0,0,-.033),Vector3(.058,.083,.024),hardware,"torso","steel")
	if id=="armor_crystal_field":
		var crystal:Material=Materials.make("quartz",1.0,0)
		for side in [-1.0,1.0]:
			var mount:Vector3=_torso_surface(torso_rows,side*.095,1.31,-1.0,0.0)
			_patch(parent,"CrystalInterfaceFrame",mount+Vector3(0,0,-.018),Vector3(.065,.12,.052),hardware,"torso","steel")
			var inset:MeshInstance3D=_add_loft(parent,"InactiveCrystalInterface",[[1.265,.019,.012],[1.305,.024,.015],[1.35,.016,.011]],6,crystal,"torso","quartz",0.0,0,false)
			inset.position=Vector3(side*.095,0,mount.z-.046)
			inset.set_meta("crystal_effect","unconfigured")
	if id=="armor_diving" and _option(root,"buoyancy_modules",true):
		for side in [-1.0,1.0]:
			_patch(parent,"BuoyancyEquipmentInterface",Vector3(side*.19,1.23,.02),Vector3(.07,.3,.19),trim,"torso",trim_id)
			_fitting(parent,"buckle",Vector3(side*.12,1.15,-.15-outer),Vector3.ONE,hardware,"torso","steel")

static func _sewn_chest_pocket(parent:Node3D,rows:Array,side:float,material:Material,material_id:String,trim:Material,trim_id:String,hardware:Material)->void:
	var x:float=side*.10;var y:float=1.285;var r:Vector2=_radii_at(rows,y)
	var seat:Vector3=_torso_surface(rows,x,y,-1.0,.001)
	var normal:=Vector3(x/(r.x*r.x),0,seat.z/(r.y*r.y)).normalized()
	var holder:=Node3D.new();holder.name="ChestPocketAssembly"+("Left" if side<0 else "Right");parent.add_child(holder)
	holder.position=seat;holder.basis=Basis(Vector3(-normal.z,0,normal.x),Vector3.UP,-normal)
	_patch(holder,"SewnChestPocket",Vector3(0,0,-.007),Vector3(.102,.123,.019),material,"torso",material_id)
	_patch(holder,"PocketFlap",Vector3(0,.053,-.017),Vector3(.11,.032,.009),material,"torso",material_id)
	for sx in [-.043,.043]:
		_curve(holder,"PocketInsetStitch",PackedVector3Array([Vector3(sx,.042,-.018),Vector3(sx,-.047,-.018),Vector3(0,-.053,-.019)]),.0008,trim,"torso",trim_id,4)
	_fitting(holder,"snap",Vector3(0,.048,-.024),Vector3.ONE*.5,hardware,"torso","steel")
	holder.set_meta("surface_seated",true)

static func _sewn_belt_pouch(parent:Node3D,rows:Array,side:float,material:Material,material_id:String,hardware:Material)->void:
	var x:float=side*.125;var y:float=1.005
	var radii:Vector2=_radii_at(rows,y)
	var seat:Vector3=_torso_surface(rows,x,y,-1.0,.002)
	var outward:=Vector3(x/(radii.x*radii.x),0,seat.z/(radii.y*radii.y)).normalized()
	var holder:=Node3D.new();holder.name="BeltPouchAssembly"+("Left" if side<0 else "Right");parent.add_child(holder)
	# Local -Z points outward; local X follows the belt tangent.
	holder.basis=Basis(Vector3(-outward.z,0,outward.x),Vector3.UP,-outward);holder.position=seat
	_patch(holder,"SewnPouchGusset",Vector3(0,-.053,-.026),Vector3(.104,.145,.058),material,"torso",material_id)
	_patch(holder,"OverlappingPouchFlap",Vector3(0,.012,-.042),Vector3(.111,.046,.019),material,"torso",material_id)
	for sx in [-.036,.036]:
		var loop:=PackedVector3Array([Vector3(sx,-.02,.001),Vector3(sx,.014,.001)])
		for i in range(13):
			var a:float=PI*float(i)/12;loop.append(Vector3(sx,.021+sin(a)*.007,-.006+cos(a)*.007))
		loop.append(Vector3(sx,-.018,-.013))
		_ribbon(holder,"PouchBeltRetentionLoop",loop,.014,.0025,material,"torso",material_id)
		_curve(holder,"PouchSideSeam",PackedVector3Array([Vector3(sx,-.11,-.05),Vector3(sx,-.05,-.056),Vector3(sx,.001,-.05)]),.0009,material,"torso",material_id,4)
	_curve(holder,"PouchFlapBoundEdge",PackedVector3Array([Vector3(-.046,-.009,-.052),Vector3(0,-.013,-.055),Vector3(.046,-.009,-.052)]),.0011,material,"torso",material_id,4)
	_fitting(holder,"snap",Vector3(0,-.006,-.055),Vector3.ONE*.65,hardware,"torso","steel")
	holder.set_meta("surface_seated",true);holder.set_meta("seat_point",[seat.x,seat.y,seat.z]);holder.set_meta("retention_loops",2)

static func set_preview_pose(root:Node3D,pose_id:int) -> void:
	for side in ["Left","Right"]:
		var shoulder:Node3D=root.get_node_or_null(side+"Shoulder")
		var hip:Node3D=root.get_node_or_null(side+"Hip")
		if shoulder:
			shoulder.transform=shoulder.get_meta("rest_transform")
			var elbow:Node3D=shoulder.get_node_or_null(side+"Elbow")
			if elbow:elbow.transform=elbow.get_meta("rest_transform")
			if pose_id==1:
				shoulder.basis=Basis(Vector3.RIGHT,.48)*shoulder.basis
				if elbow:elbow.basis=shoulder.basis.inverse()*Basis(Vector3.RIGHT,.34)*shoulder.basis*elbow.basis
		if hip:
			hip.transform=hip.get_meta("rest_transform")
			var knee:Node3D=hip.get_node_or_null(side+"Knee")
			if knee:knee.transform=knee.get_meta("rest_transform")
			if pose_id==2:
				hip.basis=Basis(Vector3.RIGHT,.16 if side=="Left" else -.16)*hip.basis
				if knee and side=="Right":knee.basis=hip.basis.inverse()*Basis(Vector3.RIGHT,-.18)*hip.basis*knee.basis
	root.set_meta("preview_pose",pose_id)
	var mannequin:Node3D=root.get_node_or_null("PreviewMannequin")
	if mannequin:set_preview_pose(mannequin,pose_id)
	_update_coverage_preview(root)

static func _pivot(parent:Node3D,label:String,start:Vector3,end:Vector3) -> Node3D:
	var node:=Node3D.new();node.name=label;node.position=start;var up:Vector3=(end-start).normalized();var back:Vector3=(Vector3.BACK-up*up.dot(Vector3.BACK)).normalized();var right:Vector3=up.cross(back).normalized();node.basis=Basis(right,up,back);parent.add_child(node);node.set_meta("rest_transform",node.transform);return node

static func _radii_at(rows:Array,y:float) -> Vector2:
	for i in range(rows.size()-1):
		if y>=float(rows[i][0]) and y<=float(rows[i+1][0]):
			var t:float=inverse_lerp(float(rows[i][0]),float(rows[i+1][0]),y)
			return Vector2(lerpf(float(rows[i][1]),float(rows[i+1][1]),t),lerpf(float(rows[i][2]),float(rows[i+1][2]),t))
	return Vector2(float(rows[0][1]),float(rows[0][2]))

static func _quilt_lift(angle:float,y:float,component:String,parameters:Dictionary)->float:
	var spacing:float=clampf(float(parameters.get("quilt_spacing",.078)),.035,.16)
	var thickness:float=clampf(float(parameters.get("padding_thickness",parameters.get("thickness",.012))),.003,.04)
	var phase:float=angle*(12.0 if component=="torso" else 6.0)
	var vertical:float=(y-.89)*TAU/spacing
	if str(parameters.get("quilt_pattern","box"))=="diamond":phase+=vertical
	# Stitch intersections compress the fill; pillow centres have material volume.
	return minf(.017,thickness*.58)*(1.0 if component=="torso" else .65)*pow(maxf(0.0,.5+.5*cos(phase)),.72)*pow(maxf(0.0,.5-.5*cos(vertical)),.72)

static func _add_loft(parent:Node3D,label:String,rows:Array,seg:int,material:Material,component:String,material_id:String,fold:float,seed_value:int,quilt:bool) -> MeshInstance3D:
	var tailoring:Dictionary=_settings(parent).get("parameters",{})
	var quilt_spacing:float=clampf(float(tailoring.get("quilt_spacing",.078)),.035,.16)
	var quilt_pattern:String=str(tailoring.get("quilt_pattern","box"))
	if quilt:
		var detail:int=0 if seg<=12 else (1 if seg<=20 else 2)
		rows=_densify_rows(rows,[.04,.022,.016][detail])
		seg=[32,48,64][detail] if component=="torso" else [16,24,32][detail]
	elif label in ["TailoredTorso","UpperSleeve","ForearmSleeve","TrouserThigh","TrouserShin"]:
		rows=_densify_rows(rows,.035)
	var vertices:=PackedVector3Array();var normals:=PackedVector3Array();var uv:=PackedVector2Array();var indices:=PackedInt32Array()
	var count:int=rows.size()
	for i in range(count):
		var row:Array=rows[i];var y:float=float(row[0]);var rx:float=float(row[1]);var rz:float=float(row[2]);var cz:float=float(row[3]) if row.size()>3 else 0.0
		for j in range(seg+1):
			var a:float=TAU*float(j)/seg
			var t:float=float(i)/float(count-1)
			var fold_zone:float=exp(-pow((t-.82)/.15,2.0))*.4
			if label=="TailoredTorso":fold_zone=exp(-pow((y-1.025)/.065,2.0))*.65
			elif "Forearm" in label or "Gusset" in label:fold_zone=exp(-pow((t-.16)/.19,2.0))*.65
			var wave:float=fold*sin(a*4.0+float(seed_value%71)*.2+y*30.0)*fold_zone*(.12 if quilt else .6)
			if not quilt and label in ["TailoredTorso","UpperSleeve","ForearmSleeve","TrouserThigh","TrouserShin"]:
				var textile:bool=material_id in ["cotton","heavy_fabric","wool","cloth","canvas","wool_felt","waterproof_fabric","aramid_fabric"]
				var leather:bool=material_id in ["leather","hide","rawhide"]
				var amplitude:float=.0032 if textile else (.0017 if leather else .0010)
				var frequency:float=5.0 if textile else 3.0
				var anchored:float=pow(sin(t*PI),2)
				var compression:float=exp(-pow((t-.76)/.22,2))+.45*exp(-pow((t-.2)/.18,2))
				var directionality:float=.2+.8*pow(maxf(0.0,sin(a)),2)
				wave+=amplitude*anchored*compression*directionality*sin(t*24.0+sin(a)*1.8)
			if quilt:
				wave+=_quilt_lift(a,y,component,tailoring)
			vertices.append(Vector3(cos(a)*(rx+wave),y,sin(a)*(rz+wave)+cz))
			var prev:Array=rows[maxi(i-1,0)];var next:Array=rows[mini(i+1,count-1)]
			var dy:float=maxf(float(next[0])-float(prev[0]),.0001)
			var slope:float=((float(next[1])-float(prev[1]))*cos(a)*cos(a)+(float(next[2])-float(prev[2]))*sin(a)*sin(a))/dy
			normals.append(Vector3(cos(a),-slope,sin(a)).normalized())
			uv.append(Vector2(float(j)/seg*maxf(rx+rz,.06)*PI,y))
	# Derive shading normals from the actual folded and padded surface, not its base envelope.
	for i in range(count):
		for j in range(seg+1):
			var jj:int=j%seg
			var along:Vector3=vertices[mini(i+1,count-1)*(seg+1)+jj]-vertices[maxi(i-1,0)*(seg+1)+jj]
			var around:Vector3=vertices[i*(seg+1)+(jj+1)%seg]-vertices[i*(seg+1)+posmod(jj-1,seg)]
			var actual:Vector3=along.cross(around).normalized()
			if actual.length()>.5:normals[i*(seg+1)+j]=actual
	for i in range(count-1):
		for j in range(seg):
			var a:int=i*(seg+1)+j;var b:int=a+seg+1
			indices.append_array(PackedInt32Array([a,a+1,b,b,a+1,b+1]))
	# Garments have an inner wall and annular hems, never a solid disk across the neck/cuffs.
	var open_garment:bool=label in ["TailoredTorso","UnderlayerCollar","UpperSleeve","ForearmSleeve","TrouserThigh","TrouserShin","FlexibleElbowGusset","FlexibleKneeGusset","GlovePalm","ShapedBootUpper","InsulatedParkaSkirt","FabricCarrierBody","PaddedProtectiveCollar","PaddingLiningHem"]
	if open_garment:
		var outer_count:int=vertices.size();var outer_index_count:int=indices.size()
		var wall:float=.0035 if quilt else (.0025 if material_id in ["leather","hide","rawhide","rubber","natural_rubber","synthetic_rubber"] else .0018)
		for k in outer_count:
			vertices.append(vertices[k]-normals[k]*wall);normals.append(-normals[k]);uv.append(uv[k])
		for k in range(0,outer_index_count,3):indices.append_array(PackedInt32Array([indices[k]+outer_count,indices[k+2]+outer_count,indices[k+1]+outer_count]))
		for end in [0,count-1]:
			var rim_start:int=vertices.size();var rim_normal:=Vector3.DOWN if end==0 else Vector3.UP
			for j in range(seg+1):
				var k:int=end*(seg+1)+j
				vertices.append(vertices[k]);normals.append(rim_normal);uv.append(Vector2(float(j)/seg,0))
				vertices.append(vertices[k+outer_count]);normals.append(rim_normal);uv.append(Vector2(float(j)/seg,wall))
			for j in range(seg):
				var k:int=rim_start+j*2
				if end==0:indices.append_array(PackedInt32Array([k,k+1,k+2,k+2,k+1,k+3]))
				else:indices.append_array(PackedInt32Array([k,k+2,k+1,k+2,k+3,k+1]))
	# Non-garment solid details retain end caps.
	for end in ([] if open_garment else [0,count-1]):
		var row:Array=rows[end];var center:=Vector3(0,float(row[0]),float(row[3]) if row.size()>3 else 0.0)
		var idx:int=vertices.size();vertices.append(center);normals.append(Vector3.DOWN if end==0 else Vector3.UP);uv.append(Vector2(.5,.5))
		var ring_start:int=vertices.size()
		for j in range(seg+1):
			vertices.append(vertices[end*(seg+1)+j]);normals.append(Vector3.DOWN if end==0 else Vector3.UP);uv.append(Vector2(.5+.5*cos(TAU*j/seg),.5+.5*sin(TAU*j/seg)))
		for j in range(seg):
			if end==0:indices.append_array(PackedInt32Array([idx,ring_start+j+1,ring_start+j]))
			else:indices.append_array(PackedInt32Array([idx,ring_start+j,ring_start+j+1]))
	var generated:MeshInstance3D=_mesh(parent,label,vertices,normals,uv,indices,material,component,material_id)
	var area:float=0.0
	for k in range(0,(count-1)*seg*6,3):
		area+=(vertices[indices[k+1]]-vertices[indices[k]]).cross(vertices[indices[k+2]]-vertices[indices[k]]).length()*.5
	generated.set_meta("tailored_shell_area_m2",area)
	generated.set_meta("garment_openings",open_garment)
	generated.set_meta("construction_profile","quilted" if quilt else ("soft_textile" if material_id in ["cotton","heavy_fabric","wool","cloth","canvas","wool_felt","waterproof_fabric","aramid_fabric"] else ("leather_panel" if material_id in ["leather","hide","rawhide"] else "formed_shell")))
	var end_ring:Array=[]
	for ri in [0,seg/4,seg/2,seg*3/4]:
		var point:Vector3=vertices[(count-1)*(seg+1)+int(ri)]
		end_ring.append([point.x,point.y,point.z])
	generated.set_meta("joint_end_ring",end_ring)
	return generated

static func _shell_patch(parent:Node3D,label:String,rows:Array,seg:int,a0:float,a1:float,thickness:float,material:Material,component:String,material_id:String,cuts:Array=[]) -> MeshInstance3D:
	var v:=PackedVector3Array();var n:=PackedVector3Array();var uv:=PackedVector2Array();var idx:=PackedInt32Array();var layers:int=rows.size();var stride:int=seg+1;var shell_count:int=layers*stride
	for inside in [false,true]:
		for ri in range(rows.size()):
			var row:Array=rows[ri]
			var prev:Array=rows[maxi(ri-1,0)];var next:Array=rows[mini(ri+1,rows.size()-1)]
			for j in range(seg+1):
				var aa0:float=PI*1.5+float(cuts[ri]) if not cuts.is_empty() else a0
				var aa1:float=PI*3.5-float(cuts[ri]) if not cuts.is_empty() else a1
				if row.size()>3 and cuts.is_empty():
					var middle:float=(a0+a1)*.5;var half_span:float=(a1-a0)*.5*float(row[3])
					aa0=middle-half_span;aa1=middle+half_span
				var a:float=lerpf(aa0,aa1,float(j)/seg);var d:float=-minf(thickness,minf(float(row[1]),float(row[2]))*.45) if inside else 0.0
				v.append(Vector3(cos(a)*(float(row[1])+d),float(row[0]),sin(a)*(float(row[2])+d)))
				var dy:float=maxf(float(next[0])-float(prev[0]),.0001)
				var slope:float=((float(next[1])-float(prev[1]))*cos(a)*cos(a)+(float(next[2])-float(prev[2]))*sin(a)*sin(a))/dy
				n.append(Vector3(cos(a),-slope,sin(a)).normalized()*(-1 if inside else 1))
				uv.append(Vector2(float(j)/seg*(a1-a0)*float(row[1]),float(row[0])))
		var offset:int=shell_count if inside else 0
		for i in range(layers-1):
			for j in range(seg):
				var a:int=offset+i*stride+j;var b:int=a+stride
				if inside:idx.append_array(PackedInt32Array([a,b,a+1,b,b+1,a+1]))
				else:idx.append_array(PackedInt32Array([a,a+1,b,b,a+1,b+1]))
	# Close four panel boundaries.
	var boundary:Array=[]
	for j in range(seg):boundary.append([j,j+1])
	if absf(a1-a0-TAU)>.001:
		for i in range(layers-1):boundary.append([i*stride+seg,(i+1)*stride+seg])
	for j in range(seg,0,-1):boundary.append([(layers-1)*stride+j,(layers-1)*stride+j-1])
	if absf(a1-a0-TAU)>.001:
		for i in range(layers-1,0,-1):boundary.append([i*stride,(i-1)*stride])
	for edge in boundary:
		var a:int=edge[0];var b:int=edge[1]
		var corners:Array=[v[a],v[a+shell_count],v[b],v[b+shell_count]]
		var edge_normal:Vector3=-(corners[1]-corners[0]).cross(corners[2]-corners[0]).normalized()
		var start:int=v.size()
		for k in range(4):
			v.append(corners[k]);n.append(edge_normal);uv.append(Vector2(float(k%2)*thickness,float(k/2)*corners[0].distance_to(corners[2])))
		idx.append_array(PackedInt32Array([start,start+1,start+2,start+2,start+1,start+3]))
	return _mesh(parent,label,v,n,uv,idx,material,component,material_id)

static func _mesh(parent:Node3D,label:String,v:PackedVector3Array,n:PackedVector3Array,uv:PackedVector2Array,idx:PackedInt32Array,material:Material,component:String,material_id:String) -> MeshInstance3D:
	var arrays:Array=[];arrays.resize(Mesh.ARRAY_MAX);arrays[Mesh.ARRAY_VERTEX]=v;arrays[Mesh.ARRAY_NORMAL]=n;arrays[Mesh.ARRAY_TEX_UV]=uv;arrays[Mesh.ARRAY_INDEX]=idx
	var mesh:=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
	# Tangents are required for UV-aligned fabric grain and leather normal details.
	var st:=SurfaceTool.new();st.create_from(mesh,0);st.generate_tangents();mesh=st.commit()
	var mi:=MeshInstance3D.new();mi.name=_unique_name(parent,label);mi.mesh=mesh;mi.material_override=material;mi.set_meta("component_id",component);mi.set_meta("material_id",material_id);mi.set_meta("moving",false);parent.add_child(mi);return mi

static func _curve(parent:Node3D,label:String,points:PackedVector3Array,radius:float,material:Material,component:String,material_id:String,sides:int=6) -> void:
	if points.size()<2:return
	var v:=PackedVector3Array();var n:=PackedVector3Array();var uv:=PackedVector2Array();var idx:=PackedInt32Array();var dist:float=0
	for i in range(points.size()):
		var direction:Vector3=(points[mini(i+1,points.size()-1)]-points[maxi(i-1,0)]).normalized()
		var up:Vector3=Vector3.UP if absf(direction.dot(Vector3.UP))<.9 else Vector3.RIGHT
		var x:Vector3=direction.cross(up).normalized();var z:Vector3=direction.cross(x).normalized()
		if i>0:dist+=points[i].distance_to(points[i-1])
		for j in range(sides+1):
			var a:float=TAU*j/sides;var normal:Vector3=x*cos(a)+z*sin(a);v.append(points[i]+normal*radius);n.append(normal);uv.append(Vector2(float(j)/sides,dist))
	for i in range(points.size()-1):
		for j in range(sides):
			var a:int=i*(sides+1)+j;var b:int=a+sides+1;idx.append_array(PackedInt32Array([a,b,a+1,b,b+1,a+1]))
	var curve_mesh:MeshInstance3D=_mesh(parent,label,v,n,uv,idx,material,component,material_id)
	curve_mesh.set_meta("contact_endpoints",[[points[0].x,points[0].y,points[0].z],[points[-1].x,points[-1].y,points[-1].z]])

static func _ring(parent:Node3D,label:String,center:Vector3,rx:float,rz:float,radius:float,material:Material,component:String,material_id:String,seg:int) -> void:
	var points:=PackedVector3Array()
	for i in range(seg+1):
		var a:float=TAU*i/seg;points.append(center+Vector3(cos(a)*rx,0,sin(a)*rz))
	_curve(parent,label,points,radius,material,component,material_id,3 if "Stitch" in label else 6)

static func _patch(parent:Node3D,label:String,center:Vector3,size:Vector3,material:Material,component:String,material_id:String) -> void:
	# Rounded, folded gusset profile rather than an unmodified box.
	var rows:Array=[[-size.y*.5,size.x*.43,size.z*.34],[-size.y*.44,size.x*.5,size.z*.5],[size.y*.38,size.x*.5,size.z*.5],[size.y*.5,size.x*.44,size.z*.34]]
	var mesh:MeshInstance3D=_add_loft(parent,label,rows,12,material,component,material_id,.0005,0,false);mesh.position=center

static func _fitting(parent:Node3D,kind:String,position:Vector3,size:Vector3,material:Material,component:String,material_id:String,rotation_y:float=0.0) -> void:
	var path:String="res://studio_sources/PredatorIsleItemGenerator/assets/armor/fittings/"+kind+".glb"
	if not _fitting_cache.has(path):
		if not ResourceLoader.exists(path):return
		_fitting_cache[path]=load(path)
	var node:Node3D=_fitting_cache[path].instantiate();node.name=_unique_name(parent,kind.to_pascal_case());node.position=position;node.scale=size;node.rotation.y=rotation_y;parent.add_child(node)
	var stack:Array=[node]
	while not stack.is_empty():
		var child:Node=stack.pop_back()
		# This is now an assembled item, not an inherited GLB scene. Otherwise
		# Node.duplicate() reinstantiates deleted authored children after batching.
		child.scene_file_path=""
		if child is MeshInstance3D:
			child.material_override=material;child.set_meta("component_id",component);child.set_meta("material_id",material_id);child.set_meta("moving",false)
		stack.append_array(child.get_children())

static func _mannequin(seg:int) -> Node3D:
	var node:=Node3D.new();node.name="PreviewMannequin";node.set_meta("preview_only",true)
	var mat:=StandardMaterial3D.new();mat.albedo_color=Color(.23,.235,.23);mat.roughness=.88
	_add_loft(node,"BodyReference",[[.87,.165,.09],[1.03,.15,.09],[1.25,.2,.125],[1.42,.205,.11],[1.48,.08,.068]],seg,mat,"reference","reference",0.0,0,false)
	_add_loft(node,"NeckReference",[[1.47,.064,.061],[1.57,.065,.064]],seg,mat,"reference","reference",0.0,0,false)
	_add_loft(node,"HeadReference",[[1.55,.047,.05],[1.57,.067,.069],[1.61,.086,.081],[1.67,.092,.087],[1.73,.084,.084],[1.77,.057,.06],[1.785,.008,.01]],seg,mat,"reference","reference",0.0,0,false)
	for side in [-1.0,1.0]:
		var prefix:String="Left" if side<0 else "Right"
		var shoulder:=Vector3(side*.208,1.445,0);var elbow:=Vector3(side*.365,1.16,.008);var wrist:=Vector3(side*.416,.941,-.006)
		var arm:Node3D=_pivot(node,prefix+"Shoulder",shoulder,elbow)
		var upper:float=shoulder.distance_to(elbow)
		_add_loft(arm,"UpperArmReference",[[0,.068,.068],[upper*.35,.062,.062],[upper,.044,.047]],12,mat,"reference","reference",0.0,0,false)
		var lower:Node3D=_pivot(arm,prefix+"Elbow",Vector3(0,upper,0),Vector3(0,upper,0)+arm.basis.inverse()*(wrist-elbow))
		var fore:float=elbow.distance_to(wrist)
		_add_loft(lower,"ForearmReference",[[0,.045,.048],[fore*.3,.048,.05],[fore,.031,.032]],12,mat,"reference","reference",0.0,0,false)
		var hip:=Vector3(side*.098,.94,0);var knee:=Vector3(side*.105,.52,-.004);var ankle:=Vector3(side*.108,.115,.004)
		var leg:Node3D=_pivot(node,prefix+"Hip",hip,knee)
		var thigh:float=hip.distance_to(knee)
		_add_loft(leg,"ThighReference",[[0,.068,.082],[thigh*.3,.082,.095],[thigh,.054,.062]],12,mat,"reference","reference",0.0,0,false)
		var shin:Node3D=_pivot(leg,prefix+"Knee",Vector3(0,thigh,0),Vector3(0,thigh,0)+leg.basis.inverse()*(ankle-knee))
		var calf:float=knee.distance_to(ankle)
		_add_loft(shin,"CalfReference",[[0,.056,.063],[calf*.25,.063,.07],[calf,.033,.036]],12,mat,"reference","reference",0.0,0,false)
	return node

static func _apply_shell_mass(node:Node,thickness:float) -> void:
	if bool(node.get_meta("preview_only",false)):return
	if node is MeshInstance3D and node.has_meta("tailored_shell_area_m2"):
		var material_id:String=Materials.canonical_id(str(node.get_meta("material_id","canvas")))
		var material_thickness:float={"cloth":.0015,"canvas":.0025,"wool_felt":.004,"leather":.003,"natural_rubber":.003,"hard_polymer":.002,"steel":.0015,"fiberglass_composite":.0025,"chitin":.003}.get(material_id,.002)
		# Only the wearable shell counts as material, never the enclosed body volume.
		node.set_meta("volume_m3",float(node.get_meta("tailored_shell_area_m2"))*material_thickness*clampf(thickness/.012,.3,2.5))
	for child in node.get_children():_apply_shell_mass(child,thickness)

static func _unique_name(parent:Node,label:String) -> String:
	var candidate:String=label
	var i:int=1
	while parent.has_node(NodePath(candidate)):
		candidate=label+"_%02d"%i;i+=1
	return candidate

static func _densify_rows(rows:Array,spacing:float) -> Array:
	var result:Array=[]
	for i in range(rows.size()-1):
		var a:Array=rows[i];var b:Array=rows[i+1]
		var subdivisions:int=maxi(1,int(ceil((float(b[0])-float(a[0]))/spacing)))
		for j in range(subdivisions):
			var t:float=float(j)/subdivisions
			var row:Array=[]
			for k in range(a.size()):
				if k==0:row.append(lerpf(float(a[k]),float(b[k]),t));continue
				var p0:float=float(rows[maxi(i-1,0)][k]);var p1:float=float(a[k]);var p2:float=float(b[k]);var p3:float=float(rows[mini(i+2,rows.size()-1)][k])
				var value:float=.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t*t*t)
				row.append(clampf(value,minf(p1,p2)-absf(p2-p1)*.15,maxf(p1,p2)+absf(p2-p1)*.15))
			result.append(row)
	result.append(rows[-1]);return result

static func _build_modern_carrier(parent:Node3D,id:String,rows:Array,seg:int,insert:Material,insert_id:String,outer:float) -> void:
	var fabric:Material=Materials.make("heavy_fabric",1.0,0)
	var carrier_rows:Array=[]
	for yy in [1.055,1.1,1.2,1.3,1.395]:
		var r:Vector2=_radii_at(rows,yy);carrier_rows.append([yy,r.x+.004,r.y+.004])
	_add_loft(parent,"FabricCarrierBody",carrier_rows,seg,fabric,"torso","heavy_fabric",.0008,0,false)
	for back in [false,true]:
		var center:float=PI*.5 if back else PI*1.5
		var pocket_rows:Array=[]
		for yy in [1.075,1.11,1.23,1.34,1.405]:
			var r:Vector2=_radii_at(rows,yy);pocket_rows.append([yy,r.x+.012,r.y+.012])
		_shell_patch(parent,"FabricInsertPocketBack" if back else "FabricInsertPocketFront",pocket_rows,16,center-.65,center+.65,.007,fabric,"torso","heavy_fabric")
		var rim_r:Vector2=_radii_at(rows,1.399)
		_shell_patch(parent,"ProtectedInsertLip",[[1.392,rim_r.x+.009,rim_r.y+.009],[1.416,rim_r.x+.009,rim_r.y+.009]],12,center-.53,center+.53,.004,insert,"torso",insert_id)
		for yy in [1.13,1.2,1.27,1.34]:
			var r:Vector2=_radii_at(rows,yy)
			_shell_patch(parent,"SewnEquipmentWebbing",[[yy-.008,r.x+.016,r.y+.016],[yy+.008,r.x+.016,r.y+.016]],16,center-.66,center+.66,.002,fabric,"torso","heavy_fabric")
	if id=="armor_heavy_manufactured":
		_add_loft(parent,"PaddedProtectiveCollar",[[1.465,.12,.095],[1.515,.112,.09],[1.55,.09,.08]],seg,fabric,"torso","heavy_fabric",0.0,0,false)
		for side in [-1.0,1.0]:
			var center:float=PI*1.5+side*.4
			_shell_patch(parent,"HeavySegmentedChestInsert",[[1.105,.192+outer,.134+outer],[1.21,.215+outer,.151+outer],[1.33,.236+outer,.155+outer]],12,center-.32,center+.32,.005,insert,"torso",insert_id)
			_ribbon(parent,"HeavySideCarrierRetention",PackedVector3Array([Vector3(side*.2,1.1,-.075),Vector3(side*.225,1.2,0),Vector3(side*.2,1.31,.075)]),.04,.004,fabric,"torso","heavy_fabric")

static func _ribbon(parent:Node3D,label:String,points:PackedVector3Array,width:float,thickness:float,material:Material,component:String,material_id:String) -> void:
	var v:=PackedVector3Array();var n:=PackedVector3Array();var uv:=PackedVector2Array();var indices:=PackedInt32Array()
	var rings:Array=[];var distances:Array=[0.0]
	for i in range(points.size()):
		var tangent:Vector3=(points[mini(i+1,points.size()-1)]-points[maxi(i-1,0)]).normalized()
		var side:Vector3=(Vector3.RIGHT-tangent*tangent.dot(Vector3.RIGHT)).normalized()
		if side.length()<.5:side=Vector3.UP
		var normal:Vector3=side.cross(tangent).normalized()
		rings.append([points[i]-side*width*.5-normal*thickness*.5,points[i]+side*width*.5-normal*thickness*.5,points[i]+side*width*.5+normal*thickness*.5,points[i]-side*width*.5+normal*thickness*.5])
		if i>0:distances.append(float(distances[-1])+points[i].distance_to(points[i-1]))
	for i in range(points.size()-1):
		for j in range(4):
			var corners:Array=[rings[i][j],rings[i][(j+1)%4],rings[i+1][j],rings[i+1][(j+1)%4]]
			var normal:Vector3=-(corners[1]-corners[0]).cross(corners[2]-corners[0]).normalized()
			var start:int=v.size()
			for k in range(4):v.append(corners[k]);n.append(normal);uv.append(Vector2(float(k%2)*width,float(distances[i if k<2 else i+1])))
			indices.append_array(PackedInt32Array([start,start+1,start+2,start+2,start+1,start+3]))
	var ribbon_mesh:MeshInstance3D=_mesh(parent,label,v,n,uv,indices,material,component,material_id)
	ribbon_mesh.set_meta("contact_endpoints",[[points[0].x,points[0].y,points[0].z],[points[-1].x,points[-1].y,points[-1].z]])


static func _batch_static_details(root:Node3D) -> void:
	for part in root.get_children():
		if part is Node3D and not bool(part.get_meta("preview_only",false)):_batch_part(part)
	root.set_meta("batched_static_details",true)

static func _is_articulated_boundary(node:Node) -> bool:
	return node.has_meta("rest_transform") or str(node.name).ends_with("Glove") or str(node.name).ends_with("Boot")

static func _batch_part(part:Node3D) -> void:
	for child in part.get_children():
		if child is Node3D and _is_articulated_boundary(child):_batch_part(child)
	var records:Array=[]
	_collect_static_meshes(part,Transform3D.IDENTITY,records,true)
	var groups:Array=[]
	for record in records:
		var group_index:int=-1
		for i in range(groups.size()):
			if groups[i].material==record.material and groups[i].component==record.component and groups[i].material_id==record.material_id:
				group_index=i;break
		if group_index<0:
			group_index=groups.size();groups.append({"material":record.material,"component":record.component,"material_id":record.material_id,"records":[]})
		groups[group_index].records.append(record)
	for group in groups:
		if group.records.size()<2:continue
		var combined_mesh:ArrayMesh=_merge_surface_records(group.records,group.material)
		var nodes:Dictionary={};var source_names:Array=[];var volume:float=0.0
		for record in group.records:
			if not nodes.has(record.node.get_instance_id()):
				nodes[record.node.get_instance_id()]=record.node
				source_names.append(str(part.get_path_to(record.node)))
				volume+=_material_volume(record.node)*absf(record.transform.basis.determinant())
		var merged:=MeshInstance3D.new();merged.name=_unique_name(part,"TailoredDetails_"+str(group.component)+"_"+str(group.material_id));merged.mesh=combined_mesh;merged.material_override=group.material
		merged.set_meta("component_id",group.component);merged.set_meta("material_id",group.material_id);merged.set_meta("volume_m3",volume);merged.set_meta("batch_source_names",source_names);merged.set_meta("moving",false)
		for node in nodes.values():node.free()
		part.add_child(merged)

static func _collect_static_meshes(node:Node,transform:Transform3D,records:Array,is_root:bool=false) -> void:
	if not is_root and _is_articulated_boundary(node):return
	if not is_root and node is Node3D:transform=transform*node.transform
	var protected:Array=["TailoredTorso","UnderlayerCollar","FrontClosureWelt","WaistBelt","UpperSleeve","ForearmSleeve","TrouserThigh","TrouserShin"]
	if node is MeshInstance3D and not str(node.name) in protected:
		var material:Material=node.material_override
		if material!=null:
			for surface in range(node.mesh.get_surface_count()):records.append({"node":node,"surface":surface,"transform":transform,"material":material,"component":str(node.get_meta("component_id","")),"material_id":str(node.get_meta("material_id",""))})
	for child in node.get_children():_collect_static_meshes(child,transform,records)

static func _material_volume(node:MeshInstance3D) -> float:
	var volume:float=float(node.get_meta("volume_m3",0.0))
	if volume>0.0:return volume
	var signed_volume:float=0.0;var area:float=0.0
	for surface in range(node.mesh.get_surface_count()):
		var a:Array=node.mesh.surface_get_arrays(surface);var vertices:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var indices:PackedInt32Array=a[Mesh.ARRAY_INDEX]
		if indices.is_empty():
			for i in range(vertices.size()):indices.append(i)
		for i in range(0,indices.size(),3):
			var p:Vector3=vertices[indices[i]];var q:Vector3=vertices[indices[i+1]];var r:Vector3=vertices[indices[i+2]]
			signed_volume+=p.dot(q.cross(r))/6.0;area+=(q-p).cross(r-p).length()*.5
	volume=absf(signed_volume)
	if volume<area*.0002:volume=area*.001
	return volume


static func _merge_surface_records(records:Array,material:Material) -> ArrayMesh:
	var vertices:=PackedVector3Array();var normals:=PackedVector3Array();var uv:=PackedVector2Array();var tangents:=PackedFloat32Array();var indices:=PackedInt32Array()
	for record in records:
		var a:Array=record.node.mesh.surface_get_arrays(record.surface)
		var source_v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var source_n:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var source_uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV];var source_t:PackedFloat32Array=a[Mesh.ARRAY_TANGENT];var source_i:PackedInt32Array=a[Mesh.ARRAY_INDEX]
		var xf:Transform3D=record.transform;var normal_basis:Basis=xf.basis.inverse().transposed();var offset:int=vertices.size()
		for i in range(source_v.size()):
			var normal:Vector3=(normal_basis*source_n[i]).normalized()
			vertices.append(xf*source_v[i]);normals.append(normal);uv.append(source_uv[i] if source_uv.size()>i else Vector2.ZERO)
			var tangent:Vector3;var handedness:float=1.0
			if source_t.size()>i*4+3:
				tangent=xf.basis*Vector3(source_t[i*4],source_t[i*4+1],source_t[i*4+2]);handedness=source_t[i*4+3]
			else:tangent=normal.cross(Vector3.UP if absf(normal.y)<.9 else Vector3.RIGHT)
			tangent=(tangent-normal*normal.dot(tangent)).normalized()
			tangents.append_array(PackedFloat32Array([tangent.x,tangent.y,tangent.z,handedness]))
		if source_i.is_empty():
			for i in range(source_v.size()):indices.append(offset+i)
		else:
			for index in source_i:indices.append(offset+index)
	var arrays:Array=[];arrays.resize(Mesh.ARRAY_MAX);arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals;arrays[Mesh.ARRAY_TEX_UV]=uv;arrays[Mesh.ARRAY_TANGENT]=tangents;arrays[Mesh.ARRAY_INDEX]=indices
	var mesh:=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);mesh.surface_set_material(0,material);return mesh

static func _torso_surface(rows:Array,x:float,y:float,side_z:float,offset:float) -> Vector3:
	var r:Vector2=_radii_at(rows,y)
	return Vector3(x,y,side_z*(r.y*sqrt(maxf(0.0,1.0-x*x/(r.x*r.x)))+offset))

static func _closest_fitting_vertex(fitting:Node3D,desired:Vector3) -> Vector3:
	var stack:Array=[{"node":fitting,"transform":fitting.transform}]
	var best:Vector3=desired;var distance:float=INF
	while not stack.is_empty():
		var entry:Dictionary=stack.pop_back();var node:Node=entry.node;var xf:Transform3D=entry.transform
		if node is MeshInstance3D:
			for surface in range(node.mesh.get_surface_count()):
				for vertex in node.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX]:
					var p:Vector3=xf*vertex;var d:float=p.distance_squared_to(desired)
					if d<distance:distance=d;best=p
		for child in node.get_children():
			stack.append({"node":child,"transform":xf*child.transform if child is Node3D else xf})
	return best
