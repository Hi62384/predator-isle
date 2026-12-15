extends RefCounted
## Material-specific visual construction. Every fitting samples the same surfaces as its host.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const METAL=["steel","iron","bronze","aluminum","stainless_steel"]
const FIBER=["woven_rope","plant_fiber"]
const LEATHER=["leather","hide"]
const STONE=["stone","flint","chert","obsidian","granite","basalt"]
static func is_metal(id:String)->bool:return M.material_family(id)=="metals"
static func is_stone(id:String)->bool:return M.material_family(id)=="stone"
static func is_fiber(id:String)->bool:return M.material_family(id)=="cordage"
static func is_leather(id:String)->bool:return M.canonical_id(id) in ["leather","rawhide"]
static func is_wood(id:String)->bool:return M.material_family(id)=="wood_plants" and M.canonical_id(id)!="bamboo"
static func design(cfg:Dictionary)->Dictionary:
	var quality:float=clampf(float(cfg.get("quality",.8)),0,1)
	var chosen_seed:int=731 if quality>=1.0 else int(cfg.get("seed",731))
	var rng:=RandomNumberGenerator.new();rng.seed=chosen_seed+17319
	var p:Dictionary=cfg.get("parameters",{})
	var result:Dictionary={"profile_id":str(cfg.get("profile_id","")),"optional_components":cfg.get("optional_components",{}),"head_height":float(p.get("head_height",0)),"head_thickness":float(p.get("head_thickness",0)),"wedge_shape":float(p.get("wedge_shape",.5)),"rear_head":str(p.get("rear_head","poll")),"utility_profile":str(cfg.get("utility_profile","")),"straight":str(cfg.get("blueprint_id","")) in ["mining_hammer","hammer_weapon","chisel"],"length":float(p.get("length",.72)),"radius":float(p.get("thickness",.031))*.5,"size":float(p.get("head_size",.22)),"curve":float(p.get("curvature",.025)),"style":posmod(chosen_seed*11+chosen_seed/7,7),"belly":rng.randf_range(.82,1.22),"poll":rng.randf_range(.82,1.18),"swell":rng.randf_range(.72,1.32),"waist":rng.randf_range(.25,.48),"neck":rng.randf_range(.80,1.25),"drift":rng.randf_range(-.018,.018),"node_phase":rng.randf_range(.10,.22),"nodes":rng.randi_range(3,5),"seed":chosen_seed,"quality":quality,"condition":float(cfg.get("condition",.92)),"handle":str(cfg.materials.get("handle","hardwood")),"beard_depth":float(p.get("beard_depth",1.0)),"edge_sweep":float(p.get("edge_sweep",1.0)),"poll_length":float(p.get("poll_length",1.0)),"head":str(cfg.materials.get("head","steel")),"fittings":str(cfg.materials.get("fittings","woven_rope"))}
	# Broad low-quality variation converges continuously on the chosen design.
	var strength:float=clampf((1.0-quality)*3.0,0,1)
	var canonical:=RandomNumberGenerator.new();canonical.seed=731+17319
	var defaults:Dictionary={"belly":canonical.randf_range(.82,1.22),"poll":canonical.randf_range(.82,1.18),"swell":canonical.randf_range(.72,1.32),"waist":canonical.randf_range(.25,.48),"neck":canonical.randf_range(.80,1.25),"drift":canonical.randf_range(-.018,.018),"node_phase":canonical.randf_range(.10,.22),"nodes":canonical.randi_range(3,5)}
	for key in defaults:
		result[key]=lerpf(float(defaults[key]),float(result[key]),strength)
	result.nodes=roundi(result.nodes)
	result.style=roundi(lerpf(float(posmod(731*11+731/7,7)),float(result.style),strength))
	return result
static func shaft(d:Dictionary,t:float)->Vector4:
	# x-centre, y, x-radius, z-radius. Head/neck always shares this exact surface.
	t=clampf(t,0,1)
	if d.has("blade_grip_samples"):
		var samples:Array=d.blade_grip_samples
		for i in range(samples.size()-1):
			var a:Vector4=samples[i];var b:Vector4=samples[i+1]
			if t<=b.y:
				var u:float=smoothstep(a.y,b.y,t)
				return Vector4(lerpf(a.x,b.x,u),d.length*t,lerpf(a.z,b.z,u),lerpf(a.w,b.w,u))
		var last:Vector4=samples[-1]
		return Vector4(last.x,d.length*t,last.z,last.w)
	var material:String=d.handle;var r:float=d.radius;var l:float=d.length
	var cx:float=(d.curve+d.drift)*sin(t*PI)*t-.012*sin(t*TAU)*(1-t)
	var swell:float=.94+.35*d.swell*exp(-pow((t-.045)*17,2))+.16*d.neck*exp(-pow((t-.91)*9,2))-.14*exp(-pow((t-d.waist)*6,2))
	var oval:float=.78
	if material=="stick":
		# Naturally asymmetric branch, including a taper and local knot swells.
		var phase:float=float(d.style)*.82
		cx=d.curve*sin(t*PI)*t+sin(t*PI)*(d.radius*.42*sin(t*TAU*1.5+phase)+d.drift*.75)
		swell=1.12-.30*t+.10*sin(t*TAU*2.0+phase)*sin(t*PI)+.17*exp(-pow((t-.33)*19,2))+.08*exp(-pow((t-.71)*16,2))
		oval=.81+.08*sin(t*TAU+phase)
	elif material=="bamboo":
		cx=(d.curve+d.drift*.35)*sin(t*PI)*t;swell=1.06-.13*t;oval=.94
		for i in range(d.nodes):
			var nt:float=d.node_phase+float(i)*.78/d.nodes
			swell+=.12*exp(-pow((t-nt)*l/maxf(.003,r*.17),2))
	elif is_metal(material):
		cx=d.curve*sin(t*PI)*t;swell=.96-.06*t+.14*exp(-pow((t-.07)*12,2))+.07*exp(-pow((t-.92)*9,2));oval=.88
	elif M.material_family(material)=="manufactured_solids":
		cx=d.curve*sin(t*PI)*t;swell=.90+.24*d.swell*exp(-pow((t-.075)*13,2))-.08*exp(-pow((t-.30)*8,2))+.12*exp(-pow((t-.93)*10,2));oval=.77
		if t<.28:swell+=.025*pow(maxf(0,sin(t*PI*36)),2)
	elif M.canonical_id(material) in ["bone","antler"]:
		cx=(d.curve+d.drift)*sin(t*PI)*t;swell=.76+.55*exp(-pow(t*9,2))+.25*exp(-pow((t-.95)*10,2));oval=.72+.10*sin(t*PI)
	elif material=="horn":
		cx=d.curve*sin(t*PI)*t+d.drift*sin(t*PI);swell=1.27-.40*t+.10*sin(t*PI);oval=.82
	match (str(d.get("utility_profile","")) if is_wood(material) and material!="stick" else ""):
		"long_round":
			cx=d.curve*.18*sin(t*PI);swell=1.04-.10*t+.05*exp(-pow((t-.04)*18,2));oval=.97
		"pick_oval":
			cx=d.curve*.22*sin(t*PI)*t;swell=.98+.16*exp(-pow((t-.05)*16,2))+.12*exp(-pow((t-.94)*12,2));oval=.87
		"sickle_short":
			cx=0;swell=.91+.20*sin(t*PI)-.06*t;oval=.94
	# Low workmanship affects a coherent shaft profile, never independent random vertices.
	cx+=(1.0-d.quality)*r*(.35 if is_wood(material) else .08)*sin(t*PI*3.0)*(1-t)
	swell*=1.0-(1.0-d.condition)*.045*exp(-pow((t-.12)*8,2))
	if bool(d.get("short_grip",false)):cx*=clampf(l/.72,.12,.3)
	if bool(d.get("straight",false)) and material!="stick":cx=0
	return Vector4(cx,l*t,r*swell,r*swell*oval)
