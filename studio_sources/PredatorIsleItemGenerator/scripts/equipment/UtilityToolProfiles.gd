extends RefCounted
## Purpose-shaped utility tools, metres; fixed working heads and explicit connections.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const CLUB=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ClubConstruction.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static func supports(id:String)->bool:return id in ["pickaxe","hammer_weapon","shovel","hoe","sickle","hand_saw","chisel"]
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get("parameters",{}).get(k,d))
static func utility_style(c:Dictionary)->int:return int(AX.design(c).style)%4
static func optional(c:Dictionary,key:String,default_value:bool=false)->bool:
	var value=c.get("optional_components",{}).get(key,default_value)
	return bool(value.get("enabled",default_value)) if value is Dictionary else bool(value)
static func profile(c:Dictionary,fallback:String)->String:return str(c.get("profile_id",fallback))
static func material_key(c:Dictionary,component:String,fallback:String="head")->String:return component if c.get("materials",{}).has(component) else fallback
static func part(r:Node3D,m:Mesh,n:String,c:Dictionary,k:String="head")->MeshInstance3D:
	var mid:String=str(c.get("materials",{}).get(k,"hardwood" if k=="handle" else "steel"))
	var metric:Mesh=m if m.has_meta("uv_units") else AX.metric_planar(m)
	var node:=G.mesh_node(r,metric,n,M.make(mid,float(c.get("condition",1)),int(c.get("seed",0)),float(c.get("quality",.8))),mid)
	node.set_meta("uv_units","metres")
	return node
static func box(r:Node3D,n:String,s:Vector3,at:Vector3,c:Dictionary,k:String="head")->MeshInstance3D:
	var a:=part(r,G.rounded_box(s,minf(s.x,minf(s.y,s.z))*.16),n,c,k);a.position=at;return a
static func shaft(r:Node3D,c:Dictionary,h:float,d:float)->void:
	AX.build_handle(r,c,AX.design(c))
static func handle_config(c:Dictionary,id:String)->Dictionary:
	var copy:=c.duplicate(true)
	if id=="chisel":
		copy.parameters.length=.13;copy.parameters.thickness=.034;copy.parameters.curvature=0.0
	return copy
static func connection_fitting(r:Node3D,c:Dictionary,id:String,h:float)->void:
	if id=="hand_saw":
		var path:Array=[];var metal:bool=AX.is_metal(str(c.materials.get("handle","hardwood")));var width:=p(c,"width",.1);var mid:=str(c.materials.get("fittings","steel"))
		for i in range(49):
			var a:=TAU*i/48;path.append(Vector3(-width*.1+signf(cos(a))*sqrt(absf(cos(a)))*.020,.11,sin(a)*(.006 if metal else .014)))
		part(r,G.tube(path,.0015,8) if AX.is_fiber(mid) else retention_band(path,Vector3(-width*.1,.11,0),.010,.0015 if AX.is_metal(mid) else .0025),"ConnectionGripRetention",c,"fittings")
		return
	var cfg:=handle_config(c,id);var design:=AX.design(cfg)
	var span:float=minf(design.length*.10,maxf(.014,design.radius*1.5))
	var y:float=design.length*.78 if id=="chisel" else h-minf(h*.24,.115)
	if AX.is_fiber(design.fittings):AX.neck_rope(r,cfg,design,y,span,"ConnectionNeckBinding")
	else:AX.collar(r,cfg,design,"ConnectionMetalCollar" if AX.is_metal(design.fittings) else "ConnectionLeatherBand","fittings",y,span,.0016 if AX.is_metal(design.fittings) else .0025)
static func retention_band(path:Array,center:Vector3,width:float,thick:float)->ArrayMesh:
	# Flat strap width is axial (Y); radial thickness must not become band width.
	var v:Array=[];var uv:Array=[]
	for j in range(path.size()-1):
		var a:Vector3=path[j];var b:Vector3=path[j+1];var ra:Vector3=(a-center).normalized();var rb:Vector3=(b-center).normalized();var out:Vector3=(ra+rb).normalized();var up:=Vector3.UP*width*.5
		var ai:Vector3=a-ra*thick*.5;var ao:Vector3=a+ra*thick*.5;var bi:Vector3=b-rb*thick*.5;var bo:Vector3=b+rb*thick*.5
		AX.quad(v,uv,ao-up,ao+up,bo+up,bo-up,out)
		AX.quad(v,uv,ai-up,ai+up,bi+up,bi-up,-out)
		AX.quad(v,uv,ai-up,ao-up,bo-up,bi-up,Vector3.DOWN)
		AX.quad(v,uv,ai+up,ao+up,bo+up,bi+up,Vector3.UP)
	return G._mesh(v,uv,false)
