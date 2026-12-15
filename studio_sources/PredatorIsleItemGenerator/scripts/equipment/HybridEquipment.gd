extends RefCounted
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const F=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/FlexibleCampProfiles.gd")
const SUPPORTED=["holster","water_collector","crossbow","snare","small_pouch","tool_belt","satchel","small_backpack","expedition_backpack","heavy_cargo_pack","medical_bag","quiver","weapon_sheath","waterskin","storage_case","resource_basket","ore_container","harvesting_basket","ore_collection_container","medical_pouch","first_aid_kit","bandage","wound_dressing","splint","sleeping_mat","bedroll","tent","tarp_shelter","hammock","bow","slingshot","hand_sling","fishing_rod","fishing_net","hunting_net","fish_trap","small_animal_cage_trap","bait_container","defensive_barrier_trap","raft","canoe","rowboat","small_sailboat","handcart","sled","snowshoes","portable_stretcher","flotation_vest","climbing_harness"]
static func supports(id: String)->bool: return id in SUPPORTED
static func generate(bp: Dictionary,cfg: Dictionary)->Node3D:
	var id:=str(bp.get("id",cfg.get("blueprint_id","")))
	if not supports(id): return null
	var root:=Node3D.new(); root.name=id.to_pascal_case()
	if id in ["small_pouch","tool_belt","satchel","small_backpack","expedition_backpack","heavy_cargo_pack","medical_bag","quiver","weapon_sheath","holster","waterskin","storage_case","resource_basket","ore_container","harvesting_basket","ore_collection_container","medical_pouch","first_aid_kit","bait_container","holster"]: _storage(root,cfg,id)
	elif id in ["sleeping_mat","bedroll","tent","tarp_shelter","hammock","water_collector","portable_stretcher"]: _camp(root,cfg,id)
	elif id in ["bow","crossbow","slingshot","hand_sling","fishing_rod"]: _bow(root,cfg,id)
	elif id in ["raft","canoe","rowboat","small_sailboat","handcart","sled","snowshoes"]: _transport(root,cfg,id)
	elif id in ["fishing_net","hunting_net","fish_trap","small_animal_cage_trap","tripwire_alarm","defensive_barrier_trap","snare"]: _net(root,cfg,id)
	elif id in ["flotation_vest","climbing_harness"]: _harness(root,cfg,id)
	else: _medical(root,cfg,id)
	if not root.has_meta("sockets"): root.set_meta("sockets",[])
	G.assemblies(root,{"body":["body","bladder","quiver","sheath","shell","belt","padded","panel","mat","canopy","hull","rod","stave","fork","pouch","frame","floatlog","bedplank","warp","support","dressing","strip","stake","canvasbed","webbing","basket","funnel","cage"],"straps":["strap","sling","carry","belt","binding","webbing"],"closure":["lid","flap","buckle","latch","stopper","retention"],"handle":["carry","sling","handle"],"connections":["strap","sling","carry","binding","webbing","pole","line","frame","lacing","cross","axle","strut","guide","string","elastic","rubberband","cord","gunwale","seat","weft","seam","rolledhead","weave","basketband","rib","oarlock","transom"]})
	if id in ["fish_trap","small_animal_cage_trap","fishing_net","hunting_net","holster","weapon_sheath","resource_basket","harvesting_basket","ore_container","ore_collection_container"]:G.batch_static(root)
	return G.finish(root)

## Soft-sided panel body: bowed faces and stitched seams use coherent connected topology.
static func _soft_body(root: Node3D,cfg: Dictionary,w: float,h: float,d: float,label: String="BagBody")->void:
	var rings: Array=[]
	for i in range(25):
		var t:=float(i)/24
		var width:=w*.5*(.84+.16*sin(t*PI))
		var depth:=d*.5*(.74+.26*sin(t*PI))
		rings.append(Vector3(t*h,width,depth))
	var mid:String=M.canonical_id(str(cfg.get("materials",{}).get("body","canvas")))
	var mesh:=G.loft(rings,[32,48,64][clampi(int(cfg.get("lod",1)),0,2)],.007,.003,int(cfg.get("seed",0)),4.0)
	if M.material_family(mid)=="flexible":
		mesh=_soft_front_folds(mesh,cfg,w,h,d)
	var shell:=E._part(root,mesh,label,cfg,"body","heavy_fabric",w*h*d*.12)
	shell.material_override=shell.material_override.duplicate()
	var tile:float=maxf(.005,float(shell.material_override.get_meta("physical_tile_m",.10)))
	shell.material_override.uv1_scale=Vector3((w+d)*2/tile,h/tile,1)
	shell.set_meta("fabric_construction","Fitted front panel with material-dependent slack and continuous bound seams")
	for sign_value in [-1,1]:
		var path: Array=[]
		for i in range(13):
			var t:=lerpf(.025,.975,float(i)/12);var angle:=.80
			path.append(Vector3(sign_value*w*.5*(.84+.16*sin(t*PI))*sqrt(cos(angle))+.007*sin(t*PI)*t,h*t,d*.5*(.74+.26*sin(t*PI))*sqrt(sin(angle))+.0015))
		E._part(root,G.tube(path,.0022,5),"BoundSeam%d"%sign_value,cfg,"fabric","heavy_fabric")

static func _soft_front_folds(mesh:ArrayMesh,cfg:Dictionary,w:float,h:float,d:float)->ArrayMesh:
	var arrays:=mesh.surface_get_arrays(0)
	var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
	var phase:float=float(posmod(int(cfg.get("seed",731)),97))*.061
	var strength:float=lerpf(.65,1.0,1.0-float(cfg.get("quality",.8)))
	var material_id:String=M.canonical_id(str(cfg.get("materials",{}).get("body","canvas")))
	if material_id=="leather":strength*=.62
	if material_id=="waterproof_fabric":strength*=.85
	for i in vertices.size():
		var point:Vector3=vertices[i]
		var t:float=clampf(point.y/maxf(.001,h),0,1)
		var u:float=point.x/maxf(.001,w*.5)
		# Restrict folds to the unsupported front interior: rear strap
		# anchors, top flap, panel edge and side fittings remain unchanged.
		var envelope:float=pow(maxf(0.0,1.0-absf(u)/.68),1.5)*pow(sin(clampf((t-.08)/.45,0,1)*PI),1.5)*smoothstep(d*.28,d*.43,point.z)
		# Two broad compression folds and smaller diagonal wrinkles. Fade before
		# the side seams and upper closure tabs, and never modify the rear face.
		var ridge:float=sin(u*7.5+t*17.0+phase)+.35*sin(u*19.0-t*13.0+phase)
		point.z+=minf(d*.16,.018)*envelope*ridge*strength
		vertices[i]=point
	arrays[Mesh.ARRAY_VERTEX]=vertices
	var one:=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
	var st:=SurfaceTool.new();st.create_from(one,0);st.generate_normals();st.generate_tangents()
	return st.commit()

