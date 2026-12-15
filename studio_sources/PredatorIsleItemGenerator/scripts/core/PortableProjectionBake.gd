extends RefCounted
## Export-only local-space triplanar PBR bake. Never modifies a live item.
## Axis projections and vertex blend weights match Godot 4.6 BaseMaterial3D
## (scene/resources/material.cpp, MIT). The bounded atlas is a sampled
## approximation; exact native shader filtering is retained in scene exports.
const MAX_PIXELS:int=2097152
const SURFACE_PIXELS:int=393216
const MAX_SIDE:int=2048
const PADDING:int=2
const SLOTS:Array[int]=[BaseMaterial3D.TEXTURE_ALBEDO,BaseMaterial3D.TEXTURE_ROUGHNESS,BaseMaterial3D.TEXTURE_METALLIC,BaseMaterial3D.TEXTURE_NORMAL]

static func weights(n:Vector3,sharpness:float)->Vector3:
	var w:=Vector3(pow(absf(n.x),sharpness),pow(absf(n.y),sharpness),pow(absf(n.z),sharpness))
	return w/maxf(.000001,w.x+w.y+w.z)

static func _sample(img:Image,uv:Vector2,srgb:bool,repeat:bool)->Color:
	var w:int=img.get_width();var h:int=img.get_height()
	var px:float=uv.x*w-.5;var py:float=uv.y*h-.5
	var x:int=floori(px);var y:int=floori(py)
	var u:float=px-x;var v:float=py-y
	var x0:int=posmod(x,w) if repeat else clampi(x,0,w-1)
	var x1:int=posmod(x+1,w) if repeat else clampi(x+1,0,w-1)
	var y0:int=posmod(y,h) if repeat else clampi(y,0,h-1)
	var y1:int=posmod(y+1,h) if repeat else clampi(y+1,0,h-1)
	var a:Color=img.get_pixel(x0,y0);var b:Color=img.get_pixel(x1,y0)
	var c:Color=img.get_pixel(x0,y1);var d:Color=img.get_pixel(x1,y1)
	if srgb:
		a=a.srgb_to_linear();b=b.srgb_to_linear();c=c.srgb_to_linear();d=d.srgb_to_linear()
	return a.lerp(b,u).lerp(c.lerp(d,u),v)

static func projected_sample(img:Image,pos:Vector3,w:Vector3,srgb:bool,repeat:bool)->Color:
	var result:=Color(0,0,0,0)
	if w.z>.000001:result+=_sample(img,Vector2(pos.x,pos.y),srgb,repeat)*w.z
	if w.y>.000001:result+=_sample(img,Vector2(pos.x,pos.z),srgb,repeat)*w.y
	if w.x>.000001:result+=_sample(img,Vector2(-pos.z,pos.y),srgb,repeat)*w.x
	return result.linear_to_srgb() if srgb else result

static func _native_tangent(n:Vector3)->Vector3:
	return Vector3(absf(n.y)+absf(n.z),0,-absf(n.x)).normalized()
static func _native_binormal(n:Vector3)->Vector3:
	return Vector3(0,absf(n.x)+absf(n.z),-absf(n.y)).normalized()

static func _basis_tangent(n:Vector3,edge:Vector3)->Vector3:
	var tangent:Vector3=edge-n*edge.dot(n)
	if tangent.length_squared()<1e-12:
		tangent=n.cross(Vector3.RIGHT if absf(n.x)<.8 else Vector3.UP)
	return tangent.normalized()

static func _eligible(mat:StandardMaterial3D,arrays:Array)->bool:
	if mat.uv1_world_triplanar or mat.uv2_triplanar or mat.heightmap_enabled:return false
	for slot in range(BaseMaterial3D.TEXTURE_MAX):
		if not slot in SLOTS and mat.get_texture(slot)!=null:return false
	for slot in [Mesh.ARRAY_BONES,Mesh.ARRAY_WEIGHTS,Mesh.ARRAY_CUSTOM0,Mesh.ARRAY_CUSTOM1,Mesh.ARRAY_CUSTOM2,Mesh.ARRAY_CUSTOM3]:
		if arrays[slot]!=null and arrays[slot].size()>0:return false
	return true

static func _read_image(tex:Texture2D)->Image:
	var img:Image=tex.get_image() if tex else null
	if not img or img.is_empty():return null
	if img.is_compressed() and img.decompress()!=OK:return null
	return img