static func attachments(r:Node3D,c:Dictionary,id:String)->void:
	var cfg:=handle_config(c,id)
	if id!="hand_saw":
		if bool(c.get("attachments",{}).get("grip_wrap",false)):AX.grip_wrap(r,cfg)
		if bool(c.get("attachments",{}).get("lanyard",false)):AX.lanyard(r,cfg)
		return
	# The saw is gripped at its rear vertical oval limb, not around the blade cheek.
	var w:=p(c,"width",.1);var fit:=str(c.materials.get("fittings","steel"));var wrap:=str(c.materials.get("wrap","woven_rope"));var hc:=c.duplicate(true);var radius:=.009 if AX.is_metal(str(c.materials.get("handle","hardwood"))) else .013
	hc.materials.wrap=wrap;hc.materials.fittings="leather" if AX.is_metal(fit) else fit
	if bool(c.get("attachments",{}).get("grip_wrap",false)):
		if AX.is_fiber(wrap):
			var path:Array=[];var turns:=12;var samples:int=[10,12,16][clampi(int(c.get("lod",1)),0,2)];var sides:int=[5,6,8][clampi(int(c.get("lod",1)),0,2)]
			for i in range(turns*samples+1):
				var t:=float(i)/(turns*samples);var angle:=PI*.60+t*PI*.80
				var center:=Vector3(-w*.36+cos(angle)*.045,.067+sin(angle)*.067,0)
				var tangent:=Vector3(-sin(angle)*.045,cos(angle)*.067,0).normalized();var across:=tangent.cross(Vector3.FORWARD).normalized()
				path.append(center+(Vector3.FORWARD*cos(t*TAU*turns)+across*sin(t*TAU*turns))*(radius+.0015))
			part(r,G.tube(path,.0017,sides),"GripWrap",hc,"wrap")
		else:
			var arc:Array=[]
			for i in range(33):
				var angle:=PI*.60+float(i)/32*PI*.80;arc.append(Vector3(-w*.36+cos(angle)*.045,.067+sin(angle)*.067,0))
			part(r,G.pipe(arc,radius+.0025,.0023,16),"GripSleeve",hc,"wrap")
	if bool(c.get("attachments",{}).get("lanyard",false)):
		var anchor:=Vector3(-w*.36-.032,.020,.010 if AX.is_metal(str(c.materials.get("handle","hardwood"))) else .014);var path:Array=[]
		for i in range(49):
			var a:=TAU*i/48;path.append(anchor+Vector3(sin(a)*.025,-.045*(1-cos(a)),.004*sin(a*.5)))
		part(r,G.tube(path,.002,8) if AX.is_fiber(hc.materials.fittings) else AX.band(path,.005,.0015),"Lanyard",hc,"fittings")
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
	var r:=Node3D.new();r.name=str(bp.id).to_pascal_case();var id:=str(bp.id)
	c=c.duplicate(true);c["utility_profile"]={"shovel":"long_round","hoe":"long_round","pickaxe":"pick_oval","sickle":"sickle_short","hammer_weapon":"hammer_straight","chisel":"chisel_short"}.get(id,"")
	var h:=p(c,"length",1.0);var d:=p(c,"thickness",.031);var s:=p(c,"head_size",.22)
	var chosen:=profile(c,id)
	if c.has("optional_components"):c.attachments["grip_wrap"]=optional(c,"grip",false)
	if id=="hammer_weapon" and chosen=="club":
		CLUB.build(r,c,"wooden_club")
		if not optional(c,"grip",true) and r.has_node("FittedGrip"):r.get_node("FittedGrip").free()
		r.set_meta("construction_profile",chosen);return G.finish(r)
	if id=="shovel" and chosen=="digging_stick":
		shaft(r,c,h,d);var tip:=part(r,G.loft([Vector3(h-.008,d*.46,d*.45),Vector3(h+.07,d*.35,d*.21),Vector3(h+.13,d*.10,d*.035)],16),"IntegralDiggingPoint",c,"handle")
		attachments(r,c,id);r.set_meta("construction_profile",chosen);return G.finish(r)
	if id in ["hand_saw","chisel"]:
		if id=="hand_saw":saw(r,c)
		else:chisel(r,c)
	else:
		shaft(r,c,h,d)
		if id=="pickaxe":pick(r,c,h,d,s)
		elif id=="hammer_weapon":hammer_profile(r,c,h,d,s)
		elif id=="shovel":
			if chosen=="hoe":hoe(r,c,h,d,s)
			else:shovel(r,c,h,d,s)
		elif id=="hoe":hoe(r,c,h,d,s)
		elif id=="sickle":sickle(r,c,h,d,s)
		else:scythe(r,c,h,d,s)
	connection_fitting(r,c,id,h)
	r.set_meta("construction_profile",chosen)
	attachments(r,c,id)
	var handle_d:=AX.design(handle_config(c,id));var span:float=clampf(handle_d.length*.30,.09,.32);var grip_y:float=handle_d.length*.035+span*.5
	var grip_point:=AX.shaft(handle_d,grip_y/handle_d.length);var grip_x:float=grip_point.x
	if id=="hand_saw":grip_x=-p(c,"width",.1)*.36-.045;grip_y=.067;span=.13
	r.set_meta("sockets",[{"id":"grip_wrap","position":[grip_x,grip_y,0],"category":"grip","max_size":span+.02,"max_weight":.3},{"id":"lanyard","position":[0,0,0],"category":"strap","max_size":.18,"max_weight":.2}])
	G.assemblies(r,{"handle":["handle","grip"],"head":["head","blade","bit","poll","jaw"],"connection":["socket","ferrule","rivet","eye","tang","neck","connection","collar"],"body":["head","handle","blade"]})
	var pairs:Dictionary={"pickaxe":[["Handle","HeadEye"],["HeadEye","HeadPickArm-1_0"],["HeadEye","HeadPickArm1_0"]],"hammer_weapon":[["Handle","HeadForgedPoll"],["Handle","EyeSocket"]],"shovel":[["Handle","RolledSocket"],["RolledSocket","HeadDishedBlade"]],"hoe":[["Handle","EyeSocket"],["EyeSocket","ForgedNeck"],["ForgedNeck","HeadHoeBlade"]],"sickle":[["Handle","Ferrule"],["Ferrule","BladeTang"],["BladeTang","HeadCrescentBlade"]],"scythe":[["Handle","BladeSocket"],["BladeSocket","HeadScytheBlade"]],"hand_saw":[["HandleClosedGrip","HandleBladeCheek"],["HandleBladeCheek","HeadSawBlade"]],"chisel":[["HandleTurnedGrip","Ferrule"],["Ferrule","HeadBeveledBlade"]]}
	if id=="pickaxe":
		pairs[id]=[["Handle","HeadEye"]]
		for child in r.get_children():
			if str(child.name).begins_with("Head") and str(child.name)!="HeadEye":pairs[id].append(["HeadEye",str(child.name)])
	if id=="hammer_weapon" and chosen=="mallet":pairs[id]=[["Handle","HeadMalletBlock"]]
	elif id=="hammer_weapon" and chosen=="mace":pairs[id]=[["Handle","HeadMaceCrown"]]
	elif id=="shovel" and chosen=="hoe":pairs[id]=pairs.hoe
	r.set_meta("intended_connections",pairs[id])
	var contacts:Array=[]
	if id=="hand_saw":
		for yy in [.085,.135]:contacts.append({"id":"saw_screw_to_cheek_"+str(yy),"point":[-p(c,"width",.1)*.1,yy,.0045 if AX.is_metal(str(c.materials.handle)) else .013],"target_path":"HandleBladeCheek","max_gap_m":.001})
	elif id=="chisel":
		contacts.append({"id":"chisel_ferrule_to_handle","point":[0,.115,.015],"target_path":"HandleTurnedGrip","max_gap_m":.006})
		contacts.append({"id":"chisel_tang_to_ferrule","point":[0,.14,.016],"target_path":"Ferrule","max_gap_m":.002})
	else:
		# Actual shaft endpoint is embedded in the head/socket; tolerance is the
		# declared half-thickness of that receiving part, not a free world-space gap.
		var target:String={"pickaxe":"HeadEye","hammer_weapon":"HeadMalletBlock" if chosen=="mallet" else "HeadMaceCrown" if chosen=="mace" else "HeadForgedPoll","shovel":"EyeSocket" if chosen=="hoe" else "RolledSocket","hoe":"EyeSocket","sickle":"Ferrule","scythe":"BladeSocket"}[id]
		var contact_y:float=h
		if id=="hammer_weapon":contact_y=h-.029 if chosen=="mace" else h-p(c,"face_width",.075)*.5+.001 if chosen=="mallet" else h-p(c,"face_width",.035)*(.50+.015*float(utility_style(c)))+.001
		if id=="hammer_weapon" and chosen in ["utility_hammer","warhammer"]:contact_y=h-p(c,"face_width",.035)*(.65 if chosen=="warhammer" and head_construction(c)=="formed_metal" else .62)+.001
		contacts.append({"id":"haft_to_"+target,"point":[0,contact_y,0],"target_path":target,"max_gap_m": .003 if id=="hammer_weapon" else minf(.049,maxf(d*.9,.012))})
	if id=="shovel" and chosen!="hoe" and optional(c,"footrest",true):
		var blade_width:=p(c,"blade_width",.22);var bowl:=p(c,"dish_depth",.032)*(1.75 if chosen=="scoop" else .38 if chosen=="spade" else 1.0)
		var contact_z:float=bowl*(pow(.6,2.5)-1)*sin(.30)+d*.62*exp(-9)
		for side in [-1.0,1.0]:contacts.append({"id":"turned_shoulder_contact_"+str(side),"point":[side*blade_width*.30,h-.017,contact_z+.001],"target_path":"HeadDishedBlade","max_gap_m":.004})
	r.set_meta("intended_contacts",contacts)
	if optional(c,"auxiliary_grip",false) and id=="shovel":
		var loop:Array=[]
		for i in range(49):
			var a:float=TAU*i/48;loop.append(Vector3(sin(a)*.060,-.035+cos(a)*.070,0))
		part(r,G.tube(loop,.010,12),"AuxiliaryDGrip",c,material_key(c,"auxiliary_grip","handle"))
	var angle:float=deg_to_rad(p(c,"head_angle",0))
	if absf(angle)>.0001:
		var rotation:=Basis(Vector3.RIGHT if id=="shovel" else Vector3.FORWARD,angle);var pivot:=Vector3(0,h,0);var transformed:Array=[]
		for child in r.get_children():
			if child is MeshInstance3D and (str(child.name).begins_with("Head") or str(child.name) in ["ForgedNeck","EyeWedge","ReinforcedCuttingLip"]):
				child.transform=Transform3D(rotation,pivot-rotation*pivot)*child.transform;transformed.append(str(child.name))
		for contact in contacts:
			if not str(contact.target_path) in transformed:continue
			var pt:Vector3=rotation*(Vector3(contact.point[0],contact.point[1],contact.point[2])-pivot)+pivot;contact.point=[pt.x,pt.y,pt.z]
	return G.finish(r)

