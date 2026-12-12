class_name PredatorLabCharacterWearables
extends RefCounted
## Generated shells inherit exact customized body skin weights and shared Skin binds.
static func get_controls()->Array[Dictionary]:
	return [
		{'id':'accessories.glasses','label':'Eyewear','group':'Accessories','type':'enum','options':['none','round','rectangular','sunglasses','oval','rounded square','cat eye','aviator','wire round','micro round','half rim','frameless','sport'],'default':'none'},
		{'id':'accessories.frame_color','label':'Frame color','group':'Accessories','type':'color','default':'#25272b'},
		{'id':'accessories.glasses_scale','label':'Frame width','group':'Accessories','type':'float','min':0.8,'max':1.3,'step':0.01,'default':1.0},
		{'id':'accessories.glasses_height','label':'Frame height (mm)','group':'Accessories','type':'float','min':-10.,'max':10.,'step':.5,'default':0.},
		{'id':'accessories.glasses_depth','label':'Bridge clearance (mm)','group':'Accessories','type':'float','min':0.,'max':10.,'step':.5,'default':0.},
		{'id':'accessories.frame_thickness','label':'Frame thickness','group':'Accessories','type':'float','min':.6,'max':1.6,'step':.05,'default':1.},
		{'id':'accessories.lens_tint','label':'Lens tint','group':'Accessories','type':'float','min':0.,'max':1.,'step':.02,'default':.1},
		{'id':'accessories.earrings','label':'Earrings','group':'Accessories','type':'enum','options':['none','hoops','studs','huggies','drop','double hoop','bar drop'],'default':'none'},
		{'id':'accessories.earring_side','label':'Earring placement','group':'Accessories','type':'enum','options':['both','left','right'],'default':'both'},
		{'id':'accessories.necklace','label':'Necklace and pendant','group':'Accessories','type':'bool','default':false},
		{'id':'accessories.necklace_style','label':'Necklace design','group':'Accessories','type':'enum','options':['pendant','chain','double chain','choker','dog tag','gem drop'],'default':'pendant'},
		{'id':'accessories.bracelet','label':'Wrist jewelry','group':'Accessories','type':'enum','options':['none','chain','cuff','beads'],'default':'none'},
		{'id':'accessories.ring','label':'Finger jewelry','group':'Accessories','type':'enum','options':['none','band','gem'],'default':'none'},
		{'id':'accessories.jewelry_side','label':'Hand / wrist placement','group':'Accessories','type':'enum','options':['both','left','right'],'default':'both'},
		{'id':'accessories.piercing','label':'Facial piercing','group':'Accessories','type':'enum','options':['none','nose stud','septum','lip ring','brow bar'],'default':'none'},
		{'id':'accessories.hair_accessory','label':'Hair accessory','group':'Accessories','type':'enum','options':['none','barrette','hairpins'],'default':'none'},
		{'id':'accessories.gem_color','label':'Gem color','group':'Accessories','type':'color','default':'#356d88'},
		{'id':'accessories.metal_color','label':'Jewelry metal','group':'Accessories','type':'color','default':'#b7a16b'}]
static func has_accessories(config:Dictionary)->bool:
	var a:Dictionary=config.get('accessories',{})
	if bool(a.get('necklace',false)):return true
	for key in ['glasses','earrings','bracelet','ring','piercing','hair_accessory']:
		if str(a.get(key,'none'))!='none':return true
	return false