static func part(root:Node3D,cfg:Dictionary,mesh:Mesh,label:String,key:String,volume:float=0)->MeshInstance3D:
	var mid:String=cfg.materials.get(key,"steel")
	var n:=G.mesh_node(root,mesh,label,M.make(mid,float(cfg.get("condition",1)),int(cfg.get("seed",0)),float(cfg.get("quality",1))),mid,volume)
	if mesh.has_meta("uv_units"):n.set_meta("uv_units",mesh.get_meta("uv_units"))
	if mesh.has_meta("uv_mapping"):n.set_meta("uv_mapping",mesh.get_meta("uv_mapping"))
	return n
static func tri(v:Array,u:Array,a:Vector3,b:Vector3,c:Vector3,outward:Vector3,ua:Vector2,ub:Vector2,uc:Vector2)->void:
	# Godot front faces use clockwise vertex order; geometric cross is INWARD.
	if (b-a).cross(c-a).dot(outward)>0:G._tri(v,u,a,c,b,ua,uc,ub)
	else:G._tri(v,u,a,b,c,ua,ub,uc)
static func quad(v:Array,u:Array,a:Vector3,b:Vector3,c:Vector3,d:Vector3,outward:Vector3,uv0:Vector2=Vector2.ZERO,uv1:Vector2=Vector2.RIGHT,uv2:Vector2=Vector2.ONE,uv3:Vector2=Vector2.DOWN)->void:
	tri(v,u,a,b,c,outward,uv0,uv1,uv2);tri(v,u,a,c,d,outward,uv0,uv2,uv3)
static func build(root:Node3D,cfg:Dictionary)->void:
	var d:=design(cfg);root.set_meta("construction_family",{"handle":d.handle,"head":"knapped" if is_stone(d.head) else "forged","fittings":d.fittings,"seed_style":d.style})
	build_handle(root,cfg,d)
	var hd:=head_design(d)
	build_head(root,cfg,d,hd)
	build_fittings(root,cfg,d,hd)
	if bool(cfg.get("optional_components",{}).get("reinforcement",false)):
		var rc:=cfg.duplicate(true);rc.materials.fittings=str(cfg.materials.get("reinforcement","steel"))
		var rd:=d.duplicate(true);rd.fittings=rc.materials.fittings
		if is_fiber(rd.fittings):neck_rope(root,rc,rd,hd.cy-hd.height*1.2-.04,.065,"ReinforcementBinding")
		else:collar(root,rc,rd,"ReinforcementSleeve","fittings",hd.cy-hd.height*1.2-.04,.065,.0025)
	if bool(cfg.get("optional_components",{}).get("grip_wrap",false)):grip_wrap(root,cfg)
	root.set_meta("head_art_family",head_art_family(d.head))
	root.set_meta("shape_profile",str(cfg.get("profile_id","legacy_seeded")))
	root.set_meta("axe_design",d)
static func build_handle(root:Node3D,cfg:Dictionary,d:Dictionary)->void:
	var detail:int=int(cfg.get("lod",1));var rows:int=[28,40,52][clampi(detail,0,2)];var sides:int=[12,20,24][clampi(detail,0,2)];var rings:Array=[];var centers:Array=[];var samples:Array=[]
	for j in range(rows+1):samples.append(float(j)/rows)
	if d.handle=="stick":
		for center:float in [.46,.64]:
			var span:float=clampf(float(d.radius)/float(d.length),.012,.06)
			for j in range(-4,5):samples.append(clampf(center+j*span*.45,0,1))
		samples.sort()
		var unique:Array=[]
		for t:float in samples:
			if unique.is_empty() or absf(t-float(unique[-1]))>.00001:unique.append(t)
		samples=unique;rows=samples.size()-1
	if d.handle=="bamboo":
		for i in range(d.nodes):
			var nt:float=d.node_phase+float(i)*.78/d.nodes
			for offset in [-3,-2,-1,0,1,2,3]:samples.append(clampf(nt+offset*maxf(.003,d.radius*.17)/d.length,0,1))
		samples.sort()
		var unique:Array=[]
		for t:float in samples:
			if unique.is_empty() or absf(t-float(unique[-1]))>.00001:unique.append(t)
		samples=unique;rows=samples.size()-1
	for j in range(rows+1):
		var s:=shaft(d,float(samples[j]));var ring:Array=[];centers.append(Vector3(s.x,s.y,0))
		for i in range(sides):
			var a:=TAU*i/sides
			ring.append(shaft_point(d,float(samples[j]),a))
		rings.append(ring)
	var v:Array=[];var uv:Array=[]
	for j in range(rows):
		for i in range(sides):
			var k:=(i+1)%sides;var outward:Vector3=(rings[j][i]+rings[j][k])*.5-centers[j]
			quad(v,uv,rings[j][i],rings[j+1][i],rings[j+1][k],rings[j][k],outward,Vector2(float(i)/sides,float(samples[j])),Vector2(float(i)/sides,float(samples[j+1])),Vector2(float(i+1)/sides,float(samples[j+1])),Vector2(float(i+1)/sides,float(samples[j])))
	var cap_vertices:Array=[];var cap_uv:Array=[]
	for end in [0,rows]:
		if end==0 and d.handle=="bamboo":continue
		for i in range(sides):
			if d.handle=="stick":
				var a:Vector3=rings[end][i]-centers[end];var b:Vector3=rings[end][(i+1)%sides]-centers[end]
				var scale:float=maxf(float(d.radius)*2.8,.0001)
				tri(cap_vertices,cap_uv,centers[end],rings[end][i],rings[end][(i+1)%sides],Vector3.DOWN if end==0 else Vector3.UP,Vector2(.5,.5),Vector2(.5,.5)+Vector2(a.x,a.z)/scale,Vector2(.5,.5)+Vector2(b.x,b.z)/scale)
			else:tri(v,uv,centers[end],rings[end][i],rings[end][(i+1)%sides],Vector3.DOWN if end==0 else Vector3.UP,Vector2(.5,.5),Vector2.ZERO,Vector2.ONE)
	if d.handle=="bamboo":
		var center:Vector3=centers[0];var inner:Array=[];var floor_ring:Array=[]
		for i in range(sides):
			inner.append(center+(rings[0][i]-center)*.76);floor_ring.append(inner[-1]+Vector3.UP*minf(.022,d.radius*1.2))
		for i in range(sides):
			var k:=(i+1)%sides
			quad(v,uv,rings[0][i],rings[0][k],inner[k],inner[i],Vector3.DOWN)
			quad(v,uv,inner[i],inner[k],floor_ring[k],floor_ring[i],center-inner[i])
			tri(v,uv,center+Vector3.UP*minf(.022,d.radius*1.2),floor_ring[i],floor_ring[k],Vector3.DOWN,Vector2(.5,.5),Vector2.ZERO,Vector2.ONE)
	var shaft_mesh:=metric_shaft(G._mesh(v,uv,true),d)
	if not cap_vertices.is_empty():
		var caps:=G._mesh(cap_vertices,cap_uv,false)
		shaft_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,caps.surface_get_arrays(0))
	var handle:=part(root,cfg,shaft_mesh,"Handle","handle",PI*d.radius*d.radius*d.length*.8*(.30 if d.handle=="bamboo" else .24 if is_metal(d.handle) else 1.0))
	if d.handle=="stick" and shaft_mesh.get_surface_count()>1:
		var bark:Material=handle.material_override;handle.material_override=null
		handle.set_surface_override_material(0,bark)
		handle.set_surface_override_material(1,M.branch_end(float(cfg.get("condition",1)),int(cfg.get("seed",731)),float(cfg.get("quality",1))))
		root.set_meta("handle_construction","Raw tapered branch with integrated knots, branch scars and separate exposed end grain")
	handle.set_meta("shaft_profile",d)
	if d.handle=="bamboo":
		for i in range(d.nodes):
			var t:float=d.node_phase+float(i)*.78/d.nodes
			collar(root,cfg,d,"BambooNode%d"%i,"handle",d.length*t,maxf(.003,d.radius*.20),.0012)
		root.set_meta("handle_construction","Nodal culm with genuinely recessed cut-end pith cavity")