static func head_construction(c:Dictionary,key:String="head")->String:
	var mid:=str(c.get("materials",{}).get(key,"steel"));var family:=M.material_family(mid)
	if family=="metals":return "formed_metal"
	if family=="stone" or mid in ["glass","structural_ceramic"]:return "ground_solid"
	if family in ["wood_plants","biological_solids"]:return "carved_solid"
	return "molded_solid"
static func solid_retention(r:Node3D,c:Dictionary,h:float,d:float,name_string:String)->void:
	# A thick fitted shank, not a rolled sheet-metal socket recolored as stone.
	var design:=AX.design(c);var span:=minf(.14,h*.24)
	var rings:Array=[Vector3(h-span,d*.48,d*.43),Vector3(h-.025,d*.65,d*.52),Vector3(h+.026,d*.72,d*.50)]
	var shank:=part(r,G.loft(rings,16),name_string,c,"handle")
	shank.set_meta("construction","carved_support_shank")
	if AX.is_fiber(str(c.materials.get("fittings","steel"))):AX.neck_rope(r,c,design,h-span*.43,span*.65,"HeadRetentionBinding")
	else:AX.collar(r,c,design,"HeadRetentionBand","fittings",h-span*.43,span*.65,.0025)

static func pick(r:Node3D,c:Dictionary,h:float,d:float,s:float)->void:
	if head_construction(c)=="formed_metal":
		forged_pick(r,c,h,d,s)
		return
	part(r,G.loft([Vector3(h-.038,d*.95,d*.74),Vector3(h+.025,d*.95,d*.74),Vector3(h+.043,d*.75,d*.62)],20),"HeadEye",c)
	var chosen:=profile(c,"double_pick");var construction:=head_construction(c)
	r.set_meta("head_construction",construction)
	for sign_v in [-1.0,1.0]:
		var second:=optional(c,"second_end",chosen!="short_mining_pick")
		if sign_v<0 and not second:
			box(r,"HeadCompactPoll",Vector3(.060,.048,d*1.35),Vector3(.026,h+.004,0),c);continue
		if sign_v<0 and optional(c,"chisel_end",chosen in ["long_pickaxe","pick_chisel"]):
			var extent:=p(c,"arm_span",.572)*(.34 if chosen=="long_pickaxe" else .44)
			var adze:=part(r,G.loft([Vector3(0,d*.72,d*.68),Vector3(extent*.72,.020 if construction!="formed_metal" else .009,d*1.1),Vector3(extent,.006 if construction!="formed_metal" else .002,d*1.42)],12,0,0,0,5),"HeadChiselEnd",c,material_key(c,"chisel_end"));adze.rotation.z=-PI/2;adze.position=Vector3(0,h+.004,0);continue
		var rings:Array=[]
		var reach:float=p(c,"arm_span",.572)*.5*(1+sign_v*p(c,"arm_asymmetry",.05))
		for i in range(17):
			var t:=float(i)/16;var width:=lerpf(d*(1.20 if construction=="ground_solid" else 1.05 if construction!="formed_metal" else .91),.006 if construction!="formed_metal" else .002,pow(t,clampf(p(c,"point_profile",.52+.20*float(AX.design(c).belly)),.35,1.5)));var depth:=lerpf(d*(.92 if construction!="formed_metal" else .68),.005 if construction!="formed_metal" else .0017,t)
			rings.append(Vector3(t*reach,width,depth))
		var original:=G.loft(rings,8 if construction=="ground_solid" else 16,0)
		var arr:=original.surface_get_arrays(0);var vv:PackedVector3Array=arr[Mesh.ARRAY_VERTEX]
		for i in range(vv.size()):
			var t:float=vv[i].y/reach;vv[i].x-=sign_v*s*(.24+.04*float(utility_style(c))+.07*float(AX.design(c).belly))*t*t
		arr[Mesh.ARRAY_VERTEX]=vv;var bent:=ArrayMesh.new();bent.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arr)
		var st:=SurfaceTool.new();st.create_from(bent,0);st.generate_normals();st.generate_tangents()
		var arm:=part(r,st.commit(),"HeadPickArm"+str(sign_v),c,material_key(c,"second_end") if sign_v<0 else "head")
		arm.rotation.z=sign_v*PI/2;arm.position=Vector3(0,h+.004,0)
	box(r,"EyeWedge",Vector3(d*.65,.012,d*.23),Vector3(0,h+.044,0),c,"head")
