extends RefCounted
## Continuous carved/formed club body. No separate pointed lump over a full shaft.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static func build(root:Node3D,cfg:Dictionary,id:String)->void:
	if id=="improvised_melee_weapon":
		_salvaged(root,cfg)
		_metric_uvs(root)
		return
	var p:Dictionary=cfg.parameters;var mats:Dictionary=cfg.materials
	var h:float=float(p.get("length",.65));var r:float=float(p.get("thickness",.028))*.5
	var seed_value:int=int(cfg.seed);var rng:=RandomNumberGenerator.new();rng.seed=seed_value+10331
	var style:int=posmod(seed_value,4);var quality:float=float(cfg.quality);var condition:float=float(cfg.condition)
	var body:String=str(mats.get("body","hardwood"));var grip:String=str(mats.get("wrap",mats.get("handle",body)))
	var bamboo:bool=body=="bamboo";var metal:bool=AX.is_metal(body)
	var bone:bool=body in ["bone","horn","chitin"]
	var curve:float=float(p.get("curvature",.012))*(.15 if bamboo or metal else 1.0)
	var crown:float=clampf(float(p.get("crown_position",.83))+rng.randf_range(-.025,.025),.70,.92);var weight:float=[2.8,2.35,2.7,2.5][style]*float(p.get("crown_width",1.0))
	if bamboo:weight=1.05+.06*style
	elif metal:weight=1.55+.13*style
	elif bone:weight=1.8+.16*style
	var rings:Array=[];var profile:Array=[];var rows:int=40;var sides:int=16+int(cfg.get("lod",1))*8
	for j in range(rows+1):
		var t:float=float(j)/rows
		var grip_swell:float=.96+.20*exp(-pow((t-.045)*22,2))
		var onset:float=[.45,.22,.59,.38][style]
		var transition:float=smoothstep(onset,crown,t)
		var width:float=lerpf(grip_swell,weight,transition)
		if not bamboo and not metal:
			if style==0:width=lerpf(grip_swell,weight,exp(-pow((t-.85)*7,2)))
			elif style==2:width=lerpf(grip_swell,weight,smoothstep(.53,.69,t))
			elif style==3:width+=.36*exp(-pow((t-.63)*10,2))
		if bone:width+=.24*exp(-pow((t-.90)*14,2))
		# Rounded, blunt crown and heel rather than conical spikes.
		if t>.93:width*=sqrt(maxf(.06,1.0-pow((t-.93)/.071,2)))
		if t<.025:width*=.72+.28*smoothstep(0,.025,t)
		var craftsmanship:float=1.0+(1-quality)*.055*sin(t*PI*3+float(style))
		var rx:float=r*width*craftsmanship;var rz:float=rx*((.84+.10*style) if bamboo else .91 if metal else [.95,.78,.48,.87][style])
		rings.append(Vector3(t*h,rx,rz))
		profile.append([t*h,curve*sin(t*PI)*t,rx,rz])
	var irregularity:float=0.0 if metal or bamboo else .008+(1-quality)*.025+(1-condition)*.014
	var mesh:=G.loft(rings,sides,curve,irregularity,seed_value)
	var vol:float=0
	for j in range(rows):vol+=PI*rings[j].y*rings[j].z*h/rows
	if metal:vol*=.22
	G.mesh_node(root,mesh,"Handle",M.make(body,condition,seed_value,quality),body,vol)
	_build_grip(root,cfg,rings,h,curve,irregularity,grip,sides)
	if bamboo:
		for j in range(1,5):
			var t:float=float(j)/5;var row:Vector3=rings[int(t*rows)]
			var node:=G.mesh_node(root,G.loft([Vector3(row.x-.003,row.y*1.04,row.z*1.04),Vector3(row.x,row.y*1.10,row.z*1.10),Vector3(row.x+.004,row.y*1.04,row.z*1.04)],sides),"BambooNode"+str(j),M.make(body,condition,seed_value,quality),body)
			node.position.x=curve*sin(t*PI)*t
	if id=="improvised_melee_weapon":
		for at in [.72,.88]:
			var row:Vector3=rings[int(at*rows)];var band:=G.mesh_node(root,G.loft([Vector3(row.x-.009,row.y+.002,row.z+.002),Vector3(row.x+.009,row.y+.002,row.z+.002)],sides),"SeatedReinforcement"+str(at),M.make("iron",condition,seed_value,quality),"iron",TAU*row.y*.018*.002)
			band.position.x=curve*sin(at*PI)*at
	root.set_meta("handle_profile",profile)
	root.set_meta("handle_cross_power",2.0)
	root.set_meta("handle_irregularity",irregularity)
	root.set_meta("handle_seed",seed_value)
	root.set_meta("grip_shell_thickness",.0015)
	root.set_meta("seed_style",["rounded_knob","long_taper","flattened_crown","root_shoulder"][style])
	root.set_meta("construction_family","nodal_culm" if bamboo else "formed_metal" if metal else "anatomical_bone" if bone else "continuous_carved_wood")

	_metric_uvs(root)