static func bake_surface(arrays:Array,mat:StandardMaterial3D,budget:Dictionary,surface_limit:int=SURFACE_PIXELS)->Dictionary:
	if arrays.size()!=Mesh.ARRAY_MAX or not _eligible(mat,arrays):return {}
	var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
	var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL] if arrays[Mesh.ARRAY_NORMAL]!=null else PackedVector3Array()
	if normals.size()!=vertices.size() or vertices.is_empty():return {}
	var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX]!=null else PackedInt32Array()
	if indices.is_empty():
		indices.resize(vertices.size())
		for i in vertices.size():indices[i]=i
	if indices.size()%3!=0:return {}
	# Zero-area source triangles cannot contribute any visible texels. Do
	# not abandon an entire portable surface because of one such face.
	var usable:=PackedInt32Array()
	for j in range(0,indices.size(),3):
		var ia:int=indices[j];var ib:int=indices[j+1];var ic:int=indices[j+2]
		if mini(ia,mini(ib,ic))<0 or maxi(ia,maxi(ib,ic))>=vertices.size():return {}
		if (vertices[ib]-vertices[ia]).cross(vertices[ic]-vertices[ia]).length_squared()>=1e-20:
			usable.append_array(PackedInt32Array([ia,ib,ic]))
	var skipped:int=(indices.size()-usable.size())/3
	indices=usable
	var count:int=indices.size()/3
	if count==0:return {}
	var cols:int=ceili(sqrt(float(count)))
	var rows:int=ceili(float(count)/cols)
	var available:int=mini(int(budget.get("remaining",MAX_PIXELS)),surface_limit)
	var tile:int=mini(32,mini(MAX_SIDE/maxi(cols,rows),floori(sqrt(float(available)/maxi(1,cols*rows)))))
	if tile<PADDING*2+6:return {}
	var width:int=cols*tile;var height:int=rows*tile
	var input_images:Dictionary={};var baked_images:Dictionary={}
	for slot in SLOTS:
		var texture:Texture2D=mat.get_texture(slot)
		if not texture:continue
		var img:=_read_image(texture)
		if not img:return {}
		input_images[slot]=img
		baked_images[slot]=Image.create(width,height,false,Image.FORMAT_RGBA8)
	if input_images.is_empty():return {}
	var out_vertices:=PackedVector3Array();var out_normals:=PackedVector3Array()
	var out_uv:=PackedVector2Array();var out_tangents:=PackedFloat32Array();var out_indices:=PackedInt32Array()
	var out_uv2:=PackedVector2Array();var out_colors:=PackedColorArray()
	var input_uv2:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV2] if arrays[Mesh.ARRAY_TEX_UV2]!=null else PackedVector2Array()
	var input_colors:PackedColorArray=arrays[Mesh.ARRAY_COLOR] if arrays[Mesh.ARRAY_COLOR]!=null else PackedColorArray()
	var inner:float=float(tile-PADDING*2-1)
	for triangle in range(count):
		var ai:int=indices[triangle*3];var bi:int=indices[triangle*3+1];var ci:int=indices[triangle*3+2]
		var a:Vector3=vertices[ai];var b:Vector3=vertices[bi];var c:Vector3=vertices[ci]
		var edge_u:=b-a;var edge_v:=c-a
		if edge_u.cross(edge_v).length_squared()<1e-20:return {}
		var ns:Array[Vector3]=[normals[ai],normals[bi],normals[ci]]
		var ps:Array[Vector3]=[a,b,c]
		var ws:Array[Vector3]=[];var native_t:Array[Vector3]=[];var native_b:Array[Vector3]=[]
		var atlas_t:Array[Vector3]=[];var atlas_b:Array[Vector3]=[]
		var origin:=Vector2i((triangle%cols)*tile,(triangle/cols)*tile)
		for k in range(3):
			var n:Vector3=ns[k].normalized()
			if not n.is_finite() or n.length_squared()<.1:return {}
			var tangent:=_basis_tangent(n,edge_u)
			var handedness:float=1.0 if n.cross(tangent).dot(edge_v)>=0 else -1.0
			ws.append(weights(n,mat.uv1_triplanar_sharpness))
			native_t.append(_native_tangent(n));native_b.append(_native_binormal(n))
			atlas_t.append(tangent);atlas_b.append(n.cross(tangent)*handedness)
			out_vertices.append(ps[k]);out_normals.append(n)
			out_tangents.append_array([tangent.x,tangent.y,tangent.z,handedness])
			out_indices.append(out_indices.size())
			var corner:=Vector2(origin)+Vector2.ONE*(PADDING+.5)
			if k==1:corner.x+=inner
			if k==2:corner.y+=inner
			out_uv.append(Vector2(corner.x/width,corner.y/height))
			var source_index:int=indices[triangle*3+k]
			if input_uv2.size()==vertices.size():out_uv2.append(input_uv2[source_index])
			if input_colors.size()==vertices.size():out_colors.append(input_colors[source_index])
		for yy in range(tile):
			for xx in range(tile):
				# Fill the guard band using the closest point on the triangular
				# patch, avoiding empty texels and immediate filtering seams.
				var u:float=clampf((xx-PADDING)/inner,0.0,1.0)
				var v:float=clampf((yy-PADDING)/inner,0.0,1.0)
				if u+v>1.0:
					var sum:float=u+v;u/=sum;v/=sum
				var q:float=1.0-u-v
				var pos:Vector3=(a*q+b*u+c*v)*mat.uv1_scale+mat.uv1_offset
				pos.y=-pos.y
				var w:Vector3=ws[0]*q+ws[1]*u+ws[2]*v
				for slot in input_images:
					var value:=projected_sample(input_images[slot],pos,w,slot==BaseMaterial3D.TEXTURE_ALBEDO,mat.texture_repeat)
					if slot==BaseMaterial3D.TEXTURE_NORMAL:
						var xy:=Vector2(value.r*2.0-1.0,value.g*2.0-1.0)
						var z:float=sqrt(maxf(0.0,1.0-xy.length_squared()))
						var n:Vector3=ns[0]*q+ns[1]*u+ns[2]*v
						var nt:Vector3=native_t[0]*q+native_t[1]*u+native_t[2]*v
						var nb:Vector3=native_b[0]*q+native_b[1]*u+native_b[2]*v
						var desired:Vector3=n.lerp(nt*xy.x+nb*xy.y+n*z,mat.normal_scale).normalized()
						var basis:=Basis(atlas_t[0]*q+atlas_t[1]*u+atlas_t[2]*v,atlas_b[0]*q+atlas_b[1]*u+atlas_b[2]*v,n)
						var local:=Vector3.BACK
						if absf(basis.determinant())>.00001:
							local=(basis.inverse()*desired).normalized()
							local.z=maxf(.001,local.z);local=local.normalized()
						value=Color(local.x*.5+.5,local.y*.5+.5,local.z*.5+.5,1)
					var img:Image=baked_images[slot]
					img.set_pixel(origin.x+xx,origin.y+yy,value)
	var baked:StandardMaterial3D=mat.duplicate()
	baked.uv1_triplanar=false;baked.uv1_world_triplanar=false
	baked.uv1_scale=Vector3.ONE;baked.uv1_offset=Vector3.ZERO
	for slot in baked_images:
		var img:Image=baked_images[slot]
		img.generate_mipmaps(slot==BaseMaterial3D.TEXTURE_NORMAL)
		baked.set_texture(slot,ImageTexture.create_from_image(img))
	if baked_images.has(BaseMaterial3D.TEXTURE_NORMAL):baked.normal_scale=1.0
	baked.set_meta("projection_baked",true)
	baked.set_meta("projection_atlas_size",Vector2i(width,height))
	var output:Array=[];output.resize(Mesh.ARRAY_MAX)
	output[Mesh.ARRAY_VERTEX]=out_vertices;output[Mesh.ARRAY_NORMAL]=out_normals
	output[Mesh.ARRAY_TEX_UV]=out_uv;output[Mesh.ARRAY_TANGENT]=out_tangents;output[Mesh.ARRAY_INDEX]=out_indices
	if not out_uv2.is_empty():output[Mesh.ARRAY_TEX_UV2]=out_uv2
	if not out_colors.is_empty():output[Mesh.ARRAY_COLOR]=out_colors
	budget.remaining=int(budget.get("remaining",MAX_PIXELS))-width*height
	return {"arrays":output,"material":baked,"pixels":width*height,"degenerate_skipped":skipped}

