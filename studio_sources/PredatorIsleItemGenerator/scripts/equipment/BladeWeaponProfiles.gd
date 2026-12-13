extends RefCounted
## Explicit exterior-game-prop blade profiles. No manufacturing dimensions or mechanisms.
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const PROFILES=["knife","dagger","machete","shortsword","longsword","curved_sword","greatsword"]
static func enabled(cfg:Dictionary,key:String,fallback:bool=false)->bool:
	var value=cfg.get("optional_components",{}).get(key,fallback)
	return bool(value.get("enabled",fallback)) if value is Dictionary else bool(value)
static func number(cfg:Dictionary,key:String,fallback:float)->float:return float(cfg.get("parameters",{}).get(key,fallback))
static func build(root:Node3D,cfg:Dictionary)->void:
	var profile:String=str(cfg.get("profile_id","knife"))
	if profile not in PROFILES:return
	var sword:bool=profile in ["shortsword","longsword","curved_sword","greatsword"]
	var length:float=number(cfg,"length",.16);var width:float=number(cfg,"width",.032);var thick:float=number(cfg,"thickness",.005);var grip:float=number(cfg,"grip_length",.12)
	var radius:float=clampf(.013+grip*.012,.014,.019)
	var hc:=cfg.duplicate(true);hc.parameters.length=grip;hc.parameters.thickness=radius*2;hc.parameters.curvature=.002 if not sword else 0.0
	var d:=AX.design(hc);d.short_grip=true;d.straight=sword or profile=="dagger"
	if d.handle=="bamboo":d.nodes=1;d.node_phase=.48
	else:d.blade_grip_samples=grip_samples(cfg,profile,radius)

	AX.build_handle(root,hc,d);root.get_node("Handle").set_meta("shaft_profile",d)
	var mesh:=blade_mesh(cfg,profile,length,width,thick,grip)
	var blade:=AX.part(root,cfg,AX.metric_planar(mesh),"ProfileBlade","head",0.0)
	if AX.is_metal(str(cfg.materials.get("head","steel"))) and blade.material_override is StandardMaterial3D:
		var finish:StandardMaterial3D=blade.material_override.duplicate(true)
		finish.roughness=clampf(finish.roughness*.72,.22,.68);finish.normal_scale*=.45
		blade.material_override=finish
		blade.set_meta("surface_finish_settings",[{"zone":"ground_blade","albedo_scale":1.0,"roughness_scale":.72,"roughness_offset":0.0,"roughness_min":.22,"roughness_max":.68,"normal_scale_multiplier":.45}])
	var connection:=cfg.duplicate(true);connection.materials.fittings=str(cfg.materials.get("fittings","steel"))
	if AX.is_fiber(connection.materials.fittings):AX.neck_rope(root,connection,d,grip-.015,.026,"TangBinding")
	else:
		AX.collar(root,connection,d,"TangFerrule","fittings",grip-.006,.016,.0018)
		smooth_sleeve(root.get_node("TangFerrule"))
	if enabled(cfg,"guard",sword or profile=="dagger"):
		var span:float=clampf(width*(4.5 if sword else 2.7),.085,.32);var swept:bool=str(cfg.parameters.get("guard_profile","straight"))=="swept"
		var rise:float=span*.14 if swept else 0.0;var y:float=grip+.003
		var polygon:=PackedVector2Array([Vector2(-span*.5,y+rise-.006),Vector2(-span*.18,y-.005),Vector2(span*.18,y-.005),Vector2(span*.5,y-rise-.006),Vector2(span*.5,y-rise+.008),Vector2(span*.18,y+.007),Vector2(-span*.18,y+.007),Vector2(-span*.5,y+rise+.008)])
		var guard_cfg:=cfg.duplicate(true);guard_cfg.materials.fittings=str(cfg.materials.get("guard",cfg.materials.get("fittings","steel")))
		if AX.is_fiber(guard_cfg.materials.fittings):guard_cfg.materials.fittings=str(cfg.materials.get("head","steel"))
		AX.part(root,guard_cfg,AX.metric_planar(G.profile(polygon,radius*1.3,.0015)),"Guard","fittings",span*.010*radius*1.3)
	if enabled(cfg,"pommel",sword or profile=="dagger"):
		var size:float=number(cfg,"pommel_size",.024 if sword else .019);var pc:=cfg.duplicate(true);pc.materials.fittings=str(cfg.materials.get("pommel",cfg.materials.get("fittings","steel")))
		if AX.is_fiber(pc.materials.fittings):pc.materials.fittings=str(cfg.materials.get("head","steel"))
		var rings:Array=[Vector3(-size*.90,size*.30,size*.26),Vector3(-size*.68,size*.72,size*.57),Vector3(-size*.25,size*.83,size*.64),Vector3(.007,radius*1.01,radius*.80)]
		if profile=="greatsword":rings=[Vector3(-size*1.3,size*.25,size*.23),Vector3(-size*.7,size*.64,size*.53),Vector3(-size*.22,size*.75,size*.63),Vector3(.007,radius*1.01,radius*.80)]
		AX.part(root,pc,AX.metric_planar(G.loft(rings,20)),"Pommel","fittings",size*size*size*1.8)
	if enabled(cfg,"grip_wrap",false):
		var wc:=hc.duplicate(true);wc.materials.fittings=str(cfg.materials.get("wrap","leather"));d.fittings=wc.materials.fittings
		if AX.is_fiber(d.fittings):AX.neck_rope(root,wc,d,grip*.49,grip*.76,"GripWrap")
		else:
			AX.collar(root,wc,d,"GripSleeve","fittings",grip*.49,grip*.76,.0017)
			smooth_sleeve(root.get_node("GripSleeve"))
	root.set_meta("shape_profile",profile);root.set_meta("construction_family","explicit_blade_weapon")
	root.set_meta("profile_components",["ProfileBlade","Handle","TangBinding/TangFerrule","Guard(optional)","Pommel(optional)","GripWrap(optional)"])