static func build(character:Node3D,config:Dictionary)->Node3D:
	var root:=Node3D.new();root.name='FittedWearables'
	character.add_child(root)
	if not has_accessories(config):return root
	var body:MeshInstance3D=_find_body(character)
	if body==null:return root
	var anatomy:Dictionary=character.get_meta('anatomy',{})
	var arr:Array=(anatomy.arrays if anatomy.has('arrays') else body.mesh.surface_get_arrays(0)).duplicate()
	root.set_meta('anchor_surface',arr);root.set_meta('anchor_query',character.get_meta('accessory_query') if character.has_meta('accessory_query') else load('res://character_lab/scripts/surface_query.gd').for_arrays(arr,hash(arr[Mesh.ARRAY_VERTEX])))
	if body.has_meta('full_indices'):arr[Mesh.ARRAY_INDEX]=body.get_meta('full_indices')
	var vertices:PackedVector3Array=arr[Mesh.ARRAY_VERTEX]
	var eyes:MeshInstance3D=character.find_child('Eyes',true,false) as MeshInstance3D
	var eye_centers:Array[Vector3]=[Vector3(-0.032,1.568,0.132),Vector3(0.032,1.568,0.132)]
	if eyes!=null:
		var ev:PackedVector3Array=eyes.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
		for side in 2:
			var sum:=Vector3.ZERO;var count:int=0
			for v in ev:
				if (v.x<0)==(side==0):sum+=v;count+=1
			if count>0:eye_centers[side]=sum/float(count)
	var ey:float=(eye_centers[0].y+eye_centers[1].y)*0.5
	var height:float=0.0
	for p in vertices:height=maxf(height,p.y)
	var head_width:float=0.0;var head_back:float=0.0;var neck_width:float=0.0
	for p in vertices:
		if p.y>ey-0.045:head_width=maxf(head_width,absf(p.x));head_back=minf(head_back,p.z)
		if p.y>ey-0.16 and p.y<ey-0.12:neck_width=maxf(neck_width,absf(p.x))
	var head_bone:int=_bind_index(body,'head')
	var neck_bone:int=_bind_index(body,'neck01')
	var a:Dictionary=config.get('accessories',{})
	var e:Dictionary=config.get('equipment',{})
	var frame:=_material(Color(str(a.get('frame_color','#25272b'))),0.55,0.3)
	var jewel:=_material(Color(str(a.get('metal_color','#b7a16b'))),0.85,0.22);jewel.resource_name='AccessoryMetal'
	var eyewear:String=str(a.get('glasses','none'))
	load('res://character_lab/scripts/wearables/eyewear.gd').build(root,body,a,eye_centers,head_bone)
	var ear_style:String=str(a.get('earrings','none'))
	if ear_style!='none':
		for side in 2:
			var side_name:String='left' if side==1 else 'right'
			if str(a.get('earring_side','both')) not in ['both',side_name]:continue
			var sgn:float=-1 if side==0 else 1
			var anchor:=Vector3(sgn*head_width,ey-0.05,0.005)
			var best:float=INF
			for p in vertices:
				if p.x*sgn>head_width*0.8 and p.y<ey-0.025 and p.y>ey-0.075:
					var d:float=p.distance_squared_to(anchor)
					if d<best:best=d;anchor=p
			anchor.x+=sgn*0.002
			var ring:PackedVector3Array=[]
			var rad:float=.0028 if ear_style in ['drop','bar drop'] else .006 if ear_style=='huggies' else .010
			if ear_style=='studs':
				_add_mesh(root,body,_ellipsoid(anchor,Vector3.ONE*.0027,head_bone),'EarStud'+str(side),jewel);continue
			for i in 33:
				var t:float=float(i)/32*TAU;ring.append(anchor+Vector3(cos(t)*rad,sin(t)*rad-rad,0.002))
			_add_mesh(root,body,_tubes([ring],0.0012,head_bone),'Earring'+str(side),jewel)
			if ear_style=='double hoop':
				var second=PackedVector3Array()
				for p in ring:second.append(anchor+(p-anchor)*.65+Vector3(0,-.011,0))
				_add_mesh(root,body,_tubes([second],.001,head_bone),'SecondHoop'+str(side),jewel)
			if ear_style in ['drop','bar drop']:
				var end=anchor+Vector3(0,-.04,.003);_add_mesh(root,body,_tubes([PackedVector3Array([anchor,end])],.0008,head_bone),'EarDropChain'+str(side),jewel)
				_add_mesh(root,body,_ellipsoid(end,Vector3(.003,.007,.003) if ear_style=='drop' else Vector3(.0015,.01,.0015),head_bone),'EarDrop'+str(side),jewel)
	if bool(a.get('necklace',false)):
		var path:PackedVector3Array=[]
		var design=str(a.get('necklace_style','pendant'))
		var ny:float=ey-(.11 if design=='choker' else .13)
		var nw:float=maxf(neck_width,0.055)
		for i in 65:
			var t:float=float(i)/64*TAU
			var yy:float=ny-maxf(0,sin(t))*(.008 if design=='choker' else .045)
			path.append(_radial_surface(vertices,t,yy,0.009))
		_add_mesh(root,body,_tubes([path],0.0018,neck_bone),'Necklace',jewel)
		var anchor:Vector3=_radial_surface(vertices,PI*0.5,ny-0.045,0.016)
		var pendant:PackedVector3Array=[anchor+Vector3(-0.008,0,0),anchor+Vector3(0,-0.022,0.005),anchor+Vector3(0.008,0,0),anchor+Vector3(0,0.007,-0.002),anchor+Vector3(-0.008,0,0)]
		if design in ['pendant','gem drop']:
			var pendant_material=jewel
			if design=='gem drop':pendant_material=_material(Color(str(a.get('gem_color','#356d88'))),.1,.18);pendant_material.resource_name='AccessoryGem'
			_add_mesh(root,body,_ellipsoid(anchor+Vector3(0,-.012,0),Vector3(.007,.014,.003),neck_bone),'Pendant',pendant_material)
		if design=='dog tag':_add_mesh(root,body,_rounded_plate(anchor+Vector3(0,-.012,0),Vector2(.008,.014),neck_bone),'DogTag',jewel)
		if design=='double chain':
			var second=PackedVector3Array()
			for p in path:second.append(p+Vector3(0,-.015,.003))
			_add_mesh(root,body,_tubes([second],.0013,neck_bone),'SecondChain',jewel)
	load('res://character_lab/scripts/wearables/jewelry.gd').add(root,body,a,ey,head_bone,jewel)
	return root