static func head_art_family(material_id:String)->String:
	if is_stone(material_id):return "natural_stone"
	if M.canonical_id(material_id) in ["copper","bronze","brass"]:return "cast_metal"
	if is_metal(material_id):return "formed_metal"
	if is_wood(material_id) or material_id=="bamboo":return "carved_wood"
	if M.material_family(material_id)=="biological_solids":return "organic_solid"
	return "molded_solid"

static func head_design(d:Dictionary)->Dictionary:
	var s:float=d.size;var r:float=d.radius
	var halfheight:float=maxf(float(d.get("head_height",0))*.5,r*1.35) if float(d.get("head_height",0))>0 else maxf(s*.22,r*1.35)
	var thickness:float=maxf(float(d.get("head_thickness",0))*.5,r*1.20) if float(d.get("head_thickness",0))>0 else maxf(s*.10,r*1.20)
	var named:String=str(d.get("profile_id",""));var variation:float=lerpf(.96,1.04,(float(d.belly)-.82)/.40)
	var toe:float=.93;var heel:float=-1.04;var throat:float=-.52;var poll_ratio:float=.26
	match named:
		"hatchet":toe=.88;heel=-1.02;throat=-.48;poll_ratio=.25
		"felling":toe=.92;heel=-1.08;throat=-.58;poll_ratio=.28
		"splitting":toe=.81;heel=-.87;throat=-.65;poll_ratio=.32;thickness=maxf(thickness,s*.17)
		"broad":toe=.98;heel=-1.04;throat=-.53;poll_ratio=.22
		"bearded":toe=.72;heel=-1.28;throat=-.28;poll_ratio=.24
		"battle":toe=.95;heel=-1.05;throat=-.28;poll_ratio=.18
		"double_bit":toe=.90;heel=-.93;throat=-.62;poll_ratio=.25
		_:heel*=lerpf(.92,1.10,float(d.style)/6.0);toe*=variation
	# The selected height bounds the head; beard controls shift the heel modestly,
	# rather than multiplying into a huge triangular fan.
	heel*=clampf(float(d.beard_depth),.65,1.5)*.25+.75
	var cy:float=d.length-halfheight*(.97 if is_stone(d.head) else .69)+.001
	var poll:float=maxf(s*poll_ratio*lerpf(.94,1.06,(float(d.poll)-.82)/.36)*d.poll_length,r*1.45)
	if str(d.get("rear_head","poll"))=="rounded":poll*=.78
	var reach:float=s-poll
	# Thick eye/poll, tapered planar cheek and a deliberately separate edge grind.
	var shoulder:float=lerpf(.25,.48,clampf(float(d.get("wedge_shape",.5)),0,1))
	var sections:Array=[Vector4(-poll,.63,-.58,.80),Vector4(-poll*.88,.66,-.60,.87),Vector4(-r*.72,.69,-.64,1.0),Vector4(r*.72,.72,throat,1.0),Vector4(maxf(r*.88,reach*.31),lerpf(.72,toe,.28),throat-.05,.77),Vector4(maxf(r*1.28,reach*.57),lerpf(.72,toe,.72),lerpf(throat,heel,.75),.53),Vector4(maxf(r*1.58,reach*.82),toe*.995,heel*.98,shoulder),Vector4(maxf(r*1.8,reach*.94),toe,heel,.12),Vector4(maxf(r*1.96,reach),toe*.985,heel*.985,.025)]
	if named=="bearded" or named=="battle":
		sections[4].z=throat-.10;sections[5].z=heel*.82;sections[6].z=heel
	if named=="broad":
		sections[4].z=-.78;sections[5].z=heel*.97
	if is_stone(d.head):
		sections=[Vector4(-poll*.67,.52,-.49,.38),Vector4(-r*.80,.86,-.80,.82),Vector4(0,1.0,-.94,1.04),Vector4(maxf(r*.85,s*.17),1.12*variation,-1.08*variation,.90),Vector4(maxf(r*1.5,s*.34),1.25*variation,-1.24*variation,.52),Vector4(maxf(r*1.9,s*.50),1.13*variation,-1.16*variation,.04)]
	# Material-aware exterior silhouettes: outer contours vary by the visual
	# construction family while the shared central attachment envelope stays intact.
	var art:String=head_art_family(d.head)
	if art!="natural_stone" and art!="formed_metal":
		for j in range(sections.size()):
			var section:Vector4=sections[j]
			var u:float=smoothstep(r*.78,maxf(r*1.5,s*.62),absf(section.x))
			if art=="carved_wood":
				section.y*=1.0-.16*u;section.z*=1.0+.09*u;section.w*=1.0+.22*u
			elif art=="organic_solid":
				section.y*=1.0+.14*u*sin(float(j)*.76);section.z*=1.0-.15*u;section.w*=1.0+.24*u
			elif art=="cast_metal":
				section.y*=1.0+.08*u;section.z*=1.0-.08*u;section.w*=1.0+.12*u
			else:
				section.y*=1.0-.12*u;section.z*=1.0-.12*u;section.w*=1.0+.20*u
			sections[j]=section
	var double_bit:bool=bool(d.get("optional_components",{}).get("second_blade",named=="double_bit"))
	if not named.is_empty() and not double_bit and not bool(d.get("optional_components",{}).get("blunt_rear_face",true)):
		var rear:Vector4=sections[0];sections[0]=Vector4(rear.x,rear.y*.9,rear.z*.9,rear.w*.8)
	if double_bit:
		var right:Array=[]
		for sec:Vector4 in sections:
			if sec.x>r*.5:right.append(sec)
		var mirrored:Array=[]
		for j in range(right.size()-1,-1,-1):
			var sec:Vector4=right[j];mirrored.append(Vector4(-sec.x,sec.y,sec.z,sec.w))
		mirrored.append(Vector4(0,.72,-.62,1.0));mirrored.append_array(right);sections=mirrored
	return {"cy":cy,"height":halfheight,"thickness":thickness,"sections":sections,"double_bit":double_bit}