static func smooth_sleeve(node:MeshInstance3D)->void:
	var result:=ArrayMesh.new()
	for si in node.mesh.get_surface_count():
		var a:Array=node.mesh.surface_get_arrays(si);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var sums:Dictionary={}
		for i in v.size():
			if absf(n[i].y)>.65:continue
			var key:String="%d,%d,%d"%[roundi(v[i].x*1000000),roundi(v[i].y*1000000),roundi(v[i].z*1000000)]
			sums[key]=sums.get(key,Vector3.ZERO)+n[i]
		for i in v.size():
			if absf(n[i].y)>.65:continue
			var key:String="%d,%d,%d"%[roundi(v[i].x*1000000),roundi(v[i].y*1000000),roundi(v[i].z*1000000)]
			n[i]=sums[key].normalized()
		a[Mesh.ARRAY_NORMAL]=n;var one:=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a);var st:=SurfaceTool.new();st.create_from(one,0);st.generate_tangents();st.commit(result)
	node.mesh=result

static func grip_samples(cfg:Dictionary,profile:String,radius:float)->Array:
	var samples:Array=[];var mid:String=str(cfg.materials.get("handle","hardwood"));var metal:bool=AX.is_metal(mid)
	var sword:bool=profile in ["shortsword","longsword","greatsword","curved_sword"]
	var rng:=RandomNumberGenerator.new();rng.seed=int(cfg.seed)+22019;var swell:float=rng.randf_range(.96,1.06)
	for t:float in [0.0,.035,.13,.37,.65,.86,.97,1.0]:
		var rx:float=radius;var rz:float=radius*.72;var cx:float=0
		if sword:
			rx=radius*lerpf(.84,1.0,t);rz=rx*.72
			if profile=="curved_sword":cx=-radius*.38*pow(1-t,2)
		else:
			var shape:float=.88+.14*sin(t*PI)+.09*exp(-pow((t-.06)*12,2))-.08*exp(-pow((t-.88)*13,2))
			rx=radius*shape*swell;rz=radius*(.66+.09*sin(t*PI))
			cx=radius*.14*sin(t*PI)
		if metal:rx*=.92;rz*=.94
		elif M.material_family(mid)=="biological_solids":rx*=1+.045*sin(t*PI*2);cx+=radius*.12*sin(t*PI)
		if t==0:rx*=.84;rz*=.84
		if t==1:rx*=.93;rz*=.93
		samples.append(Vector4(cx,t,rx,rz))
	return samples