static func _find_body(root:Node)->MeshInstance3D:
	for n in root.find_children('*','MeshInstance3D',true,false):
		if str(n.name).to_lower() in ['body','bodymesh']:return n
	return null
static func _bind_index(body:MeshInstance3D,term:String)->int:
	if body.skin==null:return 0
	for i in body.skin.get_bind_count():
		if str(body.skin.get_bind_name(i))==term:return i
	var skeleton:Skeleton3D=body.get_node_or_null(body.skeleton) as Skeleton3D
	if skeleton!=null:
		var target:int=skeleton.find_bone(term)
		for i in body.skin.get_bind_count():
			if body.skin.get_bind_bone(i)==target:return i
	return 0
static func _add_mesh(root:Node3D,body:MeshInstance3D,mesh:ArrayMesh,title:String,mat:Material)->void:
	if mesh.get_surface_count()==0:return
	var arrays:Array=mesh.surface_get_arrays(0);var dynamic=ArrayMesh.new();dynamic.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,[],{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE)
	var mi:=MeshInstance3D.new();mi.name=title;mi.mesh=dynamic;mi.skin=body.skin;mi.material_override=mat
	root.add_child(mi)
	var sk:Node=body.get_node_or_null(body.skeleton)
	if sk!=null:mi.skeleton=mi.get_path_to(sk)
	mi.transform=body.transform
	if root.has_meta('anchor_query') and sk is Skeleton3D:
		var points:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var refs=PackedInt32Array();var weights=PackedFloat32Array();var binding=int(arrays[Mesh.ARRAY_BONES][0]);var bone=int(body.skin.get_bind_bone(binding));var name_=str(body.skin.get_bind_name(binding))
		if name_!='':bone=sk.find_bone(name_)
		var center:Vector3=sk.get_bone_global_rest(bone).origin if bone>=0 else Vector3(0,1.5,0)
		if name_=='head':center+=Vector3(0,.08,0)
		for point in points:
			var direction=(point-center).normalized()
			if direction.length_squared()<.1:direction=Vector3.BACK
			var hit=load('res://character_lab/scripts/surface_query.gd').project(root.get_meta('anchor_query'),point,direction,.15)
			if hit.is_empty():refs.append_array(PackedInt32Array([0,0,0]));weights.append_array(PackedFloat32Array([0.,0.,0.]));continue
			var anchor=load('res://character_lab/scripts/markings/paint_layers.gd').anchor(root.get_meta('anchor_surface'),hit);refs.append_array(PackedInt32Array(anchor.refs));weights.append_array(PackedFloat32Array(anchor.weights))
		mi.set_meta('root_vertex_indices',refs);mi.set_meta('root_vertex_weights',weights);mi.set_meta('groom_base_arrays',arrays)
static func _material(color:Color,metal:float,rough:float)->StandardMaterial3D:
	var mat:=StandardMaterial3D.new();mat.albedo_color=color;mat.metallic=metal;mat.roughness=rough;mat.cull_mode=BaseMaterial3D.CULL_DISABLED;return mat
