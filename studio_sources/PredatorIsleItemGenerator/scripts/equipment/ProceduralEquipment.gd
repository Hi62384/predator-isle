extends RefCounted
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const BladeProfiles=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/BladeWeaponProfiles.gd")
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const SUPPORTED=["improvised_melee_weapon","heavy_protective_shield","foundation","roof","ramp","crop_bed","watchtower_module","knife","dagger","machete","sword","axe","hatchet","club","mace","hammer_weapon","spear","staff","pickaxe","mining_hammer","shovel","hoe","sickle","scythe","hand_saw","chisel","excavation_brush","buckler","round_shield","rectangular_shield","cooking_pot","frying_pan","kettle","canteen","water_carrier","food_container","preservation_container","torch","cave_marker","oar","paddle","throwing_spear","fishing_spear","harpoon","arrows","crossbow_bolts","sling_projectiles","post","pillar","floor","wall","door","window","stairs","fence","gate","barricade","bridge_module","dock_module","storage_shelf","storage_chest","planter","basic_workbench","woodworking_bench","cooking_stand","drying_rack","portable_ladder","rope_ladder","rope"]
static func supports(id: String)->bool: return id in SUPPORTED
static func p(cfg: Dictionary,key: String,default_value: float)->float: return float(cfg.get("parameters",{}).get(key,default_value))
static func mat(cfg: Dictionary,key: String,fallback: String)->String: return str(cfg.get("materials",{}).get(key,fallback))
static func _part(root: Node3D,mesh: Mesh,label: String,cfg: Dictionary,key: String,fallback: String,volume: float=0.0)->MeshInstance3D:
	var mid:=mat(cfg,key,fallback)
	return G.mesh_node(root,mesh,label,M.make(mid,float(cfg.get("condition",1.0)),int(cfg.get("seed",0)),float(cfg.get("quality",1.0))),mid,volume)
static func _box(root: Node3D,label: String,size: Vector3,pos: Vector3,cfg: Dictionary,key: String="body",fallback: String="hardwood",bevel: float=.005)->MeshInstance3D:
	var n:=_part(root,G.rounded_box(size,bevel),label,cfg,key,fallback,size.x*size.y*size.z)
	n.position=pos; return n
static func _shaft(root: Node3D,cfg: Dictionary,length: float,radius: float,label: String="Handle")->MeshInstance3D:
	var shaft_cfg:=cfg.duplicate(true);shaft_cfg.parameters["length"]=length;shaft_cfg.parameters["thickness"]=radius*2
	var d:=AX.design(shaft_cfg)
	if length<.30:
		d.short_grip=true
		d.drift*=clampf(length/.72,.12,1.0);d.curve=clampf(float(d.curve)*.20,-.009,.009)
		if d.handle=="bamboo":d.nodes=1;d.node_phase=.48
	if str(cfg.get("blueprint_id","")) in ["arrows","crossbow_bolts"]:d.straight=true
	AX.build_handle(root,shaft_cfg,d)
	var n:MeshInstance3D=root.get_node("Handle");n.name=label;n.set_meta("shaft_profile",d)
	return n
static func _wrap(root: Node3D,cfg: Dictionary,start: float,length: float,radius: float,label: String="GripWrap")->void:
	if label=="FuelBinding" and root.has_meta("fuel_profile"):
		_fuel_binding(root,cfg,start,length)
		return
	var handle:=root.get_node_or_null("Handle")
	if handle and handle.has_meta("shaft_profile") and label!="FuelBinding":
		var d:Dictionary=handle.get_meta("shaft_profile")
		var y:float=clampf(start+length*.5,length*.5,float(d.length)-length*.5)
		if AX.is_fiber(mat(cfg,"fittings","woven_rope")):AX.neck_rope(root,cfg,d,y,length,label)
		else:AX.collar(root,cfg,d,label,"fittings",y,length,.0015 if AX.is_metal(mat(cfg,"fittings","woven_rope")) else .0025)
		return
	var path: Array=[]; var turns:=10
	for i in range(turns*24+1):
		var t:=float(i)/(turns*24); var a:=t*TAU*turns
		path.append(Vector3(cos(a)*radius,start+t*length,sin(a)*radius*.8))
	_part(root,G.tube(path,.0018,8),label,cfg,"fittings","woven_rope")
static func _rivet(root: Node3D,cfg: Dictionary,pos: Vector3,radius: float=.004)->void:
	var hardware_cfg:=cfg.duplicate(true);hardware_cfg.materials["fittings"]="steel"
	var n:=_part(root,G.loft([Vector3(-.002,radius*.85,radius*.85),Vector3(0,radius,radius),Vector3(.003,radius*.7,radius*.7)],12),"Rivet%02d"%root.get_child_count(),hardware_cfg,"fittings","steel")
	n.rotation.x=PI*.5; n.position=pos

static func generate(bp: Dictionary,cfg: Dictionary)->Node3D:
	var id:=str(bp.get("id",cfg.get("blueprint_id","")))
	if not supports(id): return null
	var root:=Node3D.new(); root.name=id.to_pascal_case()
	if str(cfg.get("profile_id","")) in BladeProfiles.PROFILES and id in ["knife","dagger","machete","sword"]:BladeProfiles.build(root,cfg)
	elif id in ["knife","dagger","machete","sword","chisel","hand_saw"]: _blade(root,cfg,id)
	elif id in ["axe","hatchet","pickaxe","mining_hammer","hammer_weapon","mace","shovel","hoe","sickle","scythe","excavation_brush"]: _tool(root,cfg,id)
	elif id in ["staff","club","improvised_melee_weapon","spear","throwing_spear","fishing_spear","harpoon","oar","paddle","arrows","crossbow_bolts","cave_marker","torch"]: _long_tool(root,cfg,id)
	elif id in ["buckler","round_shield","rectangular_shield","heavy_protective_shield"]: _shield(root,cfg,id)
	elif id in ["cooking_pot","frying_pan","kettle","canteen","water_carrier","food_container","preservation_container"]: _vessel(root,cfg,id)
	elif id=="sling_projectiles":
		_part(root,G.loft([Vector3(0,.012,.011),Vector3(.008,.022,.020),Vector3(.025,.025,.022),Vector3(.042,.018,.016),Vector3(.048,.006,.005)],16,0,.08,int(cfg.get("seed",0))),"StoneProjectile",cfg,"body","stone",.000035)
	elif id in ["portable_ladder","rope_ladder","rope","cooking_stand","drying_rack"]: _rack(root,cfg,id)
	else: _building(root,cfg,id)
	if not (cfg.has("optional_components") and (id in ["axe","hatchet"] or (id in ["knife","dagger","machete","sword"] and str(cfg.get("profile_id","")) in BladeProfiles.PROFILES))) and bool(cfg.get("attachments",{}).get("grip_wrap",false)) and root.has_node("Handle"): _grip_wrap(root,cfg,id)
	if bool(cfg.get("attachments",{}).get("lanyard",false)) and id in ["axe","hatchet"]:AX.lanyard(root,cfg)
	elif bool(cfg.get("attachments",{}).get("lanyard",false)):
		_generic_lanyard(root,cfg)
	if id in ["arrows","crossbow_bolts","sling_projectiles"]:
		var quantity:=clampi(int(p(cfg,"quantity",1)),1,10)
		var source_parts:=root.get_children()
		for q in range(1,quantity):
			var item:=Node3D.new();item.name="BundleItem%02d"%q;root.add_child(item)
			for child in source_parts:item.add_child(child.duplicate())
			if id=="sling_projectiles":item.position=Vector3((q%3)*.045,(q/6)*.038,(q/3%2)*.045)
			else:item.position=Vector3(sin(q*2.4)*.018*sqrt(q),0,cos(q*2.4)*.018*sqrt(q));item.rotation.z=sin(q)*.016
		root.set_meta("quantity",quantity)
	root.set_meta("sockets",[])
	if root.has_node("Handle"):
		root.set_meta("sockets",[{"id":"grip_wrap","category":"grip","position":[0,.08,0],"rotation":[0,0,0],"max_size":.3,"max_weight":.3},{"id":"lanyard","category":"strap","position":[0,.03,0],"rotation":[0,0,0],"max_size":.15,"max_weight":.2}])
	if not str(cfg.get("profile_id","")).is_empty() and root.has_node("Handle"):
		var handle:Node3D=root.get_node("Handle")
		if handle.has_meta("shaft_profile"):
			var sample:Dictionary=handle.get_meta("shaft_profile");var t:float=.035 if id in ["axe","hatchet"] else .045
			var anchor:Vector3=AX.shaft_point(sample,t,PI*.5)
			root.set_meta("sockets",[{"id":"lanyard","category":"strap","interface":"flexible_loop_on_shaft","position":[anchor.x,anchor.y,anchor.z],"rotation":[0,0,0],"normal":[0,0,1],"min_size":.001,"max_size":.16,"max_weight":.4,"host_radius":float(sample.radius),"contact_target":"Handle"}])
	G.assemblies(root,{"body":["body","handle","head","blade","point","plank","post","rail","lid","bottom","support","step","joist","shelf","board","mat","rope","beam","stretcher","leg","striking","projectile","deck","roof","ramp","soil"],"head":["head","blade","point","brushferrule"],"handle":["handle","retentionloop","retentionhandle"],"connection":["head","binding","bolster","guard","socket","rivet","haftend","wedge","ferrule"],"connections":["handle","wrap","binding","bracket","knob","cap","rail","rung","joist","apron","stretcher","leg","frame","post","striking","bottom","stringer","upright","support","rafter","ridge","corner","binding","hook","crossrail","brace","hinge"],"retention":["retentionloop","retentionhandle"],"closure":["cap","lid"],"straps":["carryloop","sling"]})
	if id in ["wall","door","window","fence","gate","barricade","storage_chest","planter","storage_shelf","basic_workbench","woodworking_bench","watchtower_module","roof","floor","foundation","ramp","stairs","crop_bed","bridge_module","dock_module"]:G.batch_static(root)
	return G.finish(root)