static func _fallback(mat:StandardMaterial3D,cache:Dictionary)->StandardMaterial3D:
	var key:int=mat.get_instance_id()
	if not cache.has(key):
		var copy:StandardMaterial3D=mat.duplicate()
		copy.uv1_triplanar=false;copy.uv1_world_triplanar=false;copy.uv1_scale.z=1.0
		cache[key]=copy
	return cache[key]

static func _surface_key(source:Mesh,index:int,material:Material)->String:
	return "%s/%s/%s"%[source.get_instance_id(),index,material.get_instance_id()]

static func _mesh_eligible(node:MeshInstance3D)->bool:
	return (node.mesh is PrimitiveMesh or node.mesh is ArrayMesh) and not node.skin and (not node.mesh is ArrayMesh or node.mesh.get_blend_shape_count()==0)

# Preflight unique local-space surfaces. Reserve the minimum viable atlas
# for later candidates before granting spare resolution to an earlier one.
static func _estimate(node:Node,plan:Dictionary)->void:
	if node is MeshInstance3D and node.mesh and _mesh_eligible(node):
		var source:Mesh=node.mesh
		for i in source.get_surface_count():
			var mat:Material=node.get_active_material(i)
			if not mat is StandardMaterial3D or not mat.uv1_triplanar:continue
			if source is ArrayMesh and source.surface_get_primitive_type(i)!=Mesh.PRIMITIVE_TRIANGLES:continue
			var key:String=_surface_key(source,i,mat)
			if plan.has(key):continue
			var arrays:Array=source.surface_get_arrays(i)
			if arrays.size()!=Mesh.ARRAY_MAX or not _eligible(mat,arrays):continue
			var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX]!=null else PackedInt32Array()
			var count:int=(indices.size() if not indices.is_empty() else arrays[Mesh.ARRAY_VERTEX].size())/3
			if count<1:continue
			var cols:int=ceili(sqrt(float(count)));var rows:int=ceili(float(count)/cols)
			var minimum:int=cols*rows*int(pow(PADDING*2+6,2))
			if minimum<=MAX_PIXELS and maxi(cols,rows)*(PADDING*2+6)<=MAX_SIDE:plan[key]=minimum
	for child in node.get_children():_estimate(child,plan)

