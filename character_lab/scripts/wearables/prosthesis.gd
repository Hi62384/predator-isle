extends RefCounted
## Optional original mechanical below-knee replacement. Original skin data stays
## intact; only display indices are masked, and shared skeleton binds drive parts.
const W=preload('res://character_lab/scripts/wearables/wearables.gd')
static var topology:Dictionary={}
static func get_controls()->Array:
	return [
		{'id':'prosthesis.side','label':'Lower-leg replacement','group':'Prosthetics','type':'enum','options':['None','Left','Right','Both'],'default':'None'},
		{'id':'prosthesis.style','label':'Design','group':'Prosthetics','type':'enum','options':['Pylon','Wooden peg','Running blade','Anatomical shell','Articulated mechanical'],'default':'Pylon'},
		{'id':'prosthesis.socket_length','label':'Socket coverage','group':'Prosthetics','type':'float','min':.28,'max':.58,'step':.01,'default':.45},
		{'id':'prosthesis.support_width','label':'Support thickness','group':'Prosthetics','type':'float','min':.65,'max':1.5,'step':.025,'default':1.},
		{'id':'prosthesis.foot_length','label':'Foot length','group':'Prosthetics','type':'float','min':.8,'max':1.2,'step':.025,'default':1.},
		{'id':'prosthesis.blade_curve','label':'Blade curve','group':'Prosthetics','type':'float','min':.7,'max':1.35,'step':.025,'default':1.},
		{'id':'prosthesis.wood_color','label':'Wood color','group':'Prosthetics','type':'color','default':'#7c4926'},
		{'id':'prosthesis.roughness','label':'Surface roughness','group':'Prosthetics','type':'float','min':.2,'max':1.,'step':.025,'default':.57},
		{'id':'prosthesis.shell_color','label':'Socket color','group':'Prosthetics','type':'color','default':'#30353c'},
		{'id':'prosthesis.metal_color','label':'Pylon metal','group':'Prosthetics','type':'color','default':'#9b8b71'}]
static func enabled(config:Dictionary)->bool:return str(config.get('prosthesis',{}).get('side','None'))!='None'
static func sides(config:Dictionary)->Array:
	return {'None':[],'Left':['L'],'Right':['R'],'Both':['L','R']}.get(str(config.get('prosthesis',{}).get('side','None')),[])
static func update_materials(character:Node3D,config:Dictionary)->void:
	var root=character.get_node_or_null('GeneratedProstheses')
	if root==null:return
	var c:Dictionary=config.get('prosthesis',{})
	for node in root.find_children('*','MeshInstance3D',true,false):
		var mat=node.material_override
		if mat is StandardMaterial3D:
			if mat.resource_name=='ProsthesisShell':mat.albedo_color=Color(str(c.get('shell_color','#30353c')))
			if mat.resource_name=='ProsthesisMetal':mat.albedo_color=Color(str(c.get('metal_color','#9b8b71')))
			if mat.resource_name=='ProsthesisWood':mat.albedo_color=Color(str(c.get('wood_color','#7c4926')))
			if mat.resource_name in ['ProsthesisShell','ProsthesisWood','ProsthesisCarbon']:mat.roughness=float(c.get('roughness',.57))
static func hidden_point(character:Node3D,p:Vector3)->bool:
	for region in character.get_meta('prosthesis_regions',[]):
		if p.x*region.sign>0. and p.y<region.cut and (not region.has('bounds') or (region.bounds as AABB).has_point(p)):return true
	return false