static func _blade(root: Node3D,cfg: Dictionary,id: String)->void:
	var length:=p(cfg,"length",.24 if id=="knife" else .85 if id=="sword" else .45)
	var width:=p(cfg,"width",.038 if id=="knife" else .055)
	var thick:=p(cfg,"thickness",.004)
	var grip:=.16 if id=="sword" else .115 if id=="dagger" else clampf(p(cfg,"grip_length",.14 if id=="machete" else .12),.10,.17)
	var profile:=PackedVector2Array()
	if id=="dagger" or id=="sword": profile=PackedVector2Array([Vector2(-width*.45,grip),Vector2(-width*.52,grip+length*.72),Vector2(0,grip+length),Vector2(width*.52,grip+length*.72),Vector2(width*.45,grip)])
	elif id=="chisel": profile=PackedVector2Array([Vector2(-width*.24,grip),Vector2(-width*.4,grip+length),Vector2(width*.4,grip+length),Vector2(width*.24,grip)])
	elif id=="hand_saw":
		profile.append(Vector2(-width*.6,grip)); profile.append(Vector2(-width*.40,grip+length)); profile.append(Vector2(width*.5,grip+length))
		for i in range(26): profile.append(Vector2(width*(.48 if i%2==0 else .34),grip+length*(1-float(i)/25)))
	else:
		profile=PackedVector2Array([Vector2(-width*.4,grip),Vector2(-width*.48,grip+length*.65),Vector2(-width*.32,grip+length*.89),Vector2(width*.26,grip+length),Vector2(width*.5,grip+length*.78),Vector2(width*.45,grip)])
	var bend:=p(cfg,"curvature",0.0)
	for i in range(profile.size()):
		var t:=clampf((profile[i].y-grip)/length,0.0,1.0)
		profile[i].x+=bend*t*t
	if id in ["knife","dagger","machete","sword"]:
		_ground_blade(root,cfg,id,length,width,thick,grip)
	else:
		_part(root,G.profile(profile,thick,minf(thick*.42,.003)),"Blade",cfg,"head","steel",length*width*thick*.72)
	if id in ["sword","dagger"]:
		_sword_hilt(root,cfg,id,grip,width)
	else:
		var radius:=.017 if id=="machete" else .014
		var handle:=_shaft(root,cfg,grip,radius,"Handle")
		var d:Dictionary=handle.get_meta("shaft_profile")
		var hardware_cfg:=cfg.duplicate(true)
		hardware_cfg.materials["fittings"]=mat(cfg,"head","steel") if AX.is_metal(mat(cfg,"head","steel")) else "leather"
		AX.collar(root,hardware_cfg,d,"Bolster","fittings",grip-.006,.012,.002)
		_wrap(root,cfg,grip-.041,.025,radius,"NeckBinding")
		for t in [.24,.60]:
			var surface:=AX.shaft(d,t)
			_rivet(root,cfg,Vector3(surface.x,surface.y,surface.w+.0003),.0028)

static func _tool(root: Node3D,cfg: Dictionary,id: String)->void:
	if id in ["axe","hatchet"]:
		AX.build(root,cfg)
		return
	var length:=p(cfg,"length",.48 if id in ["axe","hatchet","hammer_weapon","mace"] else 1.05)
	var width:=p(cfg,"head_size",p(cfg,"width",.18 if id=="axe" else .12 if id=="hatchet" else .28))
	var radius:=p(cfg,"thickness",.031)*.5
	if id in ["axe","hatchet"]: _axe_haft(root,cfg,length,radius)
	else: _shaft(root,cfg,length,radius)
	var y:=length*.90
	if id in ["axe","hatchet"]:
		if mat(cfg,"head","steel") in ["stone","flint","chert","obsidian","granite","basalt"]: _stone_axe_head(root,cfg,length,width,radius)
		else: _forged_axe_head(root,cfg,length,width,radius)

	elif id=="mace":
		var rr:=width*.22
		_part(root,G.loft([Vector3(y-width*.28,rr*.55,rr*.55),Vector3(y-width*.20,rr,rr),Vector3(y+width*.20,rr,rr),Vector3(y+width*.28,rr*.45,rr*.45)],16),"MaceHead",cfg,"head","steel")
		for i in range(6):
			var fin:=_part(root,G.profile(PackedVector2Array([Vector2(rr*.65,y-width*.24),Vector2(rr*1.45,y-width*.17),Vector2(rr*1.60,y+width*.12),Vector2(rr*1.25,y+width*.24),Vector2(rr*.65,y+width*.24)]),.008,.002),"HeadFlange%d"%i,cfg,"head","steel")
			fin.rotation.y=TAU*i/6
	elif id in ["hammer_weapon","mining_hammer"]:
		_box(root,"StrikingHead",Vector3(width,.075,.075),Vector3(0,y,0),cfg,"head","steel",.014)
		for sign_value in [-1,1]: _box(root,"StrikingFace%d"%sign_value,Vector3(.018,.080,.080),Vector3(sign_value*width*.48,y,0),cfg,"head","steel",.009)
	elif id=="pickaxe":
		var poly:=PackedVector2Array([Vector2(-width*.65,y-.07),Vector2(-width*.40,y+.015),Vector2(-width*.10,y+.045),Vector2(width*.12,y+.045),Vector2(width*.40,y+.015),Vector2(width*.65,y-.06),Vector2(width*.38,y-.025),Vector2(0,y-.008),Vector2(-width*.38,y-.025)])
		_part(root,G.profile(poly,.038,.007),"PickHead",cfg,"head","steel",width*.035*.025)
	elif id in ["shovel","hoe"]:
		var poly:=PackedVector2Array([Vector2(-width*.18,y),Vector2(-width*.43,y+.04),Vector2(-width*.48,y+.21),Vector2(-width*.34,y+.27),Vector2(0,y+.31),Vector2(width*.34,y+.27),Vector2(width*.48,y+.21),Vector2(width*.43,y+.04),Vector2(width*.18,y)])
		var node:=_part(root,G.profile(poly,.008,.003),"WorkingBlade",cfg,"head","steel",width*.25*.006)
		if id=="hoe": node.rotation.x=1.1; node.position=Vector3(0,y-y*cos(1.1),-y*sin(1.1))
		_box(root,"Socket",Vector3(radius*2.4,.16,radius*2),Vector3(0,y,0),cfg,"head","steel")
	elif id=="scythe":
		var reach:=width*2.4
		_part(root,G.profile(PackedVector2Array([Vector2(-.02,y),Vector2(.07,y+.055),Vector2(reach*.48,y+.07),Vector2(reach*.85,y+.02),Vector2(reach,y-.04),Vector2(reach*.72,y-.015),Vector2(reach*.30,y+.005),Vector2(.025,y-.025)]),.006,.0015),"ScytheBlade",cfg,"head","steel")
		_box(root,"BladeSocket",Vector3(.05,.07,.04),Vector3(0,y,0),cfg,"fittings","steel")
		for yy in [length*.38,length*.67]:_part(root,G.tube([Vector3(0,yy,0),Vector3(.14,yy,.025)],.014,12),"SideHandle%02d"%root.get_child_count(),cfg,"handle","hardwood")
	elif id=="sickle":
		var pts:=PackedVector2Array()
		for i in range(17):
			var a: float=-.5+float(i)/16*2.7; pts.append(Vector2(sin(a)*width,y+cos(a)*width))
		for i in range(16,-1,-1):
			var a: float=-.5+float(i)/16*2.7; var rr:=width*(.78+.20*float(i)/16); pts.append(Vector2(sin(a)*rr,y+cos(a)*rr))
		_part(root,G.profile(pts,.006,.002),"CurvedBlade",cfg,"head","steel")
		_box(root,"BladeSocket",Vector3(radius*2.3,.065,radius*2),Vector3(0,y,0),cfg,"fittings","steel")
	else:
		_box(root,"BrushFerrule",Vector3(width,.04,.025),Vector3(0,y,0),cfg,"fittings","steel")
		for i in range(12): _box(root,"Bristle%02d"%i,Vector3(width/15,.06,.021),Vector3((i-5.5)*width/12,y+.04,0),cfg,"head","plant_fiber",.001)

