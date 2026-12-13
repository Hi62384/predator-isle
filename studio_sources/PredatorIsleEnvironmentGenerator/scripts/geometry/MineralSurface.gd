extends RefCounted
## Partition the host itself into mineral/stone regions. No overlapping decal
## shell: both sides share exact boundary vertices and relief vanishes there.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/GeometryBuilder.gd")

static func coat(host_parts: Array, target: Dictionary, field: FastNoiseLite, threshold: float, amplitude: float, quality: int, mineral: String) -> void:
	var maximum := _partition_refinement(host_parts, quality)
	var values: Dictionary = {}
	for host in host_parts:
		var retained := G.make_part(str(host.name),host.material)
		for i in range(0,host.indices.size(),3):
			var triangle := _vertices(host,i)
			var normal: Vector3 = (triangle[2].point-triangle[0].point).cross(triangle[1].point-triangle[0].point).normalized()
			if normal.y < -0.3:
				_emit(retained,triangle,normal)
				continue
			var center: Vector3 = (triangle[0].point+triangle[1].point+triangle[2].point)/3.0
			var close := _coat_cached(center,field,threshold,mineral,values)>-0.16
			for vertex in triangle:
				close = close or _coat_cached(vertex.point,field,threshold,mineral,values)>-0.16
			var divisions: int = 1 # Host LOD already bounds feature sampling; independent refinements create T-junctions.
			for polygon in _subdivide(triangle,divisions):
				var low := INF
				var high := -INF
				for vertex in polygon:
					vertex.value = _coat_cached(vertex.point,field,threshold,mineral,values)
					low = minf(low,vertex.value)
					high = maxf(high,vertex.value)
				if high <= 0.0:
					_emit(retained,polygon,normal)
					continue
				var inside: Array
				if low >= 0.0:
					inside = polygon.duplicate(true)
				else:
					_emit(retained,_clip(polygon,"value",false),normal)
					inside = _clip(polygon,"value",true)
				_relief(inside,normal,field,amplitude,false)
				_emit(target,inside,normal,true)
		_replace_geometry(host,retained)
	# Preserve interpolated host normals at exact mineral boundaries.

static func seam(host_parts: Array, target: Dictionary, plane: Vector3, distance: float, width: float, field: FastNoiseLite, warp: float, quality: int, smooth: bool = true) -> Array:
	var samples: Array = []
	var maximum := _partition_refinement(host_parts, quality)
	var values: Dictionary = {}
	for host in host_parts:
		var retained := G.make_part(str(host.name),host.material)
		for i in range(0,host.indices.size(),3):
			var triangle := _vertices(host,i)
			var normal: Vector3 = (triangle[2].point-triangle[0].point).cross(triangle[1].point-triangle[0].point).normalized()
			if normal.y < -0.35:
				_emit(retained,triangle,normal)
				continue
			var low := INF
			var high := -INF
			for vertex in triangle:
				var signed: float = _seam_cached(vertex.point,plane,distance,width,field,warp,values).x
				low=minf(low,signed)
				high=maxf(high,signed)
			if low > width*1.8 or high < -width*1.8:
				_emit(retained,triangle,normal)
				continue
			var divisions: int = 1
			for polygon in _subdivide(triangle,divisions):
				for vertex in polygon:
					var point: Vector3 = vertex.point
					var sample := _seam_cached(point,plane,distance,width,field,warp,values)
					vertex.low=sample.x+sample.y
					vertex.high=sample.y-sample.x
				_emit(retained,_clip(polygon,"low",false),normal)
				_emit(retained,_clip(polygon,"high",false),normal)
				var inside := _clip(_clip(polygon,"low",true),"high",true)
				if inside.size()<3:
					continue
				var center := Vector3.ZERO
				for vertex in inside:
					center += vertex.point
				center/=float(inside.size())
				samples.append({"point":center,"normal":normal})
				for vertex in inside:
					vertex.value=minf(vertex.low,vertex.high)/maxf(width,0.00001)*0.15
				_relief(inside,normal,field,width*0.14,true)
				_emit(target,inside,normal,true)
		_replace_geometry(host,retained)
	# Preserve interpolated host normals at exact mineral boundaries.
	return samples