static func head_point(h:Dictionary,j:int,a:float,d:Dictionary)->Vector3:
	var s:Vector4=h.sections[j]
	var zshape:float=sin(a);var yshape:float=cos(a)
	if not is_stone(d.head):
		# Related materials share a cross-section family, rather than recolouring a single form.
		var power:float=5.0 if is_metal(d.head) else 2.4
		if M.canonical_id(d.head) in ["copper","bronze","brass"]:power=3.5
		if is_wood(d.head):power=3.0
		var scale:float=pow(pow(absf(yshape),power)+pow(absf(zshape),power),-1.0/power)
		zshape*=scale;yshape*=scale
	var y:float=lerpf(s.z,s.y,(yshape+1)*.5)*h.height+h.cy
	var x:float=s.x
	if j>=h.sections.size()-2 or (bool(h.get("double_bit",false)) and j<2):
		x+=(-1.0 if bool(h.get("double_bit",false)) and j<2 else 1.0)*d.size*.035*d.edge_sweep*sin(a)*sin(a)
		# Localized edge abrasion/chips: affects only the cutting margin, preserving cheek/eye.
		var wear:float=1.0-d.condition
		x-=wear*d.size*.018*pow(maxf(0.0,sin(a*7.0+d.seed*.31)),4.0)*(1.0 if j==h.sections.size()-1 else .22)
	var edge_fraction:float=maxf(s.w,.12) if not is_metal(d.head) and not is_stone(d.head) else s.w
	var z:float=zshape*edge_fraction*h.thickness
	if is_stone(d.head):
		var cut:float=1.0+.075*sin(j*2.13+a*3.0+d.seed*.17)
		z*=cut
		y=h.cy+(y-h.cy)*(1.0+.035*sin(a*5+j*1.7+d.seed*.11))
	else:
		# Workmanship is a coherent faint taper asymmetry, never a melted face wave.
		z*=1.0+(1.0-d.quality)*.012*float(j)/maxf(1,h.sections.size()-1)
		y+=(1.0-d.quality)*h.height*.006*sin(a)*float(j)/maxf(1,h.sections.size()-1)
	return Vector3(x,y,z)
static func build_head(root:Node3D,cfg:Dictionary,d:Dictionary,h:Dictionary)->void:
	var v:Array=[];var uv:Array=[];var rings:Array=[];var centers:Array=[];var sides:int=[28,40,56][clampi(int(cfg.get("lod",1)),0,2)] if is_stone(d.head) else [24,32,40][clampi(int(cfg.get("lod",1)),0,2)]
	for j in range(h.sections.size()):
		var ring:Array=[];var sec:Vector4=h.sections[j];centers.append(Vector3(sec.x,h.cy+(sec.y+sec.z)*h.height*.5,0))
		for i in range(sides):ring.append(head_point(h,j,TAU*i/sides,d))
		rings.append(ring)
	if is_stone(d.head):
		# Extra longitudinal shading stations follow the existing exterior.
		# Keep the original silhouette and attachment envelope unchanged.
		var refined:Array=[]
		for j in range(rings.size()-1):
			refined.append(rings[j])
			var intermediate:Array=[]
			for i in range(sides):intermediate.append(rings[j][i].lerp(rings[j+1][i],.5))
			refined.append(intermediate)
		refined.append(rings[-1]);rings=refined
	for j in range(rings.size()-1):
		for i in range(sides):
			var k:=(i+1)%sides
			# Ring ordering already establishes CW outward topology. A local radial
			# dot heuristic can flip a worn steep grind triangle independently.
			var uv0:=Vector2(float(j)/(rings.size()-1),float(i)/sides);var uv1:=Vector2(float(j+1)/(rings.size()-1),float(i)/sides);var uv2:=Vector2(float(j+1)/(rings.size()-1),float(i+1)/sides);var uv3:=Vector2(float(j)/(rings.size()-1),float(i+1)/sides)
			G._tri(v,uv,rings[j][i],rings[j+1][i],rings[j+1][k],uv0,uv1,uv2)
			G._tri(v,uv,rings[j][i],rings[j+1][k],rings[j][k],uv0,uv2,uv3)
	var side_vertices:int=v.size()
	for end in [0,rings.size()-1]:
		# Fan centre is coplanar only at poll; curved bit uses its exact mean and shared boundary.
		var center:=Vector3.ZERO
		for q:Vector3 in rings[end]:center+=q
		center/=sides
		for i in range(sides):tri(v,uv,center,rings[end][i],rings[end][(i+1)%sides],Vector3.LEFT if end==0 else Vector3.RIGHT,Vector2(.5,.5),Vector2.ZERO,Vector2.ONE)
	var mesh:=head_metric(head_mesh(v,uv,sides,side_vertices,is_stone(d.head),bool(h.get("double_bit",false)),M.canonical_id(d.head)=="obsidian"))
	var node:=part(root,cfg,mesh,"KnappedStoneHead" if is_stone(d.head) else "ForgedHead","head",d.size*h.height*h.thickness*.8)
	if is_metal(d.head) and mesh.get_surface_count()==2:
		var forged:StandardMaterial3D=node.material_override.duplicate(true)
		var ground:StandardMaterial3D=node.material_override.duplicate(true)
		forged.albedo_color*=Color(.96,.96,.96,1);forged.roughness=clampf(forged.roughness+.045,.28,.98)
		ground.roughness=clampf(ground.roughness*.87,.24,.94)
		node.material_override=null;node.set_surface_override_material(0,forged);node.set_surface_override_material(1,ground)
		node.set_meta("surface_finishes",["forged_cheek","ground_edge"])
		node.set_meta("surface_finish_settings",[{"zone":"forged_cheek","albedo_scale":.96,"roughness_offset":.045,"roughness_min":.28,"roughness_max":.98},{"zone":"ground_edge","roughness_scale":.87,"roughness_min":.24,"roughness_max":.94}])