static func _strap(root: Node3D,cfg: Dictionary,path: Array,width: float,label: String,material_key: String="fittings")->void:
	var smooth_path: Array=[]
	for i in range(path.size()-1):
		for j in range(5): smooth_path.append(path[i].cubic_interpolate(path[i+1],path[maxi(0,i-1)],path[mini(path.size()-1,i+2)],float(j)/5))
	smooth_path.append(path[-1]);path=smooth_path
	var material_id:=str(cfg.get("materials",{}).get(material_key,"leather"))
	if material_id in ["woven_rope","plant_fiber"]:
		# Paired load-bearing cords, not a textile ribbon painted as rope.
		for side in [-1.0,1.0]:
			var cord:Array=[]
			for i in path.size():
				var tangent:Vector3=(path[mini(i+1,path.size()-1)]-path[maxi(i-1,0)]).normalized()
				var across:=Vector3(tangent.y,-tangent.x,0).normalized()
				var fan:=sin(PI*float(i)/maxi(path.size()-1,1))
				cord.append(path[i]+across*side*width*.25*fan)
			E._part(root,G.tube(cord,clampf(width*.12,.0018,.0055),8),label+"Cord"+str(int(side)),cfg,material_key,"woven_rope")
		return
	var sides: Array=[];var old:=Vector3.RIGHT
	for i in range(path.size()):
		var tangent: Vector3=(path[mini(i+1,path.size()-1)]-path[maxi(i-1,0)]).normalized()
		var across:=Vector3(tangent.y,-tangent.x,0).normalized()
		if across.length_squared()<.1:across=old
		if across.dot(old)<0:across=-across
		old=across;sides.append(across*width*.5)
	var vertices: Array=[];var uvs: Array=[];var length:=0.0;var dz:=Vector3(0,0,.003)
	for i in range(path.size()-1):
		var a: Vector3=path[i];var b: Vector3=path[i+1];var sa: Vector3=sides[i];var sb: Vector3=sides[i+1]
		var next_length:=length+a.distance_to(b)
		G._quad(vertices,uvs,a-sa,b-sb,b+sb,a+sa,Vector2(0,length),Vector2(0,next_length),Vector2(1,next_length),Vector2(1,length))
		G._quad(vertices,uvs,a+sa+dz,b+sb+dz,b-sb+dz,a-sa+dz,Vector2(0,length),Vector2(0,next_length),Vector2(1,next_length),Vector2(1,length))
		G._quad(vertices,uvs,a-sa,a-sa+dz,b-sb+dz,b-sb,Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
		G._quad(vertices,uvs,a+sa,b+sb,b+sb+dz,a+sa+dz,Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
		length=next_length
	for end in [0,path.size()-1]:
		var a: Vector3=path[end];var side: Vector3=sides[end]
		if end==0:G._quad(vertices,uvs,a-side,a+side,a+side+dz,a-side+dz,Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
		else:G._quad(vertices,uvs,a-side,a-side+dz,a+side+dz,a+side,Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
	var strap:=E._part(root,G._mesh(vertices,uvs,true),label,cfg,material_key,"leather")
	strap.material_override=strap.material_override.duplicate();strap.material_override.uv1_scale=Vector3(width/.14,1/.14,1)

static func _storage(root: Node3D,cfg: Dictionary,id: String)->void:
	var w:=E.p(cfg,"width",.34); var h:=E.p(cfg,"length",.48); var d:=E.p(cfg,"depth",.18)
	root.set_meta("sockets",[{"id":"extra_pouch","category":"container","position":[w*.43,h*.20,0],"rotation":[0,0,0],"max_size":w*.5,"max_weight":3.0},{"id":"bedroll_straps","category":"strap","position":[0,h+.09,0],"rotation":[0,0,1.5708],"max_size":w*1.1,"max_weight":4.0}])
	if id in ["small_pouch","medical_pouch","bait_container"]: w=minf(w,.20); h=minf(h,.24); d=minf(d,.10)
	if id in ["quiver","weapon_sheath"]: w=minf(w,.12); d=minf(d,.075); h=maxf(h,.34)
	if id=="waterskin": pass
	if id in ["resource_basket","harvesting_basket"]:
		_harvest_basket(root,cfg,w,h,d)
		return
	if id in ["ore_collection_container","ore_container"]:
		_ore_carrier(root,cfg,w,h,d)
		return
	if id=="holster":
		root.scale=Vector3(w/.10,h/.24,E.p(cfg,"thickness",d)/.05)
		var shell_rings:=G.smooth_rings([Vector3(0,.020,.012),Vector3(.025,.035,.020),Vector3(.09,.044,.026),Vector3(.16,.048,.025),Vector3(.20,.046,.023),Vector3(.23,.043,.023)],4)
		E._part(root,G.pocket_shell(shell_rings,.003,32),"FormedHolster",cfg,"body","leather")
		_pocket_seams(root,cfg,shell_rings,"Holster")
		_strap(root,cfg,[Vector3(-.035,.17,.024),Vector3(-.030,.25,.030),Vector3(.02,.255,.030),Vector3(.032,.17,.024)],.017,"RetentionStrap")
		_fitting(root,cfg,"snap",Vector3(.031,.18,.031),"RetentionSnap")
		_contact(root,"retention_left",Vector3(-.035,.17,.024),"FormedHolster",.004);_contact(root,"retention_right",Vector3(.032,.17,.024),"FormedHolster",.004)
		_strap(root,cfg,[Vector3(-.025,.08,-.027),Vector3(-.025,.20,-.044),Vector3(.025,.20,-.044),Vector3(.025,.08,-.027)],.018,"BeltLoop")
		return
	if id=="waterskin":
		root.scale=Vector3(w/.22,h/.30,d/.12)
		root.set_meta("capacity_litres",3.2*root.scale.x*root.scale.y*root.scale.z)
		var rings: Array=[Vector3(0,.035,.022),Vector3(.025,.075,.042),Vector3(.10,.11,.06),Vector3(.20,.10,.05),Vector3(.26,.045,.025),Vector3(.29,.015,.015),Vector3(.31,.015,.015)]
		E._part(root,G.loft(G.smooth_rings(rings,5),36,0,.006,int(cfg.get("seed",0)),2.5),"LeatherBladder",cfg,"body","leather",.135*.0025)
		for side in [-1,1]:
			var seam:Array=[]
			for r:Vector3 in G.smooth_rings(rings,5):seam.append(Vector3(side*(r.y+.0008),r.x,0))
			E._part(root,G.tube(seam,.0016,6),"BladderBoundSeam"+str(side),cfg,"body","leather")
		E._part(root,G.loft([Vector3(.30,.017,.017),Vector3(.325,.018,.018),Vector3(.33,.015,.015)],18),"Stopper",cfg,"handle","hardwood")
		_strap(root,cfg,[Vector3(-.05,.25,0),Vector3(-.10,.40,0),Vector3(.10,.40,0),Vector3(.05,.25,0)],.016,"Sling")
		return
	if id=="quiver":
		root.scale.z=d/w
		E._part(root,G.lathe([Vector2(.001,0),Vector2(w*.35,0),Vector2(w*.5,h),Vector2(w*.5-.004,h),Vector2(w*.35-.004,.008),Vector2(.001,.008)],28),"OpenQuiver",cfg,"body","leather")
		_strap(root,cfg,[Vector3(w*.4,.06,0),Vector3(w*1.4,h*.5,0),Vector3(w*.5,h*.93,0)],.022,"CarrySling")
		return
	if id=="weapon_sheath":
		var shell_rings:=G.smooth_rings([Vector3(0,w*.05,d*.065),Vector3(h*.06,w*.24,d*.15),Vector3(h*.25,w*.34,d*.19),Vector3(h*.70,w*.39,d*.20),Vector3(h,w*.40,d*.20)],5)
		E._part(root,G.pocket_shell(shell_rings,minf(.003,d*.06),32),"ShapedSheath",cfg,"body","leather")
		_pocket_seams(root,cfg,shell_rings,"Sheath")
		_contact(root,"sheath_belt_left",Vector3(-w*.20,h*.86,-d*.18),"ShapedSheath",.004);_contact(root,"sheath_belt_right",Vector3(w*.20,h*.86,-d*.18),"ShapedSheath",.004)
		_strap(root,cfg,[Vector3(-w*.20,h*.86,-d*.18),Vector3(-w*.20,h+.035,-d*.45),Vector3(w*.20,h+.035,-d*.45),Vector3(w*.20,h*.86,-d*.18)],.015,"BeltLoop")
		return
	if id=="storage_case":
		var lower:=E._box(root,"CaseLowerShell",Vector3(w,h*.72,d),Vector3(0,h*.36,0),cfg,"body","polymer",.025)
		lower.set_meta("volume_m3",(w*d+2*h*.72*(w+d))*.003)
		var lid:=E._box(root,"CaseLid",Vector3(w+.002,h*.26,d+.002),Vector3(0,h*.845,0),cfg,"body","polymer",.023)
		lid.set_meta("volume_m3",(w*d+2*h*.26*(w+d))*.003)
		root.set_meta("capacity_litres",maxf(w-.006,0)*maxf(d-.006,0)*maxf(h*.97-.006,0)*1000)
		for sign_value in [-1,1]:
			_fitting(root,cfg,"buckle",Vector3(sign_value*w*.27,h*.70,d*.505),"CaseLatch%d"%sign_value)
			E._box(root,"CaseHinge%d"%sign_value,Vector3(.045,.055,.008),Vector3(sign_value*w*.27,h*.72,-d*.5-.003),cfg,"hardware","steel",.003)
		var bail:Array=[]
		for i in range(33):
			var t:=float(i)/32;bail.append(Vector3(-cos(t*PI)*w*.20,h*.975+sin(t*PI)*minf(w*.17,.07),0))
		E._part(root,G.tube(bail,clampf(w*.018,.004,.009),12),"RigidCarryBail",cfg,"handle","steel")
		for side in [-1,1]:
			var anchor:=Vector3(side*w*.20,h*.972,0)
			E._box(root,"BailMount"+str(side),Vector3(.024,.014,.027),anchor,cfg,"handle","steel",.004)
			_contact(root,"case_bail_mount"+str(side),anchor,"CaseLid",.01)

		return
	if id=="tool_belt":
		var path:Array=[];var normals:Array=[]
		for i in range(49):
			var angle:=TAU*i/48;path.append(Vector3(cos(angle)*w*.5,.28,sin(angle)*d*.5));normals.append(Vector3(cos(angle),0,sin(angle)))
		_basket_strip(root,cfg,path,normals,clampf(h*.18,.035,.09),.004,"Belt")
		for i in range(4):
			var x:float=-w*.4+i*w*.27;var belt_z:float=sqrt(maxf(0.0,1.0-pow(x/(w*.5),2)))*d*.5
			var holder:=Node3D.new();holder.name="Pouch%d"%i;root.add_child(holder);holder.position=Vector3(x,.08,belt_z+d*.08)
			var pouch_rings:Array=[Vector3(0,w*.085,d*.075),Vector3(.025,w*.11,d*.105),Vector3(.12,w*.115,d*.11),Vector3(.18,w*.11,d*.105)]
			E._part(holder,G.pocket_shell(G.smooth_rings(pouch_rings,3),.0025,24),"OpenToolPouch",cfg,"fabric","heavy_fabric")
			# Sewn rear tabs bridge pocket lip to belt even at the narrowest band.
			E._box(root,"PouchBeltTab%d"%i,Vector3(w*.065,.05,maxf(.004,d*.06)),Vector3(holder.position.x,.265,belt_z+.002),cfg,"fabric","heavy_fabric",.002)
		_fitting(root,cfg,"buckle",Vector3(0,.28,d*.5+.007),"BeltBuckle")
		return
	_soft_body(root,cfg,w,h,d)
	_flap(root,cfg,w*.95,h,d,"OverlappingLid")
	# Two real shoulder loops anchored to upper and lower back panels.
	if id in ["small_backpack","expedition_backpack","heavy_cargo_pack"]:
		for sign_value in [-1,1]:
			var upper:=Vector3(sign_value*w*.24,h*.88,-_body_surface_z(w,h,d,sign_value*w*.24,h*.88)+.001);var lower:=Vector3(sign_value*w*.28,h*.12,-_body_surface_z(w,h,d,sign_value*w*.28,h*.12)+.001)
			_strap(root,cfg,[upper,Vector3(sign_value*w*.28,h*.82,-d*.85),Vector3(sign_value*w*.27,h*.52,-d*1.22),Vector3(sign_value*w*.27,h*.25,-d*.90),lower],.045,"ShoulderStrap%d"%sign_value)
			_contact(root,"shoulder_upper_%d"%sign_value,upper,"BagBody",.004);_contact(root,"shoulder_lower_%d"%sign_value,lower,"BagBody",.004)
		_strap(root,cfg,[Vector3(-w*.18,h-.001,-d*.12),Vector3(-w*.17,h+.024,-d*.12),Vector3(-w*.10,h+.045,-d*.12),Vector3(w*.10,h+.045,-d*.12),Vector3(w*.17,h+.024,-d*.12),Vector3(w*.18,h-.001,-d*.12)],.018,"FabricCarryLoop","handle")
		_contact(root,"carry_left",Vector3(-w*.18,h-.001,-d*.12),"BagBody",.003);_contact(root,"carry_right",Vector3(w*.18,h-.001,-d*.12),"BagBody",.003)
		var pocket:=Node3D.new(); pocket.name="FrontPocket"; root.add_child(pocket); pocket.position=Vector3(0,h*.16,d*.41)
		_soft_body(pocket,cfg,w*.72,h*.42,d*.38,"PocketBody")
		_flap(pocket,cfg,w*.70,h*.42,d*.38,"PocketFlap")
	else:
		_strap(root,cfg,[Vector3(-w*.4,h*.8,0),Vector3(-w*.47,h+.20,0),Vector3(w*.47,h+.20,0),Vector3(w*.4,h*.8,0)],.026,"CarryStrap")
	if id=="heavy_cargo_pack":
		for sign_value in [-1,1]:
			E._part(root,G.tube([Vector3(sign_value*w*.37,.02,-d*.55),Vector3(sign_value*w*.37,h+.045,-d*.55)],.012,12),"CargoFrameUpright%d"%sign_value,cfg,"frame","aluminum")
			var pad:=Node3D.new();pad.name="HipPad%d"%sign_value;root.add_child(pad);pad.position=Vector3(sign_value*w*.42,h*.06,-d*.62);pad.rotation.y=sign_value*.55
			_soft_body(pad,cfg,w*.48,.095,.045,"PaddedHipBelt")
		for y in [h*.10,h*.52,h*.94]:E._part(root,G.tube([Vector3(-w*.37,y,-d*.55),Vector3(w*.37,y,-d*.55)],.010,12),"CargoFrameCrossbar%02d"%root.get_child_count(),cfg,"frame","aluminum")
		_strap(root,cfg,[Vector3(-w*.58,h*.11,-d*.85),Vector3(-w*.35,h*.11,-d*.60),Vector3(w*.35,h*.11,-d*.60),Vector3(w*.58,h*.11,-d*.85)],.065,"HipRetentionBelt")
	if id in ["medical_bag","first_aid_kit"]:
		var organizer:=Node3D.new();organizer.name="MedicalOrganizer";root.add_child(organizer);organizer.position=Vector3(0,h*.17,d*.46)
		_soft_body(organizer,cfg,w*.72,h*.36,d*.18,"DressingPocket")
		var insignia_mat:=StandardMaterial3D.new();insignia_mat.albedo_color=Color(.80,.83,.78);insignia_mat.roughness=.95
		var mark_y:=h*.37;var mark_z:=d*.58
		G.mesh_node(root,G.rounded_box(Vector3(w*.075,h*.20,.002),.002),"MedicalMarkVertical",insignia_mat,"cotton").position=Vector3(0,mark_y,mark_z)
		G.mesh_node(root,G.rounded_box(Vector3(w*.23,h*.065,.002),.002),"MedicalMarkHorizontal",insignia_mat,"cotton").position=Vector3(0,mark_y,mark_z+.0005)
	for sign_value in [-1,1]:
		_strap(root,cfg,[Vector3(sign_value*w*.26,h*.95,d*.25),Vector3(sign_value*w*.26,h*.78,d*.47),Vector3(sign_value*w*.26,h*.52,d*.47)],.025,"ClosureStrap%d"%sign_value)
		_fitting(root,cfg,"buckle",Vector3(sign_value*w*.26,h*.64,d*.49),"Buckle%d"%sign_value)
	if bool(cfg.get("attachments",{}).get("extra_pouch",false)):
		var extra:=Node3D.new();extra.name="AttachedSidePouch";root.add_child(extra);extra.position=Vector3(w*.55,h*.20,0)
		_soft_body(extra,cfg,w*.4,h*.42,d*.75,"AccessoryPouch")
		_flap(extra,cfg,w*.39,h*.42,d*.75,"AccessoryFlap")
		for fraction in [.31,.51]:
			var y:float=h*fraction
			var anchor:=Vector3(w*.36,y,_body_surface_z(w,h,d,w*.36,y)-.001)
			var target:=Vector3(w*.55,y,_body_surface_z(w*.4,h*.42,d*.75,0,y-h*.20)-.001)
			_strap(root,cfg,[anchor,anchor.lerp(target,.4)+Vector3(0,0,.003),target],clampf(h*.065,.009,.025),"AttachedPouchMount"+str(fraction))
			_contact(root,"pouch_body_"+str(fraction),anchor,"BagBody",.004)
			_contact(root,"pouch_mount_"+str(fraction),target,"AttachedSidePouch/AccessoryPouch",.004)
	if bool(cfg.get("attachments",{}).get("bedroll_straps",false)):
		_attached_bedroll(root,cfg,w,h,d)

static func _attached_bedroll(root:Node3D,cfg:Dictionary,w:float,h:float,d:float)->void:
	var radius:=clampf(minf(w*.22,d*.45),.020,.075)
	var ry:=radius*.85;var half:=w*.56;var cy:=h+ry-.003
	var rings:Array=[Vector3(-half,ry*.95,radius*.95),Vector3(-half*.87,ry,radius),Vector3(0,ry*1.015,radius*1.015),Vector3(half*.87,ry,radius),Vector3(half,ry*.95,radius*.95)]
	var roll:=E._part(root,G.loft(rings,32,0,.008,int(cfg.get("seed",0))),"AttachedBedroll",cfg,"fabric","heavy_fabric",w*radius*7.0*.002)
	roll.rotation.z=PI*.5;roll.position=Vector3(0,cy,0)
	# Folded textile edges at both ends distinguish a rolled blanket from a pipe.
	for sign_value in [-1.0,1.0]:
		var edge:Array=[]
		for i in range(81):
			var t:=float(i)/80;var angle:=t*TAU*1.7;var r:=lerpf(.12,.92,t)
			edge.append(Vector3(sign_value*(half+.0007),cy+cos(angle)*ry*r,sin(angle)*radius*r))
		E._part(root,G.tube(edge,minf(.0012,radius*.045),5),"AttachedBedrollFold"+str(sign_value),cfg,"fabric","heavy_fabric")
	var width:=clampf(w*.075,.012,.035)
	for side in [-1.0,1.0]:
		var x:float=side*w*.27
		var front:=Vector3(x,h*.72,_body_surface_z(w,h,d,x,h*.72)-.001)
		var back:=Vector3(x,h*.72,-_body_surface_z(w,h,d,x,h*.72)+.001)
		var path:Array=[front,Vector3(x,h*.91,_body_surface_z(w,h,d,x,h*.91)+.001)]
		for i in range(33):
			var a:=PI*.5-PI*float(i)/32
			path.append(Vector3(x,cy+cos(a)*(ry+.0015),sin(a)*(radius+.0015)))
		path.append(Vector3(x,h*.91,-_body_surface_z(w,h,d,x,h*.91)-.001));path.append(back)
		var fitting:=str(cfg.get("materials",{}).get("fittings","leather"))
		if fitting in ["woven_rope","plant_fiber"]:
			for offset in [-.22,.22]:
				var cord:Array=[]
				for point:Vector3 in path:cord.append(point+Vector3(width*offset,0,0))
				E._part(root,G.tube(cord,clampf(width*.12,.0018,.0035),8),"AttachedBedrollCord"+str(side)+str(offset),cfg,"fittings","woven_rope")
		else:
			_retention_ribbon(root,cfg,path,width,"AttachedBedrollStrap"+str(side))
			_fitting(root,cfg,"buckle",Vector3(x,h*.82,_body_surface_z(w,h,d,x,h*.82)+.004),"AttachedBedrollBuckle"+str(side))
			(root.get_child(root.get_child_count()-1) as Node3D).scale=Vector3.ONE*clampf(width/.025,.55,1.25)
		_contact(root,"bedroll_front_"+str(side),front,"BagBody",.004)
		_contact(root,"bedroll_back_"+str(side),back,"BagBody",.004)
		_contact(root,"bedroll_retention_"+str(side),Vector3(x,cy+ry+.0015,0),"AttachedBedroll",.004)
	root.set_meta("attached_bedroll",{"retention_paths":2,"seated_on_lid":true,"rolled_textile":true})

static func _retention_ribbon(root:Node3D,cfg:Dictionary,path:Array,width:float,label:String)->void:
	var v:Array=[];var uv:Array=[];var rows:Array=[];var normals:Array=[];var thick:=.0022
	for i in path.size():
		var tangent:Vector3=(path[mini(i+1,path.size()-1)]-path[maxi(i-1,0)]).normalized()
		var normal:=Vector3(0,-tangent.z,tangent.y).normalized();normals.append(normal)
		rows.append([path[i]-Vector3.RIGHT*width*.5-normal*thick*.5,path[i]+Vector3.RIGHT*width*.5-normal*thick*.5,path[i]+Vector3.RIGHT*width*.5+normal*thick*.5,path[i]-Vector3.RIGHT*width*.5+normal*thick*.5])
	for i in range(rows.size()-1):
		var a:Array=rows[i];var b:Array=rows[i+1];var normal:Vector3=(normals[i]+normals[i+1]).normalized()
		_retention_quad(v,uv,a[0],b[0],b[1],a[1],-normal)
		_retention_quad(v,uv,a[3],a[2],b[2],b[3],normal)
		_retention_quad(v,uv,a[0],a[3],b[3],b[0],Vector3.LEFT)
		_retention_quad(v,uv,a[1],b[1],b[2],a[2],Vector3.RIGHT)
	for i in [0,rows.size()-1]:
		var row:Array=rows[i];var outward:Vector3=(path[0]-path[1]).normalized() if i==0 else (path[-1]-path[-2]).normalized()
		_retention_quad(v,uv,row[0],row[1],row[2],row[3],outward)
	var node:=E._part(root,G._mesh(v,uv,true),label,cfg,"fittings","leather")
	var path_length:=0.0
	for i in range(path.size()-1):path_length+=(path[i+1] as Vector3).distance_to(path[i])
	node.set_meta("volume_m3",path_length*width*thick)
	node.set_meta("fabric_area_m2",path_length*width)

static func _retention_quad(v:Array,uv:Array,a:Vector3,b:Vector3,c:Vector3,d:Vector3,outward:Vector3)->void:
	# Godot front faces are clockwise: geometric cross points inward.
	if (b-a).cross(c-a).dot(outward)>0:G._quad(v,uv,a,d,c,b,Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
	else:G._quad(v,uv,a,b,c,d,Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))

static func _camp(root: Node3D,cfg: Dictionary,id: String)->void:
	if F.supports(id):
		F.generate(root,cfg,id)
		return
	var length:=E.p(cfg,"length",2.0); var w:=E.p(cfg,"width",1.2)
	if id=="water_collector":
		var vertices: Array=[];var uv: Array=[];var cells:=16;var height:=.8
		for j in range(cells):
			for i in range(cells):
				var q: Array=[];var tex: Array=[]
				for off in [Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0)]:
					var u:=float(i+int(off.x))/cells;var v:=float(j+int(off.y))/cells
					var x: float=(u-.5)*w;var z: float=(v-.5)*length
					q.append(Vector3(x,height-.3*(1-maxf(absf(u-.5)*2,absf(v-.5)*2)),z));tex.append(Vector2(u*w/.14,v*w/.14))
				G._quad(vertices,uv,q[0],q[1],q[2],q[3],tex[0],tex[1],tex[2],tex[3])
		var tarp:=E._part(root,G._mesh(vertices,uv,true),"CollectorCanopy",cfg,"fabric","heavy_fabric");tarp.material_override=tarp.material_override.duplicate();tarp.material_override.cull_mode=BaseMaterial3D.CULL_DISABLED;tarp.material_override.uv1_scale=Vector3.ONE
		_cloth_volume(tarp,vertices,.001)
		var pole_cfg:=cfg.duplicate(true);pole_cfg.materials["body"]="hardwood"
		for x in [-w*.5,w*.5]:
			for z in [-length*.5,length*.5]:E._part(root,G.tube([Vector3(x,0,z),Vector3(x,height+.03,z)],.018,10),"SupportPole%02d"%root.get_child_count(),pole_cfg,"body","hardwood")
		E._part(root,G.lathe([Vector2(.001,0),Vector2(.14,0),Vector2(.16,.35),Vector2(.16-E.p(cfg,"thickness",.007),.35),Vector2(.14-E.p(cfg,"thickness",.007),.012),Vector2(.001,.012)],32),"CollectionVessel",cfg,"body","steel",(TAU*.15*.35+PI*.14*.14)*E.p(cfg,"thickness",.0012))
		root.set_meta("capacity_litres",PI*pow(.15-E.p(cfg,"thickness",.0012),2)*.338*1000)
		return
	if id in ["bedroll","sleeping_mat"]:
		var mat_body:=E._box(root,"QuiltedMat",Vector3(w*.6,.035,length),Vector3(0,.022,0),cfg,"body","heavy_fabric",.014)
		mat_body.set_meta("volume_m3",(2*w*.6*length+2*.035*(w*.6+length))*.0012)
		for i in range(16): E._box(root,"QuiltSeam%02d"%i,Vector3(w*.58,.004,.006),Vector3(0,.043,-length*.46+i*length*.92/15),cfg,"fittings","cotton",.001)
		if id=="bedroll":
			var roll:=E._part(root,G.loft([Vector3(-w*.3,.085,.085),Vector3(w*.3,.085,.085)],28),"RolledHead",cfg,"body","heavy_fabric")
			roll.rotation.z=PI*.5; roll.position=Vector3(0,.095,-length*.46)
		return
	if id=="portable_stretcher":
		var bed:=E._box(root,"CanvasBed",Vector3(w*.6,.018,length*.75),Vector3(0,.15,0),cfg,"body","heavy_fabric")
		bed.set_meta("volume_m3",w*.6*length*.75*.0012)
		for x in [-w*.32,w*.32]: E._part(root,G.tube([Vector3(x,.15,-length*.5),Vector3(x,.15,length*.5)],.023,12),"CarryPole%02d"%root.get_child_count(),cfg,"handle","hardwood")
		return
	var h:=E.p(cfg,"height",1.10)
	var vertices: Array=[]; var uvs: Array=[]
	if id=="hammock":
		var rows:=20; var cols:=10
		for j in range(rows):
			for i in range(cols):
				var quad: Array=[]
				for off in [Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0)]:
					var s: float=(i+off.x)/cols; var t: float=(j+off.y)/rows
					quad.append(Vector3((s-.5)*w*sin(PI*t),.7-.35*sin(PI*t)+.12*pow((s-.5)*2,2),(t-.5)*length))
				G._quad(vertices,uvs,quad[0],quad[1],quad[2],quad[3],Vector2(float(i)/cols,float(j)/rows),Vector2(float(i)/cols,float(j+1)/rows),Vector2(float(i+1)/cols,float(j+1)/rows),Vector2(float(i+1)/cols,float(j)/rows))
		for sign_value in [-1,1]:
			E._part(root,G.tube([Vector3(0,.7,sign_value*length*.5),Vector3(0,.82,sign_value*(length*.5+.3))],.005,8),"SuspensionLine%d"%sign_value,cfg,"fittings","woven_rope")
			var seam: Array=[]
			for j in range(41):
				var t:=float(j)/40
				seam.append(Vector3(sign_value*w*.5*sin(PI*t),.82-.35*sin(PI*t),(t-.5)*length))
			E._part(root,G.tube(seam,.004,6),"BoundClothEdge%d"%sign_value,cfg,"body","heavy_fabric")
			E._part(root,G.tube([Vector3(0,.7,sign_value*length*.5),Vector3(0,.82,sign_value*length*.5)],.006,8),"GatheredEndBinding%d"%sign_value,cfg,"fittings","woven_rope")
		root.set_meta("sockets",[{"id":"left_suspension","category":"environment_anchor","position":[0,.82,-length*.5-.3],"rotation":[0,0,0],"max_size":.05,"max_weight":120.0},{"id":"right_suspension","category":"environment_anchor","position":[0,.82,length*.5+.3],"rotation":[0,0,0],"max_size":.05,"max_weight":120.0}])
	else:
		for sign_value in [-1,1]:
			G._quad(vertices,uvs,Vector3(0,h,-length*.5),Vector3(sign_value*w*.5,.04,-length*.5),Vector3(sign_value*w*.5,.04,length*.5),Vector3(0,h,length*.5),Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
		for z in [-length*.48,length*.48]:
			E._part(root,G.tube([Vector3(-w*.48,0,z),Vector3(0,h-.015,z),Vector3(w*.48,0,z)],.018,10),"TentPole%02d"%root.get_child_count(),cfg,"fittings","hardwood")
		E._part(root,G.tube([Vector3(0,h,-length*.55),Vector3(0,h,length*.55)],.015,10),"RidgePole",cfg,"fittings","hardwood")
		if id=="tent":
			for z in [-length*.5,length*.5]:
				for sign_value in [-1,1]:
					G._tri(vertices,uvs,Vector3(sign_value*.035,.05,z),Vector3(sign_value*w*.5,.05,z),Vector3(0,h,z),Vector2(.5,1),Vector2(1,1),Vector2(.5,0))
		for x in [-w*.5,w*.5]:
			for z in [-length*.5,length*.5]: E._part(root,G.tube([Vector3(x,.08,z),Vector3(x*1.4,.015,z*1.25)],.004,5),"GuyLine%02d"%root.get_child_count(),cfg,"fittings","woven_rope")
	var fabric:=E._part(root,G._mesh(vertices,uvs,true),"FabricCanopy",cfg,"body","heavy_fabric")
	_cloth_volume(fabric,vertices,.001)
	fabric.material_override=fabric.material_override.duplicate(); fabric.material_override.cull_mode=BaseMaterial3D.CULL_DISABLED

static func _bow(root: Node3D,cfg: Dictionary,id: String)->void:
	if id in ["bow","crossbow"]:
		preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/BowCrossbowConstruction.gd").build(root,cfg,id)
		return
	var length:=E.p(cfg,"length",1.5)
	if id=="crossbow":
		var span:=E.p(cfg,"width",.70);var stock_length:=length
		var stock:=E._part(root,G.profile(PackedVector2Array([Vector2(-.055,0),Vector2(-.045,stock_length*.25),Vector2(-.022,stock_length*.35),Vector2(-.026,stock_length),Vector2(.026,stock_length),Vector2(.024,stock_length*.3),Vector2(.075,.06)]),E.p(cfg,"thickness",.055),.010),"StockBody",cfg,"body","hardwood")
		stock.rotation.x=PI*.5;stock.position.y=.13
		var path: Array=[]
		for i in range(29):
			var t:=float(i)/28;path.append(Vector3((t-.5)*span,.15,stock_length*.84-.08*sin(t*PI)))
		E._part(root,G.tube(path,.012,12),"BowLimb",cfg,"body","hardwood")
		E._part(root,G.tube([path[0],Vector3(0,.16,stock_length*.50),path[-1]],.002,6),"BowString",cfg,"fittings","woven_rope")
		E._box(root,"LimbBinding",Vector3(.08,.04,.07),Vector3(0,.14,stock_length*.76),cfg,"fittings","leather",.007)
		E._part(root,G.tube([Vector3(-.06,.13,stock_length),Vector3(-.07,.13,stock_length+.12),Vector3(.07,.13,stock_length+.12),Vector3(.06,.13,stock_length)],.007,8),"FootLoop",cfg,"fittings","steel")
		var trigger:=E._part(root,G.profile(PackedVector2Array([Vector2(0,0),Vector2(.012,-.005),Vector2(.015,-.045),Vector2(.002,-.06),Vector2(-.007,-.047),Vector2(.004,-.032)]),.006,.001),"Trigger",cfg,"fittings","steel");trigger.position=Vector3(0,.11,stock_length*.32);trigger.set_meta("moving",true)
		return
	if id=="slingshot":
		var shape:=PackedVector2Array([Vector2(-.017,0),Vector2(-.022,.07),Vector2(-.025,.12),Vector2(-.065,.19),Vector2(-.070,.245),Vector2(-.055,.265),Vector2(-.040,.250),Vector2(-.040,.205),Vector2(-.012,.16),Vector2(.012,.16),Vector2(.040,.205),Vector2(.040,.250),Vector2(.055,.265),Vector2(.070,.245),Vector2(.065,.19),Vector2(.025,.12),Vector2(.022,.07),Vector2(.017,0)])
		for iteration in range(2):
			var rounded:=PackedVector2Array()
			for i in range(shape.size()):rounded.append(shape[i].lerp(shape[(i+1)%shape.size()],.25));rounded.append(shape[i].lerp(shape[(i+1)%shape.size()],.75))
			shape=rounded
		E._part(root,G.profile(shape,.032,.005),"CarvedForkBody",cfg,"body","hardwood")
		for sign_value in [-1,1]:_strap(root,cfg,[Vector3(sign_value*.054,.25,.015),Vector3(sign_value*.042,.235,.05),Vector3(sign_value*.014,.22,.11)],.010,"RubberBand%d"%sign_value,"fittings")
		var pouch:=E._part(root,G.lathe([Vector2(.001,0),Vector2(.014,.002),Vector2(.022,.009),Vector2(.021,.012),Vector2(.012,.006),Vector2(.001,.003)],20),"LeatherPouch",cfg,"pouch","leather");pouch.position=Vector3(0,.22,.11);pouch.scale.z=1.6
		for side in [-1,1]:
			_contact(root,"band_fork_%d"%side,Vector3(side*.054,.25,.015),"CarvedForkBody",.003)
			_contact(root,"band_pouch_%d"%side,Vector3(side*.014,.22,.11),"LeatherPouch",.003)
		return
	if id=="hand_sling":
		var pouch:=E._part(root,G.lathe([Vector2(.001,0),Vector2(.021,.004),Vector2(.029,.014),Vector2(.027,.017),Vector2(.021,.008),Vector2(.001,.003)],24),"FormedLeatherPouch",cfg,"body","leather");pouch.position.y=.35;pouch.scale.z=2.1
		for sign_value in [-1,1]:
			var path:=_curved([Vector3(0,.362,sign_value*.055),Vector3(sign_value*.035,.29,sign_value*.09),Vector3(sign_value*.085,.16,sign_value*.14),Vector3(sign_value*.09,.015,sign_value*.17)],7)
			E._part(root,G.tube(path,.003,7),"FlexibleCord%d"%sign_value,cfg,"fittings","woven_rope")
			_contact(root,"cord_pouch_%d"%sign_value,path[0],"FormedLeatherPouch",.004)
		return
	if id=="fishing_rod":
		var rings: Array=[]
		for i in range(20):
			var t:=float(i)/19; rings.append(Vector3(length*t,.014*(1-t)*.9+.0015,.014*(1-t)*.9+.0015))
		E._part(root,G.loft(rings,12,.15),"TaperedRod",cfg,"body","bamboo")
		var binding: Array=[]
		for i in range(181):
			var y:=.03+minf(.25,length*.27)*i/180;var t:=y/length;var a:=TAU*12*i/180;var r:=.014*(1-t)*.9+.0025
			binding.append(Vector3(.15*sin(t*PI)*t+cos(a)*r,y,sin(a)*r))
		E._part(root,G.tube(binding,.0017,6),"GripWrap",cfg,"fittings","woven_rope")
		_contact(root,"rod_wrap_start",binding[0],"TaperedRod",.002);_contact(root,"rod_wrap_end",binding[-1],"TaperedRod",.002)
		var line: Array=[Vector3(0,.10,.025)]
		for i in range(1,7):
			var t:=float(i)/7;var y:=length*t;var center_x:=.15*sin(t*PI)*t;var radius:=.014*(1-t)*.9+.0015;var guide_center:=Vector3(center_x,y,radius+.014);var loop: Array=[]
			for j in range(17):loop.append(guide_center+Vector3(cos(TAU*j/16)*.010,0,sin(TAU*j/16)*.010))
			E._part(root,G.tube(loop,.0013,6),"LineGuide%d"%i,cfg,"guides","steel")
			E._part(root,G.tube([Vector3(center_x,y-.014,radius),guide_center+Vector3(0,0,-.008),Vector3(center_x,y+.014,radius)],.0018,6),"GuideFoot%d"%i,cfg,"guides","steel")
			_contact(root,"guide_foot_%d"%i,Vector3(center_x,y-.014,radius),"TaperedRod",.0035)
			_contact(root,"guide_ring_%d"%i,guide_center+Vector3(0,0,-.009),"LineGuide%d"%i,.002)
			line.append(guide_center)
		line.append(Vector3(0,length,.008));line.append(Vector3(.035,length*.75,.025))
		E._part(root,G.tube(line,.00065,5),"FishingLine",cfg,"fittings","woven_rope")
		return
	var path: Array=[]
	for i in range(29):
		var t:=float(i)/28; path.append(Vector3(.15*sin(t*PI)-.06*sin(t*TAU),t*length,0))
	E._part(root,G.tube(path,.014,12),"BowStave",cfg,"body","hardwood")
	E._part(root,G.tube([path[0],Vector3(.06,length*.5,0),path[-1]],.0018,6),"BowString",cfg,"fittings","woven_rope")
	var binding: Array=[]
	for i in range(145):
		var t:=.44+.12*i/144;var a:=TAU*10*i/144
		binding.append(Vector3(.15*sin(t*PI)-.06*sin(t*TAU)+cos(a)*.015,t*length,sin(a)*.015))
	E._part(root,G.tube(binding,.0018,6),"GripWrap",cfg,"fittings","woven_rope")
	_contact(root,"bow_wrap_start",binding[0],"BowStave",.003);_contact(root,"bow_wrap_end",binding[-1],"BowStave",.003)

static func _transport(root: Node3D,cfg: Dictionary,id: String)->void:
	var length:=E.p(cfg,"length",2.8); var width:=E.p(cfg,"width",.9)
	if id=="raft":
		for i in range(7):
			var log:=E._part(root,G.loft([Vector3(-length*.5,width*.060,width*.060),Vector3(-length*.45,width*.079,width*.074),Vector3(length*.45,width*.070,width*.074),Vector3(length*.5,width*.056,width*.056)],16,0,.035,i),"FloatLog%d"%i,cfg,"body","softwood")
			log.rotation.x=PI*.5; log.position=Vector3((i-3)*width/7,width*.085,0)
		for z in [-length*.3,length*.3]: E._box(root,"LashingCrossbeam%02d"%root.get_child_count(),Vector3(width+.04,.05,.065),Vector3(0,width*.17,z),cfg)
		return
	if id in ["canoe","rowboat","small_sailboat"]:
		var vertices: Array=[]; var uvs: Array=[]; var rows:=24; var cols:=16; var h:=width*.42
		# Open concave hull, shell thickness and connected gunwale. Tapered bow/stern, no ellipsoid placeholder.
		var outer: Array=[]; var inner: Array=[]
		for j in range(rows+1):
			var t:=float(j)/rows; var beam:=width*.5*(.04+.96*pow(sin(PI*t),.65)); var row: Array=[]; var inside: Array=[]
			if id in ["rowboat","small_sailboat"]:beam=width*.5*(.76+.24*sin(PI*t/.90)) if t<.70 else width*.5*(.04+.96*pow((1-t)/.30,.70))
			for i in range(cols+1):
				var a: float=-PI*.5+PI*float(i)/cols
				row.append(Vector3(sin(a)*beam,h*(1-cos(a))+.035,(t-.5)*length))
				inside.append(Vector3(sin(a)*maxf(beam-.014,.005),h*(1-cos(a))+.052,(t-.5)*(length-.025)))
			outer.append(row); inner.append(inside)
		for j in range(rows):
			for i in range(cols):
				G._quad(vertices,uvs,outer[j][i],outer[j+1][i],outer[j+1][i+1],outer[j][i+1],Vector2(float(i)/cols,float(j)/rows),Vector2(float(i)/cols,float(j+1)/rows),Vector2(float(i+1)/cols,float(j+1)/rows),Vector2(float(i+1)/cols,float(j)/rows))
				G._quad(vertices,uvs,inner[j][i+1],inner[j+1][i+1],inner[j+1][i],inner[j][i],Vector2(float(i+1)/cols,float(j)/rows),Vector2(float(i+1)/cols,float(j+1)/rows),Vector2(float(i)/cols,float(j+1)/rows),Vector2(float(i)/cols,float(j)/rows))
		# Close both gunwale margins with wall-thickness faces, then both narrow end lips.
		for side in [0,cols]:
			for j in range(rows):
				if side==0:G._quad(vertices,uvs,outer[j][side],inner[j][side],inner[j+1][side],outer[j+1][side],Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
				else:G._quad(vertices,uvs,outer[j][side],outer[j+1][side],inner[j+1][side],inner[j][side],Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
		for end in [0,rows]:
			for i in range(cols):
				if end==0:G._quad(vertices,uvs,outer[end][i],outer[end][i+1],inner[end][i+1],inner[end][i],Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
				else:G._quad(vertices,uvs,outer[end][i],inner[end][i],inner[end][i+1],outer[end][i+1],Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
		for side in [0,cols]:
			var path: Array=[]
			for j in range(rows+1): path.append(outer[j][side])
			E._part(root,G.tube(path,.018,8),"Gunwale%d"%side,cfg,"fittings","hardwood")
		var hull:=E._part(root,G._mesh(vertices,uvs,true),"HullShell",cfg,"body","hardwood",length*width*.018)
		hull.material_override=hull.material_override.duplicate(); hull.material_override.cull_mode=BaseMaterial3D.CULL_BACK
		for z in [-length*.22,length*.22]: E._box(root,"Seat%02d"%root.get_child_count(),Vector3(width*.79,.025,.22),Vector3(0,h*.83,z),cfg)
		if id in ["rowboat","small_sailboat"]:
			var transom:=PackedVector2Array()
			for i in range(cols+1):transom.append(Vector2(outer[0][i].x,outer[0][i].y))
			E._part(root,G.profile(transom,.022,.004),"SternTransom",cfg,"body","hardwood").position.z=-length*.5
			for sign_value in [-1,1]:
				E._part(root,G.pipe([Vector3(sign_value*width*.49,h-.012,0),Vector3(sign_value*width*.49,h+.025,0)],.014,.004,14),"Oarlock%d"%sign_value,cfg,"fittings","steel")
		if id=="small_sailboat":
			E._part(root,G.tube([Vector3(0,.08,0),Vector3(0,length*.8,0)],.025,14),"Mast",cfg,"fittings","hardwood")
			var a:=Vector3(.025,.45,0);var b:=Vector3(.025,length*.75,0);var c:=Vector3(width*.90,.45,0)
			var vv: Array=[];var uu: Array=[];var resolution:=16
			for j in range(resolution):
				for i in range(resolution-j):
					var u0:=float(i)/resolution;var v0:=float(j)/resolution;var u1:=float(i+1)/resolution;var v1:=float(j+1)/resolution
					G._tri(vv,uu,_sail_point(a,b,c,u0,v0,width),_sail_point(a,b,c,u0,v1,width),_sail_point(a,b,c,u1,v0,width),Vector2(u0,v0),Vector2(u0,v1),Vector2(u1,v0))
					if i+j<resolution-1:G._tri(vv,uu,_sail_point(a,b,c,u1,v0,width),_sail_point(a,b,c,u0,v1,width),_sail_point(a,b,c,u1,v1,width),Vector2(u1,v0),Vector2(u0,v1),Vector2(u1,v1))
			var sail:=E._part(root,G._mesh(vv,uu,true),"Sail",cfg,"fabric","heavy_fabric");sail.material_override=sail.material_override.duplicate();sail.material_override.cull_mode=BaseMaterial3D.CULL_DISABLED
			E._part(root,G.tube([Vector3(0,.435,0),Vector3(width*.94,.435,0)],.015,12),"SailBoom",cfg,"fittings","hardwood")
			E._part(root,G.tube([a,b,c,a],.002,6),"SailEdgeSeam",cfg,"fabric","heavy_fabric")
			for i in range(6):
				var y:=lerpf(a.y,b.y,float(i)/5)
				E._part(root,G.tube([Vector3(0,y,-.025),Vector3(.026,y,0),Vector3(0,y,.025),Vector3(-.025,y,0),Vector3(0,y,-.025)],.0025,6),"MastLashing%d"%i,cfg,"fittings","woven_rope")
				_contact(root,"sail_mast_%d"%i,Vector3(.025,y,0),"Mast",.002)
			_contact(root,"sail_clew",c,"SailBoom",.002)
			_contact(root,"sail_tack",a,"SailBoom",.002)
		return
	if id=="snowshoes":
		for sign_value in [-1,1]:
			var path: Array=[]
			for i in range(33): path.append(Vector3(sign_value*.18+cos(TAU*i/32)*.12,.025,sin(TAU*i/32)*.35))
			E._part(root,G.tube(path,.012,8),"Frame%d"%sign_value,cfg,"body","hardwood")
			for i in range(10): E._part(root,G.tube([Vector3(sign_value*.18-.09,.025,-.25+i*.055),Vector3(sign_value*.18+.09,.025,-.25+i*.055)],.003,5),"Lacing%02d"%root.get_child_count(),cfg,"fittings","woven_rope")
			var x:float=sign_value*.18;var front_z:float=-.085;var back_z:float=.135
			var front_x:=.12*sqrt(1-pow(front_z/.35,2));var back_x:=.12*sqrt(1-pow(back_z/.35,2))
			_strap(root,cfg,[Vector3(x-front_x,.036,front_z),Vector3(x-.045,.085,front_z),Vector3(x+.045,.085,front_z),Vector3(x+front_x,.036,front_z)],.030,"ToeBinding%d"%sign_value)
			_strap(root,cfg,[Vector3(x-back_x,.036,back_z),Vector3(x-.055,.070,.22),Vector3(x+.055,.070,.22),Vector3(x+back_x,.036,back_z)],.025,"HeelBinding%d"%sign_value)
			for side in [-1,1]:
				_contact(root,"snowshoe_toe_%d_%d"%[sign_value,side],Vector3(x+side*front_x,.036,front_z),"Frame%d"%sign_value,.003)
				_contact(root,"snowshoe_heel_%d_%d"%[sign_value,side],Vector3(x+side*back_x,.036,back_z),"Frame%d"%sign_value,.003)
		return
	# Sled and handcart share a slatted bed, distinct runners/wheels.
	for i in range(6): E._box(root,"BedPlank%d"%i,Vector3(width/6-.005,.035,length*.65),Vector3((i-2.5)*width/6,.28,0),cfg)
	if id=="sled":
		for x in [-width*.35,width*.35]:
			for z in [-length*.23,length*.23]: E._box(root,"RunnerStrut%02d"%root.get_child_count(),Vector3(.045,.20,.045),Vector3(x,.18,z),cfg)
		for x in [-width*.35,width*.35]: E._part(root,G.tube([Vector3(x,.08,-length*.4),Vector3(x,.06,length*.3),Vector3(x,.12,length*.43),Vector3(x,.24,length*.46)],.027,10),"Runner%02d"%root.get_child_count(),cfg,"body","hardwood")
	else:
		E._part(root,G.tube([Vector3(-width*.60,.235,0),Vector3(width*.60,.235,0)],.022,12),"WheelAxle",cfg,"fittings","steel")
		for sign_value in [-1,1]:
			var wheel:=E._part(root,G.lathe([Vector2(.015,-.025),Vector2(.22,-.025),Vector2(.235,0),Vector2(.22,.025),Vector2(.015,.025)],36),"Wheel%d"%sign_value,cfg,"fittings","hardwood")
			wheel.rotation.z=PI*.5; wheel.position=Vector3(sign_value*width*.57,.235,0)
			E._part(root,G.tube([Vector3(sign_value*width*.38,.29,0),Vector3(sign_value*width*.38,.42,length*.62)],.022,10),"PullHandle%d"%sign_value,cfg,"handle","hardwood")

static func _net(root: Node3D,cfg: Dictionary,id: String)->void:
	var w:=E.p(cfg,"width",.8); var h:=E.p(cfg,"length",1.1)
	if id=="snare":
		var path: Array=[]
		for i in range(49):path.append(Vector3(cos(TAU*i/48)*w*.5,E.p(cfg,"thickness",.004)*.6,sin(TAU*i/48)*w*.55))
		E._part(root,G.tube(path,E.p(cfg,"thickness",.004)*.5,6),"LoopBody",cfg,"body","woven_rope")
		E._part(root,G.tube(_curved([Vector3(0,.004,w*.55),Vector3(h*.28,.006,w*.67),Vector3(h*.65,.006,w*.37),Vector3(h-.04,.008,0)],8),E.p(cfg,"thickness",.004)*.5,6),"SuspensionCord",cfg,"fittings","woven_rope")
		var stake:=E._part(root,G.loft([Vector3(0,.009,.009),Vector3(.07,.012,.012),Vector3(.13,.010,.010)],10),"AnchorStake",cfg,"handle","hardwood");stake.position=Vector3(h,.014,0);stake.rotation.z=PI*.5
		return
	if id=="fish_trap":
		var radius:=w*.38;var span:=h*.65
		for j in range(14):
			var t:=float(j)/13;var rr:=radius*(.65+.35*sin(PI*t));var ring: Array=[]
			for i in range(25):ring.append(Vector3(cos(TAU*i/24)*rr,t*span,sin(TAU*i/24)*rr))
			E._part(root,G.tube(ring,.003,5),"BasketBand%02d"%j,cfg,"body","plant_fiber")
		for i in range(18):
			var a:=TAU*i/18;var path: Array=[]
			for j in range(14):
				var t:=float(j)/13;var rr:=radius*(.65+.35*sin(PI*t));path.append(Vector3(cos(a)*rr,t*span,sin(a)*rr))
			E._part(root,G.tube(path,.003,5),"BasketRib%02d"%i,cfg,"body","plant_fiber")
		E._part(root,G.lathe([Vector2(radius*.65,span),Vector2(radius*.18,span*.63),Vector2(radius*.18-.003,span*.63),Vector2(radius*.65-.003,span)],28),"InwardFunnel",cfg,"body","plant_fiber")
		for i in range(12):
			var a:=TAU*i/12;E._part(root,G.tube([Vector3(0,0,0),Vector3(cos(a)*radius*.65,0,sin(a)*radius*.65)],.003,5),"BaseWeave%02d"%i,cfg,"fittings","woven_rope")
		return
	if id=="small_animal_cage_trap":
		for z in [-w*.3,w*.3]:
			for x in [-w*.5,w*.5]: E._part(root,G.tube([Vector3(x,0,z),Vector3(x,h*.5,z)],.008,7),"FramePost%02d"%root.get_child_count(),cfg,"body","hardwood")
		for j in range(13):
			var y:=h*.5*j/12; var path: Array=[Vector3(-w*.5,y,-w*.3),Vector3(w*.5,y,-w*.3),Vector3(w*.5,y,w*.3),Vector3(-w*.5,y,w*.3),Vector3(-w*.5,y,-w*.3)]
			E._part(root,G.tube(path,.003,5),"CageBand%02d"%j,cfg,"fittings","woven_rope")
		for z in [-w*.3,w*.3]:
			for i in range(11):E._part(root,G.tube([Vector3(-w*.5+i*w/10,0,z),Vector3(-w*.5+i*w/10,h*.5,z)],.003,5),"CageMeshVertical%02d"%root.get_child_count(),cfg,"fittings","woven_rope")
		E._box(root,"DoorTopFrame",Vector3(w*.7,.025,.025),Vector3(0,h*.45,-w*.305),cfg)
		for x in [-w*.35,w*.35]:E._box(root,"DoorSideFrame%02d"%root.get_child_count(),Vector3(.025,h*.4,.025),Vector3(x,h*.25,-w*.305),cfg)
		return
	if id=="defensive_barrier_trap":
		for i in range(7):
			var n:=E._part(root,G.loft([Vector3(0,.025,.025),Vector3(h*.7,.025,.025),Vector3(h,.002,.002)],10),"Stake%02d"%i,cfg,"body","hardwood")
			n.position.x=(i-3)*w/7; n.rotation.x=.30
		E._box(root,"CrossBrace",Vector3(w,.055,.055),Vector3(0,h*.3,0),cfg)
		return
	for i in range(17):
		var warp: Array=[];var weft: Array=[]
		for j in range(17):warp.append(_net_point(float(i)/16,float(j)/16,w,h));weft.append(_net_point(float(j)/16,float(i)/16,w,h))
		E._part(root,G.tube(warp,.0025,5),"Warp%02d"%i,cfg,"body","woven_rope")
		E._part(root,G.tube(weft,.0025,5),"Weft%02d"%i,cfg,"body","woven_rope")
	var border: Array=[]
	for i in range(17):border.append(_net_point(float(i)/16,0,w,h))
	for i in range(1,17):border.append(_net_point(1,float(i)/16,w,h))
	for i in range(15,-1,-1):border.append(_net_point(float(i)/16,1,w,h))
	for i in range(15,-1,-1):border.append(_net_point(0,float(i)/16,w,h))
	E._part(root,G.tube(border,.005,7),"PerimeterRope",cfg,"body","woven_rope")
	if id=="fishing_net":
		for i in range(7):
			var u:=float(i)/6
			var float_node:=E._part(root,G.loft([Vector3(-.023,.010,.010),Vector3(-.012,.018,.018),Vector3(.012,.018,.018),Vector3(.023,.010,.010)],12),"NetFloat%d"%i,cfg,"floats","softwood");float_node.rotation.z=PI*.5;float_node.position=_net_point(u,0,w,h)
			var weight:=E._part(root,G.loft([Vector3(-.009,.007,.007),Vector3(.009,.009,.009)],10),"NetWeight%d"%i,cfg,"weights","stone");weight.position=_net_point(u,1,w,h)


static func _harness(root: Node3D,cfg: Dictionary,id: String)->void:
	if id=="climbing_harness":
		_band_loop(root,cfg,"WaistWebbing",Vector3(0,.31,0),.23,.15,.065)
		for side in [-1,1]:
			var name_value: String="LegWebbing%d"%side
			_band_loop(root,cfg,name_value,Vector3(side*.11,.10,0),.10,.12,.045)
			for front in [-1,1]:
				var a:=Vector3(side*.11,.10,front*.121);var b:=Vector3(side*.08,.31,front*.141)
				_strap(root,cfg,[a,Vector3(side*.10,.20,front*.137),b],.035,"Riser%d_%d"%[side,front])
				_contact(root,"riser_leg_%d_%d"%[side,front],a,name_value,.004);_contact(root,"riser_waist_%d_%d"%[side,front],b,"WaistWebbing",.004)
			_fitting(root,cfg,"buckle",Vector3(side*.15,.31,.116),"WaistBuckle%d"%side)
		var loop: Array=[]
		for i in range(33):loop.append(Vector3(cos(TAU*i/32)*.025,.265+sin(TAU*i/32)*.055,.158))
		E._part(root,G.tube(loop,.007,8),"BelayLoop",cfg,"fittings","heavy_fabric")
		return
	for side in [-1,1]:
		var panel:=Node3D.new();panel.name="BuoyancyPanel%d"%side;root.add_child(panel);panel.position=Vector3(side*.13,.15,.05)
		_soft_body(panel,cfg,.21,.42,.08,"PaddedPanel")
	E._box(root,"BackPanel",Vector3(.43,.40,.055),Vector3(0,.36,-.16),cfg,"body","heavy_fabric",.02)
	for side in [-1,1]:
		var front:=Vector3(side*.14,.53,.088);var back:=Vector3(side*.14,.52,-.188)
		_strap(root,cfg,[front,Vector3(side*.14,.60,.06),Vector3(side*.14,.63,-.07),back],.055,"ShoulderWebbing%d"%side)
		_contact(root,"vest_shoulder_front%d"%side,front,"BuoyancyPanel%d/PaddedPanel"%side,.008);_contact(root,"vest_shoulder_back%d"%side,back,"BackPanel",.003)
		for y in [.24,.44]:
			_strap(root,cfg,[Vector3(side*.20,y,.05+_body_surface_z(.21,.42,.08,side*.07,y-.15)),Vector3(side*.25,y,-.035),Vector3(side*.20,y,-.187)],.036,"SideWebbing%02d"%root.get_child_count())
			_contact(root,"vest_side_front%d_%s"%[side,str(y)],Vector3(side*.20,y,.05+_body_surface_z(.21,.42,.08,side*.07,y-.15)),"BuoyancyPanel%d/PaddedPanel"%side,.006)
			_contact(root,"vest_side_back%d_%s"%[side,str(y)],Vector3(side*.20,y,-.187),"BackPanel",.004)
	for y in [.26,.43]:
		_strap(root,cfg,[Vector3(-.07,y,.09),Vector3(.07,y,.09)],.025,"FrontClosure%02d"%root.get_child_count())
		_fitting(root,cfg,"buckle",Vector3(0,y,.095),"VestBuckle%02d"%root.get_child_count())

static func _medical(root: Node3D,cfg: Dictionary,id: String)->void:
	if id=="splint":
		for x in [-.045,.045]: E._box(root,"Support%02d"%root.get_child_count(),Vector3(.035,.42,.014),Vector3(x,.21,0),cfg,"body","hardwood")
		for y in [.06,.21,.36]: _strap(root,cfg,[Vector3(-.065,y,0),Vector3(-.065,y,.035),Vector3(.065,y,.035),Vector3(.065,y,0)],.035,"Binding%02d"%root.get_child_count())
	else:
		E._part(root,G.lathe([Vector2(.012,0),Vector2(.035,0),Vector2(.038,.005),Vector2(.038,.065),Vector2(.035,.07),Vector2(.012,.07),Vector2(.012,0)],32),"DressingRoll",cfg,"body","cotton")
		E._box(root,"UnrolledStrip",Vector3(.065,.0015,.10),Vector3(0,.001,.07),cfg,"body","cotton",.001)


static func _fitting(root: Node3D,cfg: Dictionary,kind: String,pos: Vector3,label: String)->void:
	var path: String="res://studio_sources/PredatorIsleItemGenerator/assets/armor/fittings/"+kind+".glb"
	if not ResourceLoader.exists(path):
		root.set_meta("complete",false)
		root.set_meta("warnings",["Missing authored fitting: "+path])
		return
	var node: Node3D=load(path).instantiate();node.name=label;node.position=pos;root.add_child(node)
	for child in node.find_children("*","MeshInstance3D",true,false):
		child.material_override=M.make("steel",float(cfg.get("condition",1.0)),int(cfg.get("seed",0)))
		child.set_meta("component_id","fittings");child.set_meta("material_id","steel");child.set_meta("authored_asset",path)


static func _flap(root: Node3D,cfg: Dictionary,w: float,h: float,d: float,label: String)->void:
	var vertices: Array=[];var uvs: Array=[];var grid: Array=[];var underside: Array=[];var rows:=18;var cols:=18
	for j in range(rows+1):
		var t:=float(j)/rows;var row: Array=[];var inside: Array=[]
		for i in range(cols+1):
			var u:=float(i)/cols;var edge:=absf(u-.5)*2
			var z: float;var y: float
			if t<.60:
				z=lerpf(-d*.34,d*.34,t/.60);y=h+.012*sin(t/.60*PI*.6)
			else:
				var f: float=(t-.60)/.40;z=d*.34+d*.12*sin(f*PI*.5);y=h+.011-h*.13*(1-cos(f*PI*.5))
			var breadth:=w*(.80+.13*sin(t*PI))
			y-=.012*pow(edge,4)
			var point:=Vector3((u-.5)*breadth,y,z)
			row.append(point);inside.append(point+Vector3(0,-.004,-.001))
		grid.append(row);underside.append(inside)
	for j in range(rows):
		for i in range(cols):
			var ua:=Vector2(float(i)/cols*w/.14,float(j)/rows*d*1.8/.14);var ub:=Vector2(float(i)/cols*w/.14,float(j+1)/rows*d*1.8/.14);var uc:=Vector2(float(i+1)/cols*w/.14,float(j+1)/rows*d*1.8/.14);var ud:=Vector2(float(i+1)/cols*w/.14,float(j)/rows*d*1.8/.14)
			G._quad(vertices,uvs,grid[j][i],grid[j+1][i],grid[j+1][i+1],grid[j][i+1],ua,ub,uc,ud)
			G._quad(vertices,uvs,underside[j][i+1],underside[j+1][i+1],underside[j+1][i],underside[j][i],ud,uc,ub,ua)
	var border: Array=[];var back: Array=[]
	for j in range(rows+1):border.append(grid[j][0]);back.append(underside[j][0])
	for i in range(1,cols+1):border.append(grid[-1][i]);back.append(underside[-1][i])
	for j in range(rows-1,-1,-1):border.append(grid[j][-1]);back.append(underside[j][-1])
	for i in range(cols-1,0,-1):border.append(grid[0][i]);back.append(underside[0][i])
	for i in range(border.size()):
		var nxt: int=(i+1)%border.size()
		G._quad(vertices,uvs,border[i],back[i],back[nxt],border[nxt],Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
	var flap:=E._part(root,G._mesh(vertices,uvs,true),label,cfg,"fabric","heavy_fabric")
	flap.material_override=flap.material_override.duplicate();flap.material_override.uv1_scale=Vector3.ONE
	border.append(border[0]);E._part(root,G.tube(border,.0012,5),label+"Piping",cfg,"fabric","heavy_fabric")


static func _curved(points: Array,steps: int=6)->Array:
	var result: Array=[]
	for i in range(points.size()-1):
		for j in range(steps):result.append(points[i].cubic_interpolate(points[i+1],points[maxi(0,i-1)],points[mini(points.size()-1,i+2)],float(j)/steps))
	result.append(points[-1]);return result

static func _net_point(u: float,v: float,w: float,h: float)->Vector3:
	return Vector3((u-.5)*w,.20*w+(1-v)*h-.15*w*sin(u*PI)*(1-.35*v),.07*sin(u*PI)*sin(v*PI))


static func _body_surface_z(w: float,h: float,d: float,x: float,y: float)->float:
	var t:=clampf(y/h,0,1);var rx:=w*.5*(.84+.16*sin(t*PI));var rz:=d*.5*(.74+.26*sin(t*PI));var cx:=.007*sin(t*PI)*t
	return rz*pow(maxf(0,1-pow(absf(x-cx)/rx,4)),.25)

static func _contact(root: Node3D,id: String,point: Vector3,target: String,gap: float)->void:
	var contacts: Array=root.get_meta("intended_contacts",[])
	contacts.append({"id":id,"point":[point.x,point.y,point.z],"target_path":target,"max_gap_m":gap})
	root.set_meta("intended_contacts",contacts)

static func _band_loop(root: Node3D,cfg: Dictionary,label: String,center: Vector3,rx: float,rz: float,width: float)->void:
	var v: Array=[];var uv: Array=[];var count:=48
	for i in range(count):
		var a0:=TAU*i/count;var a1:=TAU*(i+1)/count
		var p0:=Vector3(cos(a0)*rx,0,sin(a0)*rz)+center;var p1:=Vector3(cos(a1)*rx,0,sin(a1)*rz)+center
		var q0:=Vector3(cos(a0)*(rx-.003),0,sin(a0)*(rz-.003))+center;var q1:=Vector3(cos(a1)*(rx-.003),0,sin(a1)*(rz-.003))+center;var up:=Vector3.UP*width*.5
		G._quad(v,uv,p0-up,p0+up,p1+up,p1-up,Vector2(float(i)/count,0),Vector2(float(i)/count,1),Vector2(float(i+1)/count,1),Vector2(float(i+1)/count,0))
		G._quad(v,uv,q1-up,q1+up,q0+up,q0-up,Vector2(float(i+1)/count,0),Vector2(float(i+1)/count,1),Vector2(float(i)/count,1),Vector2(float(i)/count,0))
		G._quad(v,uv,p0+up,q0+up,q1+up,p1+up,Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
		G._quad(v,uv,q0-up,p0-up,p1-up,q1-up,Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
	E._part(root,G._mesh(v,uv,true),label,cfg,"fittings","heavy_fabric")


static func _sail_point(a: Vector3,b: Vector3,c: Vector3,u: float,v: float,width: float)->Vector3:
	var point:=a+(c-a)*u+(b-a)*v
	point.z+=width*.09*sin(u*PI)*sin(v*PI)*sin((1-u-v)*PI)*3.0
	return point

static func _pocket_seams(root:Node3D,cfg:Dictionary,rings:Array,label:String)->void:
	var thread_cfg:=cfg.duplicate(true);thread_cfg.materials["thread"]="cotton"
	for side in [-1,1]:
		var path:Array=[]
		for r:Vector3 in rings:path.append(Vector3(side*r.y*.90,r.x,r.z*.767+.0005))
		E._part(root,G.tube(path,.0008,5),label+"BoundEdge"+str(side),cfg,"body","leather")
		for j in range(1,path.size()-1,2):
			E._part(root,G.tube([path[j].lerp(path[j+1],.1),path[j].lerp(path[j+1],.62)],.00065,4),label+"Stitch"+str(side)+"_"+str(j),thread_cfg,"thread","cotton")

static func _cloth_volume(node:MeshInstance3D,vertices:Array,gauge:float)->void:
	var area:=0.0
	for i in range(0,vertices.size(),3):area+=(vertices[i+1]-vertices[i]).cross(vertices[i+2]-vertices[i]).length()*.5
	node.set_meta("volume_m3",area*gauge);node.set_meta("fabric_area_m2",area)


static func _basket_point(angle:float,t:float,w:float,h:float,d:float,belly:float)->Vector3:
	var radius:=lerpf(belly,.5,pow(t,.72))
	return Vector3(cos(angle)*w*radius,h*t,sin(angle)*d*radius)

static func _harvest_basket(root:Node3D,cfg:Dictionary,w:float,h:float,d:float)->void:
	var rng:=RandomNumberGenerator.new();rng.seed=int(cfg.get("seed",0))+1709
	var belly:=rng.randf_range(.29,.37)
	var detail:=clampi(int(cfg.get("lod",1)),0,2)
	var ribs:=16 if detail==0 else 24+detail*8;var bands:=12 if detail==0 else 16+detail*6;var steps:=ribs*2
	var cord:=clampf(minf(w,d)*.009,.0008,.0025)
	var reed_width:float=h/bands*.76;var reed_gauge:float=clampf(minf(w,d)*.0028,.0005,.0013)
	var bamboo:=str(cfg.get("materials",{}).get("body","plant_fiber"))=="bamboo"
	for j in range(ribs):
		var path:Array=[];var normals:Array=[];var angle:=TAU*j/ribs
		for k in range(9):
			var t:=float(k)/8;path.append(_basket_point(angle,t,w,h,d,belly));normals.append(Vector3(cos(angle),0,sin(angle)))
		_basket_strip(root,cfg,path,normals,PI*sqrt(w*d)*.42/ribs,reed_gauge*(.85 if bamboo else 1.1),"BasketSplitBambooRib%02d"%j if bamboo else "BasketReedStake%02d"%j)
	for j in range(bands):
		var path:Array=[];var normals:Array=[];var t:float=(j+.5)/bands
		for k in range(steps+1):
			var angle:=TAU*k/steps;var normal:=Vector3(cos(angle),0,sin(angle))
			path.append(_basket_point(angle,t,w,h,d,belly)+normal*reed_gauge*1.2*cos(angle*ribs*.5+j*PI))
			normals.append(normal)
		_basket_strip(root,cfg,path,normals,reed_width*(1.08 if bamboo else 1.0),reed_gauge,"BasketBambooWeave%02d"%j if bamboo else "BasketFlatReedWeave%02d"%j)
	for level in [0.0,1.0]:
		var path:Array=[]
		for k in range(steps+1):path.append(_basket_point(TAU*k/steps,level,w,h,d,belly))
		var label:="BasketBottomBoundRim" if level==0 else "BasketTopBoundRim"
		if str(cfg.get("materials",{}).get("fittings","plant_fiber"))=="leather":
			var normals:Array=[]
			for k in range(steps+1):normals.append(Vector3(cos(TAU*k/steps),0,sin(TAU*k/steps)))
			_basket_strip(root,cfg,path,normals,cord*4.5,cord*.9,label,"fittings")
		else:E._part(root,G.tube(path,cord*1.8,8),label,cfg,"fittings","plant_fiber")
	# Crossed woven floor, not a solid opaque duplicate bucket.
	for orientation in [0,1]:
		for j in range(-7,8):
			var t:=float(j)/8;var extent:=sqrt(maxf(.0,1-t*t));var path:Array=[]
			for k in range(2):
				var q:=lerpf(-extent,extent,float(k))
				path.append(Vector3(q*w*belly,cord*(.2+orientation*.8),t*d*belly) if orientation==0 else Vector3(t*w*belly,cord*(.2+orientation*.8),q*d*belly))
			_basket_strip(root,cfg,path,[Vector3.UP,Vector3.UP],minf(w,d)*belly/8*.72,reed_gauge,"BasketBottomWeave%d_%d"%[orientation,j])
	var arch:Array=[]
	for k in range(41):
		var t:=float(k)/40;arch.append(Vector3(-cos(t*PI)*w*.5,h+sin(t*PI)*w*.38,0))
	var handle:=E._part(root,G.tube(arch,cord*2.3,12),"CarryHandle",cfg,"handle","hardwood")
	for side in [-1,1]:
		var attachment:=Vector3(side*w*.5,h,0)
		_contact(root,"basket_handle_"+str(side),attachment,"BasketTopBoundRim",cord*2.5)
	root.set_meta("capacity_litres",PI*w*d*h*(belly*belly+belly*.5+.25)/3.0*1000)
	var basket_materials:Dictionary={}
	for node in root.find_children("*","MeshInstance3D",true,false):
		var mid:=str(node.get_meta("material_id",""))
		if mid not in ["plant_fiber","woven_rope"]:continue
		if not basket_materials.has(mid):
			var reed_material:StandardMaterial3D=node.material_override.duplicate()
			reed_material.albedo_color=Color(.74,.72,.67,1);reed_material.roughness=.95;reed_material.normal_scale=.18
			reed_material.set_meta("surface_context","natural flattened basket reed")
			basket_materials[mid]=reed_material
		node.material_override=basket_materials[mid]
	root.set_meta("construction_family","open_woven_harvest_basket")

static func _basket_strip(root:Node3D,cfg:Dictionary,path:Array,normals:Array,width:float,thick:float,label:String,material_key:String="body")->void:
	var rows:Array=[];var v:Array=[];var uv:Array=[]
	var closed:bool=(path[0] as Vector3).distance_to(path[-1])<=.00001
	for i in path.size():
		var tangent:Vector3=(path[mini(i+1,path.size()-1)]-path[maxi(i-1,0)]).normalized()
		if closed and i in [0,path.size()-1]:tangent=(path[1]-path[-2]).normalized()
		var outward:Vector3=normals[i].normalized();var across:=tangent.cross(outward).normalized()*width*.5
		rows.append([path[i]-across-outward*thick*.5,path[i]+across-outward*thick*.5,path[i]+across+outward*thick*.5,path[i]-across+outward*thick*.5])
	for i in range(rows.size()-1):
		var a:Array=rows[i];var b:Array=rows[i+1];var normal:Vector3=(normals[i]+normals[i+1]).normalized();var across:Vector3=(a[1]-a[0]).normalized()
		_strip_quad(v,uv,a[0],b[0],b[1],a[1],-normal);_strip_quad(v,uv,a[3],a[2],b[2],b[3],normal)
		_strip_quad(v,uv,a[0],a[3],b[3],b[0],-across);_strip_quad(v,uv,a[1],b[1],b[2],a[2],across)
	if (path[0] as Vector3).distance_to(path[-1])>.00001:
		for i in [0,rows.size()-1]:
			var row:Array=rows[i];var outward:Vector3=(path[0]-path[1]).normalized() if i==0 else (path[-1]-path[-2]).normalized()
			_strip_quad(v,uv,row[0],row[1],row[2],row[3],outward)
	var length:=0.0
	for i in range(path.size()-1):length+=(path[i+1] as Vector3).distance_to(path[i])
	E._part(root,G._mesh(v,uv,true),label,cfg,material_key,"bamboo",length*width*thick)

static func _strip_quad(v:Array,uv:Array,a:Vector3,b:Vector3,c:Vector3,d:Vector3,outward:Vector3)->void:
	var u:float=a.distance_to(b)/.025;var t:float=a.distance_to(d)/.025
	if (b-a).cross(c-a).dot(outward)>0:G._quad(v,uv,a,d,c,b,Vector2(0,0),Vector2(0,t),Vector2(u,t),Vector2(u,0))
	else:G._quad(v,uv,a,b,c,d,Vector2(0,0),Vector2(u,0),Vector2(u,t),Vector2(0,t))

static func _ore_band_mesh(section:Array,sides:int)->ArrayMesh:
	# Explicit per-profile normals: smooth circumference, crisp sheet-metal folds.
	var st:=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES);var distance:=0.0
	for j in range(section.size()-1):
		var a:Vector2=section[j];var b:Vector2=section[j+1];var delta:Vector2=b-a
		for i in range(sides):
			var angle0:float=TAU*i/sides;var angle1:float=TAU*(i+1)/sides
			var points:Array=[Vector3(a.x*cos(angle0),a.y,a.x*sin(angle0)),Vector3(b.x*cos(angle0),b.y,b.x*sin(angle0)),Vector3(b.x*cos(angle1),b.y,b.x*sin(angle1)),Vector3(a.x*cos(angle1),a.y,a.x*sin(angle1))]
			var normals:Array=[Vector3(delta.y*cos(angle0),-delta.x,delta.y*sin(angle0)).normalized(),Vector3(delta.y*cos(angle0),-delta.x,delta.y*sin(angle0)).normalized(),Vector3(delta.y*cos(angle1),-delta.x,delta.y*sin(angle1)).normalized(),Vector3(delta.y*cos(angle1),-delta.x,delta.y*sin(angle1)).normalized()]
			var uvs:Array=[Vector2(float(i)/sides,distance),Vector2(float(i)/sides,distance+delta.length()),Vector2(float(i+1)/sides,distance+delta.length()),Vector2(float(i+1)/sides,distance)]
			for tri in [[0,2,1],[0,3,2]]:
				if (points[tri[1]]-points[tri[0]]).cross(points[tri[2]]-points[tri[0]]).length_squared()<1e-20:continue
				for k in tri:st.set_normal(normals[k]);st.set_uv(uvs[k]);st.add_vertex(points[k])
		distance+=delta.length()
	st.generate_tangents();st.index();return st.commit()

static func _ore_carrier(root:Node3D,cfg:Dictionary,w:float,h:float,d:float)->void:
	var body:=str(cfg.get("materials",{}).get("body","hardwood"))
	var metal:=body in ["steel","iron","stainless_steel","aluminum","titanium"]
	var wall:=clampf(minf(w,d)*(.009 if metal else .035),.0018 if metal else .004,.005 if metal else .012)
	var n:=48 if metal else 16+2*(absi(int(cfg.get("seed",0)))%3)
	if metal:
		var shell:=E._part(root,_ore_band_mesh([Vector2(0,0),Vector2(w*.38,0),Vector2(w*.5,h),Vector2(w*.5-wall,h),Vector2(w*.38-wall,wall),Vector2(0,wall)],64),"OreBodyPressedMetal",cfg,"body","steel",(PI*w*h+w*d)*wall)
		shell.scale.z=d/w
	else:
		var floor_node:=E._part(root,G.loft([Vector3(0,w*.38,d*.38),Vector3(wall,w*.38,d*.38)],48),"OreBodyWoodFloor",cfg,"body","hardwood",PI*w*d*.38*.38*wall)
		for j in range(n):
			var a0:=TAU*(j+.012)/n;var a1:=TAU*(j+.988)/n
			var points:Array=[]
			for inside in [false,true]:
				for y in [0.0,h]:
					var fraction:float=.38+.12*y/h
					for angle in [a0,a1]:
						var point:=Vector3(cos(angle)*w*fraction,y,sin(angle)*d*fraction)
						if inside:point-=Vector3(cos(angle)/w,0,sin(angle)/d).normalized()*wall
						points.append(point)
			var v:Array=[];var uv:Array=[];var center:=Vector3.ZERO
			for point:Vector3 in points:center+=point/8.0
			for ids in [[0,1,3,2],[4,6,7,5],[0,4,5,1],[2,3,7,6],[0,2,6,4],[1,5,7,3]]:
				var face_center:Vector3=(points[ids[0]]+points[ids[1]]+points[ids[2]]+points[ids[3]])*.25
				_retention_quad(v,uv,points[ids[0]],points[ids[1]],points[ids[2]],points[ids[3]],(face_center-center).normalized())
			E._part(root,G._mesh(v,uv,false),"OreBodyStave%02d"%j,cfg,"body","hardwood",TAU*sqrt(w*d)*.44/n*h*wall)
	# Broad structural metal hoops and rolled rim, not wicker strands.
	var band_material:StandardMaterial3D=M.make(str(cfg.get("materials",{}).get("fittings","steel")),float(cfg.get("condition",1.0)),int(cfg.get("seed",0))).duplicate()
	band_material.roughness=maxf(band_material.roughness,.62);band_material.normal_scale=minf(band_material.normal_scale,.16)
	for t in [.07,.82]:
		var y:float=h*t;var radius:float=w*(.38+.12*t)+.001;var band_height:=clampf(h*.09,.012,.035);var band_wall:=clampf(w*.008,.001,.003)
		var y0:float=y-band_height*.5;var y1:float=y+band_height*.5
		# Follow the actual flared wall over the full band, not a constant-radius
		# cylinder that lets upper stave edges poke through and sparkle.
		var r0:float=w*(.38+.12*y0/h)+.0015+band_wall
		var r1:float=w*(.38+.12*y1/h)+.0015+band_wall
		var section:Array=[Vector2(r0,y0),Vector2(r1,y1),Vector2(r1-band_wall,y1),Vector2(r0-band_wall,y0),Vector2(r0,y0)]
		var hoop:=E._part(root,_ore_band_mesh(section,64),"OreReinforcingHoop"+str(t),cfg,"fittings","steel",TAU*radius*band_height*band_wall);hoop.scale.z=d/w;hoop.material_override=band_material
	var rim:Array=[]
	for j in range(49):rim.append(Vector3(cos(TAU*j/48)*w*.5,h,sin(TAU*j/48)*d*.5))
	var rolled_rim:=E._part(root,G.tube(rim,clampf(w*.012,.002,.006),10),"OreRolledRim",cfg,"fittings","steel");rolled_rim.material_override=band_material
	for side in [-1,1]:
		var y:=h*.72;var fraction:=.38+.12*.72;var z:=d*.18
		var x:float=side*w*fraction*sqrt(1-pow(z/(d*fraction),2))
		var a:=Vector3(x,y,-z);var b:=Vector3(x,y,z)
		var curve:Array=[a,Vector3(x+side*w*.10,h*.65,-z),Vector3(x+side*w*.12,h*.60,0),Vector3(x+side*w*.10,h*.65,z),b]
		var path:=_curved(curve,8)
		E._part(root,G.tube(path,clampf(minf(w,d)*.024,.003,.008),12),"CarryHandle"+str(side),cfg,"handle","hardwood")
		for k in [0,1]:
			var anchor:Vector3=a if k==0 else b;var label:="OreHandleMount"+str(side)+"_"+str(k)
			E._box(root,label,Vector3(w*.055,h*.11,d*.10),anchor,cfg,"fittings","steel",.002)
			_contact(root,"ore_handle_"+str(side)+"_"+str(k),anchor,label,minf(w*.028,.02))
			var angle:=fposmod(atan2(anchor.z/(d*fraction),anchor.x/(w*fraction)),TAU)
			var target:="OreBodyPressedMetal" if metal else "OreBodyStave%02d"%int(floor(angle/TAU*n))
			_contact(root,"ore_mount_body_"+str(side)+"_"+str(k),anchor,target,maxf(.003,w*.008))
	root.set_meta("capacity_litres",PI*maxf(w-2*wall,0)*maxf(d-2*wall,0)*h*(.38*.38+.38*.5+.25)/3.0*1000)
	root.set_meta("construction_family","reinforced_metal_ore_pail" if metal else "reinforced_stave_ore_carrier")