static func _partition_refinement(parts: Array, quality: int) -> int:
	# Refinement is a shared region budget, never a fresh full-mesh multiplier
	# at every coat / fracture pass. The clipping itself is retained at all LODs.
	var triangles := 0
	for part in parts:
		triangles += part.indices.size() / 3
	var budget: int = [1800, 4200, 8000][clampi(quality,0,2)]
	return clampi(int(sqrt(float(budget)/maxi(triangles,1))),1,[1,2,2][clampi(quality,0,2)])

static func _coat_cached(point: Vector3, field: FastNoiseLite, threshold: float, mineral: String, values: Dictionary) -> float:
	if not values.has(point):
		values[point] = _coat_value(point,field,threshold,mineral)
	return values[point]

static func _seam_cached(point: Vector3, plane: Vector3, distance: float, width: float, field: FastNoiseLite, warp: float, values: Dictionary) -> Vector2:
	if not values.has(point):
		values[point] = Vector2(plane.dot(point)-distance+field.get_noise_3dv(point)*warp,
			width*clampf(0.42+field.get_noise_3dv(point*3.1)*2.2,0.006,1.6))
	return values[point]

static func _coat_value(point: Vector3, field: FastNoiseLite, threshold: float, mineral: String) -> float:
	# A fragmented weathering front, not a single low-frequency camouflage mask.
	var large := field.get_noise_3dv(point*1.15)
	var granular := field.get_noise_3dv(point*5.3)
	var fine := field.get_noise_3dv(point*13.7)
	if mineral in ["iron","titanium"]:
		return granular*0.75+fine*0.28+large*0.23-threshold*0.65
	return large*0.52+granular*0.58+fine*0.14-threshold

static func _vertices(host: Dictionary, offset: int) -> Array:
	var result: Array = []
	for j in range(3):
		var index: int = host.indices[offset+j]
		result.append({"point":host.vertices[index],"normal":host.normals[index],"uv":host.uvs[index],"color":host.colors[index]})
	return result

static func _mix(a: Dictionary,b: Dictionary,t: float) -> Dictionary:
	var output := {"point":a.point.lerp(b.point,t),"normal":a.normal.lerp(b.normal,t).normalized(),"uv":a.uv.lerp(b.uv,t),"color":a.color.lerp(b.color,t)}
	for key in ["value","low","high"]:
		if a.has(key) and b.has(key):
			output[key]=lerpf(a[key],b[key],t)
	return output

static func _barycentric(triangle: Array,u: float,v: float) -> Dictionary:
	var w := 1.0-u-v
	return {"point":triangle[0].point*w+triangle[1].point*u+triangle[2].point*v,
		"normal":(triangle[0].normal*w+triangle[1].normal*u+triangle[2].normal*v).normalized(),
		"uv":triangle[0].uv*w+triangle[1].uv*u+triangle[2].uv*v,
		"color":triangle[0].color*w+triangle[1].color*u+triangle[2].color*v}

static func _refinement(triangle: Array,maximum: int,spacing: float) -> int:
	# Refine in physical feature units, not again at every partition pass.
	# Already-small gravel facets and earlier clipped slivers stay unchanged.
	var longest := 0.0
	for i in range(3):
		longest=maxf(longest,triangle[i].point.distance_to(triangle[(i+1)%3].point))
	# A long, already-clipped sliver has almost no area and must not trigger
	# another square subdivision merely because its longest edge is long.
	var twice_area: float = (triangle[1].point-triangle[0].point).cross(triangle[2].point-triangle[0].point).length()
	var feature_span := minf(longest,twice_area/maxf(longest,0.0001)*2.0)
	return clampi(int(ceil(feature_span/maxf(spacing,0.0001))),1,maximum)

static func _subdivide(triangle: Array,divisions: int) -> Array:
	if divisions <= 1:
		return [triangle]
	var output: Array = []
	for row in range(divisions):
		for col in range(divisions-row):
			var a := _barycentric(triangle,float(row)/divisions,float(col)/divisions)
			var b := _barycentric(triangle,float(row+1)/divisions,float(col)/divisions)
			var c := _barycentric(triangle,float(row)/divisions,float(col+1)/divisions)
			output.append([a,b,c])
			if col+row<divisions-1:
				var d := _barycentric(triangle,float(row+1)/divisions,float(col+1)/divisions)
				output.append([b,d,c])
	return output