static func _long_tool(root: Node3D,cfg: Dictionary,id: String)->void:
	if id in ["club","improvised_melee_weapon"]:
		preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ClubConstruction.gd").build(root,cfg,id)
		return
	var length:=p(cfg,"length",1.7 if id in ["staff","spear","fishing_spear","harpoon","oar","paddle"] else .65)
	var radius:=p(cfg,"thickness",.028)*.5
	if id in ["arrows","crossbow_bolts"]: radius=.004
	_shaft(root,cfg,length,radius,"Handle")
	if id in ["spear","throwing_spear","fishing_spear","harpoon","arrows","crossbow_bolts"]:
		var w:=p(cfg,"head_size",.033 if radius>.005 else .012); var tip:=p(cfg,"point_length",.20 if radius>.005 else .045)
		var head_material:=mat(cfg,"head","steel")
		if head_material=="bone":
			_part(root,G.loft([Vector3(length-.025,w*.22,w*.19),Vector3(length+.02,w*.38,w*.29),Vector3(length+tip*.55,w*.24,w*.18),Vector3(length+tip,w*.018,w*.014)],14,0,.015,int(cfg.get("seed",0))),"BonePoint",cfg,"head","bone")
		elif AX.is_stone(head_material):
			_ground_blade(root,cfg,"dagger",tip+.025,w,.006,length-.025)
		else:
			var rng:=RandomNumberGenerator.new();rng.seed=int(cfg.get("seed",731))+911
			var belly:float=rng.randf_range(.87,1.13)
			_part(root,G.profile(PackedVector2Array([Vector2(-w*.35,length-.035),Vector2(-w*.5*belly,length+.045),Vector2(0,length+tip),Vector2(w*.5*belly,length+.045),Vector2(w*.35,length-.035)]),.007 if radius>.005 else .003,.001),"Point",cfg,"head","steel")
		_wrap(root,cfg,length-.055,.065,radius*1.1,"PointBinding")
		if id=="harpoon":
			for sign_value in [-1,1]:
				_part(root,G.profile(PackedVector2Array([Vector2(sign_value*.007,length+.05),Vector2(sign_value*.045,length+.018),Vector2(sign_value*.035,length+.067),Vector2(sign_value*.008,length+.12)]),.005,.001),"HeadBarb%d"%sign_value,cfg,"head","steel")
			_part(root,G.pipe([Vector3(0,length-.04,-.018),Vector3(0,length-.04,.018)],.014,.004,14),"LineEye",cfg,"fittings","steel")
		if id=="fishing_spear":
			for sign_value in [-1,1]:
				_part(root,G.tube([Vector3(0,length-.04,0),Vector3(sign_value*.045,length+.04,0),Vector3(sign_value*.038,length+.18,0)],.003,7),"SideProng%d"%sign_value,cfg,"head","steel")
		if id in ["arrows","crossbow_bolts"]:
			for i in range(3):
				var feather:=_part(root,G.profile(PackedVector2Array([Vector2(0,.035),Vector2(.018,.055),Vector2(.016,.12),Vector2(0,.14)]),.001),"Fletching%d"%i,cfg,"fabric","heavy_fabric")
				feather.rotation.y=i*TAU/3
	elif id in ["club","improvised_melee_weapon"]:
		_part(root,G.loft([Vector3(length*.60,radius*.9,radius*.8),Vector3(length*.72,radius*2,radius*1.6),Vector3(length*.9,radius*2.3,radius*1.8),Vector3(length,radius*1.8,radius*1.5),Vector3(length*1.02,radius*.5,radius*.5)],18,0,.06,int(cfg.get("seed",0))),"StrikingBody",cfg,"body","hardwood")
		if id=="improvised_melee_weapon":
			for yy in [length*.72,length*.9]:
				_part(root,G.loft([Vector3(yy-.012,radius*2.35,radius*1.9),Vector3(yy+.012,radius*2.35,radius*1.9)],18),"ReinforcingBand%02d"%root.get_child_count(),cfg,"fittings","iron")
	elif id in ["oar","paddle"]:
		var width:=p(cfg,"width",.19)
		if id=="paddle":_part(root,G.tube([Vector3(-.055,.025,0),Vector3(.055,.025,0)],.014,12),"TGrip",cfg,"handle","hardwood")
		_part(root,G.profile(PackedVector2Array([Vector2(-radius,length*.57),Vector2(-width*.45,length*.72),Vector2(-width*.5,length*.97),Vector2(-width*.3,length*1.04),Vector2(width*.3,length*1.04),Vector2(width*.5,length*.97),Vector2(width*.45,length*.72),Vector2(radius,length*.57)]),.018,.005),"PaddleBlade",cfg,"head","hardwood")
	elif id=="cave_marker":
		var flag:=_part(root,G.profile(PackedVector2Array([Vector2(0,length*.78),Vector2(.13,length*.77),Vector2(.11,length*.92),Vector2(0,length*.93)]),.0015),"MarkerFlag",cfg,"fabric","heavy_fabric")
		flag.material_override=flag.material_override.duplicate();flag.material_override.albedo_color=Color(.72,.53,.10);flag.material_override.metallic=0;flag.material_override.roughness=.88
		_part(root,G.loft([Vector3(length*.70,radius*1.07,radius*.86),Vector3(length*.76,radius*1.07,radius*.86)],16),"ReflectiveBand",cfg,"reflector","aluminum")
		_wrap(root,cfg,length*.79,length*.12,radius*1.09,"FlagBinding")
	elif id=="torch":
		var fuel_scale:float=maxf(1.0,radius/.014)
		var rings:Array=[Vector3(length-.14,.019*fuel_scale,.018*fuel_scale),Vector3(length-.12,.031*fuel_scale,.028*fuel_scale),Vector3(length-.08,.035*fuel_scale,.030*fuel_scale),Vector3(length-.035,.032*fuel_scale,.029*fuel_scale),Vector3(length+.005,.025*fuel_scale,.023*fuel_scale)]
		_part(root,G.loft(rings,24,0,0,int(cfg.get("seed",731))),"ContinuousFuelWrap",cfg,"fabric","heavy_fabric")
		root.set_meta("fuel_profile",rings)
		_wrap(root,cfg,length-.13,.13,.033,"FuelBinding")

static func _shield(root: Node3D,cfg: Dictionary,id: String)->void:
	var width:=p(cfg,"width",.55 if id=="round_shield" else .30 if id=="buckler" else .65)
	var height:=p(cfg,"length",width if id in ["buckler","round_shield"] else .90)
	var thick:=p(cfg,"thickness",.021)
	if id=="heavy_protective_shield":
		_heavy_shield(root,cfg,width,height,thick);return
	var pts:=PackedVector2Array()
	if id in ["round_shield","buckler"]:
		for i in range(40): pts.append(Vector2(cos(TAU*i/40)*width*.5,height*.5+sin(TAU*i/40)*height*.5))
	else: pts=PackedVector2Array([Vector2(-width*.45,0),Vector2(width*.45,0),Vector2(width*.5,.05),Vector2(width*.5,height-.05),Vector2(width*.45,height),Vector2(-width*.45,height),Vector2(-width*.5,height-.05),Vector2(-width*.5,.05)])
	_part(root,G.profile(pts,thick,.004),"ShieldBody",cfg,"body","hardwood",width*height*thick*.8)
	var path: Array=[]
	for q in pts: path.append(Vector3(q.x,q.y,0))
	path.append(path[0]); _part(root,G.tube(path,.008,8),"BoundRim",cfg,"fittings","leather")
	for y in [height*.33,height*.67]:
		_part(root,G.tube([Vector3(-width*.16,y,-thick*.5),Vector3(-width*.1,y,-.065),Vector3(width*.1,y,-.065),Vector3(width*.16,y,-thick*.5)],.009,8),"RetentionLoop%02d"%root.get_child_count(),cfg,"fittings","leather")
		for x in [-width*.16,width*.16]: _rivet(root,cfg,Vector3(x,y,thick*.5+.002),.007)
	if id in ["round_shield","buckler"]:
		var boss:=_part(root,G.lathe([Vector2(0,0),Vector2(width*.13,0),Vector2(width*.16,.01),Vector2(width*.13,.04),Vector2(width*.08,.07),Vector2(.001,.08)],32),"CentralBoss",cfg,"head","steel",TAU*pow(width*.16,2)*.0012)
		boss.rotation.x=PI*.5; boss.position=Vector3(0,height*.5,thick*.5)

static func _vessel(root: Node3D,cfg: Dictionary,id: String)->void:
	var h:=p(cfg,"length",.19); var r:=p(cfg,"width",.25)*.5
	var t:=clampf(p(cfg,"thickness",.004),.002,.012)
	if id=="frying_pan": h=.045
	var mid:=mat(cfg,"body","steel")
	# Gameplay shell estimate uses material gauge, not the solid envelope of a capped visual mesh.
	var gauge:float=.0009 if mid in ["steel","stainless_steel","aluminum","titanium_alloy"] else .0013 if mid in ["copper","bronze"] else .0030 if mid=="iron" else .0035
	if id in ["canteen","water_carrier"]:
		var perimeter:=PI*(3*(r+r*.5)-sqrt((3*r+r*.5)*(r+3*r*.5)))
		var body_volume:float=(perimeter*h*.84+2*PI*r*r*.5*.72)*gauge
		root.set_meta("capacity_litres",PI*maxf(r-gauge,0)*maxf(r*.5-gauge,0)*maxf(h-2*gauge,0)*.75*1000)
		_part(root,G.loft(G.smooth_rings([Vector3(0,r*.55,r*.3),Vector3(h*.10,r*.85,r*.43),Vector3(h*.3,r,r*.5),Vector3(h*.75,r*.92,r*.48),Vector3(h*.88,r*.60,r*.36),Vector3(h*.95,r*.24,r*.24),Vector3(h,r*.24,r*.24)],5),40),"ContainerBody",cfg,"body","stainless_steel",body_volume)
		_part(root,G.loft([Vector3(h,r*.26,r*.26),Vector3(h+.018,r*.26,r*.26),Vector3(h+.024,r*.21,r*.21)],24),"ScrewCap",cfg,"fittings","polymer",(PI*pow(r*.26,2)+TAU*r*.26*.018)*.0015)
		var strap_path:Array=[];var knots:Array=[Vector3(-r*.60,h*.88,0),Vector3(-r*.76,h+.045,0),Vector3(-r*.40,h+.10,0),Vector3(r*.40,h+.10,0),Vector3(r*.76,h+.045,0),Vector3(r*.60,h*.88,0)]
		for j in range(knots.size()-1):
			for k in range(8):strap_path.append(knots[j].cubic_interpolate(knots[j+1],knots[maxi(0,j-1)],knots[mini(knots.size()-1,j+2)],float(k)/8))
		strap_path.append(knots[-1]);var strap_cfg:=cfg.duplicate(true);strap_cfg.materials["carry_strap"]="heavy_fabric"
		var strap:=_part(root,G.tube(strap_path,.008,8),"CarryLoop",strap_cfg,"carry_strap","heavy_fabric");strap.scale.z=.26
		root.set_meta("intended_contacts",[{"id":"carry_left","point":[-r*.60,h*.88,0],"target_path":"ContainerBody","max_gap_m":.002},{"id":"carry_right","point":[r*.60,h*.88,0],"target_path":"ContainerBody","max_gap_m":.002}])

		return
	root.set_meta("capacity_litres",PI*pow(maxf(r-gauge,0),2)*maxf(h-gauge,0)*.88*1000)
	var sec: Array=[Vector2(.001,0),Vector2(r*.78,0),Vector2(r*.94,.012),Vector2(r,h*.85),Vector2(r,h),Vector2(r-t,h+.001),Vector2(r-t,h*.85),Vector2(r*.92,.016),Vector2(.001,t)]
	_part(root,G.lathe(sec,40),"VesselBody",cfg,"body","steel",(TAU*r*h*.92+PI*r*r*.88)*gauge)
	if id=="frying_pan":
		var handle:=_box(root,"PanHandle",Vector3(.035,.024,r*1.8),Vector3(0,h*.7,r+r*.85),cfg,"handle","hardwood",.007)
		_box(root,"HandleBracket",Vector3(.032,.018,.08),Vector3(0,h*.7,r+.02),cfg,"fittings","steel")
	else:
		for sign_value in [-1,1]:
			_part(root,G.tube([Vector3(sign_value*r*.96,h*.65,-r*.25),Vector3(sign_value*r*1.3,h*.72,-r*.25),Vector3(sign_value*r*1.38,h*.72,r*.25),Vector3(sign_value*r*.96,h*.65,r*.25)],.008,10),"Handle%d"%sign_value,cfg,"fittings","steel")
	if id in ["kettle","food_container","preservation_container"]:
		_part(root,G.lathe([Vector2(0,h+.016),Vector2(r*.35,h+.015),Vector2(r*.88,h+.006),Vector2(r*.97,h+.004),Vector2(r*.97,h-.002),Vector2(r*.35,h+.009),Vector2(0,h+.010)],36),"Lid",cfg,"body","steel",PI*pow(r*.97,2)*gauge)
		_box(root,"LidKnob",Vector3(.035,.025,.035),Vector3(0,h+.028,0),cfg,"fittings","hardwood",.008)
	if id=="kettle":
		_part(root,G.pipe([Vector3(r*.85,h*.25,0),Vector3(r*1.2,h*.45,0),Vector3(r*1.4,h*.75,0),Vector3(r*1.55,h*.84,0)],r*.14,minf(t,r*.035),20),"PourSpout",cfg,"body","steel")