static func collar(root:Node3D,cfg:Dictionary,d:Dictionary,label:String,key:String,y:float,height:float,thick:float)->void:
	var v:Array=[];var uv:Array=[];var sides:=24;var rows:int=maxi(2,ceili(height/.008))
	for row in range(rows):
		var y0:float=y-height*.5+height*row/rows;var y1:float=y-height*.5+height*(row+1)/rows
		for i in range(sides):
			var a:=TAU*i/sides;var b:=TAU*(i+1)/sides
			var s0:=shaft(d,y0/d.length);var s1:=shaft(d,y1/d.length)
			var rings:Array=[]
			for s:Vector4 in [s0,s1]:
				for extra in [0.00015,thick]:rings.append([shaft_point(d,s.y/d.length,a)+Vector3(cos(a),0,sin(a))*extra,shaft_point(d,s.y/d.length,b)+Vector3(cos(b),0,sin(b))*extra])
			var outward:=Vector3(cos((a+b)*.5),0,sin((a+b)*.5))
			quad(v,uv,rings[1][0],rings[3][0],rings[3][1],rings[1][1],outward)
			quad(v,uv,rings[0][0],rings[2][0],rings[2][1],rings[0][1],-outward)
			if row==0:quad(v,uv,rings[0][0],rings[1][0],rings[1][1],rings[0][1],Vector3.DOWN)
			if row==rows-1:quad(v,uv,rings[2][0],rings[3][0],rings[3][1],rings[2][1],Vector3.UP)
	part(root,cfg,metric_planar(G._mesh(v,uv,false)),label,key,TAU*d.radius*height*thick)
	if root.has_node("Handle"):
		for fraction in [.1,.5,.9]:
			var ss:=shaft(d,(y-height*.5+height*fraction)/d.length)
			contact(root,label+str(fraction),shaft_point(d,ss.y/d.length,PI*.5)+Vector3(0,0,.00015),"Handle",.002)
static func neck_rope(root:Node3D,cfg:Dictionary,d:Dictionary,y:float,span:float,label:String)->void:
	var detail:int=clampi(int(cfg.get("lod",1)),0,2)
	var samples:int=[10,12,16][detail];var sides:int=[5,6,8][detail]
	var rr:float=clampf(d.radius*(.17 if span>.08 else .11),.0022 if span>.08 else .0012,.0033 if span>.08 else .0025)
	var turns:int=maxi(3,int(span/(rr*2.1)));var path:Array=[]
	for i in range(turns*samples+1):
		var t:=float(i)/(turns*samples);var pitch_t:float=t+(1.0-d.quality)*.065*sin(t*TAU*3)*t*(1-t);var a:=t*TAU*turns
		path.append(shaft_point(d,(y-span*.5+pitch_t*span)/d.length,a)+Vector3(cos(a),0,sin(a))*rr*.85)
	part(root,cfg,metric_tube(G.tube(path,rr,sides),rr),label,"fittings",PI*rr*rr*TAU*d.radius*turns)
	if root.has_node("Handle"):
		for index in [int(path.size()*.15),int(path.size()*.5),int(path.size()*.85)]:contact(root,label+str(index),path[index],"Handle",rr+.0015)
static func build_fittings(root:Node3D,cfg:Dictionary,d:Dictionary,h:Dictionary)->void:
	var y:float=h.cy-h.height*1.12-.010
	var span:float=minf(d.length*.10,maxf(.020,d.radius*1.5))
	if is_fiber(d.fittings):neck_rope(root,cfg,d,y,span,"NeckBinding")
	else:collar(root,cfg,d,"SteelFerrule" if is_metal(d.fittings) else "LeatherNeckStrap","fittings",y,span,.0017 if is_metal(d.fittings) else .0025)
	if is_fiber(d.fittings):
		visual_lashing(root,cfg,d,h,y,span)
		return
	if is_stone(d.head):
		# Over-head retainers return around the outside of the actual shaft, not through it.
		for lane in range(3 if is_fiber(d.fittings) else 2):
			var x:float=(lane-(1.0 if is_fiber(d.fittings) else .5))*d.radius*.52
			var return_y:float=y+(lane-1)*.004
			var s:=shaft(d,return_y/d.length);var path:Array=[]
			var return_side:float=-1.0 if x>s.x else 1.0
			for k in range(25):
				var angle:float=lerpf(2.5,-2.5,float(k)/24)
				var surface:=head_at_x(h,x,angle,d)
				var radial:Vector3=Vector3(0,surface.y-h.cy,surface.z).normalized()
				path.append(surface+radial*.0018)
			var phase:float=0.0
			path.append(shaft_point(d,return_y/d.length,-PI*.5)+Vector3(0,0,-.002))
			for k in range(1,25):
				var a:float=phase+PI*k/24;var surface_angle:float=-PI*.5+return_side*a
				path.append(shaft_point(d,return_y/d.length,surface_angle)+Vector3(cos(surface_angle),0,sin(surface_angle))*.002)
			path.append(path[0])
			for index in [6,12,18]:contact(root,"HeadRetention%d_%d"%[lane,index],path[index],"KnappedStoneHead",.004)
			contact(root,"HeadRetentionShaft%d"%lane,path[37],"Handle",.0035)
			if is_fiber(d.fittings):
				var detail:int=clampi(int(cfg.get("lod",1)),0,2)
				part(root,cfg,metric_tube(G.tube(resample_path(path,[.004,.003,.002][detail]),minf(.0013,d.radius*.07),[5,6,8][detail]),minf(.0013,d.radius*.07)),"HeadLashing%d"%lane,"fittings")
			else:part(root,cfg,metric_planar(head_band(path,.009 if is_leather(d.fittings) else .007,.002 if is_leather(d.fittings) else .0015)),"LeatherRetentionStrap%d"%lane if is_leather(d.fittings) else "SteelRetentionBand%d"%lane,"fittings")
	else:
		# A seated end grain/wedge remains a fixed construction detail, not a rope-shaped wedge.
		var s:=shaft(d,1);var box:=BoxMesh.new();box.size=Vector3(minf(.004,d.radius*.22),.004,s.w*1.3)
		var wedge_cfg:=cfg.duplicate(true);wedge_cfg.materials.fittings="steel"
		var wedge:=part(root,wedge_cfg,box,"SeatedWedge","fittings",box.size.x*box.size.y*box.size.z);wedge.position=Vector3(s.x,d.length+.001,0)