static func _next_limit(key:String,state:Dictionary)->int:
	var plan:Dictionary=state.plan
	if not plan.has(key):return 0
	var minimum:int=int(plan[key]);plan.erase(key)
	state.minimum_remaining-=minimum
	var spare:int=maxi(0,int(state.remaining)-minimum-int(state.minimum_remaining))
	var share:int=spare/maxi(1,plan.size()+1)
	return mini(int(state.remaining),mini(maxi(SURFACE_PIXELS,minimum),minimum+share))

static func prepare(root:Node)->Dictionary:
	var plan:Dictionary={};_estimate(root,plan)
	var minimum:int=0
	for value in plan.values():minimum+=int(value)
	var state:Dictionary={"remaining":MAX_PIXELS,"baked":0,"fallback":0,"pixels":0,"reused":0,"unique_baked":0,"degenerate_skipped":0,"fallback_reasons":{},"plan":plan,"minimum_remaining":minimum}
	_walk(root,state,{}, {})
	state.erase("plan");state.erase("minimum_remaining")
	return state

static func _walk(node:Node,state:Dictionary,fallback_cache:Dictionary,bake_cache:Dictionary)->void:
	if node is MeshInstance3D and node.mesh:
		var source:Mesh=node.mesh
		var eligible_mesh:bool=_mesh_eligible(node)
		var surfaces:Array=[];var changed:bool=false;var rebuilt:bool=false
		for i in source.get_surface_count():
			var material:Material=node.get_active_material(i)
			var arrays:Array=source.surface_get_arrays(i)
			var topology:=Mesh.PRIMITIVE_TRIANGLES
			if source is ArrayMesh:topology=source.surface_get_primitive_type(i)
			var surface_name:String=source.surface_get_name(i) if source is ArrayMesh else ""
			if material is StandardMaterial3D and material.uv1_triplanar:
				var result:Dictionary={}
				var reason:String="unsupported_mesh_or_material"
				if eligible_mesh and topology==Mesh.PRIMITIVE_TRIANGLES and arrays.size()==Mesh.ARRAY_MAX and _eligible(material,arrays):
					var key:String=_surface_key(source,i,material)
					if bake_cache.has(key):
						result=bake_cache[key]
						if not result.is_empty():state.reused+=1
						reason="previous_identical_surface_fallback"
					else:
						var limit:int=_next_limit(key,state)
						reason="budget_or_atlas_limits"
						if limit>0:
							result=bake_surface(arrays,material,state,limit)
							reason="unsupported_surface_or_texture" if result.is_empty() else ""
						bake_cache[key]=result
						if not result.is_empty():
							state.unique_baked+=1;state.pixels+=int(result.pixels)
							state.degenerate_skipped+=int(result.get("degenerate_skipped",0))
				changed=true
				if result.is_empty():
					material=_fallback(material,fallback_cache);state.fallback+=1
					var reasons:Dictionary=state.fallback_reasons
					reasons[reason]=int(reasons.get(reason,0))+1
				else:
					arrays=result.arrays;material=result.material;rebuilt=true;state.baked+=1
			surfaces.append({"arrays":arrays,"material":material,"topology":topology,"name":surface_name})
		if changed:
			if rebuilt:
				var mesh:=ArrayMesh.new()
				for surface in surfaces:
					mesh.add_surface_from_arrays(surface.topology,surface.arrays)
					mesh.surface_set_name(mesh.get_surface_count()-1,surface.name)
				for key in source.get_meta_list():mesh.set_meta(key,source.get_meta(key))
				node.mesh=mesh
			node.material_override=null
			for i in surfaces.size():node.set_surface_override_material(i,surfaces[i].material)
	for child in node.get_children():_walk(child,state,fallback_cache,bake_cache)