static func forged_pick(r:Node3D,c:Dictionary,h:float,d:float,s:float)->void:
	# A single continuous forged cheek/eye/arm envelope, not a bulb with primitives pasted on.
	var chosen:=profile(c,"long_pickaxe");var span:=p(c,"arm_span",.58)
	var second:=optional(c,"second_end",chosen!="short_mining_pick")
	var chisel_end:=second and optional(c,"chisel_end",chosen in ["long_pickaxe","pick_chisel"])
	var asym:=p(c,"arm_asymmetry",.05);var left:=span*.5*(1+asym)
	var right:=span*(.40 if chosen=="pick_chisel" else .32 if chisel_end else .5)*(1-asym) if second else maxf(d*1.2,span*.12)
	var rings:Array=[];var centers:Array=[];var samples:=64
	for j in range(samples+1):
		var x:float=lerpf(-left,right,float(j)/samples);var side_length:=left if x<0 else right;var t:=absf(x)/side_length
		var core:=exp(-pow(x/(d*1.12),4));var taper:=pow(1-t,clampf(p(c,"point_profile",.72),.35,1.5))
		var half_y:=lerpf(.0025,d*.48,taper);var half_z:=lerpf(.0022,d*.43,taper)
		if x>=0 and not second:half_y=d*.56;half_z=d*.52
		elif x>=0 and chisel_end:
			half_y=lerpf(d*.42,.0028,pow(t,.78));half_z=lerpf(d*.46,d*(1.22 if chosen=="pick_chisel" else .83),smoothstep(.28,.95,t))
		half_y=lerpf(half_y,d*.79,core);half_z=lerpf(half_z,d*.64,core)
		var drop:=span*(.16 if x<0 else .12)*pow(t,1.65)
		if x>=0 and not second:drop=0
		elif x>=0 and chisel_end:drop=span*(.17 if chosen=="pick_chisel" else .065)*t*t
		rings.append(Vector3(x,half_y,half_z));centers.append(drop)
	var mesh:=G.loft(rings,16,0,0,0,3.5)
	var arrays:=mesh.surface_get_arrays(0);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
	for j in vertices.size():
		var at:=clampf((vertices[j].y+left)/(left+right)*samples,0,samples);var k:=mini(int(at),samples-1)
		vertices[j].x+=lerpf(centers[k],centers[k+1],at-k)
	arrays[Mesh.ARRAY_VERTEX]=vertices
	var shaped:=ArrayMesh.new();shaped.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
	var st:=SurfaceTool.new();st.create_from(shaped,0);st.generate_normals();st.generate_tangents()
	var head:=part(r,st.commit(),"HeadEye",c);head.rotation.z=-PI*.5;head.position.y=h+.008
	head.set_meta("construction","continuous_forged_eye_and_arms")
	r.set_meta("head_construction","formed_metal")
	# Seated wood end is deliberately small and flush with the thick eye boss.
	box(r,"EyeWedge",Vector3(d*.55,.004,d*.18),Vector3(0,h+d*.79+.009,0),c,"handle")