static func contour(samples:Array,t:float)->float:
	for i in range(samples.size()-1):
		var a:Vector2=samples[i];var b:Vector2=samples[i+1]
		if t<=b.x:
			var u:float=clampf((t-a.x)/(b.x-a.x),0,1);var delta:float=(b.y-a.y)/(b.x-a.x)
			var ma:float=delta;var mb:float=delta
			if i>0:ma=(b.y-samples[i-1].y)/(b.x-samples[i-1].x)
			if i+2<samples.size():mb=(samples[i+2].y-a.y)/(samples[i+2].x-a.x)
			if absf(delta)<.000001:ma=0;mb=0
			else:
				ma=signf(delta)*clampf(ma*signf(delta),0,absf(delta)*3);mb=signf(delta)*clampf(mb*signf(delta),0,absf(delta)*3)
			return (2*u*u*u-3*u*u+1)*a.y+(u*u*u-2*u*u+u)*(b.x-a.x)*ma+(-2*u*u*u+3*u*u)*b.y+(u*u*u-u*u)*(b.x-a.x)*mb
	return samples[-1].y

static func blade_mesh(cfg:Dictionary,profile:String,length:float,width:float,thick:float,grip:float)->ArrayMesh:
	var rng:=RandomNumberGenerator.new();rng.seed=int(cfg.get("seed",731))+7031
	var variation:float=rng.randf_range(.96,1.0);var tip_begin:float=rng.randf_range(.69,.76)
	var curvature:float=number(cfg,"curvature",0);var taper:float=number(cfg,"taper",.45)
	var edge_count:int=int(number(cfg,"edge_count",2 if profile in ["dagger","shortsword","longsword","greatsword"] else 1))
	var cross_section:String=str(cfg.parameters.get("cross_section","diamond" if edge_count==2 else "single_bevel"))
	var point:String=str(cfg.parameters.get("point_shape","pointed" if edge_count==2 else "drop"))
	var stone:bool=AX.is_stone(str(cfg.materials.get("head","steel")));var wood:bool=AX.is_wood(str(cfg.materials.get("head","steel")))
	var rows:int=[36,52,64][clampi(int(cfg.get("lod",1)),0,2)] if not stone else [16,22,28][clampi(int(cfg.get("lod",1)),0,2)]
	var rings:Array=[]
	for j in range(rows+1):
		var t:float=float(j)/rows;var left:float=-.5;var right:float=.5;var center:float=curvature*t*t
		if edge_count==1:
			if profile=="machete":
				left=contour([Vector2(0,-.31),Vector2(.65,-.38),Vector2(.88,-.43),Vector2(1,-.22)],t)
				right=contour([Vector2(0,.33),Vector2(.18,.40),Vector2(.76,.59),Vector2(.88,.59),Vector2(1,.02)],t)
				if point=="rounded":
					var nose:float=sqrt(maxf(.0002,1-pow(clampf((t-.84)/.16,0,1),2)))
					left=-.43*nose;right=.59*nose
			elif profile=="curved_sword":
				left=contour([Vector2(0,-.45),Vector2(.65,-.43),Vector2(.88,-.37),Vector2(1,-.23)],t)
				right=contour([Vector2(0,.45),Vector2(.72,.50),Vector2(.87,.45),Vector2(1,-.215)],t)
			else:
				left=contour([Vector2(0,-.43),Vector2(tip_begin,-.43),Vector2(.87,-.35),Vector2(1,-.17)],t)
				right=contour([Vector2(0,.35),Vector2(.16,.48),Vector2(.62,.49),Vector2(.83,.34),Vector2(1,-.155)],t)
			if point=="clipped" and profile!="machete":left=lerpf(left,-.17,clampf((t-.78)/.22,0,1))
			elif point=="rounded" and profile!="machete" and t>.84:
				var nose:float=sqrt(maxf(.0002,1-pow((t-.84)/.16,2)))
				left=-.04-.32*nose;right=-.04+.32*nose
		else:
			var w:float=1.0
			match profile:
				"dagger":w=lerpf(.96,.64,t)
				"shortsword":w=.88+.12*sin(t*PI)
				"longsword":w=lerpf(1.0,.78,t)
				"greatsword":w=lerpf(.88,1.0,smoothstep(.12,.20,t))*(1-.16*t)
				_:w=.96-.15*t
			var point_t:float=clampf((t-tip_begin)/(1-tip_begin),0,1)
			if point=="rounded":w*=sqrt(maxf(.0002,1-point_t*point_t))
			elif point=="clipped":w*=maxf(.015,1-point_t);center+=width*.12*point_t
			else:w*=maxf(.015,1-point_t*point_t)
			left=-w*.5;right=w*.5
		if stone:
			var leaf:float=.63+.37*sin(t*PI)
			left*=leaf;right*=leaf
			if t<.16:left*=.78;right*=.78
		var half:float=maxf(.00025,(right-left)*width*.5*variation);center+=(left+right)*width*.5
		var depth:float=thick*.5*(1-taper*.42*t)
		if stone:depth=maxf(depth,width*.115)*(1-.65*pow(t,4))*(1+.07*sin(j*1.7));cross_section="diamond"
		elif wood:depth=maxf(depth,width*.065)
		# Broad metal faces stay smooth; workmanship is not periodic corrugation.
		var section:Array=section_points(half,depth,cross_section,edge_count,.00045 if wood else .00012)
		if stone:
			var scar:float=sin(float(j)*1.87+float(int(cfg.seed)%19))
			section=[Vector2(-half,depth*.045),Vector2(-half*.47,depth*(.62+.10*scar)),Vector2(half*.04,depth),Vector2(half*.52,depth*(.52-.10*scar)),Vector2(half,-depth*.045),Vector2(half*.42,-depth*(.65-.08*scar)),Vector2(-half*.12,-depth*.92),Vector2(-half*.55,-depth*(.53+.09*scar))]
		var ring:Array=[]
		for k in section.size():
			var v:Vector2=section[k]
			var offset:float=length/rows*.17*sin(k*2.1+j*1.3)*sin(t*PI) if stone else 0.0
			ring.append(Vector3(center+v.x,grip+t*length+offset,v.y))
		rings.append(ring)
	return closed_rings(rings,stone)