static func refresh(character:Node3D,config:Dictionary,fit_points:PackedVector3Array=PackedVector3Array())->void:
	if not character.has_meta('anatomy'):return
	if not enabled(config) and character.get_meta('prosthesis_regions',[]).is_empty():return
	var info:Dictionary=character.get_meta('anatomy');var body:MeshInstance3D=info.body
	var old=character.get_node_or_null('GeneratedProstheses')
	if old:old.free()
	var root=Node3D.new();root.name='GeneratedProstheses';character.add_child(root)
	var regions=[];var points:PackedVector3Array=info.arrays[Mesh.ARRAY_VERTEX]
	var hidden=PackedByteArray();hidden.resize(points.size())
	var c:Dictionary=config.get('prosthesis',{})
	var shell=W._material(Color(str(c.get('shell_color','#30353c'))),.15,.57);shell.resource_name='ProsthesisShell'
	var metal=W._material(Color(str(c.get('metal_color','#9b8b71'))),.8,.32);metal.resource_name='ProsthesisMetal'
	var rubber=W._material(Color('#191c20'),.0,.88)
	var style=str(c.get('style','Pylon'));var support_width=float(c.get('support_width',1.));var socket_length=float(c.get('socket_length',.45))
	shell.roughness=float(c.get('roughness',.57))
	var wood=W._material(Color(str(c.get('wood_color','#7c4926'))),0.,float(c.get('roughness',.57)));wood.resource_name='ProsthesisWood';wood.albedo_texture=load('res://character_lab/assets/wearables/prosthesis_wood.png')
	var carbon=W._material(Color('#252a2d'),.15,float(c.get('roughness',.57)));carbon.resource_name='ProsthesisCarbon';carbon.albedo_texture=load('res://character_lab/assets/wearables/prosthesis_carbon.png')
	for side in sides(config):
		var knee:Vector3=info.landmarks['lowerleg01.'+side];var ankle:Vector3=info.landmarks['foot.'+side]
		var length=maxf(.08,knee.distance_to(ankle));var sign_=1. if side=='L' else -1.
		var cut=lerpf(knee.y,ankle.y,.12)
		var shin=W._bind_index(body,'lowerleg01.'+side);var foot=W._bind_index(body,'foot.'+side)
		var leg_binds={}
		for i in body.skin.get_bind_count():
			var name_=str(body.skin.get_bind_name(i))
			if name_=='':
				var sk:Skeleton3D=body.get_node(body.skeleton);name_=sk.get_bone_name(body.skin.get_bind_bone(i))
			if name_.ends_with('.'+side) and (name_.begins_with('lowerleg') or name_.begins_with('foot') or name_.begins_with('toe')):leg_binds[i]=true
		var bones:PackedInt32Array=info.arrays[Mesh.ARRAY_BONES];var weights:PackedFloat32Array=info.arrays[Mesh.ARRAY_WEIGHTS]
		var foot_min=Vector3(INF,INF,INF);var foot_max=Vector3(-INF,-INF,-INF)
		if topology.is_empty():topology=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/prosthesis_support.json'))
		var authored={}
		var topology_matches=int(topology.get('vertex_count',-1))==points.size()
		if topology_matches:
			for vertex in topology.get(side,[]):authored[int(vertex)]=true
		var region_min=Vector3(INF,INF,INF);var region_max=Vector3(-INF,-INF,-INF)
		for i in points.size():
			var influence=0.
			for j in 4:
				if leg_binds.has(bones[i*4+j]):influence+=weights[i*4+j]
			# An index mask is not sufficient proof of anatomical membership: the
			# current mesh must also be on this lower leg, below its current knee,
			# and bound to its shin/foot/toes. Never cut torso/thigh skin if an old
			# or remapped topology table reaches the display path.
			var lower_leg=points[i].x*sign_>0. and points[i].y<cut and influence>.35
			if lower_leg and (authored.has(i) or not topology_matches):
				hidden[i]=1;region_min=region_min.min(points[i]);region_max=region_max.max(points[i])
			if influence>.45 and points[i].y<ankle.y+length*.035:
				foot_min=foot_min.min(points[i]);foot_max=foot_max.max(points[i])
		if is_finite(region_min.x):regions.append({'sign':sign_,'cut':cut,'bounds':AABB(region_min,region_max-region_min).grow(length*.04)})
		var rings=[]
		for sample in [.025,.07,.14,.27,.40,.45]:
			var t=lerpf(.025,socket_length,(sample-.025)/.425)
			var center=knee.lerp(ankle,t);var rx=length*.075;var rz=length*.075
			for p in (fit_points if not fit_points.is_empty() else points):
				if p.x*sign_>0. and absf(p.y-center.y)<length*.035 and absf(p.x-center.x)<length*.6:
					rx=maxf(rx,absf(p.x-center.x));rz=maxf(rz,absf(p.z-center.z))
			rings.append({'center':center,'rx':rx+length*.018,'rz':rz+length*.018})
		W._add_mesh(root,body,_loft(rings,shin,true),'Socket_'+side,shell)
		var lip=rings.slice(0,2)
		for ring in lip:ring.rx+=length*.007;ring.rz+=length*.007
		W._add_mesh(root,body,_loft(lip,shin,false),'SocketRim_'+side,rubber)
		var lower:Vector3=rings[-1].center;var joint=ankle+Vector3(0,length*.035,0)
		var ground=foot_min.y if is_finite(foot_min.y) else ankle.y-length*.15
		if style=='Wooden peg':
			var peg=[]
			for t in [0.,.10,.35,.72,1.]:peg.append({'center':lower.lerp(Vector3(ankle.x,ground+length*.02,ankle.z),t),'rx':length*lerpf(.075,.043,t)*support_width,'rz':length*lerpf(.075,.043,t)*support_width})
			W._add_mesh(root,body,_loft(peg,shin,true),'WoodenPeg_'+side,wood)
			var end:Vector3=peg[-1].center
			W._add_mesh(root,body,_loft([{'center':end+Vector3(0,length*.04,0),'rx':length*.048*support_width,'rz':length*.048*support_width},{'center':Vector3(end.x,ground,end.z),'rx':length*.051*support_width,'rz':length*.051*support_width}],shin,true),'PegTip_'+side,rubber)
		elif style=='Running blade':
			var curve=float(c.get('blade_curve',1.));var toe=foot_max.z if is_finite(foot_max.z) else ankle.z+length*.38
			var path=[]
			for i in 21:
				var t=float(i)/20.;var a=lower;var b=Vector3(ankle.x,ground+length*.20,ankle.z-length*.27*curve);var d=Vector3(ankle.x,ground+length*.015,toe);var cc=Vector3(ankle.x,ground+length*.015,ankle.z+length*.16*curve)
				path.append(a*pow(1.-t,3.)+b*3.*pow(1.-t,2.)*t+cc*3.*(1.-t)*t*t+d*t*t*t)
			W._add_mesh(root,body,_blade(path,length*.16*support_width,length*.018,shin,foot),'CarbonBlade_'+side,carbon)
		elif style=='Anatomical shell':
			var calf=[]
			for fraction in [0.,.20,.43,.66,.84,1.]:
				var t=lerpf(socket_length,1.,fraction)
				var radius=lerpf(length*.115,length*.055,smoothstep(.52,1.,t))*support_width
				calf.append({'center':knee.lerp(ankle,t),'rx':radius,'rz':radius*.87})
			W._add_mesh(root,body,_loft(calf,shin,true),'ContouredShin_'+side,shell)
		else:
			W._add_mesh(root,body,W._tubes([[lower,joint]],length*.045*support_width,shin),'Pylon_'+side,metal)
			for t in [.46,.53,.86,.94]:
				var center=knee.lerp(ankle,t)
				W._add_mesh(root,body,_loft([{'center':center+Vector3(0,length*.016,0),'rx':length*.063,'rz':length*.063},{'center':center-Vector3(0,length*.016,0),'rx':length*.063,'rz':length*.063}],shin,true),'Collar_'+side+'_'+str(t),rubber if t==.53 else metal)
			W._add_mesh(root,body,W._tubes([[joint+Vector3(-length*.08,0,0),joint+Vector3(length*.08,0,0)]],length*.047,foot),'AnkleAxle_'+side,metal)
			if style=='Articulated mechanical':
				for direction in [-1.,1.]:
					var offset=Vector3(direction*length*.075,0,0)
					W._add_mesh(root,body,W._tubes([[lower+offset,joint+offset*.65]],length*.023*support_width,shin),'SideStrut_'+side+'_'+str(direction),metal)
				var guard=[]
				for t in [.46,.52,.68,.80]:guard.append({'center':knee.lerp(ankle,t)+Vector3(0,0,length*.035),'rx':length*.095*support_width,'rz':length*.035})
				W._add_mesh(root,body,_loft(guard,shin,true),'ShinShield_'+side,shell)
		if is_finite(foot_min.x) and style not in ['Wooden peg','Running blade']:
			var width=maxf(.025,(foot_max.x-foot_min.x)*.48);var heel=ankle.z+(foot_min.z-ankle.z)*float(c.get('foot_length',1.));var toe=ankle.z+(foot_max.z-ankle.z)*float(c.get('foot_length',1.))
			W._add_mesh(root,body,W._tubes([[joint,Vector3(ankle.x,ground+length*.09,lerpf(heel,toe,.38)),Vector3(ankle.x,ground+length*.05,lerpf(heel,toe,.65))]],length*.045,foot),'FootKeel_'+side,metal)
			var centers=[]
			for entry in [[0.,.5,.025],[.12,.88,.035],[.35,.95,.05],[.70,1.,.03],[.94,.82,.018],[1.,.35,.014]]:
				centers.append({'center':Vector3(ankle.x,ground+length*entry[2]+length*.015,lerpf(heel,toe,entry[0])),'rx':width*entry[1],'rz':length*entry[2]})
			W._add_mesh(root,body,_loft(centers,foot,true,true),'FootShell_'+side,shell)
			var sole=[]
			for ring in centers:sole.append({'center':Vector3(ring.center.x,ground+length*.012,ring.center.z),'rx':ring.rx*1.025,'rz':length*.012})
			W._add_mesh(root,body,_loft(sole,foot,true,true),'FootSole_'+side,rubber)
	character.set_meta('prosthesis_regions',regions)
	var underwear=character.get_node_or_null('FittedUnderwear')
	var base:PackedInt32Array=underwear.get_meta('projection_template').visible if underwear and underwear.has_meta('projection_template') else info.arrays[Mesh.ARRAY_INDEX]
	var visible=PackedInt32Array()
	for i in range(0,base.size(),3):
		if hidden[base[i]] or hidden[base[i+1]] or hidden[base[i+2]]:continue
		visible.append_array(PackedInt32Array([base[i],base[i+1],base[i+2]]))
	body.set_meta('prosthesis_visible_indices',visible) # Exact pre-clothing base, never the combined mask.
	body.set_meta('underwear_visible_indices',visible)
	var arrays=body.mesh.surface_get_arrays(0)
	if arrays[Mesh.ARRAY_INDEX]!=visible:
		arrays[Mesh.ARRAY_INDEX]=visible
		var mesh=ArrayMesh.new();mesh.blend_shape_mode=body.mesh.blend_shape_mode
		for i in body.mesh.get_blend_shape_count():mesh.add_blend_shape(body.mesh.get_blend_shape_name(i))
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,body.mesh.surface_get_blend_shape_arrays(0));mesh.surface_set_material(0,body.mesh.surface_get_material(0));body.mesh=mesh
static func _loft(rings:Array,bone:int,cap:bool,along_z:bool=false)->ArrayMesh:
	var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES);var count=32
	for r in range(rings.size()-1):
		for i in count:
			for corner in [[r,i],[r+1,i],[r+1,i+1],[r,i],[r+1,i+1],[r,i+1]]:
				var ring:Dictionary=rings[corner[0]];var a=TAU*float(corner[1])/count;var radial=Vector3(cos(a)*ring.rx,0,sin(a)*ring.rz)
				if along_z:radial=Vector3(radial.x,radial.z,0)
				st.set_normal(Vector3(cos(a)/ring.rx,sin(a)/ring.rz,0).normalized() if along_z else Vector3(cos(a)/ring.rx,0,sin(a)/ring.rz).normalized());st.set_bones(PackedInt32Array([bone,0,0,0]));st.set_weights(PackedFloat32Array([1,0,0,0]));st.set_uv(Vector2(float(corner[1])/count,float(corner[0])/(rings.size()-1)));st.add_vertex(ring.center+radial)
	if cap:
		for r in [0,rings.size()-1]:
			for i in count:
				for j in [-1,i,i+1] if r==0 else [-1,i+1,i]:
					var ring:Dictionary=rings[r];var a=TAU*float(j)/count;var radial=Vector3.ZERO if j<0 else Vector3(cos(a)*ring.rx,0,sin(a)*ring.rz)
					if along_z:radial=Vector3(radial.x,radial.z,0)
					st.set_normal((Vector3.FORWARD if r==0 else Vector3.BACK) if along_z else (Vector3.UP if r==0 else Vector3.DOWN));st.set_bones(PackedInt32Array([bone,0,0,0]));st.set_weights(PackedFloat32Array([1,0,0,0]));st.set_uv(Vector2(.5,.5));st.add_vertex(ring.center+radial)
	return st.commit()