static func hammer_profile(r:Node3D,c:Dictionary,h:float,d:float,s:float)->void:
	var chosen:=profile(c,"utility_hammer");var construction:=head_construction(c);r.set_meta("head_construction",construction)
	if chosen in ["utility_hammer","hammer_weapon"]:hammer(r,c,h,d,s)
	if chosen=="mallet":
		var face:=p(c,"face_width",.075);var depth:=p(c,"head_depth",.070)
		var outline:=PackedVector2Array([Vector2(-s*.5,-face*.44),Vector2(-s*.44,-face*.5),Vector2(s*.44,-face*.5),Vector2(s*.5,-face*.44),Vector2(s*.5,face*.44),Vector2(s*.44,face*.5),Vector2(-s*.44,face*.5),Vector2(-s*.5,face*.44)])
		var head:=part(r,G.profile(outline,depth,.010 if construction=="ground_solid" else .004),"HeadMalletBlock",c);head.position.y=h
		if optional(c,"second_face",true):box(r,"OptionalMalletFace",Vector3(.005,face*.90,depth*.94),Vector3(s*.5,h,0),c,material_key(c,"second_face"))
	elif chosen=="warhammer":
		if construction=="formed_metal":forged_hammer(r,c,h,d,s,true)
		else:
			var wc:=c.duplicate(true);wc["optional_components"]=c.get("optional_components",{}).duplicate(true);wc.optional_components.second_face=false
			hammer(r,wc,h,d,s*.70)
			var beak:=part(r,G.loft([Vector3(0,.024,.022),Vector3(s*.52,.021,.017),Vector3(s*.90,.006,.006)],12,s*.08),"HeadSolidBeak",c);beak.rotation.z=-PI/2;beak.position=Vector3(s*.29,h,0)
	elif chosen=="mace":
		var radius:=p(c,"face_width",.055);var crown:=part(r,G.loft([Vector3(h-.030,d*.58,d*.58),Vector3(h+.018,radius*.50,radius*.50),Vector3(h+s*.18,radius*.57,radius*.57),Vector3(h+s*.72,radius*.57,radius*.57),Vector3(h+s*.89,radius*.46,radius*.46),Vector3(h+s*.96,radius*.18,radius*.18)],20),"HeadMaceCrown",c)
		if optional(c,"flanges",true):
			var count:=clampi(int(p(c,"flange_count",6)),3,10)
			for i in range(count):
				var outline:=PackedVector2Array([Vector2(radius*.44,h+.012),Vector2(radius*.69,h+s*.10),Vector2(radius*.93,h+s*.23),Vector2(radius*1.04,h+s*.37),Vector2(radius*1.04,h+s*.60),Vector2(radius*.94,h+s*.74),Vector2(radius*.72,h+s*.86),Vector2(radius*.44,h+s*.91)])
				var flange:=part(r,G.profile(outline,.006 if construction=="formed_metal" else .016,.0008 if construction=="formed_metal" else .002),"HeadFlange%d"%i,c,material_key(c,"flanges"));flange.rotation.y=TAU*i/count
	if optional(c,"counterweight",false):
		var weight:=part(r,G.loft([Vector3(0,d*.55,d*.55),Vector3(.012,d*.65,d*.65),Vector3(.025,d*.55,d*.55)],16),"ButtCounterweight",c,material_key(c,"counterweight"));weight.position.y=.005
static func forged_hammer(r:Node3D,c:Dictionary,h:float,d:float,s:float,beaked:bool=false)->void:
	var face:=p(c,"face_width",.035);var depth:=p(c,"head_depth",.04)
	var nodes:Array
	if beaked:
		nodes=[Vector3(-s*.40,face*.55,depth*.48),Vector3(-s*.35,face*.61,depth*.51),Vector3(-s*.18,face*.54,depth*.46),Vector3(-s*.06,face*.68,depth*.53),Vector3(s*.12,face*.65,depth*.51),Vector3(s*.30,face*.44,depth*.37),Vector3(s*.53,face*.25,depth*.22),Vector3(s*.83,.0025,.0025)]
	else:
		nodes=[Vector3(-s*.50,face*.53,depth*.48),Vector3(-s*.46,face*.59,depth*.53),Vector3(-s*.32,face*.58,depth*.51),Vector3(-s*.23,face*.42,depth*.40),Vector3(-s*.12,face*.61,depth*.52),Vector3(s*.16,face*.62,depth*.52),Vector3(s*.30,face*.46,depth*.45),Vector3(s*.49,face*.17 if optional(c,"second_face",true) else face*.40,depth*.48)]
	var rings:Array=[]
	for j in range(nodes.size()-1):
		for k in range(5):rings.append(nodes[j].lerp(nodes[j+1],float(k)/5))
	rings.append(nodes[-1])
	var mesh:=G.loft(rings,20,0,0,0,3.6);var arrays:=mesh.surface_get_arrays(0);var vv:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
	if beaked:
		for j in vv.size():vv[j].x+=s*.16*pow(clampf(vv[j].y/(s*.83),0,1),1.7)
	arrays[Mesh.ARRAY_VERTEX]=vv;var shaped:=ArrayMesh.new();shaped.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
	var st:=SurfaceTool.new();st.create_from(shaped,0);st.generate_normals();st.generate_tangents()
	var head:=part(r,st.commit(),"HeadForgedPoll",c);head.rotation.z=-PI*.5;head.position.y=h
	head.set_meta("construction","continuous_forged_hammer_head")
	AX.collar(r,c,AX.design(c),"EyeSocket","head",h-face*.75,.032,.0025)
	box(r,"EyeWedge",Vector3(d*.52,.004,d*.18),Vector3(0,h+face*.64,0),c,"handle")
	r.set_meta("head_construction","formed_metal")
