extends RefCounted
const NativeMetrics = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/NativeItemMetrics.gd")
## Shared metre-scale profile modelling. Triangulated caps, UVs and tangent frames.

static func mesh_node(parent: Node3D, mesh: Mesh, label: String, material: Material, material_id: String="", volume: float=0.0) -> MeshInstance3D:
	var node := MeshInstance3D.new()
	node.name = label
	node.mesh = mesh
	node.material_override = material
	node.set_meta("component_id", label.to_snake_case())
	node.set_meta("material_id", material_id)
	node.set_meta("volume_m3", volume)
	for key in ["uv_units","uv_mapping","uv_wrap_m","uv_loop_m"]:
		if mesh.has_meta(key):node.set_meta(key,mesh.get_meta(key))
	parent.add_child(node)
	return node

static func _mesh(vertices: Array, uvs: Array, smooth: bool=false) -> ArrayMesh:
	if NativeMetrics.instance != null: return NativeMetrics.instance.BuildSurface(vertices, uvs, smooth)
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	st.set_smooth_group(0 if smooth else -1)
	for i in range(vertices.size()):
		st.set_uv(uvs[i])
		st.add_vertex(vertices[i])
	st.generate_normals()
	st.generate_tangents()
	st.index()
	return st.commit()

static func _tri(v: Array, uv: Array, a: Vector3, b: Vector3, c: Vector3, ua: Vector2, ub: Vector2, uc: Vector2) -> void:
	if (b-a).cross(c-a).length_squared()<1e-20: return
	v.append_array([a,b,c]); uv.append_array([ua,ub,uc])

static func _quad(v: Array, uv: Array, a: Vector3, b: Vector3, c: Vector3, d: Vector3, ua: Vector2, ub: Vector2, uc: Vector2, ud: Vector2) -> void:
	_tri(v,uv,a,b,c,ua,ub,uc); _tri(v,uv,a,c,d,ua,uc,ud)

## Metre-space charts for generated static geometry. Choose a projection
## from the actual triangle, so a smooth normal crossing an axis boundary
## cannot assign incompatible coordinates to vertices of the same triangle.
## Existing explicit metric unwraps are retained by the caller.
static func metric_face_uv(mesh:Mesh,grain_axis:int=-1,offset:Vector2=Vector2.ZERO)->ArrayMesh:
	var output:=ArrayMesh.new()
	for surface in mesh.get_surface_count():
		var arrays:=mesh.surface_get_arrays(surface)
		if arrays.size()!=Mesh.ARRAY_MAX or not arrays[Mesh.ARRAY_VERTEX] is PackedVector3Array:continue
		var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
		var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL] if arrays[Mesh.ARRAY_NORMAL]!=null else PackedVector3Array()
		var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX]!=null else PackedInt32Array()
		if indices.is_empty():
			indices.resize(vertices.size())
			for i in vertices.size():indices[i]=i
		var uv2:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV2] if arrays[Mesh.ARRAY_TEX_UV2]!=null else PackedVector2Array()
		var colors:PackedColorArray=arrays[Mesh.ARRAY_COLOR] if arrays[Mesh.ARRAY_COLOR]!=null else PackedColorArray()
		var st:=SurfaceTool.new()
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
		var added:int=0
		for i in range(0,indices.size()-2,3):
			var a:Vector3=vertices[indices[i]]
			var b:Vector3=vertices[indices[i+1]]
			var c:Vector3=vertices[indices[i+2]]
			var cross:Vector3=(b-a).cross(c-a)
			if cross.length_squared()<1e-20:continue
			var normal:Vector3=cross.normalized().abs()
			var axis:int=normal.max_axis_index()
			var grain:bool=grain_axis>=0 and grain_axis<3 and axis!=grain_axis
			for j in range(3):
				var index:int=indices[i+j]
				var v:Vector3=vertices[index]
				var uv:=Vector2(v.z,v.y) if axis==0 else Vector2(v.x,v.z) if axis==1 else Vector2(v.x,v.y)
				if grain:uv=Vector2(v[3-axis-grain_axis],v[grain_axis])
				st.set_uv(uv+offset)
				st.set_normal(normals[index] if normals.size()==vertices.size() else -cross.normalized())
				if uv2.size()==vertices.size():st.set_uv2(uv2[index])
				if colors.size()==vertices.size():st.set_color(colors[index])
				st.add_vertex(v);added+=1
		if added==0:continue
		st.generate_tangents();st.index()
		var next_index:int=output.get_surface_count()
		st.commit(output)
		if output.get_surface_count()>next_index:
			output.surface_set_material(next_index,mesh.surface_get_material(surface))
			if mesh is ArrayMesh:output.surface_set_name(next_index,mesh.surface_get_name(surface))
	for key in mesh.get_meta_list():output.set_meta(key,mesh.get_meta(key))
	output.set_meta("uv_units","metres")
	output.set_meta("metric_uv",true)
	output.set_meta("uv_mapping","planar")
	output.set_meta("metric_chart_method","triangle_dominant_axis")
	return output