static func filter_body_hair(character:Node3D,groom:Node)->void:
	if groom==null:return
	for node in groom.find_children('*','MeshInstance3D',true,false):
		if not node.has_meta('body_hair_region') or node.mesh==null:continue
		var arrays=node.mesh.surface_get_arrays(0)
		if not node.has_meta('prosthesis_original_indices'):
			var original:PackedInt32Array=arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX]!=null else PackedInt32Array()
			if original.is_empty():original=PackedInt32Array(range(arrays[Mesh.ARRAY_VERTEX].size()))
			node.set_meta('prosthesis_original_indices',original)
		var base:PackedInt32Array=node.get_meta('prosthesis_original_indices');var visible=PackedInt32Array();var points:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
		for i in range(0,base.size(),3):
			if hidden_point(character,points[base[i]]) or hidden_point(character,points[base[i+1]]) or hidden_point(character,points[base[i+2]]):continue
			visible.append_array(PackedInt32Array([base[i],base[i+1],base[i+2]]))
		node.visible=not visible.is_empty()
		if visible==arrays[Mesh.ARRAY_INDEX]:continue
		if visible.is_empty():continue
		arrays[Mesh.ARRAY_INDEX]=visible;var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);mesh.surface_set_material(0,node.mesh.surface_get_material(0));node.mesh=mesh