static func section_points(h:float,d:float,kind:String,edges:int,edge_floor:float=.00012)->Array:
	var edge:float=minf(edge_floor,d*.24)
	if kind=="lenticular":
		if edges==1:return [Vector2(-h*.8,d*.5),Vector2(-h*.4,d*.9),Vector2(h*.3,d*.95),Vector2(h,0),Vector2(h*.3,-d*.95),Vector2(-h*.4,-d*.9),Vector2(-h*.8,-d*.5)]
		var shape:Array=[]
		for i in range(8):var a:=PI-TAU*i/8;shape.append(Vector2(cos(a)*h,sin(a)*d))
		return shape
	if kind=="diamond":
		if edges==2:return [Vector2(-h,0),Vector2(0,d),Vector2(h,0),Vector2(0,-d)]
		return [Vector2(-h,d*.45),Vector2(-h*.15,d),Vector2(h,edge),Vector2(h,-edge),Vector2(-h*.15,-d),Vector2(-h,-d*.45)]
	if edges==2:
		var bottom:float=-d if kind=="flat" else -d*.18
		return [Vector2(-h,0),Vector2(-h*.72,d),Vector2(h*.72,d),Vector2(h,0),Vector2(h*.72,bottom),Vector2(-h*.72,bottom)]
	var shoulder:float=h*.6 if kind=="flat" else -h*.18
	return [Vector2(-h,d),Vector2(shoulder,d),Vector2(h,edge),Vector2(h,-edge),Vector2(shoulder,-d),Vector2(-h,-d)]

static func closed_rings(rings:Array,flat:bool=false)->ArrayMesh:
	var st:=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES);var sides:int=rings[0].size()
	for j in range(rings.size()-1):
		for i in range(sides):
			var k:=(i+1)%sides;st.set_smooth_group(-1 if flat else i)
			for v in [rings[j][i],rings[j+1][i],rings[j+1][k],rings[j][i],rings[j+1][k],rings[j][k]]:st.set_uv(Vector2(v.x,v.y));st.add_vertex(v)
	for end in [0,rings.size()-1]:
		var center:=Vector3.ZERO
		for v:Vector3 in rings[end]:center+=v
		center/=sides;st.set_smooth_group(-1)
		for i in range(sides):
			var order:Array=[center,rings[end][i],rings[end][(i+1)%sides]] if end==0 else [center,rings[end][(i+1)%sides],rings[end][i]]
			for v:Vector3 in order:st.set_uv(Vector2(v.x,v.z));st.add_vertex(v)
	st.generate_normals();st.generate_tangents();st.index();return st.commit()