## Exterior game-art binding. Conservative projected contour with clearance for the visual rope.
static func visual_lashing(root:Node3D,cfg:Dictionary,d:Dictionary,h:Dictionary,y:float,span:float)->void:
	var detail:int=clampi(int(cfg.get("lod",1)),0,2)
	var rr:float=minf(.0013,d.radius*.07)
	var clearance:float=rr+.0006
	# Keep the separate decorative return mesh outside the existing neck
	# artwork. Its former path intersected that mesh in the lower close-up.
	var band_radius:float=clampf(d.radius*.11,.0012,.0025)
	var return_clearance:float=clearance+band_radius*1.95
	for lane in range(3):
		var x:float=(lane-1.0)*d.radius*.52
		var return_y:float=y+span*.25+(lane-1)*rr*1.65
		var t:float=clampf(return_y/d.length,0,1)
		var section:=shaft(d,t)
		var samples:=PackedVector2Array()
		for dx:float in [-rr,0.0,rr]:
			for k in range(64):
				var point:=head_at_x(h,x+dx,TAU*k/64,d)
				samples.append(Vector2(point.y,point.z))
		# Include the neck envelope along the transition to the head.
		for j in range(9):
			var at:float=lerpf(t,1.0,float(j)/8)
			for k in range(24):
				var a:float=TAU*k/24
				var point:=shaft_point(d,at,a)
				var band_envelope:float=1.0-smoothstep(y+span*.5,y+span*.5+band_radius*3.0,point.y)
				point+=Vector3(cos(a),0,sin(a))*band_radius*1.95*band_envelope
				samples.append(Vector2(point.y,point.z))
		var hull:=Geometry2D.convex_hull(samples)
		if hull.size()<4:continue
		if hull[0].is_equal_approx(hull[-1]):hull.resize(hull.size()-1)
		var outlines:=Geometry2D.offset_polygon(hull,clearance,Geometry2D.JOIN_ROUND)
		if outlines.is_empty():continue
		var outline:PackedVector2Array=outlines[0]
		if outline.size()<3:continue
		# Only follow the upper exterior arc. The lower projected chord would
		# intersect the handle, so replace it with a full three-dimensional return.
		var angle:float=acos(clampf((x-section.x)/maxf(section.z,.0001),-.88,.88))
		var pos:=shaft_point(d,t,angle)+Vector3(cos(angle),0,sin(angle))*return_clearance
		var neg:=shaft_point(d,t,-angle)+Vector3(cos(angle),0,-sin(angle))*return_clearance
		var first:int=0;var last:int=0;var top:int=0
		for k in range(outline.size()):
			if outline[k].distance_squared_to(Vector2(pos.y,pos.z))<outline[first].distance_squared_to(Vector2(pos.y,pos.z)):first=k
			if outline[k].distance_squared_to(Vector2(neg.y,neg.z))<outline[last].distance_squared_to(Vector2(neg.y,neg.z)):last=k
			if outline[k].x>outline[top].x:top=k
		if first==last:continue
		var step:int=1
		if posmod(top-first,outline.size())>posmod(last-first,outline.size()):step=-1
		var path:Array=[]
		var index:int=first
		for k in range(outline.size()):
			path.append(Vector3(x,outline[index].x,outline[index].y))
			if index==last:break
			index=posmod(index+step,outline.size())
		var end_angle:float=angle if x>=section.x else angle-TAU
		for k in range(33):
			var a:float=lerpf(-angle,end_angle,float(k)/32)
			path.append(shaft_point(d,t,a)+Vector3(cos(a),0,sin(a))*return_clearance)
		path.append(path[0])
		# Round the closed sweep before framing it. The raw projection/return
		# junction can otherwise reverse two triangles at a tight corner.
		var smooth_path:=smooth_binding_path(path,maxf(rr*2.4,[.003,.002,.0015][detail]))
		var rope_radius:float=rr
		var rope_mesh:=G.tube(smooth_path,rope_radius,[6,8,10][detail])
		for attempt in range(3):
			if valid_sweep_normals(rope_mesh):break
			rope_radius*=.70
			rope_mesh=G.tube(smooth_path,rope_radius,[6,8,10][detail])
		var rope:=part(root,cfg,metric_tube(rope_mesh,rope_radius),"HeadLashing%d"%lane,"fittings")
		rope.set_meta("visual_rope_radius_m",rope_radius)
		rope.set_meta("visual_clearance_m",clearance)
		rope.set_meta("binding_path","seated_exterior_artwork")
		rope.set_meta("visual_return_clearance_m",return_clearance)
		contact(root,"HeadLashingReturn%d"%lane,neg,"Handle",return_clearance+.0015)
	# A small sculpted cord-end detail is purely decorative game artwork,
	# not a functional knot, load-bearing assembly or construction method.
	var t:float=clampf((y+span*.20)/d.length,0,1)
	var seat:Vector3=shaft_point(d,t,PI*.5)+Vector3(0,0,band_radius*1.9)
	var finish_mesh:=G.loft([Vector3(0,rr*1.15,rr*.9),Vector3(rr*1.8,rr*2.0,rr*1.4),Vector3(rr*3.4,rr*1.8,rr*1.35),Vector3(rr*4.8,rr*.85,rr*.65)],12,0,0,0,2.2)
	var finish:=part(root,cfg,metric_planar(finish_mesh),"DecorativeCordEnd","fittings")
	finish.position=seat-Vector3(0,rr*2.4,0)
	finish.set_meta("nonfunctional_exterior_detail",true)
	root.set_meta("binding_visual_revision",2)
## A closed curve refinement for decorative cord geometry. Bounded sampling
## avoids tiny adjacent rings and the resulting inversions at tight junctions.
static func smooth_binding_path(path:Array,spacing:float)->Array:
	var points:Array=resample_path(path,spacing,false)
	if points.size()<5:return points
	points.pop_back()
	for iteration in range(3):
		var refined:Array=[]
		for i in range(points.size()):
			var a:Vector3=points[i];var b:Vector3=points[(i+1)%points.size()]
			refined.append(a.lerp(b,.25))
			refined.append(a.lerp(b,.75))
		refined.append(refined[0])
		# Resample to a physical spacing after each corner-cutting pass.
		points=resample_path(refined,spacing,false)
		points.pop_back()
	points.append(points[0])
	return points

static func valid_sweep_normals(mesh:Mesh)->bool:
	if mesh.get_surface_count()==0:return false
	for si in mesh.get_surface_count():
		var arrays:=mesh.surface_get_arrays(si)
		var v:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
		var n:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
		var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
		for i in range(0,indices.size(),3):
			var a:int=indices[i];var b:int=indices[i+1];var c:int=indices[i+2]
			var normal:Vector3=(v[b]-v[a]).cross(v[c]-v[a])
			if normal.length_squared()<1e-20 or normal.dot(n[a]+n[b]+n[c])>1e-10:return false
	return true