static func _grip_surface(rings:Array,h:float,curve:float,irregularity:float,seed_value:int,y:float,a:float,offset:float)->Vector3:
	var u:float=clampf(y/h*(rings.size()-1),0,rings.size()-1);var k:int=mini(int(u),rings.size()-2)
	var row:Vector3=rings[k].lerp(rings[k+1],u-k);var t:float=y/h
	var uneven:float=1.0+irregularity*(sin(a*3+t*5+seed_value*.13)*.6+cos(a*5-t*3)*.4)
	return Vector3(cos(a)*(row.y*uneven+offset)+curve*sin(t*PI)*t,y,sin(a)*(row.z*uneven+offset))
static func _build_grip(root:Node3D,cfg:Dictionary,rings:Array,h:float,curve:float,irregularity:float,grip:String,sides:int)->void:
	var group:=Node3D.new();group.name="FittedGrip";root.add_child(group)
	group.set_meta("component_id","grip")
	var start:float=h*.055;var end:float=h*clampf(float(cfg.parameters.get("grip_length",.28)),.18,.36)
	var span:float=end-start;var seed_value:int=int(cfg.seed);var material=M.make(grip,float(cfg.condition),seed_value,float(cfg.quality))
	var fiber:bool=AX.is_fiber(grip) or M.canonical_id(grip)=="plant_fiber";var rubber:bool=M.canonical_id(grip) in ["natural_rubber","flexible_polymer"]
	group.set_meta("construction_family","wound_cord" if fiber else "molded_rubber" if rubber else "seamed_hide" if AX.is_leather(grip) else "sewn_fabric")
	group.set_meta("coverage_length_m",span)
	if fiber:
		var turns:int=clampi(roundi(span/.006),8,48);var radius:float=span/turns*.53
		var resolution:int=[10,12,16][clampi(int(cfg.get("lod",1)),0,2)];var path:Array=[]
		for j in range(turns*resolution+1):
			var t:float=float(j)/(turns*resolution);var a:float=t*TAU*turns
			path.append(_grip_surface(rings,h,curve,irregularity,seed_value,lerpf(start,end,t),a,radius*.70))
		var cord=G.mesh_node(group,G.tube(path,radius,6),"ContinuousCord",material,grip)
		cord.set_meta("contact_path",path);cord.set_meta("cord_radius",radius)
	else:
		# Closed shallow shell follows the body's actual radial variation. Its
		# thickness, not its enclosed wooden core, supplies the mass estimate.
		var rows:Array=[]
		for j in range(25):
			var y:float=lerpf(start,end,float(j)/24);var u:float=y/h*(rings.size()-1);var k:int=mini(int(u),rings.size()-2);var row:Vector3=rings[k].lerp(rings[k+1],u-k)
			var offset:float=.0016
			if rubber:offset+=.0007*pow(maxf(0,cos(float(j)/24*TAU*6)),4)
			rows.append(Vector3(y,row.y+offset,row.z+offset))
		var mesh=G.loft(rows,sides);var arrays=mesh.surface_get_arrays(0);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
		for j in vertices.size():
			var t:float=vertices[j].y/h;vertices[j].x+=curve*sin(t*PI)*t
		arrays[Mesh.ARRAY_VERTEX]=vertices;var shaped:=ArrayMesh.new();shaped.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);var st:=SurfaceTool.new();st.create_from(shaped,0);st.generate_normals();st.generate_tangents()
		G.mesh_node(group,st.commit(),"MoldedSleeve" if rubber else "BroadWrap",material,grip,TAU*float(rows[12].y)*span*.0016)
		if not rubber:
			var seam:Array=[]
			for j in range(25):seam.append(_grip_surface(rings,h,curve,0,seed_value,lerpf(start,end,float(j)/24),PI*.5,.0021))
			G.mesh_node(group,G.tube(seam,.0007,6),"BoundSeam",material,grip)
	group.set_meta("grip_span",[start,end])