## Rings are Vector3(y, radius_x, radius_z); curve adds x drift. Smooth oval cross-section.
static func loft(rings: Array, sides: int=16, curve: float=0.0, irregularity: float=0.0, seed_value: int=0, cross_power: float=2.0) -> ArrayMesh:
	var v: Array=[]; var uv: Array=[]
	var height: float = maxf(float(rings[-1].x)-float(rings[0].x),0.001)
	var pts: Array=[]
	for j in range(rings.size()):
		var ring: Vector3=rings[j]
		var t: float=(ring.x-float(rings[0].x))/height
		var row: Array=[]
		for i in range(sides+1):
			var a: float=TAU*float(i)/sides
			var uneven: float=1.0+irregularity*(sin(a*3.0+t*5.0+seed_value*0.13)*0.6+cos(a*5.0-t*3.0)*0.4)
			var cx: float=signf(cos(a))*pow(absf(cos(a)),2.0/cross_power)
			var cz: float=signf(sin(a))*pow(absf(sin(a)),2.0/cross_power)
			row.append(Vector3(cx*ring.y*uneven+curve*sin(t*PI)*t,ring.x,cz*ring.z*uneven))
		pts.append(row)
	for j in range(rings.size()-1):
		for i in range(sides):
			var u0: float=float(i)/sides; var u1: float=float(i+1)/sides
			var y0: float=(rings[j].x-rings[0].x)/height; var y1: float=(rings[j+1].x-rings[0].x)/height
			_quad(v,uv,pts[j][i],pts[j+1][i],pts[j+1][i+1],pts[j][i+1],Vector2(u0,y0),Vector2(u0,y1),Vector2(u1,y1),Vector2(u1,y0))
	for cap in [0,rings.size()-1]:
		var center:=Vector3.ZERO
		for i in range(sides): center+=pts[cap][i]
		center/=sides
		for i in range(sides):
			var a: Vector3=pts[cap][i]; var b: Vector3=pts[cap][i+1]
			if cap==0: _tri(v,uv,center,a,b,Vector2(.5,.5),Vector2(.5+cos(TAU*i/sides)*.5,.5+sin(TAU*i/sides)*.5),Vector2(.5+cos(TAU*(i+1)/sides)*.5,.5+sin(TAU*(i+1)/sides)*.5))
			else: _tri(v,uv,center,b,a,Vector2(.5,.5),Vector2(.5+cos(TAU*(i+1)/sides)*.5,.5+sin(TAU*(i+1)/sides)*.5),Vector2(.5+cos(TAU*i/sides)*.5,.5+sin(TAU*i/sides)*.5))
	return _mesh_reversed(v,uv,true)