static func hammer(r:Node3D,c:Dictionary,h:float,d:float,s:float)->void:
	if head_construction(c)=="formed_metal":
		forged_hammer(r,c,h,d,s)
		return
	# Forged rectangular cheek with short chamfers and planar striking faces.
	var face:=p(c,"face_width",.035);var depth:=p(c,"head_depth",.04);var waist:float=.12+.22*float(AX.design(c).poll);var waist_height:float=face*(.50+.015*float(utility_style(c)))
	var outline:=PackedVector2Array([Vector2(-s*.49,-face*.5333),Vector2(-s*.45,-face*.60),Vector2(-s*waist,-waist_height),Vector2(s*waist,-waist_height),Vector2(s*.45,-face*.60),Vector2(s*.49,-face*.5333),Vector2(s*.49,face*.5333),Vector2(s*.45,face*.60),Vector2(s*waist,waist_height),Vector2(-s*waist,waist_height),Vector2(-s*.45,face*.60),Vector2(-s*.49,face*.5333)])
	var construction:=head_construction(c);r.set_meta("head_construction",construction)
	if construction!="formed_metal":
		var roundness:float=.16 if construction=="ground_solid" else .06
		outline=PackedVector2Array([Vector2(-s*.49,-face*.62+face*roundness),Vector2(-s*.49+s*roundness*.4,-face*.62),Vector2(s*.49-s*roundness*.4,-face*.62),Vector2(s*.49,-face*.62+face*roundness),Vector2(s*.49,face*.62-face*roundness),Vector2(s*.49-s*roundness*.4,face*.62),Vector2(-s*.49+s*roundness*.4,face*.62),Vector2(-s*.49,face*.62-face*roundness)])
		depth=maxf(depth,d*(1.6 if construction=="ground_solid" else 1.35))
	var head:=part(r,G.profile(outline,depth,minf(.005 if construction!="formed_metal" else .003,s*.02)),"HeadForgedPoll",c);head.position.y=h
	for sign_v in [-1.0,1.0]:
		if sign_v<0 or optional(c,"second_face",true):box(r,"HeadStrikingFace"+str(sign_v),Vector3(.008,face,depth*.92),Vector3(sign_v*s*.49,h,0),c,material_key(c,"second_face") if sign_v>0 else "head")
	var low:=h-s*.20;var high:=h-s*.10
	var xlow:=p(c,"curvature",0)*sin(low/h*PI)*low/h
	var xhigh:=p(c,"curvature",0)*sin(high/h*PI)*high/h
	if construction=="formed_metal":part(r,G.pipe([Vector3(xlow,low,0),Vector3(xhigh,high,0)],d*.56,.003,20),"EyeSocket",c)
	else:solid_retention(r,c,h-face*.25,d,"EyeSocket")
	box(r,"EyeWedge",Vector3(d*.65,.008,d*.22),Vector3(0,h+waist_height,0),c,"head")
static func shovel(r:Node3D,c:Dictionary,h:float,d:float,s:float)->void:
	# Spade shoulders and a rounded point, shallow dish rather than an oval spoon.
	var vertices:Array=[];var uv:Array=[];var rows:=32+clampi(int(c.get("lod",1)),0,2)*8;var cols:=20+clampi(int(c.get("lod",1)),0,2)*6;var grids:Array=[]
	var construction:=head_construction(c);r.set_meta("head_construction",construction)
	var width:=p(c,"blade_width",.22);var dish:=p(c,"dish_depth",.032)*(1.75 if profile(c,"shovel")=="scoop" else .38 if profile(c,"shovel")=="spade" else 1.0);var design:=AX.design(c);var style:float=int(design.style)%4;var shoulder_t:float=.12+.08*float(design.belly);var point_start:float=.56+.08*float(design.belly)
	for face in [0,1]:
		var grid:Array=[]
		for j in range(rows+1):
			var t:=float(j)/rows;var half_width:float=width*.5
			if profile(c,"shovel")=="spade":half_width*=lerpf(.86,1.0,sin(t*PI*.65))
			elif profile(c,"shovel")=="scoop":half_width*=.88+.12*sin(t*PI)
			elif t<shoulder_t:half_width*=lerpf(.72+.16*float(design.poll),1.0,sin(t/shoulder_t*PI*.5))
			elif t>point_start:half_width*=maxf(.012,sqrt(maxf(0,1-pow((t-point_start)/(1-point_start),2))))
			var line:Array=[]
			for i in range(cols+1):
				var u:=float(i)/cols;var x:float=(u*2-1)*half_width;var y:float=h-.018+t*s*(1.12+style*.035)
				var across:float=u*2-1
				# Pressed side walls with a raised central socket rib fading into the bowl.
				var wall:float=.003 if construction=="formed_metal" else lerpf(.004,.024 if construction=="ground_solid" else .016,pow(sin(t*PI),.6)*(1-.55*absf(across)))
				var rib:float=d*.62 if construction=="formed_metal" else d*.28
				var tip_fade:float=smoothstep(.015,.38,half_width/(width*.5))
				var z:float=dish*(pow(absf(across),2.5)-1)*sin(.30+PI*t*.68)*tip_fade+rib*exp(-pow(across*5,2))*pow(1-t,2.8)+float(face)*wall
				z+=s*.12*t*t
				line.append(Vector3(x,y,z))
			grid.append(line)
		grids.append(grid)
	for f in [0,1]:
		for j in range(rows):
			for i in range(cols):
				var a:Vector3=grids[f][j][i];var b:Vector3=grids[f][j+1][i];var cc:Vector3=grids[f][j+1][i+1];var e:Vector3=grids[f][j][i+1]
				if f==1:G._quad(vertices,uv,a,b,cc,e,Vector2(i,j)/20,Vector2(i,j+1)/20,Vector2(i+1,j+1)/20,Vector2(i+1,j)/20)
				else:G._quad(vertices,uv,e,cc,b,a,Vector2(i+1,j)/20,Vector2(i+1,j+1)/20,Vector2(i,j+1)/20,Vector2(i,j)/20)
	var face_vertices:=vertices.size()
	var border:Array=[]
	for i in range(cols+1):border.append(Vector2i(i,0))
	for j in range(1,rows+1):border.append(Vector2i(cols,j))
	for i in range(cols-1,-1,-1):border.append(Vector2i(i,rows))
	for j in range(rows-1,0,-1):border.append(Vector2i(0,j))
	for i in range(border.size()):
		var a:Vector2i=border[i];var b:Vector2i=border[(i+1)%border.size()]
		G._quad(vertices,uv,grids[0][a.y][a.x],grids[1][a.y][a.x],grids[1][b.y][b.x],grids[0][b.y][b.x],Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
	# Continuous normals from the actual dished face grid: neither UV charts
	# nor the narrow border may create a false hard seam across the blade.
	var smooth_normals:Dictionary={}
	for f in [0,1]:
		for j in range(rows+1):
			for i in range(cols+1):
				var across:Vector3=grids[f][j][mini(i+1,cols)]-grids[f][j][maxi(i-1,0)]
				var along:Vector3=grids[f][mini(j+1,rows)][i]-grids[f][maxi(j-1,0)][i]
				var normal:Vector3=across.cross(along).normalized()*(1.0 if f==1 else -1.0)
				smooth_normals[grids[f][j][i]]=normal
	var st:=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for i in range(0,vertices.size(),3):
		var a:Vector3=vertices[i];var b:Vector3=vertices[i+1];var cc:Vector3=vertices[i+2]
		var face:Vector3=-(b-a).cross(cc-a).normalized()
		for k in range(3):
			var point:Vector3=vertices[i+k]
			var normal:Vector3=smooth_normals.get(point,face) if i<face_vertices else face
			if normal.dot(face)<.10:normal=face
			st.set_normal(normal);st.set_uv(uv[i+k]);st.add_vertex(point)
	st.generate_tangents();st.index()
	var blade:=part(r,st.commit(),"HeadDishedBlade",c)
	blade.set_meta("shading_profile","continuous_dish_normals_with_separate_edge")
	var socket_span:=minf(.14,h*.25)
	if construction=="formed_metal":AX.collar(r,c,AX.design(c),"RolledSocket","head",h-socket_span*.5,socket_span,.0035)
	else:solid_retention(r,c,h,d,"RolledSocket")
	if optional(c,"footrest",true):
		for sign_v in [-1.0,1.0]:
			var shoulder_rings:Array=[];var shoulder_centers:Array=[];var thickness:float=.003 if construction=="formed_metal" else .009
			for j in range(13):
				var x:float=width*lerpf(.15,.45,float(j)/12);var u:float=x/(width*.5)
				var z:float=dish*(pow(u,2.5)-1)*sin(.30)+d*.62*exp(-pow(u*5,2))
				shoulder_rings.append(Vector3(x,thickness,.014 if construction=="formed_metal" else .020));shoulder_centers.append(z+.010)
			var shoulder_mesh:=G.loft(shoulder_rings,12,0,0,0,4);var sa:=shoulder_mesh.surface_get_arrays(0);var sv:PackedVector3Array=sa[Mesh.ARRAY_VERTEX]
			for j in sv.size():
				var at:float=clampf((sv[j].y/width-.15)/.30*12,0,12);var k:=mini(int(at),11);sv[j].z+=lerpf(shoulder_centers[k],shoulder_centers[k+1],at-k)
			sa[Mesh.ARRAY_VERTEX]=sv;var altered:=ArrayMesh.new();altered.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,sa);var surface:=SurfaceTool.new();surface.create_from(altered,0);surface.generate_normals();surface.generate_tangents()
			var shoulder:=part(r,surface.commit(),"HeadTurnedShoulder"+str(sign_v),c,material_key(c,"footrest"));shoulder.rotation.z=-sign_v*PI*.5;shoulder.position.y=h-.017
			shoulder.set_meta("construction","turned_conforming_shoulder")
	if optional(c,"reinforced_edge",false):
		var lip:Array=[]
		for i in range(cols+1):lip.append(grids[1][rows-1][i])
		part(r,G.tube(lip,.0012,8),"ReinforcedCuttingLip",c,material_key(c,"reinforced_edge"))
	box(r,"SocketRivet",Vector3(d*1.12,.008,.008),Vector3(0,h-.045,d*.47),c,"head")