static func _clip(polygon: Array,key: String,positive: bool) -> Array:
	var output: Array = []
	for i in range(polygon.size()):
		var a: Dictionary=polygon[i]
		var b: Dictionary=polygon[(i+1)%polygon.size()]
		var da: float=a[key] if positive else -a[key]
		var db: float=b[key] if positive else -b[key]
		if da>=0.0:
			output.append(a.duplicate())
		if (da>0.0)!=(db>0.0):
			output.append(_mix(a,b,da/(da-db)))
	return output

static func _relief(polygon: Array,normal: Vector3,field: FastNoiseLite,amplitude: float,seam_fill: bool) -> void:
	for vertex in polygon:
		var point: Vector3=vertex.point
		var margin:=smoothstep(0.0,0.10,maxf(0.0,float(vertex.value)))
		var grain:=field.get_noise_3dv(point*17.3)
		var relief: float=(grain*0.75+(-0.25 if seam_fill else 0.15))*amplitude*margin
		# The integrated mineral skin uses the exact host positions/UV chart.
		# Per-triangle-normal displacement separated every adjacent patch into
		# a floating flake. Grain belongs in the portable PBR normal map here.
		vertex.point=point
		var tint:=clampf(0.9+grain*0.18+field.get_noise_3dv(point*4.1)*0.12,0.72,1.0)
		vertex.color=Color(tint,tint,tint,1.0)

static func _emit(part: Dictionary,polygon: Array,normal: Vector3,mineral: bool=false) -> void:
	for i in range(1,polygon.size()-1):
		var vertices: Array=[polygon[0],polygon[i],polygon[i+1]]
		var face: Vector3=(vertices[2].point-vertices[0].point).cross(vertices[1].point-vertices[0].point)
		# Clipped slivers are real shared boundaries. A world-size area cutoff
		# silently removed them, leaving holes; discard only collapsed faces.
		if face.length_squared() <= 1.0e-26: continue
		if face.dot(normal)<0.0:
			var swapped: Dictionary=vertices[1]
			vertices[1]=vertices[2]
			vertices[2]=swapped
			face=-face
		face=face.normalized()
		var start: int=part.vertices.size()
		for vertex in vertices:
			part.vertices.append(vertex.point)
			part.uvs.append(vertex.uv)
			part.colors.append(vertex.color)
			var n: Vector3=vertex.normal
			part.normals.append(n if n.dot(face)>0.1 else face)
		part.indices.append_array(PackedInt32Array([start,start+1,start+2]))