static func _tubes(paths:Array,radius:float,bone:int)->ArrayMesh:
	var st:=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for path in paths:
		for i in range(path.size()-1):
			var a:Vector3=path[i];var b:Vector3=path[i+1]
			var tangent:Vector3=(b-a).normalized();var axis:Vector3=tangent.cross(Vector3.FORWARD).normalized()
			if axis.length()<0.1:axis=tangent.cross(Vector3.UP).normalized()
			var other:Vector3=tangent.cross(axis).normalized()
			for j in 10:
				var t0:float=TAU*j/10;var t1:float=TAU*(j+1)/10
				var n0:Vector3=axis*cos(t0)+other*sin(t0);var n1:Vector3=axis*cos(t1)+other*sin(t1)
				for data in [[a+n0*radius,n0],[a+n1*radius,n1],[b+n1*radius,n1],[a+n0*radius,n0],[b+n1*radius,n1],[b+n0*radius,n0]]:
					st.set_normal(data[1]);st.set_bones(PackedInt32Array([bone,0,0,0]));st.set_weights(PackedFloat32Array([1,0,0,0]));st.add_vertex(data[0])
	return st.commit()
static func _disc(center:Vector3,rx:float,ry:float,bone:int)->ArrayMesh:
	var st:=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for i in 32:
		for v in [center,center+Vector3(cos(TAU*i/32)*rx,sin(TAU*i/32)*ry,0),center+Vector3(cos(TAU*(i+1)/32)*rx,sin(TAU*(i+1)/32)*ry,0)]:
			st.set_normal(Vector3.BACK);st.set_bones(PackedInt32Array([bone,0,0,0]));st.set_weights(PackedFloat32Array([1,0,0,0]));st.add_vertex(v)
	return st.commit()
static func _shell(arr:Array,region:String,height:float,ey:float,clearance:float)->ArrayMesh:
	var ranges:Array=[]
	match region:
		'torso':ranges=[[0.56*height,0.84*height,-0.235,0.235]]
		'limbs':ranges=[[0.16*height,0.48*height,-0.3,0.3],[0.58*height,0.76*height,0.25,0.44],[0.58*height,0.76*height,-0.44,-0.25]]
		'boots':ranges=[[0,0.14*height,-0.4,0.4]]
		'belt':ranges=[[0.535*height,0.56*height,-0.23,0.23]]
		'cap':ranges=[[ey+0.035,height+0.1,-0.3,0.3]]
		'headband':ranges=[[ey+0.025,ey+0.047,-0.3,0.3]]
	var vertices:PackedVector3Array=arr[Mesh.ARRAY_VERTEX];var indices:PackedInt32Array=arr[Mesh.ARRAY_INDEX]
	var st:=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES);var count:int=0
	for r in ranges:
		for i in range(0,indices.size(),3):
			var polygon:Array=[]
			for j in 3:polygon.append(_vertex_data(arr,indices[i+j]))
			polygon=_clip(polygon,1,float(r[0]),true);polygon=_clip(polygon,1,float(r[1]),false)
			polygon=_clip(polygon,0,float(r[2]),true);polygon=_clip(polygon,0,float(r[3]),false)
			if polygon.size()<3:continue
			for j in range(1,polygon.size()-1):
				for v in [polygon[0],polygon[j],polygon[j+1]]:
					_emit(st,v,v.p+v.n*clearance);count+=1
	if count==0:return ArrayMesh.new()
	return st.commit()
static func _vertex_data(arr:Array,i:int)->Dictionary:
	var v:Dictionary={'p':arr[Mesh.ARRAY_VERTEX][i],'n':arr[Mesh.ARRAY_NORMAL][i],'uv':arr[Mesh.ARRAY_TEX_UV][i],'b':PackedInt32Array([0,0,0,0]),'w':PackedFloat32Array([1,0,0,0])}
	if arr[Mesh.ARRAY_BONES]!=null and arr[Mesh.ARRAY_BONES].size()>=i*4+4:
		v.b=arr[Mesh.ARRAY_BONES].slice(i*4,i*4+4);v.w=arr[Mesh.ARRAY_WEIGHTS].slice(i*4,i*4+4)
	return v