static func resample_path(path:Array,spacing:float,keep_sample_count:bool=true)->Array:
	# Uniform arc-length stations prevent frames from leaning toward long return segments.
	var lengths:Array=[0.0]
	for i in range(1,path.size()):lengths.append(lengths[-1]+path[i-1].distance_to(path[i]))
	var count:int=maxi(path.size() if keep_sample_count else 8,ceili(float(lengths[-1])/maxf(spacing,.0001)));var out:Array=[];var segment:=0
	for i in range(count+1):
		var distance:float=float(lengths[-1])*i/count
		while segment<path.size()-2 and float(lengths[segment+1])<distance:segment+=1
		out.append(path[segment].lerp(path[segment+1],clampf((distance-float(lengths[segment]))/maxf(float(lengths[segment+1])-float(lengths[segment]),.0000001),0,1)))
	if path[0].distance_to(path[-1])<.000001:out[-1]=out[0]
	return out
static func head_band(path:Array,width:float,thickness:float)->ArrayMesh:
	# The band width follows the axe's transverse axis, never the tight bend radius.
	var points:Array=path.duplicate();points[-1]=points[0];var count:int=points.size()-1
	var rings:Array=[];var v:Array=[];var uv:Array=[]
	for j in range(count):
		var tangent:Vector3=((points[(j+1)%count]-points[j]).normalized()+(points[j]-points[(j-1+count)%count]).normalized()).normalized()
		var axis:Vector3=(Vector3.RIGHT-tangent*tangent.x).normalized();var across:Vector3=tangent.cross(axis).normalized();var ring:Array=[]
		for c in [Vector2(-1,-1),Vector2(1,-1),Vector2(1,1),Vector2(-1,1)]:ring.append(points[j]+axis*c.x*width*.5+across*c.y*thickness*.5)
		rings.append(ring)
	rings.append(rings[0])
	for j in range(count):
		for i in range(4):
			var k:=(i+1)%4
			G._tri(v,uv,rings[j][i],rings[j+1][i],rings[j+1][k],Vector2.ZERO,Vector2.RIGHT,Vector2.ONE)
			G._tri(v,uv,rings[j][i],rings[j+1][k],rings[j][k],Vector2.ZERO,Vector2.ONE,Vector2.DOWN)
	return G._mesh(v,uv,false)
static func band(path:Array,width:float,thickness:float)->ArrayMesh:
	var sweep:=G._sweep_data(path)
	if sweep.is_empty():return ArrayMesh.new()
	var points:Array=sweep.points;var rings:Array=[];var v:Array=[];var uv:Array=[]
	for j in range(points.size()):
		var ring:Array=[]
		for corner in [Vector2(-1,-1),Vector2(1,-1),Vector2(1,1),Vector2(-1,1)]:ring.append(points[j]+sweep.axes[j]*corner.x*width*.5+sweep.across[j]*corner.y*thickness*.5)
		rings.append(ring)
	if sweep.closed:rings[-1]=rings[0]
	for j in range(rings.size()-1):
		for i in range(4):
			var k:=(i+1)%4;quad(v,uv,rings[j][i],rings[j+1][i],rings[j+1][k],rings[j][k],(rings[j][i]+rings[j][k])*.5-points[j])
	if not sweep.closed:
		for end in [0,rings.size()-1]:
			var out:Vector3=(points[0]-points[1]).normalized() if end==0 else (points[-1]-points[-2]).normalized()
			quad(v,uv,rings[end][0],rings[end][1],rings[end][2],rings[end][3],out)
	return G._mesh(v,uv,false)
static func grip_wrap(root:Node3D,cfg:Dictionary)->void:
	var wrap_cfg:=cfg.duplicate(true);wrap_cfg.materials["fittings"]=str(cfg.materials.get("wrap","leather"))
	var d:=design(wrap_cfg);var span:float=clampf(d.length*.30,.09,.32);var y:float=d.length*.035+span*.5
	if is_fiber(d.fittings):neck_rope(root,wrap_cfg,d,y,span,"GripWrap")
	else:
		collar(root,wrap_cfg,d,"GripSleeve","fittings",y,span,.0022 if M.canonical_id(d.fittings) in ["natural_rubber","synthetic_rubber","flexible_polymer"] else .0017)
		if M.canonical_id(d.fittings) in ["natural_rubber","synthetic_rubber","flexible_polymer"]:
			for i in range(5):collar(root,wrap_cfg,d,"RubberGripRib%d"%i,"fittings",y-span*.36+i*span*.18,.003,.0028)

static func head_at_x(h:Dictionary,x:float,a:float,d:Dictionary)->Vector3:
	for j in range(h.sections.size()-1):
		var left:Vector4=h.sections[j];var right:Vector4=h.sections[j+1]
		if x<=right.x:return head_point(h,j,a,d).lerp(head_point(h,j+1,a,d),clampf((x-left.x)/(right.x-left.x),0,1))
	return head_point(h,h.sections.size()-1,a,d)
static func lanyard(root:Node3D,cfg:Dictionary)->void:
	var d:=design(cfg);var s:=shaft(d,.035);var length:float=clampf(d.length*.14,.065,.16)
	var path:Array=[]
	# Seated tied loop around the butt plus a flexible hanging carrying loop.
	for i in range(49):
		var a:=TAU*i/48
		path.append(shaft_point(d,.035,a)+Vector3(cos(a),0,sin(a))*.0015)
	var loop_cfg:=cfg.duplicate(true)
	if is_metal(d.fittings):loop_cfg.materials.fittings="leather"
	part(root,loop_cfg,G.tube(path,.0017,8),"LanyardAnchor","fittings")
	var hang:Array=[]
	for i in range(49):
		var a:=TAU*i/48
		hang.append(Vector3(s.x+sin(a)*length*.30,s.y-length*(.5-.5*cos(a)),s.w+.002+.015*sin(a*.5)))
	part(root,loop_cfg,band(hang,.005,.0015) if not is_fiber(loop_cfg.materials.fittings) else G.tube(hang,.0018,8),"Lanyard","fittings")

static func head_metric(mesh:Mesh)->ArrayMesh:
	var result:=ArrayMesh.new()
	for si in mesh.get_surface_count():
		var one:=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,mesh.surface_get_arrays(si))
		var metric:=metric_planar(one);result.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,metric.surface_get_arrays(0))
	result.set_meta("uv_units","metres");result.set_meta("uv_mapping","planar");return result