static func _rack(root: Node3D,cfg: Dictionary,id: String)->void:
	var length:=p(cfg,"length",1.8); var width:=p(cfg,"width",.48)
	if id=="rope":
		var path: Array=[]
		for i in range(241):
			var t:=float(i)/240; var a:=t*TAU*5
			path.append(Vector3(cos(a)*.16,.012+t*.05,sin(a)*.16))
		_part(root,G.tube(path,p(cfg,"thickness",.012)*.5,8),"CoiledRope",cfg,"body","woven_rope",.0003)
		return
	if id=="cooking_stand":
		for i in range(3):
			var a:=TAU*i/3
			_part(root,G.tube([Vector3(cos(a)*width*.6,0,sin(a)*width*.6),Vector3(cos(a)*.018,length,sin(a)*.018)],.022,12),"TripodLeg%d"%i,cfg,"body","hardwood")
		_part(root,G.tube([Vector3(0,length*.94,0),Vector3(0,length*.62,0),Vector3(.025,length*.60,0),Vector3(.035,length*.64,0)],.005,8),"HangingPotHook",cfg,"fittings","steel")
		_wrap(root,cfg,length*.89,length*.08,.030,"TripodBinding")
		return
	if id in ["portable_ladder","rope_ladder"]:
		for sign_value in [-1,1]:
			if id=="rope_ladder": _part(root,G.tube([Vector3(sign_value*width*.5,0,0),Vector3(sign_value*width*.5,length,0)],.009,8),"SideRope%d"%sign_value,cfg,"body","woven_rope")
			else: _rack_member(root,cfg,"Rail%d"%sign_value,Vector3(.045,length,.055),Vector3(sign_value*width*.5,length*.5,0))
		for i in range(maxi(2,int(length/.28))): _rack_member(root,cfg,"Rung%02d"%i,Vector3(width+.04,.035,.06),Vector3(0,.16+i*.28,0))
	else:
		for x in [-width*.5,width*.5]:
			for z in [-.25,.25]:
				var n:=_rack_member(root,cfg,"Leg%02d"%root.get_child_count(),Vector3(.045,length,.045),Vector3(x,length*.5,z))
				n.rotation.x=.13 if z>0 else -.13
		for tier in [.35,.65,.92]:
			for z in [-.25,.25]:_rack_member(root,cfg,"TierSupport%02d"%root.get_child_count(),Vector3(width+.04,.04,.04),Vector3(0,length*tier,z))
			for i in range(5):_rack_member(root,cfg,"DryingSlat%02d"%root.get_child_count(),Vector3(.025,.025,.56),Vector3(-width*.45+i*width*.225,length*tier+.02,0))

static func _rack_member(root:Node3D,cfg:Dictionary,label:String,size:Vector3,pos:Vector3)->MeshInstance3D:
	if mat(cfg,"body","hardwood")!="bamboo":return _box(root,label,size,pos,cfg)
	var axis:=size.max_axis_index();var length:float=size[axis];var radius:=minf(size[(axis+1)%3],size[(axis+2)%3])*.48
	var rings:Array=[];var nodes:=maxi(1,int(length/.24))
	for i in range(nodes*10+1):
		var t:=float(i)/(nodes*10);var node_bulge:=pow(maxf(0.0,cos(t*nodes*TAU)),18)*.10
		var r:=radius*(1.0-.08*t+node_bulge);rings.append(Vector3(t*length-length*.5,r,r))
	var mesh:=_part(root,G.loft(rings,12),label,cfg,"body","bamboo",PI*radius*radius*length*.28)
	mesh.position=pos
	if axis==0:mesh.rotation.z=-PI*.5
	elif axis==2:mesh.rotation.x=PI*.5
	return mesh