static func _clip(poly:Array,axis:int,bound:float,above:bool)->Array:
	if poly.is_empty():return []
	var result:Array=[]
	for i in poly.size():
		var a:Dictionary=poly[i];var b:Dictionary=poly[(i+1)%poly.size()]
		var ina:bool=a.p[axis]>=bound if above else a.p[axis]<=bound
		var inb:bool=b.p[axis]>=bound if above else b.p[axis]<=bound
		if ina:result.append(a)
		if ina!=inb:
			var t:float=(bound-a.p[axis])/(b.p[axis]-a.p[axis]);var blends:Dictionary={}
			for k in 4:
				blends[a.b[k]]=float(blends.get(a.b[k],0))+a.w[k]*(1-t)
				blends[b.b[k]]=float(blends.get(b.b[k],0))+b.w[k]*t
			var keys:Array=blends.keys();keys.sort_custom(func(x,y):return blends[x]>blends[y])
			var bones:=PackedInt32Array([0,0,0,0]);var weights:=PackedFloat32Array([0,0,0,0]);var total:float=0
			for k in mini(4,keys.size()):bones[k]=keys[k];weights[k]=blends[keys[k]];total+=weights[k]
			for k in 4:weights[k]/=maxf(total,0.0001)
			result.append({'p':a.p.lerp(b.p,t),'n':a.n.lerp(b.n,t).normalized(),'uv':a.uv.lerp(b.uv,t),'b':bones,'w':weights})
	return result
static func _emit(st:SurfaceTool,v:Dictionary,p:Vector3)->void:
	st.set_normal(v.n);st.set_uv(v.uv);st.set_bones(v.b);st.set_weights(v.w);st.add_vertex(p)
static func _radial_surface(vertices:PackedVector3Array,angle:float,y:float,offset:float)->Vector3:
	var direction:=Vector2(cos(angle),sin(angle));var best:float=INF;var result:=Vector3(direction.x*0.07,y,direction.y*0.07)
	for p in vertices:
		if absf(p.y-y)>0.025 or absf(p.x)>0.22:continue
		var radial:=Vector2(p.x,p.z-0.015)
		var score:float=(1.0-direction.dot(radial.normalized()))*0.3+absf(p.y-y)*4
		if score<best:best=score;result=p
	return Vector3(result.x+direction.x*offset,y,result.z+direction.y*offset)

static func _ellipsoid(center:Vector3,radius:Vector3,bone:int)->ArrayMesh:
	var shape=SphereMesh.new();shape.radius=1.;shape.height=2.;shape.radial_segments=12;shape.rings=6;var arrays=shape.surface_get_arrays(0);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var bones=PackedInt32Array();var weights=PackedFloat32Array()
	for i in vertices.size():vertices[i]=center+vertices[i]*radius;normals[i]=(normals[i]/radius).normalized();bones.append_array(PackedInt32Array([bone,0,0,0]));weights.append_array(PackedFloat32Array([1,0,0,0]))
	arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals;arrays[Mesh.ARRAY_BONES]=bones;arrays[Mesh.ARRAY_WEIGHTS]=weights;var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);return mesh

static func update_materials(root:Node,config:Dictionary)->void:
	if root==null:return
	var a:Dictionary=config.get('accessories',{})
	for node in root.find_children('*','MeshInstance3D',true,false):
		var material=node.material_override
		if not material is StandardMaterial3D:continue
		match material.resource_name:
			'AccessoryFrame':material.albedo_color=Color(str(a.get('frame_color','#25272b')))
			'AccessoryMetal':material.albedo_color=Color(str(a.get('metal_color','#b7a16b')))
			'AccessoryGem':material.albedo_color=Color(str(a.get('gem_color','#356d88')))
			'AccessoryLens':
				var tint=float(a.get('lens_tint',.1))
				if a.get('glasses','none') in ['sunglasses','aviator','sport']:tint=maxf(tint,.65)
				material.albedo_color=Color(.68-tint*.61,.76-tint*.68,.8-tint*.7,.045+tint*.82)

static func _rounded_plate(center:Vector3,size_:Vector2,bone:int)->ArrayMesh:
	var surface=SurfaceTool.new();surface.begin(Mesh.PRIMITIVE_TRIANGLES)
	for face in [-1.,1.]:
		for i in 48:
			var points=[]
			for j in [i,i+1]:
				var angle=TAU*j/48.;points.append(center+Vector3(signf(cos(angle))*pow(absf(cos(angle)),.35)*size_.x,signf(sin(angle))*pow(absf(sin(angle)),.35)*size_.y,face*.001))
			for point in [center+Vector3(0,0,face*.001),points[1] if face>0. else points[0],points[0] if face>0. else points[1]]:
				surface.set_normal(Vector3(0,0,face));surface.set_bones(PackedInt32Array([bone,0,0,0]));surface.set_weights(PackedFloat32Array([1,0,0,0]));surface.add_vertex(point)
	return surface.commit()