static func hoe(r:Node3D,c:Dictionary,h:float,d:float,s:float)->void:
	var construction:=head_construction(c);r.set_meta("head_construction",construction)
	if construction=="formed_metal":AX.collar(r,c,AX.design(c),"EyeSocket","head",h-.035,.07,.0035)
	else:solid_retention(r,c,h,d,"EyeSocket")
	var neck:Array=[]
	for i in range(13):
		var t:=float(i)/12;neck.append(Vector3(0,h+.055*sin(t*PI*.5),.10*(1-cos(t*PI*.5))))
	part(r,G.tube(neck,maxf(.012,d*.36) if construction=="formed_metal" else maxf(.020,d*.62),16),"ForgedNeck",c,"head" if construction=="formed_metal" else "handle")
	var width:=p(c,"blade_width",.22);var shoulder:float=.35+.08*float(AX.design(c).poll);var shape:=PackedVector2Array([Vector2(-width*shoulder,-s*.35),Vector2(width*shoulder,-s*.35),Vector2(width*.50,s*.28),Vector2(width*.45,s*.35),Vector2(-width*.45,s*.35),Vector2(-width*.50,s*.28)])
	var blade:=part(r,G.profile(shape,.004 if construction=="formed_metal" else .024 if construction=="ground_solid" else .017,.0008 if construction=="formed_metal" else .003),"HeadHoeBlade",c);blade.rotation.x=PI*.46;blade.position=Vector3(0,h+.055+.35*s*cos(PI*.46),.10+.35*s*sin(PI*.46))
	box(r,"SocketRivet",Vector3(d*1.12,.008,.008),Vector3(0,h-.04,d*.47),c,"head")
static func sickle(r:Node3D,c:Dictionary,h:float,d:float,s:float)->void:
	# Open asymmetric grass hook: continuous forged heel, broad working belly,
	# and a returning point. Not a constant-radius ornamental crescent.
	var pts:=PackedVector2Array();var spine:Array=[];var normals:Array=[];var count:=40
	var design:=AX.design(c);var depth:=minf(p(c,"hook_depth",.032),s*.20)
	var a:=Vector2(0,h+.006);var b:=a+Vector2(s*.12,s*(.70+.05*float(design.belly)));var cc:=a+Vector2(s*(1.20+.08*float(design.poll)),s*.86);var e:=a+Vector2(s*(1.02+.035*float(utility_style(c))),-s*.24)
	for i in range(count+1):
		var t:=float(i)/count;var q:=1-t
		spine.append(a*q*q*q+b*3*q*q*t+cc*3*q*t*t+e*t*t*t)
		var tangent:Vector2=(b-a)*3*q*q+(cc-b)*6*q*t+(e-cc)*3*t*t
		normals.append(Vector2(-tangent.y,tangent.x).normalized())
	for i in range(count+1):
		var t:=float(i)/count;var width:float=maxf(.0008,(.010+depth*.75*sin(t*PI))*pow(1-t,.6))
		pts.append(spine[i]+normals[i]*width*.5)
	for i in range(count,-1,-1):
		var t:=float(i)/count;var width:float=maxf(.0008,(.010+depth*.75*sin(t*PI))*pow(1-t,.6))
		pts.append(spine[i]-normals[i]*width*.5)
	part(r,G.profile(pts,.0035,.00045),"HeadCrescentBlade",c)
	part(r,G.profile(PackedVector2Array([Vector2(-d*.20,h-.025),Vector2(-.005,h+.012),Vector2(.005,h+.012),Vector2(d*.20,h-.025)]),.004,.0005),"BladeTang",c)
	AX.collar(r,c,AX.design(c),"Ferrule","head",h-.018,.036,.0018)