static func stitch_partitions(parts: Array, scale: float) -> void:
	# Material boundaries are parts of ONE closed surface. Later vein passes
	# can split an edge on only one side; conform those T-junctions explicitly.
	# Spatially index only boundary vertices, not an all-pairs mesh scan.
	var epsilon := maxf(scale*0.000001,0.00000001)
	var cell := maxf(scale*0.09,0.00001)
	var positions: Array[Vector3]=[]
	var ids: Dictionary={}
	var canonical: Dictionary={}
	var weld_buckets: Dictionary={}
	var edges: Dictionary={}
	for part in parts:
		for i in range(part.vertices.size()):
			var original: Vector3=part.vertices[i]
			var point: Vector3=canonical.get(original,original)
			if not canonical.has(original):
				var bucket:=Vector3i((original/(epsilon*2.0)).floor())
				var nearest: int=-1
				var best:=epsilon*epsilon*4.0
				for dx in range(-1,2):
					for dy in range(-1,2):
						for dz in range(-1,2):
							for candidate in weld_buckets.get(bucket+Vector3i(dx,dy,dz),[]):
								var distance: float=original.distance_squared_to(positions[candidate])
								if distance<best:
									best=distance
									nearest=candidate
				if nearest>=0:
					point=positions[nearest]
				else:
					ids[point]=positions.size()
					if not weld_buckets.has(bucket): weld_buckets[bucket]=[]
					weld_buckets[bucket].append(positions.size())
					positions.append(point)
				canonical[original]=point
			part.vertices[i]=point
		for offset in range(0,part.indices.size(),3):
			for side in range(3):
				var a: int=ids[part.vertices[part.indices[offset+side]]]
				var b: int=ids[part.vertices[part.indices[offset+(side+1)%3]]]
				if a==b: continue
				var key:=Vector2i(mini(a,b),maxi(a,b))
				edges[key]=int(edges.get(key,0))+1
	var boundary_points: Dictionary={}
	for key in edges:
		if edges[key]==1:
			boundary_points[key.x]=true
			boundary_points[key.y]=true
	var buckets: Dictionary={}
	for index in boundary_points:
		var key:=Vector3i((positions[index]/cell).floor())
		if not buckets.has(key): buckets[key]=[]
		buckets[key].append(index)
	var split_edges: Dictionary={}
	for key in edges:
		if edges[key]!=1: continue
		var a: Vector3=positions[key.x]
		var b: Vector3=positions[key.y]
		var edge:=b-a
		var length_squared:=edge.length_squared()
		if length_squared<=epsilon*epsilon: continue
		var steps:=maxi(1,int(ceil(sqrt(length_squared)/cell)))
		var candidates: Dictionary={}
		for step in range(steps+1):
			var bucket:=Vector3i((a.lerp(b,float(step)/steps)/cell).floor())
			for dx in range(-1,2):
				for dy in range(-1,2):
					for dz in range(-1,2):
						for index in buckets.get(bucket+Vector3i(dx,dy,dz),[]): candidates[index]=true
		var splits: Array=[]
		for index in candidates:
			if index==key.x or index==key.y: continue
			var point: Vector3=positions[index]
			var t: float=(point-a).dot(edge)/length_squared
			if t>0.000001 and t<0.999999 and point.distance_squared_to(a+edge*t)<=epsilon*epsilon*2.1:
				splits.append({"t":t,"point":point})
		if not splits.is_empty():
			splits.sort_custom(func(x: Dictionary,y: Dictionary)->bool:return x.t<y.t)
			split_edges[key]=splits
	for part in parts:
		var replacement:=G.make_part(part.name,part.material)
		for offset in range(0,part.indices.size(),3):
			var triangle:=_vertices(part,offset)
			var polygon: Array=[]
			var split:=false
			for side in range(3):
				var va: Dictionary=triangle[side]
				var vb: Dictionary=triangle[(side+1)%3]
				polygon.append(va)
				var a: int=ids[va.point]
				var b: int=ids[vb.point]
				var key:=Vector2i(mini(a,b),maxi(a,b))
				var inserts: Array=split_edges.get(key,[]).duplicate()
				if a>b: inserts.reverse()
				for inserted in inserts:
					var vertex:=_mix(va,vb,inserted.t if a<b else 1.0-inserted.t)
					vertex.point=inserted.point
					polygon.append(vertex)
					split=true
			var normal: Vector3=(triangle[2].point-triangle[0].point).cross(triangle[1].point-triangle[0].point).normalized()
			if split:
				var center:=_barycentric(triangle,1.0/3.0,1.0/3.0)
				for side in range(polygon.size()): _emit(replacement,[center,polygon[side],polygon[(side+1)%polygon.size()]],normal)
			else:
				_emit(replacement,triangle,normal)
		_replace_geometry(part,replacement)

static func _replace_geometry(target: Dictionary,source: Dictionary) -> void:
	for key in ["vertices","normals","uvs","indices","colors"]:
		target[key]=source[key]

static func closest_on_triangle(point: Vector3,triangle: Array) -> Vector3:
	var a: Vector3=triangle[0]
	var b: Vector3=triangle[1]
	var c: Vector3=triangle[2]
	var ab:=b-a
	var ac:=c-a
	var normal:=ab.cross(ac).normalized()
	var projected:=point-normal*(point-a).dot(normal)
	var d00:=ab.dot(ab)
	var d01:=ab.dot(ac)
	var d11:=ac.dot(ac)
	var denominator:=d00*d11-d01*d01
	if absf(denominator)>0.000000000001:
		var ap:=projected-a
		var u:=(d11*ap.dot(ab)-d01*ap.dot(ac))/denominator
		var v:=(d00*ap.dot(ac)-d01*ap.dot(ab))/denominator
		if u>=0.0 and v>=0.0 and u+v<=1.0:
			return projected
	var nearest:=a
	var best:=INF
	for i in range(3):
		var start: Vector3=triangle[i]
		var edge: Vector3=triangle[(i+1)%3]-start
		var candidate:=start+edge*clampf((point-start).dot(edge)/maxf(edge.length_squared(),0.000000000001),0.0,1.0)
		var distance:=candidate.distance_squared_to(point)
		if distance<best:
			best=distance
			nearest=candidate
	return nearest