## XY polygon, shaped thickness in Z. Small bevel has separate face normals.
static func profile(points: PackedVector2Array, depth: float, bevel: float=0.0) -> ArrayMesh:
	var p:=points
	if Geometry2D.is_polygon_clockwise(p): p.reverse()
	var v: Array=[]; var uv: Array=[]
	var minp:=p[0]; var maxp:=p[0]; var center:=Vector2.ZERO
	for q in p: minp=minp.min(q); maxp=maxp.max(q); center+=q
	center/=p.size()
	var sz: Vector2=(maxp-minp).max(Vector2(.001,.001))
	var inset:=PackedVector2Array()
	for q in p: inset.append(q+(center-q).normalized()*minf(bevel,(center-q).length()*.18))
	var dz: float=maxf(depth*.5-minf(bevel,depth*.35),depth*.15)
	var ids:=Geometry2D.triangulate_polygon(inset)
	for sign_value in [-1.0,1.0]:
		for t in range(0,ids.size(),3):
			var a: Vector2=inset[ids[t]]; var b: Vector2=inset[ids[t+1]]; var c: Vector2=inset[ids[t+2]]
			if sign_value>0: _tri(v,uv,Vector3(a.x,a.y,depth*.5),Vector3(c.x,c.y,depth*.5),Vector3(b.x,b.y,depth*.5),(a-minp)/sz,(c-minp)/sz,(b-minp)/sz)
			else: _tri(v,uv,Vector3(a.x,a.y,-depth*.5),Vector3(b.x,b.y,-depth*.5),Vector3(c.x,c.y,-depth*.5),(a-minp)/sz,(b-minp)/sz,(c-minp)/sz)
	var cap_count:=v.size()
	for i in range(p.size()):
		var j: int=(i+1)%p.size(); var a: Vector2=p[i]; var b: Vector2=p[j]; var ai: Vector2=inset[i]; var bi: Vector2=inset[j]
		_quad(v,uv,Vector3(a.x,a.y,-dz),Vector3(b.x,b.y,-dz),Vector3(b.x,b.y,dz),Vector3(a.x,a.y,dz),Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
		if bevel>0:
			_quad(v,uv,Vector3(ai.x,ai.y,depth*.5),Vector3(a.x,a.y,dz),Vector3(b.x,b.y,dz),Vector3(bi.x,bi.y,depth*.5),(ai-minp)/sz,(a-minp)/sz,(b-minp)/sz,(bi-minp)/sz)
			_quad(v,uv,Vector3(a.x,a.y,-dz),Vector3(ai.x,ai.y,-depth*.5),Vector3(bi.x,bi.y,-depth*.5),Vector3(b.x,b.y,-dz),(a-minp)/sz,(ai-minp)/sz,(bi-minp)/sz,(b-minp)/sz)
	for i in range(cap_count,v.size(),3):
		var temp=v[i+1];v[i+1]=v[i+2];v[i+2]=temp
		var ut=uv[i+1];uv[i+1]=uv[i+2];uv[i+2]=ut
	return _mesh(v,uv,false)

static func rounded_box(size: Vector3, radius: float=0.01) -> ArrayMesh:
	var x:=size.x*.5; var y:=size.y*.5; var r:=clampf(radius,0,minf(x,y)*.35)
	if r<.00001:return profile(PackedVector2Array([Vector2(-x,-y),Vector2(x,-y),Vector2(x,y),Vector2(-x,y)]),size.z,0)
	# Real circular corners instead of one coarse diagonal cut per corner.
	var outline:=PackedVector2Array()
	var centers: Array[Vector2]=[Vector2(x-r,-y+r),Vector2(x-r,y-r),Vector2(-x+r,y-r),Vector2(-x+r,-y+r)]
	for corner in range(4):
		for sample in range(5):
			var angle:float=-PI*.5+corner*PI*.5+sample*PI*.125
			outline.append(centers[corner]+Vector2(cos(angle),sin(angle))*r)
	return profile(outline,size.z,r*.45)

## Rotation-minimizing sweep frames. Closed loops share the exact closing ring;
## their residual twist is distributed instead of leaving a seam or overlapping caps.
static func _sweep_data(path: Array)->Dictionary:
	var pts:Array=[]
	for point:Vector3 in path:
		if pts.is_empty() or point.distance_squared_to(pts[-1])>1e-16:pts.append(point)
	if pts.size()<2:return {}
	var closed:bool=pts.size()>3 and pts[0].distance_squared_to(pts[-1])<1e-14
	if closed:pts[-1]=pts[0]
	var count:=pts.size()-1 if closed else pts.size()
	var tangents:Array=[];var axes:Array=[];var across:Array=[];var lengths:Array=[0.0]
	for j in range(pts.size()):
		var previous:int=(j-1+count)%count if closed else maxi(j-1,0)
		var following:int=(j+1)%count if closed else mini(j+1,count-1)
		var tangent:Vector3=(pts[following]-pts[previous]).normalized()
		if tangent.length_squared()<.1:
			tangent=(pts[following]-pts[j]).normalized()
		if tangent.length_squared()<.1:tangent=tangents[-1] if not tangents.is_empty() else Vector3.UP
		tangents.append(tangent)
		if j>0:lengths.append(lengths[-1]+pts[j].distance_to(pts[j-1]))
		var axis:Vector3
		if j==0:
			var reference:=Vector3.RIGHT if absf(tangent.x)<.8 else Vector3.UP
			axis=(reference-tangent*reference.dot(tangent)).normalized()
		else:
			axis=axes[-1];var previous_tangent:Vector3=tangents[j-1]
			var rotation_axis:=previous_tangent.cross(tangent);var sine:=rotation_axis.length()
			if sine>1e-7:axis=Basis(rotation_axis/sine,atan2(sine,clampf(previous_tangent.dot(tangent),-1,1)))*axis
			axis=(axis-tangent*axis.dot(tangent)).normalized()
		axes.append(axis)
	if closed:
		var correction:float=axes[-1].signed_angle_to(axes[0],tangents[0])
		for j in range(1,axes.size()):axes[j]=Basis(tangents[j],correction*float(lengths[j])/maxf(float(lengths[-1]),.00001))*axes[j]
		axes[-1]=axes[0];tangents[-1]=tangents[0]
	for j in range(pts.size()):across.append(tangents[j].cross(axes[j]).normalized())
	return {"points":pts,"axes":axes,"across":across,"lengths":lengths,"closed":closed}

## Sweep ring handedness already creates Godot clockwise/outward triangles.
## Do not pass these faces through _mesh_reversed (unlike Y-axis loft rings).
static func tube(path: Array, radius: float, sides: int=8) -> ArrayMesh:
	var sweep:=_sweep_data(path)
	if sweep.is_empty():return ArrayMesh.new()
	var v:Array=[];var uv:Array=[];var rings:Array=[];var pts:Array=sweep.points;var lengths:Array=sweep.lengths
	for j in range(pts.size()):
		var row:Array=[]
		for i in range(sides+1):row.append(pts[j]+radius*(sweep.axes[j]*cos(TAU*i/sides)+sweep.across[j]*sin(TAU*i/sides)))
		rings.append(row)
	if sweep.closed:rings[-1]=rings[0]
	for j in range(pts.size()-1):
		for i in range(sides):
			_quad(v,uv,rings[j][i],rings[j+1][i],rings[j+1][i+1],rings[j][i+1],Vector2(float(i)/sides,lengths[j]),Vector2(float(i)/sides,lengths[j+1]),Vector2(float(i+1)/sides,lengths[j+1]),Vector2(float(i+1)/sides,lengths[j]))
	if not sweep.closed:
		for cap in [0,pts.size()-1]:
			for i in range(sides):
				if cap==0:_tri(v,uv,pts[cap],rings[cap][i],rings[cap][i+1],Vector2(.5,.5),Vector2(0,0),Vector2(1,0))
				else:_tri(v,uv,pts[cap],rings[cap][i+1],rings[cap][i],Vector2(.5,.5),Vector2(1,0),Vector2(0,0))
	var mesh:=_mesh(v,uv,true)
	if sweep.closed:mesh.set_meta("uv_loop_m",float(lengths[-1]))
	return mesh

## Lathed cross-section in radius/Y, may include interior wall and rim.
static func lathe(section: Array, sides: int=40) -> ArrayMesh:
	var v: Array=[]; var uv: Array=[]; var length:=0.0
	for j in range(section.size()-1):
		var a: Vector2=section[j]; var b: Vector2=section[j+1]; var next_length:=length+a.distance_to(b)
		for i in range(sides):
			var a0: float=TAU*i/sides; var a1: float=TAU*(i+1)/sides
			_quad(v,uv,Vector3(a.x*cos(a0),a.y,a.x*sin(a0)),Vector3(b.x*cos(a0),b.y,b.x*sin(a0)),Vector3(b.x*cos(a1),b.y,b.x*sin(a1)),Vector3(a.x*cos(a1),a.y,a.x*sin(a1)),Vector2(float(i)/sides,length),Vector2(float(i)/sides,next_length),Vector2(float(i+1)/sides,next_length),Vector2(float(i+1)/sides,length))
		length=next_length
	return _mesh_reversed(v,uv,true)

static func finish(root: Node3D, warnings: Array=[]) -> Node3D:
	var ids: Array=[]
	for n in root.find_children("*","MeshInstance3D",true,false): ids.append(n.get_meta("component_id",n.name))
	root.set_meta("component_ids",ids)
	if not root.has_meta("warnings"): root.set_meta("warnings",warnings)
	if not root.has_meta("complete"): root.set_meta("complete",true)
	return root

static func _mesh_reversed(v: Array, uv: Array, smooth: bool=true) -> ArrayMesh:
	for i in range(0,v.size(),3):
		var temp=v[i+1]; v[i+1]=v[i+2]; v[i+2]=temp
		var ut=uv[i+1]; uv[i+1]=uv[i+2]; uv[i+2]=ut
	return _mesh(v,uv,smooth)

## Resolve semantic assemblies against actual hierarchy paths, never phantom component names.
static func assemblies(root: Node3D, specification: Dictionary) -> void:
	var resolved: Dictionary={}
	var nodes: Array=root.find_children("*","Node3D",true,false)
	for role in specification:
		var paths: Array=[]
		for node in nodes:
			for pattern in specification[role]:
				if str(node.name).to_lower().contains(str(pattern).to_lower()):
					paths.append(str(root.get_path_to(node)));break
		if not paths.is_empty():resolved[role]=paths
	root.set_meta("assemblies",resolved)

## Closed wall volume around an open channel; end rings bridge inner/outer surfaces.
static func pipe(path: Array, radius: float, wall: float, sides: int=16) -> ArrayMesh:
	var sweep:=_sweep_data(path)
	if sweep.is_empty():return ArrayMesh.new()
	var vertices:Array=[];var uvs:Array=[];var outer:Array=[];var inner:Array=[];var distances:Array=sweep.lengths;var pts:Array=sweep.points
	var inside_radius:=maxf(radius-wall,radius*.2)
	for j in range(pts.size()):
		var outside:Array=[];var inside:Array=[]
		for i in range(sides+1):
			var direction:Vector3=sweep.axes[j]*cos(TAU*i/sides)+sweep.across[j]*sin(TAU*i/sides)
			outside.append(pts[j]+radius*direction);inside.append(pts[j]+inside_radius*direction)
		outer.append(outside);inner.append(inside)
	if sweep.closed:outer[-1]=outer[0];inner[-1]=inner[0]
	for j in range(pts.size()-1):
		for i in range(sides):
			var a:=Vector2(float(i)/sides,distances[j]);var b:=Vector2(float(i)/sides,distances[j+1]);var c:=Vector2(float(i+1)/sides,distances[j+1]);var d:=Vector2(float(i+1)/sides,distances[j])
			_quad(vertices,uvs,outer[j][i],outer[j+1][i],outer[j+1][i+1],outer[j][i+1],a,b,c,d)
			_quad(vertices,uvs,inner[j][i+1],inner[j+1][i+1],inner[j+1][i],inner[j][i],d,c,b,a)
	if not sweep.closed:
		for cap in [0,pts.size()-1]:
			for i in range(sides):
				if cap==0:_quad(vertices,uvs,outer[cap][i],outer[cap][i+1],inner[cap][i+1],inner[cap][i],Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
				else:_quad(vertices,uvs,outer[cap][i],inner[cap][i],inner[cap][i+1],outer[cap][i+1],Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
	return _mesh(vertices,uvs,true)

## Combine static draw surfaces without changing any transformed triangle or UV.
## Real combined nodes retain source-part vertex/index ranges and semantic assemblies.
static func batch_static(root: Node3D, threshold: int=24) -> void:
	var meshes: Array=root.find_children("*","MeshInstance3D",true,false)
	if meshes.size()<threshold:return
	var groups: Dictionary={};var path_map: Dictionary={};var merged: Array=[]
	for node in meshes:
		if bool(node.get_meta("moving",false)) or node.mesh==null or node.mesh.get_surface_count()!=1:continue
		var eligible:=true;var ancestor: Node=node
		while ancestor!=root and ancestor!=null:
			if bool(ancestor.get_meta("moving",false)):eligible=false
			ancestor=ancestor.get_parent()
		if not eligible:continue
		for surface in range(node.mesh.get_surface_count()):
			var material: Material=node.get_active_material(surface)
			var key_value:=str(material.get_instance_id()) if material else "none"
			if not groups.has(key_value):groups[key_value]={"material":material,"entries":[]}
			groups[key_value].entries.append({"node":node,"surface":surface})
	var number:=0
	for key_value in groups:
		var group: Dictionary=groups[key_value]
		if group.entries.size()<2:continue
		var vertices:=PackedVector3Array();var normals:=PackedVector3Array();var uv:=PackedVector2Array();var tangents:=PackedFloat32Array();var indices:=PackedInt32Array();var parts: Array=[];var volume:=0.0
		for entry in group.entries:
			var node: MeshInstance3D=entry.node;var arrays: Array=node.mesh.surface_get_arrays(entry.surface)
			var transform_value: Transform3D=node.transform;var parent: Node=node.get_parent()
			while parent!=root and parent is Node3D:
				transform_value=parent.transform*transform_value;parent=parent.get_parent()
			var normal_basis:=transform_value.basis.inverse().transposed();var base:=vertices.size();var start_index:=indices.size()
			for vertex in arrays[Mesh.ARRAY_VERTEX]:vertices.append(transform_value*vertex)
			for normal in arrays[Mesh.ARRAY_NORMAL]:normals.append((normal_basis*normal).normalized())
			var tex: PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV]
			uv.append_array(tex)
			var old_tangents: PackedFloat32Array=arrays[Mesh.ARRAY_TANGENT]
			for t in range(0,old_tangents.size(),4):
				var tangent: Vector3=(transform_value.basis*Vector3(old_tangents[t],old_tangents[t+1],old_tangents[t+2])).normalized()
				tangents.append_array(PackedFloat32Array([tangent.x,tangent.y,tangent.z,old_tangents[t+3]]))
			var old_indices: PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
			if old_indices.is_empty():
				for i in range(arrays[Mesh.ARRAY_VERTEX].size()):indices.append(base+i)
			else:
				for index in old_indices:indices.append(base+index)
			var path_value:=str(root.get_path_to(node))
			parts.append({"source_path":path_value,"component_id":str(node.get_meta("component_id",node.name)),"vertex_start":base,"vertex_count":vertices.size()-base,"index_start":start_index,"index_count":indices.size()-start_index})
			volume+=_estimated_volume(node)*absf(transform_value.basis.determinant())
			if not merged.has(node):merged.append(node)
		var output: Array=[];output.resize(Mesh.ARRAY_MAX);output[Mesh.ARRAY_VERTEX]=vertices;output[Mesh.ARRAY_NORMAL]=normals;output[Mesh.ARRAY_TEX_UV]=uv;output[Mesh.ARRAY_INDEX]=indices
		if tangents.size()==vertices.size()*4:output[Mesh.ARRAY_TANGENT]=tangents
		var mesh:=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,output)
		var batch:=MeshInstance3D.new();batch.name="StaticBatch%02d"%number;number+=1;batch.mesh=mesh;batch.material_override=group.material;root.add_child(batch)
		batch.set_meta("source_parts",parts);batch.set_meta("volume_m3",volume);batch.set_meta("moving",false);batch.set_meta("component_id","static_assembly")
		if group.material:batch.set_meta("material_id",group.material.get_meta("material_id","unknown"))
		for part in parts:
			if not path_map.has(part.source_path):path_map[part.source_path]=[]
			path_map[part.source_path].append(str(root.get_path_to(batch)))
	var assemblies: Dictionary=root.get_meta("assemblies",{})
	for role in assemblies:
		var targets: Array=[]
		for path_value in assemblies[role]:
			if path_map.has(path_value):
				for target in path_map[path_value]:
					if not targets.has(target):targets.append(target)
			else:targets.append(path_value)
		assemblies[role]=targets
	var contacts: Array=root.get_meta("intended_contacts",[])
	for contact in contacts:
		if path_map.has(str(contact.get("target_path",""))):contact.target_path=path_map[str(contact.target_path)][0]
	root.set_meta("intended_contacts",contacts)
	root.set_meta("assemblies",assemblies);root.set_meta("static_batch_source_map",path_map)
	for node in merged:
		node.get_parent().remove_child(node);node.free()


static func _estimated_volume(node: MeshInstance3D)->float:
	var volume:=float(node.get_meta("volume_m3",0.0))
	if volume>0:return volume
	var signed_volume:=0.0;var area:=0.0
	for surface in range(node.mesh.get_surface_count()):
		var a: Array=node.mesh.surface_get_arrays(surface);var v: PackedVector3Array=a[Mesh.ARRAY_VERTEX];var idx: PackedInt32Array=a[Mesh.ARRAY_INDEX]
		var count:=idx.size() if not idx.is_empty() else v.size()
		for i in range(0,count-2,3):
			var p: Vector3=v[idx[i] if not idx.is_empty() else i];var q: Vector3=v[idx[i+1] if not idx.is_empty() else i+1];var r: Vector3=v[idx[i+2] if not idx.is_empty() else i+2]
			signed_volume+=p.dot(q.cross(r))/6.0;area+=(q-p).cross(r-p).length()*.5
	volume=absf(signed_volume)
	if volume<area*.0002:volume=area*.001
	return volume

## Bounded smooth meridian sampling; preserves heights and nonnegative radii.
static func smooth_rings(rings:Array, subdivisions:int=4)->Array:
	var out:Array=[]
	for j in range(rings.size()-1):
		for k in range(subdivisions):
			var t:=float(k)/subdivisions
			var q:Vector3=rings[j].cubic_interpolate(rings[j+1],rings[maxi(0,j-1)],rings[mini(rings.size()-1,j+2)],t)
			q.x=lerpf(rings[j].x,rings[j+1].x,t);q.y=maxf(q.y,.001);q.z=maxf(q.z,.001);out.append(q)
	out.append(rings[-1]);return out

## Thick open leather pocket: outer shell, inner liner, rolled rim and closed base.
static func pocket_shell(rings:Array,wall:float=.003,sides:int=32)->ArrayMesh:
	var v:Array=[];var uv:Array=[];var grids:Array=[]
	for layer in range(2):
		var grid:Array=[]
		for j in range(rings.size()):
			var r:Vector3=rings[j];var row:Array=[]
			for i in range(sides+1):
				var a:=TAU*i/sides;var rx:=maxf(.001,r.y-layer*wall);var rz:=maxf(.001,r.z-layer*wall)
				row.append(Vector3(signf(cos(a))*sqrt(absf(cos(a)))*rx,r.x+(wall if layer==1 and j==0 else 0),signf(sin(a))*sqrt(absf(sin(a)))*rz))
			grid.append(row)
		for j in range(rings.size()-1):
			for i in range(sides):
				var a:Vector3=grid[j][i];var b:Vector3=grid[j+1][i];var c:Vector3=grid[j+1][i+1];var d:Vector3=grid[j][i+1]
				if layer==0:_quad(v,uv,a,b,c,d,Vector2(float(i)/sides,rings[j].x),Vector2(float(i)/sides,rings[j+1].x),Vector2(float(i+1)/sides,rings[j+1].x),Vector2(float(i+1)/sides,rings[j].x))
				else:_quad(v,uv,d,c,b,a,Vector2(0,0),Vector2(0,1),Vector2(1,1),Vector2(1,0))
		var center:=Vector3(0,rings[0].x+layer*wall,0)
		for i in range(sides):
			if layer==0:_tri(v,uv,center,grid[0][i],grid[0][i+1],Vector2(.5,.5),Vector2(0,0),Vector2(1,0))
			else:_tri(v,uv,center,grid[0][i+1],grid[0][i],Vector2(.5,.5),Vector2(0,0),Vector2(1,0))
		grids.append(grid)
	for i in range(sides):_quad(v,uv,grids[0][-1][i],grids[1][-1][i],grids[1][-1][i+1],grids[0][-1][i+1],Vector2(0,0),Vector2(1,0),Vector2(1,1),Vector2(0,1))
	return _mesh_reversed(v,uv,true)