static func scythe(r:Node3D,c:Dictionary,h:float,d:float,s:float)->void:
	var pts:=PackedVector2Array();var spine:Array=[]
	for i in range(33):
		var t:=float(i)/32;var y:=h+.025-s*(.12+.025*float(utility_style(c)))*sin(t*PI)+s*.30*t*t;var width:=s*.25*pow(1-t,.65)+.0015
		pts.append(Vector2(p(c,"blade_reach",.81)*t,y+width*.5))
		if i<30:spine.append(Vector3(p(c,"blade_reach",.81)*t,y+width*.46,0))
	for i in range(32,-1,-1):
		var t:=float(i)/32;var y:=h+.025-s*(.12+.025*float(utility_style(c)))*sin(t*PI)+s*.30*t*t;var width:=s*.25*pow(1-t,.65)+.0015
		pts.append(Vector2(p(c,"blade_reach",.81)*t,y-width*.5))
	part(r,G.profile(pts,.004,.0014),"HeadScytheBlade",c)
	part(r,G.tube(spine,.0026,8),"HeadRolledSpine",c)
	part(r,G.pipe([Vector3(0,h-.09,0),Vector3(0,h+.04,0)],d*.64,.005,20),"BladeSocket",c,"head")
	for t in [.38,.69]:
		var x:float=AX.shaft(AX.design(c),t).x
		part(r,G.tube([Vector3(x,h*t,0),Vector3(x-.08,h*t+.015,.025),Vector3(x-.12,h*t+.04,.04)],d*.38,16),"HandleSideGrip"+str(t),c,"handle")
static func saw(r:Node3D,c:Dictionary)->void:
	var l:=p(c,"length",.40);var w:=p(c,"width",.1);var th:=p(c,"thickness",.003);var bend:=p(c,"curvature",0)
	var taper:float=.16+.06*float(utility_style(c))+.025*float(AX.design(c).poll)
	var pts:=PackedVector2Array([Vector2(-w*.47,.105),Vector2(-w*.27,.105+l),Vector2(w*taper+bend,.105+l)])
	var teeth:=clampi(int(l*p(c,"tooth_density",110)),12,72)
	for i in range(teeth*2+1):
		var t:=float(i)/(teeth*2);pts.append(Vector2(lerpf(w*taper,w*.50,t)+bend*(1-t)*(1-t)+(0.0025 if i%2 else 0),.105+l*(1-t)))
	part(r,G.profile(pts,th,minf(th*.25,.0008)),"HeadSawBlade",c)
	var handle:Array=[]
	for i in range(41):
		var a:=TAU*float(i)/40;handle.append(Vector3(-w*.36+cos(a)*.045,.067+sin(a)*.067,0))
	var metal:bool=AX.is_metal(str(c.materials.get("handle","hardwood")))
	part(r,G.pipe(handle,.009,.002,16) if metal else G.tube(handle,.013,16),"HandleClosedGrip",c,"handle")
	var cheek_shape:=PackedVector2Array([Vector2(-w*.1-.040,.063),Vector2(-w*.1-.028,.145),Vector2(-w*.1-.012,.160),Vector2(-w*.1+.025,.149),Vector2(-w*.1+.025,.069),Vector2(-w*.1+.005,.052)])
	part(r,G.profile(cheek_shape,.009 if metal else .026,.0015),"HandleBladeCheek",c,"handle")
	for y in [.085,.135]:
		var rivet:=part(r,G.loft([Vector3(-.006 if metal else -.016,.006,.006),Vector3(.006 if metal else .016,.006,.006)],16),"ConnectionRivet"+str(y),c,"head");rivet.rotation.x=PI/2;rivet.position=Vector3(-w*.1,y,0)
static func chisel(r:Node3D,c:Dictionary)->void:
	var l:=p(c,"length",.18);var w:=p(c,"blade_width",p(c,"width",.03));var th:=p(c,"thickness",.005);var bend:=p(c,"curvature",0)
	var hc:=handle_config(c,"chisel");AX.build_handle(r,hc,AX.design(hc));r.get_node("Handle").name="HandleTurnedGrip"
	part(r,G.pipe([Vector3(0,.108,0),Vector3(0,.145,0)],.018,.003,20),"Ferrule",c,"head")
	var shoulder:float=.155+.035*(float(AX.design(c).belly)-.82)/.40
	var mesh:=G.profile(PackedVector2Array([Vector2(-w*.30,.120),Vector2(-w*.5,shoulder),Vector2(-w*.5+bend,.135+l),Vector2(w*.5+bend,.135+l),Vector2(w*.5,shoulder),Vector2(w*.30,.120)]),th,minf(.001,th*.2))
	# Wedge grind is an actual tapered terminal region, not a painted stripe.
	var st:=SurfaceTool.new();st.create_from(mesh,0);var arr:=mesh.surface_get_arrays(0);var vv:PackedVector3Array=arr[Mesh.ARRAY_VERTEX]
	for i in range(vv.size()):
		var t:=clampf((vv[i].y-(.135+l-.018))/.018,0,1);vv[i].z*=1-t*.94
	arr[Mesh.ARRAY_VERTEX]=vv;var altered:=ArrayMesh.new();altered.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arr)
	st=SurfaceTool.new();st.create_from(altered,0);st.generate_normals();st.generate_tangents();part(r,st.commit(),"HeadBeveledBlade",c)