static func _salvaged(root:Node3D,cfg:Dictionary)->void:
	var p:Dictionary=cfg.parameters;var h:float=float(p.get("length",.65));var r:float=float(p.get("thickness",.028))*.5
	var mid:String=str(cfg.materials.get("body","hardwood"));var metal:bool=AX.is_metal(mid)
	var rng:=RandomNumberGenerator.new();rng.seed=int(cfg.seed)+4013
	var width:float=float(p.get("salvage_width",1.0));var style:int=posmod(int(cfg.seed),3);var bend:float=float(p.get("curvature",0))*.35
	var rings:Array=[];var centers:Array=[];var profile:Array=[];var sides:int=20;var rows:int=36
	for j in range(rows+1):
		var t:float=float(j)/rows
		var scale:float=1.0
		if not metal:
			if style==0:scale=1.0+1.15*smoothstep(.25,.47,t)-.35*smoothstep(.86,1,t)
			elif style==1:scale=1.0+.65*exp(-pow((t-.54)*11,2))+.85*smoothstep(.72,.79,t)-.35*smoothstep(.91,1,t)
			else:scale=1.0+1.8*smoothstep(.48,.59,t)-.55*smoothstep(.86,1,t)
		else:
			scale=.9+.2*smoothstep(.78,.94,t)
			if style==1:scale+=.65*exp(-pow((t-.84)*9,2))
			elif style==2:scale+=.45*smoothstep(.42,.55,t)
		var rx:float=r*scale*width*(1.25 if not metal else 1.0);var rz:float=r*([.40,.72,.32][style] if not metal else [.36,.62,.85][style])
		if t>.97:rx*=lerpf(1,.80,(t-.97)/.03)
		var cx:float=bend*sin(t*PI)+(.05+.012*style)*smoothstep(.78,1,t) if metal else bend*sin(t*PI)+rng.randf_range(-.001,.001)*(1-float(cfg.quality))
		rings.append(Vector3(t*h,rx,rz));centers.append(cx);profile.append([t*h,cx,rx,rz])
	var mesh:=G.loft(rings,sides,0,0,int(cfg.seed),(2.4 if style==1 else 7.0) if not metal else (2.0 if style==2 else 4.5))
	var a:=mesh.surface_get_arrays(0);var vv:PackedVector3Array=a[Mesh.ARRAY_VERTEX]
	for i in vv.size():
		var row:float=clampf(vv[i].y/h*rows,0,rows);var k:int=mini(int(row),rows-1);vv[i].x+=lerpf(centers[k],centers[k+1],row-k)
	a[Mesh.ARRAY_VERTEX]=vv;var shaped:=ArrayMesh.new();shaped.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
	var st:=SurfaceTool.new();st.create_from(shaped,0);st.generate_normals();st.generate_tangents()
	G.mesh_node(root,st.commit(),"Handle",M.make(mid,float(cfg.condition),int(cfg.seed),float(cfg.quality)),mid,h*r*r*(2.1 if metal else 4.1)*width)
	# Fitted grip section makes handle material a meaningful separate component.
	var grip_rows:Array=[];var end:int=int(float(p.get("grip_length",.28))*rows)
	for j in range(2,end+1):grip_rows.append(Vector3(rings[j].x,rings[j].y+.002,rings[j].z+.002))
	var grip_mesh:=G.loft(grip_rows,sides,0,0,int(cfg.seed),(2.4 if style==1 else 7.0) if not metal else (2.0 if style==2 else 4.5))
	var grip_arrays:=grip_mesh.surface_get_arrays(0);var grip_points:PackedVector3Array=grip_arrays[Mesh.ARRAY_VERTEX]
	for i in grip_points.size():
		var row:float=clampf(grip_points[i].y/h*rows,0,rows);var k:int=mini(int(row),rows-1)
		grip_points[i].x+=lerpf(centers[k],centers[k+1],row-k)
	grip_arrays[Mesh.ARRAY_VERTEX]=grip_points
	var fitted_grip:=ArrayMesh.new();fitted_grip.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,grip_arrays)
	var grip_surface:=SurfaceTool.new();grip_surface.create_from(fitted_grip,0);grip_surface.generate_normals();grip_surface.generate_tangents()
	G.mesh_node(root,grip_surface.commit(),"SalvagedGripSleeve",M.make(str(cfg.materials.handle),float(cfg.condition),int(cfg.seed),float(cfg.quality)),str(cfg.materials.handle),h*.25*TAU*r*.002)
	if not metal:
		var at:float=.80-.04*style;var row:int=int(at*rows)
		for side in [-1.0,1.0]:
			var plate:=G.mesh_node(root,G.rounded_box(Vector3(rings[row].y*1.75,h*.15,.0035),.0015),"ReclaimedRepairPlate"+str(side),M.make("iron",float(cfg.condition),int(cfg.seed)),"iron",rings[row].y*1.75*h*.15*.0035)
			plate.position=Vector3(centers[row],h*at,side*(rings[row].z+.0014))
			for yy in [at-.045,at+.045]:
				var bolt:=G.mesh_node(root,G.loft([Vector3(-.001,.0038,.0038),Vector3(.002,.0045,.0045)],12),"SeatedRivet"+str(root.get_child_count()),M.make("iron",float(cfg.condition),int(cfg.seed)),"iron")
				bolt.rotation.x=side*PI*.5;bolt.position=Vector3(centers[row],h*yy,side*(rings[row].z+.004))
	else:
		var collar:=G.mesh_node(root,G.loft([Vector3(h*.77,r*width*1.12,r*.44),Vector3(h*.80,r*width*1.12,r*.44)],20,0,0,0,4.0),"FormerToolSocket",M.make(mid,float(cfg.condition),int(cfg.seed),float(cfg.quality)),mid)
	root.set_meta("handle_profile",profile)
	root.set_meta("handle_cross_power",(2.4 if style==1 else 7.0) if not metal else (2.0 if style==2 else 4.5))
	root.set_meta("handle_irregularity",0.0)
	root.set_meta("handle_seed",int(cfg.seed))
	root.set_meta("grip_shell_thickness",.002)
	root.set_meta("seed_style",style)
	root.set_meta("construction_family",["salvaged_pry_bar","former_heavy_tool_stock","reclaimed_metal_tube"][style] if metal else ["broken_structural_timber","turned_furniture_leg","flattened_reclaimed_board"][style])

static func _metric_uvs(root:Node3D)->void:
	for node in root.find_children("*","MeshInstance3D",true,false):
		var result:=ArrayMesh.new()
		for surface in node.mesh.get_surface_count():
			var arrays=node.mesh.surface_get_arrays(surface);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV]
			var box:AABB=node.mesh.get_aabb();var perimeter:float=PI*(box.size.x+box.size.z)*.5
			for i in vertices.size():
				if absf(normals[i].y)>.85:uv[i]=Vector2(vertices[i].x,vertices[i].z)
				else:uv[i]=Vector2(uv[i].x*perimeter,vertices[i].y)
			arrays[Mesh.ARRAY_TEX_UV]=uv
			var one:=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
			var st:=SurfaceTool.new();st.create_from(one,0);st.generate_tangents();st.commit(result)
			node.set_meta("uv_units","metres")
		node.mesh=result