# Calculate the side normals once, across the entire exterior, before
# assigning finish zones. A material boundary is not a geometric crease.
# Cap normals and deliberate hard stone facets remain separate.
static func head_mesh(v:Array,uv:Array,sides:int,side_vertices:int,stone:bool,double_bit:bool=false,obsidian:bool=false)->ArrayMesh:
	var tools:Array=[]
	for surface in range(1 if stone else 2):
		var tool:=SurfaceTool.new();tool.begin(Mesh.PRIMITIVE_TRIANGLES);tools.append(tool)
	var faces:Array[Vector3]=[];var shared:Dictionary={}
	for j in range(0,v.size(),3):
		var a:Vector3=v[j];var b:Vector3=v[j+1];var c:Vector3=v[j+2]
		var face:Vector3=-(b-a).cross(c-a).normalized()
		faces.append(face)
		if j>=side_vertices:continue
		for k in range(3):
			var point:Vector3=v[j+k]
			if not shared.has(point):shared[point]=[]
			var u:Vector3=(v[j+(k+1)%3]-point).normalized()
			var w:Vector3=(v[j+(k+2)%3]-point).normalized()
			shared[point].append({"n":face,"weight":acos(clampf(u.dot(w),-1,1))})
	var longitudinal:int=side_vertices/(sides*6)
	var limit:float=cos(deg_to_rad(42.0 if obsidian else 28.0)) if stone else -1.0
	for i in range(v.size()):
		var section:int=i/(sides*6);var zone:int=0
		if not stone:
			if i<side_vertices:zone=1 if section>=longitudinal-2 or (double_bit and section<2) else 0
			elif i>=side_vertices+sides*3:zone=1
			elif double_bit:zone=1
		var face:Vector3=faces[i/3]
		var normal:Vector3=face
		if i<side_vertices:
			var total:=Vector3.ZERO
			for neighbor in shared.get(v[i],[]):
				var n:Vector3=neighbor.n
				if n.dot(face)>=limit:total+=n*float(neighbor.weight)
			if total.length_squared()>1e-12 and total.normalized().dot(face)>.12:normal=total.normalized()
		var st:SurfaceTool=tools[zone]
		st.set_normal(normal);st.set_uv(uv[i]);st.add_vertex(v[i])
	var mesh:=ArrayMesh.new()
	for st:SurfaceTool in tools:
		st.generate_tangents();st.index();st.commit(mesh)
	return mesh

static func contact(root:Node3D,label:String,point:Vector3,target:String,tolerance:float)->void:
	var contacts:Array=root.get_meta("intended_contacts",[])
	contacts.append({"id":label,"point":[point.x,point.y,point.z],"target_path":target,"max_gap_m":tolerance})
	root.set_meta("intended_contacts",contacts)

static func round_path(path:Array)->Array:
	var closed:bool=path[0].distance_to(path[-1])<.000001
	var count:int=path.size()-1 if closed else path.size();var result:Array=[]
	for i in range(count):
		if not closed and i in [0,count-1]:result.append(path[i]);continue
		var prev:Vector3=path[(i+count-1)%count];var p:Vector3=path[i];var nxt:Vector3=path[(i+1)%count]
		if (p-prev).normalized().dot((nxt-p).normalized())>.94:result.append(p);continue
		var distance:float=minf(p.distance_to(prev),p.distance_to(nxt))*.30
		var a:=p+(prev-p).normalized()*distance;var b:=p+(nxt-p).normalized()*distance
		for k in range(4):
			var t:=float(k)/3;result.append(a.lerp(p,t).lerp(p.lerp(b,t),t))
	if closed:result.append(result[0])
	return result

static func metric_planar(mesh:Mesh)->ArrayMesh:
	var st:=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for si in mesh.get_surface_count():
		var arrays:=mesh.surface_get_arrays(si);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
		if indices.is_empty():for i in vertices.size():indices.append(i)
		for i in range(0,indices.size(),3):
			var a:Vector3=vertices[indices[i]];var b:Vector3=vertices[indices[i+1]];var c:Vector3=vertices[indices[i+2]];var normal:Vector3=(b-a).cross(c-a).abs();var axis:=normal.max_axis_index()
			for j in range(3):
				var index:int=indices[i+j];var point:Vector3=vertices[index]
				st.set_normal(normals[index]);st.set_uv(Vector2(point.z,point.y) if axis==0 else Vector2(point.x,point.z) if axis==1 else Vector2(point.x,point.y));st.add_vertex(point)
	st.generate_tangents();st.index();var result:=st.commit();result.set_meta("uv_units","metres");result.set_meta("uv_mapping","planar");return result
static func metric_shaft(mesh:Mesh,d:Dictionary)->ArrayMesh:
	var result:=ArrayMesh.new()
	for si in mesh.get_surface_count():
		var a:=mesh.surface_get_arrays(si);var vertices:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV]
		for i in uv.size():
			uv[i]=Vector2(uv[i].x*TAU*float(d.radius),vertices[i].y)
		a[Mesh.ARRAY_TEX_UV]=uv;result.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
	result.set_meta("uv_units","metres");result.set_meta("uv_wrap_m",TAU*float(d.radius));return result
static func metric_tube(mesh:Mesh,radius:float)->ArrayMesh:
	var result:=ArrayMesh.new()
	for si in mesh.get_surface_count():
		var a:=mesh.surface_get_arrays(si);var uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV]
		for i in uv.size():uv[i].x*=TAU*radius
		a[Mesh.ARRAY_TEX_UV]=uv;result.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
	result.set_meta("uv_units","metres");result.set_meta("uv_wrap_m",TAU*radius)
	if mesh.has_meta("uv_loop_m"):result.set_meta("uv_loop_m",mesh.get_meta("uv_loop_m"))
	return result

static func shaft_point(d:Dictionary,t:float,a:float)->Vector3:
	var s:=shaft(d,t);var x:float=cos(a);var z:float=sin(a);var shape:=1.0
	if d.handle=="stick":
		var phase:float=float(d.style)*.82
		shape+=.095*sin(a*3+t*8+phase)+.043*sin(a*7-t*13)+.034*sin(a*11+t*21+phase)
		# Continuous localized natural branch scars, not floating cylinders.
		var width:float=clampf(float(d.radius)/float(d.length),.012,.06)
		shape+=.76*exp(-pow((t-.46)/width,2))*pow(maxf(0.0,cos(a-phase-.5)),12)
		shape+=.48*exp(-pow((t-.64)/width,2))*pow(maxf(0.0,cos(a-phase-3.0)),10)
	elif is_wood(d.handle):
		# Low workmanship retains broad hewn facets and shallow tool-shaped hollows.
		var octant:float=fposmod(a+.11*float(d.style),TAU/8)-PI/8
		shape*=lerpf(1.0,cos(PI/8)/cos(octant),(1.0-d.quality)*.92)
		shape*=1.0+(1.0-d.quality)*.055*sin(t*PI*5)*sin(t*PI)
		shape-=.12*(1.0-d.condition)*exp(-pow((t-.16)*9,2))*pow(maxf(0,cos(a-.5)),4)
	elif d.handle=="horn":shape+=.023*sin(a*5+t*4)
	elif M.canonical_id(d.handle) in ["bone","antler"]:shape+=.035*cos(a*3)
	var y:float=s.y
	if d.handle=="stick":y+=minf(.003,float(d.radius)*.16)*pow(maxf(0.0,1.0-t/.035),2)*sin(a*5+float(d.style))
	return Vector3(s.x+x*s.z*shape,y,z*s.w*shape)