static func _building(root: Node3D,cfg: Dictionary,id: String)->void:
	var width:=p(cfg,"width",1.2); var height:=p(cfg,"length",1.0); var depth:=p(cfg,"depth",.6)
	var plank:=.11
	if id in ["foundation","roof","ramp","crop_bed","watchtower_module"]:
		_special_building(root,cfg,id,width,height,depth);return
	if id in ["post","pillar"]:
		_box(root,"StructuralPost",Vector3(width*.12,height,width*.12),Vector3(0,height*.5,0),cfg,"body","hardwood",.008); return
	if id in ["basic_workbench","woodworking_bench","stoneworking_station","sewing_station","leatherworking_station","armor_assembly_bench"]:
		for x in [-width*.4,width*.4]:
			for z in [-depth*.35,depth*.35]: _box(root,"TenonedLeg%02d"%root.get_child_count(),Vector3(.075,height-.065,.075),Vector3(x,(height-.065)*.5,z),cfg)
		for z in [-depth*.35,depth*.35]: _box(root,"Apron%02d"%root.get_child_count(),Vector3(width*.86,.14,.04),Vector3(0,height-.16,z),cfg)
		for x in [-width*.4,width*.4]: _box(root,"Stretcher%02d"%root.get_child_count(),Vector3(.04,.08,depth*.75),Vector3(x,.20,0),cfg)
		for i in range(maxi(2,int(depth/plank))): _box(root,"TopPlank%02d"%i,Vector3(width,.065,plank-.003),Vector3(0,height-.032,-depth*.5+plank*.5+i*plank),cfg)
		if id=="woodworking_bench":_woodworking_details(root,cfg,width,height,depth)
		return
	if id in ["stairs","ramp"]:
		var count:=maxi(3,int(height/.18))
		for i in range(count): _box(root,"Step%02d"%i,Vector3(width,.06,depth/count+.02),Vector3(0,(i+1)*height/count,-depth*.5+(i+.5)*depth/count),cfg)
		for x in [-width*.4,width*.4]:
			var n:=_box(root,"Stringer%02d"%root.get_child_count(),Vector3(.065,sqrt(height*height+depth*depth),.1),Vector3(x,height*.5,0),cfg)
			n.rotation.x=atan2(depth,height)
		return
	if id in ["foundation","floor","roof","bridge_module","dock_module","crop_bed"]:
		for i in range(maxi(2,int(depth/plank))): _box(root,"DeckPlank%02d"%i,Vector3(width,.045,plank-.004),Vector3(0,.12,-depth*.5+plank*.5+i*plank),cfg)
		for x in [-width*.36,width*.36]: _box(root,"Joist%02d"%root.get_child_count(),Vector3(.065,.10,depth),Vector3(x,.045,0),cfg)
		if id=="bridge_module":
			for x in [-width*.47,width*.47]:
				for z in [-depth*.42,depth*.42]:_box(root,"BridgeRailPost%02d"%root.get_child_count(),Vector3(.055,.85,.055),Vector3(x,.55,z),cfg)
				_box(root,"BridgeHandrail%02d"%root.get_child_count(),Vector3(.06,.06,depth),Vector3(x,.96,0),cfg)
		elif id=="dock_module":
			for x in [-width*.40,width*.40]:
				for z in [-depth*.35,depth*.35]:_part(root,G.loft([Vector3(-.60,.065,.065),Vector3(.23,.065,.065)],14),"DockPiling%02d"%root.get_child_count(),cfg,"body","hardwood").position=Vector3(x,0,z)
		return
	if id in ["storage_chest","planter"]:
		var courses:=maxi(2,int(ceil(height/plank)));var course_height:=height/courses
		for z in [-depth*.5,depth*.5]:
			for j in range(courses): _box(root,"SidePlank%02d"%root.get_child_count(),Vector3(width,course_height-.002,.025),Vector3(0,(j+.5)*course_height,z),cfg)
		for x in [-width*.5,width*.5]:
			for j in range(courses): _box(root,"EndPlank%02d"%root.get_child_count(),Vector3(.025,course_height-.002,depth),Vector3(x,(j+.5)*course_height,0),cfg)
		_box(root,"Bottom",Vector3(width,.025,depth),Vector3(0,.012,0),cfg)
		if id=="storage_chest":
			_box(root,"Lid",Vector3(width+.025,.035,depth+.025),Vector3(0,height+.0165,0),cfg)
			for x in [-width*.30,width*.30]:
				_box(root,"LidHinge%02d"%root.get_child_count(),Vector3(.055,.055,.007),Vector3(x,height-.012,-depth*.5-.016),cfg,"fittings","steel",.003)
			_box(root,"LidLatch",Vector3(.045,.075,.008),Vector3(0,height-.015,depth*.5+.016),cfg,"fittings","steel",.003)
		return

	if id=="storage_shelf":
		for x in [-width*.5,width*.5]: _box(root,"Upright%d"%root.get_child_count(),Vector3(.045,height,depth),Vector3(x,height*.5,0),cfg)
		for i in range(4): _box(root,"Shelf%d"%i,Vector3(width,.035,depth),Vector3(0,.05+i*(height-.1)/3,0),cfg)
		return
	if id=="barricade":
		for x in [-width*.38,0.0,width*.38]:
			for sign_value in [-1,1]:
				var brace:=_box(root,"CrossedBrace%02d"%root.get_child_count(),Vector3(.075,height,.075),Vector3(x,height*.43,0),cfg)
				brace.rotation.x=sign_value*atan2(depth,height*.86)
			_box(root,"BindingPlate%02d"%root.get_child_count(),Vector3(.09,.10,.09),Vector3(x,height*.43,0),cfg,"fittings","steel",.008)
		_box(root,"BarrierCrossrail",Vector3(width,.075,.075),Vector3(0,height*.43,0),cfg)
		return
	# Framed wall/fence/gate modules. Boundary geometry is connected, not a giant cube.
	for x in [-width*.48,width*.48]: _box(root,"FramePost%02d"%root.get_child_count(),Vector3(.075,height,depth),Vector3(x,height*.5,0),cfg)
	for y in [.10,height-.10]: _box(root,"HorizontalRail%02d"%root.get_child_count(),Vector3(width,.065,depth*.8),Vector3(0,y,0),cfg)
	var count:=maxi(3,int(width/(.17 if id in ["fence","gate"] else .12)))
	for i in range(count):
		var x: float=-width*.45+(i+.5)*width*.9/count
		var board_width:=width*.9/count-(.045 if id in ["fence","gate"] else .008)
		if id=="window" and absf(x)<width*.25:
			_box(root,"BelowSillBoard%02d"%i,Vector3(board_width,height*.35,depth*.30),Vector3(x,height*.175,depth*.52),cfg)
			_box(root,"AboveHeaderBoard%02d"%i,Vector3(board_width,height*.19,depth*.30),Vector3(x,height*.905,depth*.52),cfg)
			continue
		_box(root,"Board%02d"%i,Vector3(board_width,height-.03,depth*.30),Vector3(x,height*.5,depth*.52),cfg)
	if id=="window":
		for y in [height*.35,height*.81]:_box(root,"WindowSill" if y<height*.5 else "WindowHeader",Vector3(width*.58,.055,depth*1.12),Vector3(0,y,depth*.34),cfg)
		for x in [-width*.27,width*.27]:_box(root,"WindowJamb%02d"%root.get_child_count(),Vector3(.055,height*.46,depth*.75),Vector3(x,height*.58,depth*.36),cfg)
	if id in ["door","gate"]:
		var brace:=_box(root,"DiagonalDoorBrace",Vector3(.065,sqrt(pow(width*.85,2)+pow(height*.72,2)),depth*.28),Vector3(0,height*.5,-depth*.43),cfg)
		brace.rotation.z=-atan2(width*.85,height*.72)
		for y in [height*.2,height*.8]:_box(root,"DoorHinge%02d"%root.get_child_count(),Vector3(.14,.055,.015),Vector3(-width*.43,y,depth*.70),cfg,"fittings","steel")
		_part(root,G.tube([Vector3(width*.31,height*.48,depth*.72),Vector3(width*.31,height*.48,depth*.95),Vector3(width*.31,height*.60,depth*.95),Vector3(width*.31,height*.60,depth*.72)],.010,10),"DoorHandle",cfg,"fittings","steel")