static func _blade(path:Array,width:float,depth:float,shin:int,foot:int)->ArrayMesh:
	var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var section=[Vector2(-.9,-1.),Vector2(.9,-1.),Vector2(1.,-.7),Vector2(1.,.7),Vector2(.9,1.),Vector2(-.9,1.),Vector2(-1.,.7),Vector2(-1.,-.7)]
	for r in range(path.size()-1):
		for i in 8:
			for corner in [[r,i],[r+1,i],[r+1,(i+1)%8],[r,i],[r+1,(i+1)%8],[r,(i+1)%8]]:
				var k=int(corner[0]);var q:Vector2=section[corner[1]];var tangent:Vector3=(path[mini(k+1,path.size()-1)]-path[maxi(0,k-1)]).normalized();var cross=tangent.cross(Vector3.RIGHT).normalized();var blend=smoothstep(.70,.97,float(k)/float(path.size()-1))
				st.set_normal((Vector3.RIGHT*q.x+cross*q.y).normalized());st.set_uv(Vector2(float(corner[1])/8.,float(k)/float(path.size()-1)*3.));st.set_bones(PackedInt32Array([shin,foot,0,0]));st.set_weights(PackedFloat32Array([1.-blend,blend,0.,0.]));st.add_vertex(path[k]+Vector3.RIGHT*q.x*width*.5+cross*q.y*depth*.5)
	for k in [0,path.size()-1]:
		var tangent:Vector3=(path[mini(k+1,path.size()-1)]-path[maxi(0,k-1)]).normalized();var cross=tangent.cross(Vector3.RIGHT).normalized();var bone=shin if k==0 else foot
		for i in 8:
			for corner in [-1,i,(i+1)%8] if k==0 else [-1,(i+1)%8,i]:
				var q=Vector2.ZERO if corner<0 else section[corner]
				st.set_normal(-tangent if k==0 else tangent);st.set_uv(Vector2(.5,.5)+q*.5);st.set_bones(PackedInt32Array([bone,0,0,0]));st.set_weights(PackedFloat32Array([1.,0.,0.,0.]));st.add_vertex(path[k]+Vector3.RIGHT*q.x*width*.5+cross*q.y*depth*.5)

	return st.commit()
