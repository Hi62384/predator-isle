extends RefCounted
## Transport authored action offsets through the actual customized rest surface.
## One cached topological neighborhood per position, shared by all 52 targets.
## No nearest-point cross-lip queries and no new expression/amplitude controls.
var caches:Dictionary={}
var last_frames:Dictionary={}
static func outer(a:Vector3,b:Vector3)->Basis:
	return Basis(a*b.x,a*b.y,a*b.z)
static func add_basis(a:Basis,b:Basis)->Basis:
	return Basis(a.x+b.x,a.y+b.y,a.z+b.z)
func prepare(base:ArrayMesh,sparse:Array,normal_details:Array,extra:PackedInt32Array)->Dictionary:
	var key=base.get_rid().get_id()
	if caches.has(key):return caches[key]
	var arrays=base.surface_get_arrays(0);var p:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
	var groups={};var vertex_group=PackedInt32Array();vertex_group.resize(p.size());var representatives=[];var neighbors=[]
	for i in p.size():
		var q=Vector3i(roundi(p[i].x*1000000.),roundi(p[i].y*1000000.),roundi(p[i].z*1000000.))
		if not groups.has(q):groups[q]=representatives.size();representatives.append(i);neighbors.append({})
		vertex_group[i]=groups[q]
	var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX]!=null else PackedInt32Array()
	if indices.is_empty():indices=PackedInt32Array(range(p.size()))
	for f in range(0,indices.size(),3):
		for edge in [[0,1],[1,2],[2,0]]:
			var a=vertex_group[indices[f+edge[0]]];var b=vertex_group[indices[f+edge[1]]]
			if a!=b:neighbors[a][b]=true;neighbors[b][a]=true
	var active={}
	for shapes in [sparse,normal_details]:
		for shape in shapes:
			for index in shape.indices:
				if index<vertex_group.size():active[vertex_group[index]]=true
	for index in extra:
		if index<vertex_group.size():active[vertex_group[index]]=true
	var rows=[]
	for group in representatives.size():
		if not active.has(group):rows.append({});continue
		var vertex:int=representatives[group];var edges=[];var covariance=Basis(Vector3.ZERO,Vector3.ZERO,Vector3.ZERO)
		for neighbor in neighbors[group]:
			var vi:int=representatives[neighbor];var delta:Vector3=p[vi]-p[vertex];var weight=1./maxf(delta.length_squared(),.0000001)
			edges.append({'vertex':vi,'rest':delta,'weight':weight});covariance=add_basis(covariance,outer(delta,delta)*weight)
		var normal:Vector3=n[vertex].normalized();var normal_weight=maxf(1.,float(edges.size())*.5)
		covariance=add_basis(covariance,outer(normal,normal)*normal_weight)
		var valid=absf(covariance.determinant())>.00001
		rows.append({'vertex':vertex,'edges':edges,'normal':normal,'normal_weight':normal_weight,'inverse':covariance.inverse() if valid else Basis.IDENTITY,'valid':valid})
	var active_rows=PackedInt32Array()
	for group in rows.size():
		if not rows[group].is_empty():active_rows.append(group)
	var result={'rows':rows,'vertex_group':vertex_group,'active_rows':active_rows};caches[key]=result;return result
func frames(base:ArrayMesh,points:PackedVector3Array,normals:PackedVector3Array,sparse:Array,normal_details:Array,extra:PackedInt32Array=PackedInt32Array())->Dictionary:
	var data=prepare(base,sparse,normal_details,extra);var key=base.get_rid().get_id();var previous:Dictionary=last_frames.get(key,{})
	var result:Array=[];var normal_frames:Array=[];var valid=PackedByteArray()
	var reuse=not previous.is_empty() and previous.points.size()==points.size() and previous.normals.size()==normals.size()
	if reuse:
		result=previous.result.frames.duplicate();normal_frames=previous.result.normal_frames.duplicate();valid=previous.result.valid.duplicate()
	else:
		result.resize(data.rows.size());result.fill(Basis.IDENTITY);normal_frames.resize(data.rows.size());normal_frames.fill(Basis.IDENTITY);valid.resize(data.rows.size())
	for group in data.active_rows:
		var row:Dictionary=data.rows[group]
		if reuse and points[row.vertex]==previous.points[row.vertex] and normals[row.vertex]==previous.normals[row.vertex]:
			var unchanged=true
			for edge in row.edges:
				if points[edge.vertex]!=previous.points[edge.vertex]:unchanged=false;break
			if unchanged:continue
		var covariance=Basis(Vector3.ZERO,Vector3.ZERO,Vector3.ZERO);var stretch=0.
		for edge in row.edges:
			var delta:Vector3=points[edge.vertex]-points[row.vertex];covariance=add_basis(covariance,outer(delta,edge.rest)*float(edge.weight))
			stretch+=delta.length()/maxf(edge.rest.length(),.000001)
		stretch=clampf(stretch/maxf(1.,row.edges.size()),.4,2.5)
		covariance=add_basis(covariance,outer(normals[row.vertex].normalized(),row.normal)*float(row.normal_weight)*stretch)
		var frame:Basis=covariance*row.inverse
		# Degenerate/folded local edits fall back to the existing conservative map.
		var good=bool(row.valid) and frame.is_finite() and frame.determinant()>.03
		if good:
			for axis in 3:
				var size_=frame[axis].length()
				if size_<.001:good=false;break
				frame[axis]*=clampf(size_,.4,2.5)/size_
		valid[group]=1 if good else 0;result[group]=frame if good else Basis.IDENTITY;normal_frames[group]=frame.inverse().transposed() if good else Basis.IDENTITY
	var output={'frames':result,'normal_frames':normal_frames,'valid':valid,'vertex_group':data.vertex_group}
	# Packed arrays retain immutable snapshots through copy-on-write; later jobs
	# only recompute a frame when its actual one-ring input changed.
	last_frames[key]={'points':points,'normals':normals,'result':output}
	return output
static func has_frame(data:Dictionary,index:int)->bool:
	return not data.is_empty() and index>=0 and index<data.vertex_group.size() and data.valid[data.vertex_group[index]]!=0
static func delta(data:Dictionary,index:int,value:Vector3)->Vector3:
	return data.frames[data.vertex_group[index]]*value
static func normal_delta(data:Dictionary,index:int,reference:Vector3,change:Vector3)->Vector3:
	var matrix:Basis=data.normal_frames[data.vertex_group[index]]
	return (matrix*(reference+change)).normalized()-(matrix*reference).normalized()