static func _forged_axe_head(root: Node3D,cfg: Dictionary,length: float,size_value: float,haft_radius: float)->void:
	var scale_value:=size_value/.22
	var center_y:=length-.034*scale_value
	# Six cross-sections define a thick eye/poll, forged cheek and thin continuous bit.
	# The edge follows a shallow arc; the blade is not an extruded fan silhouette.
	var stations: Array=[Vector4(-.065,.023,-.024,.018),Vector4(-.046,.025,-.025,.020),Vector4(-.021,.031,-.034,.027),Vector4(.001,.033,-.036,.029),Vector4(.025,.033,-.026,.023),Vector4(.055,.034,-.034,.015),Vector4(.083,.035,-.053,.009),Vector4(.104,.036,-.068,.0035),Vector4(.115,.036,-.070,.0008)]
	var vertices: Array=[]; var uvs: Array=[]; var rows:=10
	for side in [-1.0,1.0]:
		for j in range(stations.size()-1):
			for i in range(rows):
				var quad: Array=[]; var tex: Array=[]
				for off in [Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1)]:
					var sj:=j+int(off.x); var t:=float(i+int(off.y))/rows; var sec: Vector4=stations[sj]
					var x:=sec.x
					if sj>=7: x+=.009*sin(t*PI)*float(sj-6)/2.0
					quad.append(Vector3(x*scale_value,center_y+lerpf(sec.z,sec.y,t)*scale_value,side*sec.w*scale_value*(.93+.07*sin(t*PI))))
					tex.append(Vector2((x+.05)/.18,t))
				if side>0: G._quad(vertices,uvs,quad[0],quad[3],quad[2],quad[1],tex[0],tex[3],tex[2],tex[1])
				else: G._quad(vertices,uvs,quad[0],quad[1],quad[2],quad[3],tex[0],tex[1],tex[2],tex[3])
	var side_vertices:=vertices.size()
	for j in range(stations.size()-1):
		var a: Vector4=stations[j]; var b: Vector4=stations[j+1]
		for top in [false,true]:
			var ay:=a.y if top else a.z; var by:=b.y if top else b.z
			var q: Array=[Vector3(a.x,ay,-a.w*.93)*scale_value,Vector3(b.x,by,-b.w*.93)*scale_value,Vector3(b.x,by,b.w*.93)*scale_value,Vector3(a.x,ay,a.w*.93)*scale_value]
			for k in range(4): q[k].y+=center_y
			if top: G._quad(vertices,uvs,q[0],q[3],q[2],q[1],Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
			else: G._quad(vertices,uvs,q[0],q[1],q[2],q[3],Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
	for end in [0,stations.size()-1]:
		var sec: Vector4=stations[end]
		var q: Array=[Vector3(sec.x,sec.z,-sec.w*.93)*scale_value,Vector3(sec.x,sec.y,-sec.w*.93)*scale_value,Vector3(sec.x,sec.y,sec.w*.93)*scale_value,Vector3(sec.x,sec.z,sec.w*.93)*scale_value]
		for k in range(4): q[k].y+=center_y
		if end==0: G._quad(vertices,uvs,q[0],q[3],q[2],q[1],Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
		else: G._quad(vertices,uvs,q[0],q[1],q[2],q[3],Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
	var head:=_part(root,_head_mesh(vertices,uvs,side_vertices),"ForgedHead",cfg,"head","steel",.00019*pow(scale_value,3))
	# End-grain haft proud of eye; visible wedge seated in wood, not a collar slapped on.
	var eye_top:=center_y+.031*scale_value
	_part(root,G.loft([Vector3(eye_top-.008,haft_radius*.98,haft_radius*.76),Vector3(eye_top+.003,haft_radius*.94,haft_radius*.72)],18),"HaftEnd",cfg,"handle","hardwood")
	_box(root,"SeatedWedge",Vector3(.0025,.008,haft_radius*1.18),Vector3(0,eye_top+.002,0),cfg,"fittings","steel",.0005)
	if mat(cfg,"head","steel") in ["stone","flint","chert","obsidian","granite","basalt"]: _wrap(root,cfg,center_y-.032,.067,haft_radius*1.5,"HeadLashing")


static func _ground_blade(root: Node3D,cfg: Dictionary,id: String,length: float,width: float,thick: float,base: float)->void:
	var stone:bool=str(cfg.get("materials",{}).get("head","steel")) in ["stone","flint","chert","obsidian","granite","basalt","quartz"]
	var verts: Array=[]; var uvs: Array=[]; var rows:=14 if stone else 26
	if stone:thick=maxf(thick*2.2,.009)
	var rng:=RandomNumberGenerator.new();rng.seed=int(cfg.get("seed",731))+4801
	var belly:float=p(cfg,"blade_belly",1.0)*rng.randf_range(.91,1.09)
	var tip_profile:float=clampf(p(cfg,"tip_profile",.35)+rng.randf_range(-.15,.15),0,1)
	var flakes: Array=[]
	for j in range(rows+1):flakes.append(rng.randf_range(.93,1.06))
	var symmetric: bool=id in ["dagger","sword"]
	var grids: Array=[]
	var side_vertices:=0
	for side in [-1.0,1.0]:
		var grid: Array=[]
		for j in range(rows+1):
			var t:=float(j)/rows
			var taper:=1.0
			if symmetric: taper=1.0 if t<.76 else maxf(.012,pow((1-t)/.24,.8))
			elif id=="machete": taper=(.70+.62*belly*sin(t*PI*.65)) if t<.86 else maxf(.012,(.70+.62*belly*sin(.86*PI*.65))*sqrt(maxf(0.0,1-pow((t-.86)/.14,2))))
			else: taper=1.0-.10*t if t<.73 else maxf(.012,lerpf(pow((1-t)/.27,.7),(1-t)/.27,tip_profile)*.927)
			var bend:=p(cfg,"curvature",0.0)*t*t
			var center:=bend+((.10+.30*tip_profile)*width*pow(t,6) if not symmetric and id!="machete" else .18*width*pow(t,6) if id=="machete" else 0.0)
			if stone:taper*=float(flakes[j]);center+=width*.018*sin(j*2.7)
			var left:=center-width*.46*taper; var right:=center+width*.46*taper
			if id=="knife":right+=width*.28*(belly-1.0)*sin(t*PI)
			right-=width*.030*(1.0-float(cfg.get("condition",1)))*pow(maxf(0,sin(j*2.3+int(cfg.get("seed",0))*.13)),4)*sin(t*PI)
			var stations: Array=[]
			if symmetric: stations=[Vector2(left,thick*.04),Vector2(center-width*.10*taper,thick*.5),Vector2(center+width*.10*taper,thick*.5),Vector2(right,thick*.04)]
			else: stations=[Vector2(left,thick*.48),Vector2(left+width*.18*taper,thick*.50),Vector2(right-width*.35*taper,thick*.50),Vector2(right,thick*.04)]
			if stone:stations=[Vector2(left,thick*.035),Vector2(center-width*.13*taper,thick*(.38+.13*sin(j*1.8+side))),Vector2(center+width*.13*taper,thick*(.40+.12*cos(j*2.1+side))),Vector2(right,thick*.035)]
			var row: Array=[]
			var workmanship:float=1.0+(1.0-float(cfg.get("quality",1)))*.07*sin(j*1.4+int(cfg.get("seed",0))*.07)
			for si in range(stations.size()):stations[si].y*=workmanship
			for sec: Vector2 in stations: row.append(Vector3(sec.x,base+length*t,side*sec.y*maxf(taper,.12)))
			grid.append(row)
		for j in range(rows):
			for i in range(3):
				if side>0: G._quad(verts,uvs,grid[j][i],grid[j+1][i],grid[j+1][i+1],grid[j][i+1],Vector2(float(i)/3,float(j)/rows),Vector2(float(i)/3,float(j+1)/rows),Vector2(float(i+1)/3,float(j+1)/rows),Vector2(float(i+1)/3,float(j)/rows))
				else: G._quad(verts,uvs,grid[j][i+1],grid[j+1][i+1],grid[j+1][i],grid[j][i],Vector2(float(i+1)/3,float(j)/rows),Vector2(float(i+1)/3,float(j+1)/rows),Vector2(float(i)/3,float(j+1)/rows),Vector2(float(i)/3,float(j)/rows))
		grids.append(grid)
	side_vertices=verts.size()
	for i in [0,3]:
		for j in range(rows):
			var a: Vector3=grids[0][j][i]; var b: Vector3=grids[0][j+1][i]; var c: Vector3=grids[1][j+1][i]; var d: Vector3=grids[1][j][i]
			AX.quad(verts,uvs,a,b,c,d,Vector3.LEFT if i==0 else Vector3.RIGHT)
	for j in [0,rows]:
		for i in range(3):
			var a: Vector3=grids[0][j][i]; var b: Vector3=grids[0][j][i+1]; var c: Vector3=grids[1][j][i+1]; var d: Vector3=grids[1][j][i]
			AX.quad(verts,uvs,a,b,c,d,Vector3.DOWN if j==0 else Vector3.UP)
	_part(root,_blade_surface_mesh(verts,uvs,side_vertices,stone),"KnappedBlade" if stone else "GroundBlade",cfg,"head","steel",length*width*thick*.64)


static func _head_mesh(vertices: Array,uvs: Array,side_count: int)->ArrayMesh:
	var st:=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for i in range(vertices.size()):
		st.set_smooth_group(0 if i<side_count else -1)
		st.set_uv(uvs[i]);st.add_vertex(vertices[i])
	st.generate_normals();st.generate_tangents();st.index();return st.commit()

static func _axe_haft(root: Node3D,cfg: Dictionary,length: float,radius: float)->void:
	var v: Array=[];var uv: Array=[];var rows:=28;var sides:=20;var grid: Array=[]
	for j in range(rows+1):
		var t:=float(j)/rows
		var swell:=.92+.42*exp(-pow((t-.035)*18,2))+.18*exp(-pow((t-.92)*9,2))-.09*exp(-pow((t-.32)*6,2))
		if j==0:swell*=.80
		var cx:=p(cfg,"curvature",.025)*sin(t*PI)*t-.016*sin(t*TAU)*(1-t)-.008*exp(-t*20)
		var ring: Array=[]
		for i in range(sides+1):
			var a:=TAU*i/sides;ring.append(Vector3(cx+cos(a)*radius*swell,length*t,sin(a)*radius*.78*swell))
		grid.append(ring)
	for j in range(rows):
		for i in range(sides):G._quad(v,uv,grid[j][i],grid[j+1][i],grid[j+1][i+1],grid[j][i+1],Vector2(float(i)/sides,float(j)/rows),Vector2(float(i)/sides,float(j+1)/rows),Vector2(float(i+1)/sides,float(j+1)/rows),Vector2(float(i+1)/sides,float(j)/rows))
	for end in [0,rows]:
		var center:=Vector3.ZERO
		for i in range(sides):center+=grid[end][i]
		center/=sides
		for i in range(sides):
			if end==0:G._tri(v,uv,center,grid[end][i],grid[end][i+1],Vector2(.5,.5),Vector2(0,0),Vector2(1,0))
			else:G._tri(v,uv,center,grid[end][i+1],grid[end][i],Vector2(.5,.5),Vector2(1,0),Vector2(0,0))
	_part(root,G._mesh_reversed(v,uv,true),"Handle",cfg,"handle","hardwood",PI*radius*radius*.78*length)


static func _stone_axe_head(root: Node3D,cfg: Dictionary,length: float,size_value: float,radius: float)->void:
	var sc:=size_value/.22;var y:=length-.045*sc
	var rings: Array=[Vector3(-.045,.018,.017)*sc,Vector3(-.025,.031,.025)*sc,Vector3(.012,.035,.029)*sc,Vector3(.052,.044,.023)*sc,Vector3(.088,.048,.013)*sc,Vector3(.115,.041,.002)*sc]
	var stone:=_part(root,G.loft(rings,10,0,.09,int(cfg.get("seed",0))),"KnappedStoneHead",cfg,"head","stone",.00022*pow(sc,3))
	stone.rotation.z=-PI*.5;stone.position.y=y
	_wrap(root,cfg,y-.043*sc,.088*sc,radius*1.65,"HeadLashing")
	# Cross-binding visibly ties the stone to its shaped wooden cradle.
	for i in range(4):
		var path: Array=[Vector3(-.028*sc,y-.04*sc,(i-1.5)*.009),Vector3(.035*sc,y+.039*sc,(i-1.5)*.009),Vector3(.044*sc,y+.02*sc,(i-1.5)*.009),Vector3(-.02*sc,y-.05*sc,(i-1.5)*.009)]
		_part(root,G.tube(path,.0025,5),"CrossBinding%d"%i,cfg,"fittings","woven_rope")


static func _grip_wrap(root: Node3D,cfg: Dictionary,id: String)->void:
	if id in ["axe","hatchet"]:
		AX.grip_wrap(root,cfg)
		return
	if root.has_meta("handle_profile"):
		_profile_grip(root,cfg)
		return
	var handle:=root.get_node_or_null("Handle")
	if handle and handle.has_meta("shaft_profile"):
		var d:Dictionary=handle.get_meta("shaft_profile")
		var span:float=minf(float(d.length)*.62,.32)
		var start:float=float(d.length)*.04
		var wrap_cfg:=cfg.duplicate(true);wrap_cfg.materials["fittings"]=str(cfg.materials.get("wrap","leather"))
		_wrap(root,wrap_cfg,start,span,float(d.radius),"GripWrap")



static func _heavy_shield(root: Node3D,cfg: Dictionary,w: float,h: float,t: float)->void:
	var vertices: Array=[];var uv: Array=[];var strips:=20
	for side in [-1.0,1.0]:
		for i in range(strips):
			var u0:=float(i)/strips;var u1:=float(i+1)/strips
			var x0: float=(u0-.5)*w;var x1: float=(u1-.5)*w
			var z0: float=.09*(1-pow((u0-.5)*2,2))+side*t*.5;var z1: float=.09*(1-pow((u1-.5)*2,2))+side*t*.5
			if side>0:G._quad(vertices,uv,Vector3(x0,0,z0),Vector3(x0,h,z0),Vector3(x1,h,z1),Vector3(x1,0,z1),Vector2(u0,0),Vector2(u0,1),Vector2(u1,1),Vector2(u1,0))
			else:G._quad(vertices,uv,Vector3(x1,0,z1),Vector3(x1,h,z1),Vector3(x0,h,z0),Vector3(x0,0,z0),Vector2(u1,0),Vector2(u1,1),Vector2(u0,1),Vector2(u0,0))
	_part(root,G._mesh(vertices,uv,true),"CurvedShieldBody",cfg,"body","steel",w*h*t)
	for y in [0.0,h]:
		var path: Array=[]
		for i in range(strips+1):
			var u:=float(i)/strips;path.append(Vector3((u-.5)*w,y,.09*(1-pow((u-.5)*2,2))))
		_part(root,G.tube(path,t*.65,8),"EdgeGuard%02d"%root.get_child_count(),cfg,"fittings","rubber")
	for x in [-w*.5,w*.5]:_part(root,G.tube([Vector3(x,0,0),Vector3(x,h,0)],t*.65,8),"SideGuard%02d"%root.get_child_count(),cfg,"fittings","rubber")
	for y in [h*.35,h*.65]:
		_part(root,G.tube([Vector3(-w*.16,y,.07),Vector3(-w*.13,y,-.045),Vector3(w*.13,y,-.045),Vector3(w*.16,y,.07)],.012,10),"RetentionHandle%02d"%root.get_child_count(),cfg,"handle","rubber")
		for x in [-w*.16,w*.16]:_rivet(root,cfg,Vector3(x,y,.095),.008)
	root.set_meta("assemblies",{})

static func _special_building(root: Node3D,cfg: Dictionary,id: String,w: float,h: float,d: float)->void:
	if id=="crop_bed":
		for z in [-d*.5,d*.5]:_box(root,"RaisedBedSide%02d"%root.get_child_count(),Vector3(w,.28,.035),Vector3(0,.14,z),cfg)
		for x in [-w*.5,w*.5]:_box(root,"RaisedBedEnd%02d"%root.get_child_count(),Vector3(.035,.28,d),Vector3(x,.14,0),cfg)
		var soil:=_box(root,"SoilBody",Vector3(w-.04,.19,d-.04),Vector3(0,.105,0),cfg,"body","stone",.008)
		soil.material_override=M.make("stone",float(cfg.get("condition",1.0)),int(cfg.get("seed",0))).duplicate();soil.set_meta("material_id","stone");soil.material_override.albedo_color=Color(.16,.105,.065);soil.material_override.metallic=0;soil.material_override.roughness=1
		for x in [-w*.48,w*.48]:
			for z in [-d*.48,d*.48]:_box(root,"CornerPost%02d"%root.get_child_count(),Vector3(.05,.32,.05),Vector3(x,.16,z),cfg)
		return
	if id=="ramp":
		var span:=sqrt(h*h+d*d);var pitch:=atan2(h,d);var count:=maxi(4,int(span/.15))
		for i in range(count):
			var t:=float(i+.5)/count;var board:=_box(root,"RampPlank%02d"%i,Vector3(w,.045,span/count-.003),Vector3(0,t*h,(t-.5)*d),cfg);board.rotation.x=-pitch
		for x in [-w*.37,w*.37]:
			var rail:=_box(root,"RampStringer%02d"%root.get_child_count(),Vector3(.065,.10,span),Vector3(x,h*.5-.06,0),cfg);rail.rotation.x=-pitch
		return
	if id=="roof":
		var ridge:=minf(h,w*.45);var slope:=atan2(ridge,w*.5);var span:=sqrt(ridge*ridge+w*w*.25);var count:=maxi(3,int(d/.14))
		for sign_value in [-1,1]:
			for i in range(count):
				var board:=_box(root,"RoofBoard%02d"%root.get_child_count(),Vector3(span,.035,d/count-.003),Vector3(sign_value*w*.25,ridge*.5,(float(i+.5)/count-.5)*d),cfg);board.rotation.z=-sign_value*slope
			for z in [-d*.4,d*.4]:
				var beam:=_box(root,"Rafter%02d"%root.get_child_count(),Vector3(span,.065,.055),Vector3(sign_value*w*.25,ridge*.5-.05,z),cfg);beam.rotation.z=-sign_value*slope
		_part(root,G.tube([Vector3(0,ridge,-d*.52),Vector3(0,ridge,d*.52)],.025,12),"RidgeCap",cfg,"body","hardwood")
		return
	var deck_y:=.30 if id=="foundation" else h
	for x in [-w*.42,w*.42]:
		for z in [-d*.42,d*.42]:_box(root,"SupportPost%02d"%root.get_child_count(),Vector3(.10,deck_y,.10),Vector3(x,deck_y*.5,z),cfg)
	for i in range(maxi(3,int(d/.13))):_box(root,"DeckPlank%02d"%i,Vector3(w,.045,.125),Vector3(0,deck_y,-d*.5+.065+i*.13),cfg)
	for x in [-w*.42,w*.42]:_box(root,"SupportBeam%02d"%root.get_child_count(),Vector3(.07,.12,d),Vector3(x,deck_y-.07,0),cfg)
	if id=="watchtower_module":
		for x in [-w*.42,w*.42]:
			for z in [-d*.42,d*.42]:_box(root,"RailingPost%02d"%root.get_child_count(),Vector3(.055,.85,.055),Vector3(x,deck_y+.425,z),cfg)
		for z in [-d*.42,d*.42]:_box(root,"GuardRail%02d"%root.get_child_count(),Vector3(w,.055,.055),Vector3(0,deck_y+.82,z),cfg)
		for x in [-w*.42,w*.42]:_box(root,"GuardRail%02d"%root.get_child_count(),Vector3(.055,.055,d),Vector3(x,deck_y+.82,0),cfg)


static func _sword_hilt(root: Node3D,cfg: Dictionary,id: String,grip: float,blade_width: float)->void:
	var radius:=.017 if id=="sword" else .016
	var rings: Array=[Vector3(.018,radius*1.08,radius*.80),Vector3(.032,radius,radius*.76),Vector3(grip*.5,radius*.95,radius*.73),Vector3(grip-.025,radius*.87,radius*.70),Vector3(grip-.006,radius,radius*.78)]
	_part(root,G.loft(rings,20,0,0),"Handle",cfg,"handle","leather",grip*PI*radius*radius*.76)
	var guard_width:=maxf(.18,blade_width*3.2) if id=="sword" else maxf(.105,blade_width*2.7)
	var q:=guard_width*.5
	var shape:=PackedVector2Array([Vector2(-q,grip-.023),Vector2(-q*.94,grip-.004),Vector2(-q*.3,grip+.011),Vector2(q*.3,grip+.011),Vector2(q*.94,grip-.004),Vector2(q,grip-.023),Vector2(q*.86,grip-.028),Vector2(q*.25,grip-.006),Vector2(-q*.25,grip-.006),Vector2(-q*.86,grip-.028)])
	_part(root,G.profile(shape,.022,.004),"CrossGuard",cfg,"fittings","steel")
	var pr:=.027 if id=="sword" else .021
	_part(root,G.loft([Vector3(0,pr*.55,pr*.45),Vector3(.006,pr*.92,pr*.65),Vector3(.018,pr,pr*.70),Vector3(.028,pr*.76,pr*.58),Vector3(.034,radius,radius*.75)],24),"Pommel",cfg,"fittings","steel")
	_part(root,G.loft([Vector3(grip-.019,radius*1.09,radius*.84),Vector3(grip-.007,radius*1.09,radius*.84)],20),"GripFerrule",cfg,"fittings","steel")


static func _woodworking_details(root: Node3D,cfg: Dictionary,w: float,h: float,d: float)->void:
	# Front woodworking vise with timber-lined jaws and visible metal screw/guide exterior.
	var x: float=-w*.24;var jaw_w:=minf(w*.28,.28);var z:=d*.5
	_box(root,"FixedViseJaw",Vector3(jaw_w,.13,.040),Vector3(x,h-.065,z+.012),cfg,"body","hardwood",.006)
	_box(root,"MovingViseJaw",Vector3(jaw_w,.13,.045),Vector3(x,h-.065,z+.105),cfg,"body","hardwood",.006)
	for dx in [-jaw_w*.30,jaw_w*.30]:
		_part(root,G.tube([Vector3(x+dx,h-.09,z-.06),Vector3(x+dx,h-.09,z+.125)],.008,12),"ViseGuide%02d"%root.get_child_count(),cfg,"fittings","steel")
	_part(root,G.tube([Vector3(x,h-.08,z-.08),Vector3(x,h-.08,z+.17)],.013,16),"ViseScrewExterior",cfg,"fittings","steel")
	_part(root,G.tube([Vector3(x-.09,h-.08,z+.17),Vector3(x+.09,h-.08,z+.17)],.007,12),"ViseHandle",cfg,"fittings","steel")
	for dx in [-.09,.09]:_box(root,"ViseHandleStop%02d"%root.get_child_count(),Vector3(.016,.019,.019),Vector3(x+dx,h-.08,z+.17),cfg,"handle","hardwood",.006)
	# Bench dogs sit in the top; they are real raised pegs, not painted holes.
	for i in range(5):
		var dog:=_part(root,G.loft([Vector3(h-.012,.008,.008),Vector3(h+.018,.008,.008),Vector3(h+.021,.007,.007)],12),"BenchDog%02d"%i,cfg,"fittings","steel")
		dog.position=Vector3(-w*.30+i*w*.15,0,d*.22)
	# Recessed rear tool trough plus lower storage slats supported on existing stretchers.
	_box(root,"ToolTroughBack",Vector3(w*.88,.07,.018),Vector3(0,h+.035,-d*.42),cfg)
	_box(root,"ToolTroughFront",Vector3(w*.88,.04,.018),Vector3(0,h+.020,-d*.25),cfg)
	for xx in [-w*.44,w*.44]:_box(root,"ToolTroughEnd%02d"%root.get_child_count(),Vector3(.018,.07,d*.18),Vector3(xx,h+.035,-d*.335),cfg)
	for i in range(5):_box(root,"StorageShelfPlank%02d"%i,Vector3(w*.78,.025,d*.12),Vector3(0,.255,-d*.28+i*d*.14),cfg)

static func _blade_surface_mesh(v:Array,uv:Array,side_count:int,stone:bool)->ArrayMesh:
	var st:=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for i in range(v.size()):
		st.set_smooth_group(-1 if stone or i>=side_count else (0 if i<side_count/2 else 1));st.set_uv(uv[i]);st.add_vertex(v[i])
	st.generate_normals();st.generate_tangents();st.index();return st.commit()

static func _generic_lanyard(root:Node3D,cfg:Dictionary)->void:
	var handle:=root.get_node_or_null("Handle")
	var profiled:bool=root.has_meta("handle_profile")
	if not profiled and (not handle or not handle.has_meta("shaft_profile")):return
	var d:Dictionary=handle.get_meta("shaft_profile") if not profiled else {}
	var height:float=float(root.get_meta("handle_profile")[-1][0]) if profiled else float(d.length)
	var surface:Vector4=AX.shaft(d,.045) if not profiled else Vector4(0,height*.06,0,0)
	var flexible:=cfg.duplicate(true)
	if AX.is_metal(mat(cfg,"fittings","woven_rope")):flexible.materials.fittings="leather"
	var length:float=clampf(height*.25,.055,.14);var path:Array=[]
	for i in range(49):
		var a:=TAU*i/48
		path.append(_profile_point(root,surface.y,a,.0012) if profiled else AX.shaft_point(d,.045,a)+Vector3(cos(a),0,sin(a))*.0012)
	path[-1]=path[0] # Exact closed endpoint even for fractional-power salvage profiles.
	var anchor:=_part(root,AX.metric_tube(G.tube(path,.0015,8),.0015),"LanyardAnchor",flexible,"fittings","woven_rope");anchor.set_meta("uv_units","metres")
	var top:Vector3=path[12];var hang:Array=[]
	for i in range(49):
		var a:=TAU*i/48;hang.append(top+Vector3(sin(a)*length*.29,-length*(.5-.5*cos(a)),.012*sin(a*.5)))
	var loop:=_part(root,AX.metric_planar(AX.band(hang,.005,.0013)) if not AX.is_fiber(mat(flexible,"fittings","woven_rope")) else AX.metric_tube(G.tube(hang,.0015,8),.0015),"Lanyard",flexible,"fittings","woven_rope");loop.set_meta("uv_units","metres")
	AX.contact(root,"LanyardToAnchor",top,"LanyardAnchor",.003)
	AX.contact(root,"LanyardAnchorToGrip",top,"FittedGrip" if root.has_node("FittedGrip") else "SalvagedGripSleeve" if root.has_node("SalvagedGripSleeve") else "Handle",.0035)

static func _fuel_sample(root:Node3D,y:float)->Vector2:
	var rings:Array=root.get_meta("fuel_profile",[])
	for i in range(rings.size()-1):
		var a:Vector3=rings[i];var b:Vector3=rings[i+1]
		if y<=b.x:return Vector2(a.y,a.z).lerp(Vector2(b.y,b.z),clampf((y-a.x)/(b.x-a.x),0,1))
	return Vector2(rings[-1].y,rings[-1].z)
static func _fuel_binding(root:Node3D,cfg:Dictionary,start:float,span:float)->void:
	if AX.is_fiber(mat(cfg,"fittings","woven_rope")):
		var turns:int=maxi(5,int(span/.007));var path:Array=[]
		for i in range(turns*14+1):
			var t:=float(i)/(turns*14);var y:=start+span*t;var radii:=_fuel_sample(root,y);var a:=t*TAU*turns
			path.append(Vector3(cos(a)*(radii.x+.002),y,sin(a)*(radii.y+.002)))
		_part(root,G.tube(path,.0023,6),"FuelBinding",cfg,"fittings","woven_rope")
		for index in [int(path.size()*.15),int(path.size()*.5),int(path.size()*.85)]:AX.contact(root,"FuelBinding%d"%index,path[index],"ContinuousFuelWrap",.0035)
	else:
		for i in range(4):
			var y:float=start+span*(.12+.25*i);var height:=.014
			var vertices:Array=[];var uv:Array=[];var sides:=24;var rows:=3
			for row in range(rows):
				var y0:=y-height*.5+height*row/rows;var y1:=y-height*.5+height*(row+1)/rows
				var r0:=_fuel_sample(root,y0);var r1:=_fuel_sample(root,y1)
				for j in range(sides):
					var a:=TAU*j/sides;var b:=TAU*(j+1)/sides
					var inner0:=[Vector3(cos(a)*(r0.x+.0002),y0,sin(a)*(r0.y+.0002)),Vector3(cos(b)*(r0.x+.0002),y0,sin(b)*(r0.y+.0002))]
					var outer0:=[Vector3(cos(a)*(r0.x+.0025),y0,sin(a)*(r0.y+.0025)),Vector3(cos(b)*(r0.x+.0025),y0,sin(b)*(r0.y+.0025))]
					var inner1:=[Vector3(cos(a)*(r1.x+.0002),y1,sin(a)*(r1.y+.0002)),Vector3(cos(b)*(r1.x+.0002),y1,sin(b)*(r1.y+.0002))]
					var outer1:=[Vector3(cos(a)*(r1.x+.0025),y1,sin(a)*(r1.y+.0025)),Vector3(cos(b)*(r1.x+.0025),y1,sin(b)*(r1.y+.0025))]
					var normal:=Vector3(cos((a+b)*.5),0,sin((a+b)*.5))
					AX.quad(vertices,uv,outer0[0],outer1[0],outer1[1],outer0[1],normal);AX.quad(vertices,uv,inner0[0],inner1[0],inner1[1],inner0[1],-normal)
					if row==0:AX.quad(vertices,uv,inner0[0],inner0[1],outer0[1],outer0[0],Vector3.DOWN)
					if row==rows-1:AX.quad(vertices,uv,inner1[0],inner1[1],outer1[1],outer1[0],Vector3.UP)
			_part(root,G._mesh(vertices,uv,false),"FuelStrap%d"%i,cfg,"fittings","leather")
			var r:=_fuel_sample(root,y);AX.contact(root,"FuelStrap%d"%i,Vector3(0,y,r.y+.0002),"ContinuousFuelWrap",.003)

static func _profile_point(root:Node3D,y:float,angle:float,offset:float=0)->Vector3:
	var rows:Array=root.get_meta("handle_profile",[]);var row:Array=rows[-1]
	for i in range(rows.size()-1):
		if y<=float(rows[i+1][0]):
			var t:float=clampf((y-float(rows[i][0]))/(float(rows[i+1][0])-float(rows[i][0])),0,1)
			row=[]
			for k in range(4):row.append(lerpf(float(rows[i][k]),float(rows[i+1][k]),t))
			break
	var power:float=float(root.get_meta("handle_cross_power",2.0));var irregularity:float=float(root.get_meta("handle_irregularity",0.0));var t:float=y/maxf(float(rows[-1][0]),.001);var seed_value:int=int(root.get_meta("handle_seed",0))
	var uneven:float=1+irregularity*(sin(angle*3+t*5+seed_value*.13)*.6+cos(angle*5-t*3)*.4)
	var cx:float=signf(cos(angle))*pow(absf(cos(angle)),2.0/power);var cz:float=signf(sin(angle))*pow(absf(sin(angle)),2.0/power)
	return Vector3(float(row[1])+cx*(maxf(float(row[2])*uneven,float(row[2])+float(root.get_meta("grip_shell_thickness",.002)))+offset),y,cz*(maxf(float(row[3])*uneven,float(row[3])+float(root.get_meta("grip_shell_thickness",.002)))+offset))
static func _profile_grip(root:Node3D,cfg:Dictionary)->void:
	var rows:Array=root.get_meta("handle_profile",[])
	if rows.size()<2:return
	var h:float=float(rows[-1][0]);var start:float=h*.04;var span:float=clampf(p(cfg,"grip_length",.28)*h,.09,.30)
	var wrap_cfg:=cfg.duplicate(true);wrap_cfg.materials["fittings"]=str(cfg.materials.get("wrap","leather"));var material_id:String=wrap_cfg.materials.fittings
	var target:String="FittedGrip" if root.has_node("FittedGrip") else "SalvagedGripSleeve" if root.has_node("SalvagedGripSleeve") else "Handle"
	if AX.is_fiber(material_id):
		var rr:=.0024;var turns:int=maxi(5,int(span/(rr*2.1)));var detail:int=clampi(int(cfg.get("lod",1)),0,2);var samples:int=[10,12,16][detail];var sides:int=[5,6,8][detail];var path:Array=[]
		for i in range(turns*samples+1):
			var t:=float(i)/(turns*samples);path.append(_profile_point(root,start+span*t,t*TAU*turns,rr*.85))
		var node:=_part(root,AX.metric_tube(G.tube(path,rr,sides),rr),"GripWrap",wrap_cfg,"fittings","woven_rope");node.set_meta("uv_units","metres")
		for index in [int(path.size()*.2),int(path.size()*.5),int(path.size()*.8)]:AX.contact(root,"ProfileGrip%d"%index,path[index],target,rr+.003)
	else:
		var v:Array=[];var uv:Array=[];var sides:=24;var sections:int=maxi(2,ceili(span/.01))
		for row in range(sections):
			var y0:float=start+span*row/sections;var y1:float=start+span*(row+1)/sections
			for i in range(sides):
				var a:=TAU*i/sides;var b:=TAU*(i+1)/sides
				var ia0:=_profile_point(root,y0,a,.0001);var ib0:=_profile_point(root,y0,b,.0001);var ia1:=_profile_point(root,y1,a,.0001);var ib1:=_profile_point(root,y1,b,.0001)
				var oa0:=_profile_point(root,y0,a,.002);var ob0:=_profile_point(root,y0,b,.002);var oa1:=_profile_point(root,y1,a,.002);var ob1:=_profile_point(root,y1,b,.002)
				var normal:=Vector3(cos((a+b)*.5),0,sin((a+b)*.5))
				AX.quad(v,uv,oa0,oa1,ob1,ob0,normal);AX.quad(v,uv,ia0,ia1,ib1,ib0,-normal)
				if row==0:AX.quad(v,uv,ia0,ib0,ob0,oa0,Vector3.DOWN)
				if row==sections-1:AX.quad(v,uv,ia1,ib1,ob1,oa1,Vector3.UP)
		var node:=_part(root,AX.metric_planar(G._mesh(v,uv,false)),"GripSleeve",wrap_cfg,"fittings","leather");node.set_meta("uv_units","metres")
		for t in [.15,.50,.85]:AX.contact(root,"ProfileSleeve"+str(t),_profile_point(root,start+span*t,PI*.5,.0001),target,.003)
