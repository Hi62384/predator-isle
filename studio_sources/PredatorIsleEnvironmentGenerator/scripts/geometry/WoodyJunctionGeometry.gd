extends RefCounted
## A branch graph skin. Internal forks are a single indexed pair-of-pants surface,
## not capped cones laid across the parent. The bounded junction projection only
## evaluates three incident capsules; there is no dense/global voxel operation.
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")

static func graph(points: PackedVector3Array, radii: PackedFloat32Array, quality: int) -> Dictionary:
	return {"paths":[{"points":points,"radii":radii,"parent":-1,"at":0.0,"children":[],"bounds":_path_bounds(points,radii),"max_radius":_maximum_radius(radii)}],"quality":quality,"root_lobes":0,"root_flare":0.0,"junctions":0}

static func add_path(g: Dictionary, points: PackedVector3Array, radii: PackedFloat32Array, parent: int, at: float, avoid_other_limbs: bool=false) -> int:
	var id: int = g.paths.size()
	at = clampf(at,0.001,0.999)
	var copy := points.duplicate()
	copy[0] = _point(g.paths[parent],at)
	var safe_radii := radii.duplicate()
	for i in safe_radii.size(): safe_radii[i]=maxf(safe_radii[i],float(g.paths[0].radii[0])*.0005)
	if avoid_other_limbs:
		var original:=copy.duplicate()
		var parent_path: Dictionary=g.paths[parent]
		var segment:=mini(int(at*(parent_path.points.size()-1)),parent_path.points.size()-2)
		var axis: Vector3=(parent_path.points[segment+1]-parent_path.points[segment]).normalized()
		var fitted:=false
		for angle in [0.0,.18,-.18,.36,-.36,.55,-.55]:
			var rotation:=Basis(axis,float(angle))
			copy=original.duplicate()
			for i in range(1,copy.size()):copy[i]=copy[0]+rotation*(original[i]-original[0])
			if not _crosses_other_limb(g,copy,safe_radii,parent):
				fitted=true
				if angle!=0.0:g["reoriented_paths"]=int(g.get("reoriented_paths",0))+1
				break
		if not fitted:
			g["pruned_collision_paths"]=int(g.get("pruned_collision_paths",0))+1
			return -1
	g.paths.append({"points":copy,"radii":safe_radii,"parent":parent,"at":at,"children":[],"bounds":_path_bounds(copy,safe_radii),"max_radius":_maximum_radius(safe_radii)})
	g.paths[parent].children.append(id)
	return id

static func _maximum_radius(radii: PackedFloat32Array) -> float:
	var result:=0.0
	for radius in radii:result=maxf(result,radius)
	return result

static func _path_bounds(points: PackedVector3Array, radii: PackedFloat32Array) -> AABB:
	var result:=AABB(points[0],Vector3.ZERO)
	for point in points:result=result.expand(point)
	return result.grow(_maximum_radius(radii)*1.12+.002)

static func _crosses_other_limb(g: Dictionary, points: PackedVector3Array, radii: PackedFloat32Array, parent: int) -> bool:
	var ancestors: Dictionary={}
	var ancestor:=parent
	while ancestor>=0:ancestors[ancestor]=true;ancestor=int(g.paths[ancestor].parent)
	var threshold:=.005 # 10 mm local diameter: finer terminal contacts are advisory.
	var candidate_radius:=_maximum_radius(radii)
	if candidate_radius<threshold:return false
	var bounds:=_path_bounds(points,radii)
	for pi in g.paths.size():
		if ancestors.has(pi):continue
		var path: Dictionary=g.paths[pi]
		if float(path.max_radius)<threshold or not bounds.intersects(path.bounds):continue
		for i in range(points.size()-1):
			for j in range(path.points.size()-1):
				var near: PackedVector3Array=Geometry3D.get_closest_points_between_segments(points[i],points[i+1],path.points[j],path.points[j+1])
				var da: Vector3=points[i+1]-points[i];var db: Vector3=path.points[j+1]-path.points[j]
				var ta:=clampf((near[0]-points[i]).dot(da)/maxf(da.length_squared(),.0000000001),0,1)
				var tb:=clampf((near[1]-path.points[j]).dot(db)/maxf(db.length_squared(),.0000000001),0,1)
				var ra:=lerpf(radii[i],radii[i+1],ta);var rb:=lerpf(path.radii[j],path.radii[j+1],tb)
				if minf(ra,rb)<threshold:continue
				if near[0].distance_squared_to(near[1])<pow((ra+rb)*1.12+.002,2):return true
	return false

static func _point(path: Dictionary, t: float) -> Vector3:
	var v: float = t*(path.points.size()-1)
	var i := mini(int(v),path.points.size()-2)
	return path.points[i].lerp(path.points[i+1],v-i)

static func _radius(path: Dictionary, t: float) -> float:
	var v: float = t*(path.radii.size()-1)
	var i := mini(int(v),path.radii.size()-2)
	return lerpf(path.radii[i],path.radii[i+1],v-i)

static func build(g: Dictionary, part: Dictionary) -> Dictionary:
	part["_uv_period"]={}
	part["_uv_links"]=[]
	part["_junction_charts"]=[]
	var debug: bool=OS.get_environment("PREDATOR_WOOD_DIAGNOSTICS")=="1"
	if debug:part["_qa_spans"]=[]
	var nodes: Array = []
	var edges: Array = []
	var starts: Dictionary = {}
	for pi in g.paths.size():
		var path: Dictionary = g.paths[pi]
		var breaks: Array = [{"t":0.0,"child":-1}]
		for child in path.children:
			breaks.append({"t":float(g.paths[child].at),"child":child})
		breaks.append({"t":1.0,"child":-1})
		breaks.sort_custom(func(a,b): return a.t < b.t)
		var previous := -1
		for bi in breaks.size():
			var t: float = breaks[bi].t
			var id: int
			if bi == 0 and pi > 0:
				id = starts[pi]
			else:
				id = nodes.size()
				nodes.append({"p":_point(path,t),"edges":[],"distance":0.0})
			if breaks[bi].child >= 0: starts[breaks[bi].child] = id
			if previous >= 0:
				var lo: float = breaks[bi-1].t
				var pts := PackedVector3Array([nodes[previous].p])
				var rr := PackedFloat32Array([_radius(path,lo)])
				for k in range(1,path.points.size()-1):
					var kt: float = float(k)/(path.points.size()-1)
					if kt > lo+.00001 and kt < t-.00001:
						pts.append(path.points[k]); rr.append(path.radii[k])
				pts.append(nodes[id].p); rr.append(_radius(path,t))
				var length := 0.0
				for k in range(1,pts.size()): length += pts[k].distance_to(pts[k-1])
				var ei := edges.size()
				edges.append({"path_index":pi,"path_parent":path.parent,"a":previous,"b":id,"points":pts,"radii":rr,"length":length,"rings":{},"cuts":{},"v":float(nodes[previous].distance)})
				nodes[previous].edges.append(ei); nodes[id].edges.append(ei)
				nodes[id].distance = float(nodes[previous].distance)+length
			previous = id
	if bool(g.get("conserve_pipe_area",true)): _conserve_pipe_area(nodes,edges,float(g.get("minimum_skin_radius",0.0)))
	# Adaptive even-sided rings are joined with a monotone zipper.
	var sides: int = [8,12,14][int(g.quality)]
	for ni in nodes.size():
		var node: Dictionary = nodes[ni]
		var incident: Array = []
		for ei in node.edges:
			var edge: Dictionary = edges[ei]
			var begin: bool = edge.a == ni
			var p: PackedVector3Array = edge.points
			var direction: Vector3 = (p[1]-p[0]).normalized() if begin else (p[-2]-p[-1]).normalized()
			var r: float = edge.radii[0] if begin else edge.radii[-1]
			incident.append({"edge":ei,"begin":begin,"dir":direction,"r":r,"cut":0.0})
		if incident.size() == 3:
			g.junctions += 1
			var max_r := maxf(incident[0].r,maxf(incident[1].r,incident[2].r))
			var refine:=2 if int(g.quality)>0 and max_r>float(g.paths[0].radii[0])*.40 and not g.has("ring_sides") else 1
			for item in incident:
				item.cut = minf(maxf(item.r*1.25,max_r*.7),float(edges[item.edge].length)*.34)
			# Each circular port must lie inside the other two port half-spaces.
			# Sphere-distance alone is insufficient for acute forks and causes folds.
			for attempt in 12:
				for i in 3:
					for j in 3:
						if i==j:continue
						var cosine: float=clampf(incident[i].dir.dot(incident[j].dir),-1,1)
						var required: float=incident[i].cut*cosine+incident[i].r*sqrt(maxf(0,1-cosine*cosine))
						incident[j].cut=minf(maxf(incident[j].cut,required*1.015),float(edges[incident[j].edge].length)*.43)
			_clear_junction_ports(incident,edges)
			var plane: Vector3 = (incident[1].dir-incident[0].dir).cross(incident[2].dir-incident[0].dir).normalized()
			if plane.length_squared()<.5: plane=G.basis_y(incident[0].dir).x
			for item in incident:
				var sample := _sample(edges[item.edge],item.cut if item.begin else float(edges[item.edge].length)-item.cut)
				item.center=sample.p; item.r=sample.r
				item.dir=sample.dir if item.begin else -sample.dir
				item.axis=(plane-item.dir*plane.dot(item.dir)).normalized()
				item.side=item.axis.cross(item.dir).normalized()
				item.ring=_ring(part,item.center,item.dir,item.r,item.axis,_sides(item.r,g)*refine,float(node.distance)+(item.cut if item.begin else -item.cut),g)
				edges[item.edge].rings[ni]=item.ring
				edges[item.edge].cuts[ni]=item.cut
			for i in 3:
				for j in 3:
					if i==j:continue
					for idx in incident[i].ring:
						var clearance: float=(incident[j].center-part.vertices[idx]).dot(incident[j].dir)
						if clearance < -max_r*.02:
							g["port_domain_violations"]=int(g.get("port_domain_violations",0))+1
			var face_start: int=part.indices.size()/3
			_junction(part,node.p,incident,3 if refine>1 else 1)
			if debug:part._qa_spans.append({"kind":"junction","node":ni,"position":node.p,"start":face_start,"end":part.indices.size()/3,"incident":incident})
		elif incident.size() == 1 and not incident[0].begin:
			var tip:=G.vertex(part,node.p,-incident[0].dir,Vector2(0,float(node.distance)))
			part._uv_period[tip]=TAU*float(incident[0].r)
			edges[incident[0].edge].rings[ni]=PackedInt32Array([tip])
			edges[incident[0].edge].cuts[ni]=0.0
		elif incident.size() <= 2:
			var tangent: Vector3 = incident[0].dir
			if incident.size()==2: tangent=(incident[0].dir-incident[1].dir).normalized()
			var r: float = incident[0].r
			if incident.size()==2: r=(r+incident[1].r)*.5
			var ring := _ring(part,node.p,tangent,r,G.basis_y(tangent).x,_sides(r,g),float(node.distance),g)
			for item in incident:
				edges[item.edge].rings[ni]=ring
				edges[item.edge].cuts[ni]=0.0
			if incident.size()==1:
				var cap := G.vertex(part,node.p,-incident[0].dir,Vector2(0,float(node.distance)))
				for j in ring.size(): _face(part,cap,ring[j],ring[(j+1)%ring.size()])
	for edge in edges:
		var face_start: int=part.indices.size()/3
		var cut_a: float = edge.cuts[edge.a]
		var cut_b: float = edge.cuts[edge.b]
		var samples: Array = []
		var start_margin: float=float(_sample(edge,cut_a).r)*.75
		var end_margin: float=float(_sample(edge,float(edge.length)-cut_b).r)*.75
		var distance := 0.0
		for k in range(1,edge.points.size()-1):
			distance += edge.points[k].distance_to(edge.points[k-1])
			if distance > cut_a+start_margin+.00001 and distance < edge.length-cut_b-end_margin-.00001: samples.append(distance)
		# Basal flare has its own longitudinal rings; its toes are part of the trunk skin.
		if edge.a == 0 and int(g.root_lobes)>0:
			for d in [float(g.paths[0].radii[0])*.30,float(g.paths[0].radii[0])*.85]:
				if d < edge.length-cut_b-.00001: samples.append(d)
		if edge.a==0 and bool(g.get("hollow",false)):
			if bool(g.get("young_oak_hollow",false)):
				# Very dense tilted rings can overlap on a small curved trunk.
				# The oval clip supplies the rim tessellation; sample the young
				# basal surface at radius-spaced intervals instead of twelve rings.
				var base_radius:float=g.paths[0].radii[0]
				for factor in [1.8,3.0,4.2]:
					var d:float=base_radius*factor
					var clear:bool=d>cut_a+base_radius*.5 and d<edge.length-cut_b-base_radius*.5
					for other in samples:
						if absf(d-float(other))<base_radius*.65:clear=false
					if clear:samples.append(d)
			else:
				for k in range(1,13):
					var d: float=float(k)/13.0*(float(edge.length)-cut_b)
					if d>cut_a+.00001:samples.append(d)
		if bool(g.get("short_terminal_caps",false)) and edge.rings[edge.b].size()==1:
			# Close the terminal over a radius-sized distance, not the entire last
			# longitudinal segment (which formerly made metre-long spear caps).
			var tip_r: float=edge.radii[-1]
			var cap_length:=minf(tip_r*1.25,float(edge.length)*.12)
			if cap_length>.00001:
				for d in [float(edge.length)-cap_length,float(edge.length)-cap_length*.3]:
					if d>cut_a+start_margin+.00001:samples.append(d)
		samples.sort()
		var previous: PackedInt32Array = edge.rings[edge.a]
		for d in samples:
			var sample := _sample(edge,d)
			var ring := _ring(part,sample.p,sample.dir,sample.r,G.basis_y(sample.dir).x,_sides(sample.r,g),float(edge.v)+d,g)
			_connect(part,previous,ring); previous=ring
		_connect(part,previous,edge.rings[edge.b])
		if debug:part._qa_spans.append({"kind":"span","path_index":edge.path_index,"path_parent":edge.path_parent,"a":edge.a,"b":edge.b,"points":edge.points,"radii":edge.radii,"start":face_start,"end":part.indices.size()/3})
	if bool(g.get("hollow",false)): _hollow_shell(part,g,nodes)
	_update_uv_links(part)
	_junction_uvs(part)
	_orient(part)
	_isolate_cavity_rim(part)
	_recompute_normals(part)
	_cavity_interior_uvs(part)
	_split_uv_seams(part)
	_compact_vertices(part)
	return {"junctions":g.junctions,"graph_nodes":nodes.size(),"graph_spans":edges.size(),"topology":"shared-index trivalent branch skin","port_domain_violations":g.get("port_domain_violations",0)}

static func _clear_junction_ports(incident: Array, edges: Array) -> void:
	# Solve against the actual curved path samples, not the initial tangent at
	# the branch node. A cut crossing a bend changes both its plane and radius.
	for iteration in 18:
		for item in incident:
			var edge: Dictionary=edges[item.edge]
			var sample:=_sample(edge,item.cut if item.begin else float(edge.length)-item.cut)
			item.center=sample.p;item.r=sample.r
			item.dir=sample.dir if item.begin else -sample.dir
		var changed:=false
		for j in 3:
			var deficit:=0.0
			for i in 3:
				if i==j:continue
				var cosine: float=clampf(incident[i].dir.dot(incident[j].dir),-1,1)
				var clearance: float=(incident[j].center-incident[i].center).dot(incident[j].dir)-float(incident[i].r)*sqrt(maxf(0,1-cosine*cosine))
				deficit=maxf(deficit,-clearance+float(incident[i].r)*.025)
			if deficit>0:
				var before: float=incident[j].cut
				incident[j].cut=minf(before+deficit*1.05,float(edges[incident[j].edge].length)*.47)
				changed=changed or incident[j].cut>before+.0000001
		if not changed:break

static func _sample(edge: Dictionary, distance: float) -> Dictionary:
	var travelled := 0.0
	for k in range(edge.points.size()-1):
		var length: float = edge.points[k].distance_to(edge.points[k+1])
		if travelled+length >= distance-.000001 or k == edge.points.size()-2:
			var t := clampf((distance-travelled)/maxf(length,.000001),0,1)
			return {"p":edge.points[k].lerp(edge.points[k+1],t),"r":lerpf(edge.radii[k],edge.radii[k+1],t),"dir":(edge.points[k+1]-edge.points[k]).normalized()}
		travelled += length
	return {}

static func _ring(part: Dictionary, center: Vector3, direction: Vector3, radius: float, axis: Vector3, sides: int, v: float, graph_data: Dictionary) -> PackedInt32Array:
	var result := PackedInt32Array()
	var side := axis.cross(direction).normalized()
	var trunk_r: float = graph_data.paths[0].radii[0]
	for j in sides:
		var a := TAU*float(j)/sides
		var radial := axis*cos(a)+side*sin(a)
		var r := radius
		if int(graph_data.root_lobes)>0 and center.y < trunk_r*.85:
			var falloff := pow(clampf(1-center.y/maxf(trunk_r*.85,.001),0,1),1.6)
			var azimuth := atan2(radial.z,radial.x)
			var lobes := pow(maxf(0,.5+.5*cos(azimuth*int(graph_data.root_lobes)+.7)),3.0)
			r *= 1+falloff*(.20+float(graph_data.root_flare)*lobes)
		var position:=center+radial*r
		if absf(center.y)<.0000001:position.y=0.0
		var idx:=G.vertex(part,position,radial,Vector2(float(j)/sides*TAU*radius,v))
		part._uv_period[idx]=TAU*radius
		result.append(idx)
	return result

static func _sides(radius: float, g: Dictionary) -> int:
	if g.has("ring_sides"):return clampi(int(g.ring_sides)/2*2,6,72)
	var ratio: float=radius/maxf(g.paths[0].radii[0],.00001)
	if ratio>.25: return [8,12,14][int(g.quality)]
	if ratio>.065: return [6,8,10][int(g.quality)]
	return [4,4,6][int(g.quality)]

static func _connect(part: Dictionary, a: PackedInt32Array, b: PackedInt32Array) -> void:
	var n:=a.size(); var m:=b.size()
	if m==1:
		for j in n:_face(part,a[j],a[(j+1)%n],b[0])
		return
	if n==1:
		for j in m:_face(part,a[0],b[j],b[(j+1)%m])
		return
	var best:=INF; var offset:=0; var sign:=1
	for reverse in [1,-1]:
		for shift in m:
			var error:=0.0
			for j in n: error+=part.vertices[a[j]].distance_squared_to(part.vertices[b[posmod(shift+reverse*int(round(float(j)*m/n)),m)]])
			if error<best: best=error;offset=shift;sign=reverse
	var aa:=a.duplicate();aa.append(a[0])
	var bb:=PackedInt32Array()
	for j in range(m+1):bb.append(b[posmod(offset+sign*j,m)])
	var base_u: float=part.uvs[a[0]].x
	var period: float=part._uv_period.get(b[0],1.0)
	for j in m:part.uvs[bb[j]]=Vector2(base_u+float(j)/m*period,part.uvs[bb[j]].y)
	_bridge(part,aa,bb)

static func _bridge(part: Dictionary, a: PackedInt32Array, b: PackedInt32Array) -> void:
	var n:=a.size()-1;var m:=b.size()-1;var i:=0;var j:=0
	while i<n or j<m:
		var na: float=float(i+1)/n if i<n else INF
		var nb: float=float(j+1)/m if j<m else INF
		if absf(na-nb)<.000001:
			_quad(part,a[i],a[i+1],b[j+1],b[j]);i+=1;j+=1
		elif na<nb:
			_face(part,a[i],a[i+1],b[j]);i+=1
		else:
			_face(part,a[i],b[j+1],b[j]);j+=1

static func _arc_sample(part: Dictionary, arc: PackedInt32Array, t: float) -> Dictionary:
	var f:=t*(arc.size()-1);var i:=mini(int(f),arc.size()-2)
	return {"p":part.vertices[arc[i]].lerp(part.vertices[arc[i+1]],f-i),"uv":part.uvs[arc[i]].lerp(part.uvs[arc[i+1]],f-i),"indices":[arc[i],arc[i+1]],"weights":[1-(f-i),f-i]}

static func _junction(part: Dictionary, center: Vector3, incident: Array, axial_rows: int) -> void:
	var first_vertex: int=part.vertices.size()
	var first_face: int=part.indices.size()
	var halves: Dictionary={};var mid_front: Dictionary={};var mid_back: Dictionary={}
	for i in 3:
		var n: int=incident[i].ring.size();var half:=n/2
		var others: Array=[]
		for j in 3:
			if i!=j: others.append(j)
		var positive: int=others[0] if incident[i].side.dot(incident[others[0]].dir)>incident[i].side.dot(incident[others[1]].dir) else others[1]
		for j in others:
			var arc:=PackedInt32Array()
			for k in range(half+1):arc.append(incident[i].ring[k if j==positive else posmod(-k,n)])
			halves[Vector2i(i,j)]=arc
	for pair in [Vector2i(0,1),Vector2i(1,2),Vector2i(2,0)]:
		var a: PackedInt32Array=halves[pair];var b: PackedInt32Array=halves[Vector2i(pair.y,pair.x)]
		var previous:=a;var count:=maxi(a.size(),b.size())
		var front:=PackedInt32Array();var back:=PackedInt32Array()
		for row in range(1,axial_rows+1):
			var blend:=float(row)/(axial_rows+1)
			var mid:=PackedInt32Array()
			for k in count:
				var pa:=_arc_sample(part,a,float(k)/(count-1));var pb:=_arc_sample(part,b,float(k)/(count-1))
				var v: Vector3=_project(pa.p.lerp(pb.p,blend),center,incident)
				var idx:=G.vertex(part,v,(v-center).normalized(),pa.uv.lerp(pb.uv,blend))
				mid.append(idx)
				part._uv_links.append({"index":idx,"parents":pa.indices+pb.indices,"weights":[pa.weights[0]*(1-blend),pa.weights[1]*(1-blend),pb.weights[0]*blend,pb.weights[1]*blend]})
			_bridge(part,previous,mid);previous=mid
			front.append(mid[0]);back.append(mid[-1])
		_bridge(part,previous,b)
		mid_front[pair]=front;mid_back[pair]=back
	for end in [0,1]:
		var mids: Dictionary=mid_front if end==0 else mid_back
		var ring:=PackedInt32Array()
		for pair in [Vector2i(0,1),Vector2i(1,2),Vector2i(2,0)]:
			var item: Dictionary=incident[pair.x]
			ring.append(item.ring[0 if end==0 else item.ring.size()/2])
			ring.append_array(mids[pair])
		var position:=Vector3.ZERO;var uv:=Vector2.ZERO
		for idx in ring:position+=part.vertices[idx];uv+=part.uvs[idx]
		position=_project(position/ring.size(),center,incident)
		var c:=G.vertex(part,position,(position-center).normalized(),uv/ring.size())
		var weights: Array=[]
		for k in ring.size():weights.append(1.0/ring.size())
		part._uv_links.append({"index":c,"parents":Array(ring),"weights":weights})
		for k in ring.size():_face(part,c,ring[k],ring[(k+1)%ring.size()])

	_fair_junction(part,first_vertex,first_face)
	var incoming: Dictionary=incident[0]
	for item in incident:
		if not item.begin:incoming=item;break
	var chart_indices: Array=[]
	for item in incident:chart_indices.append_array(Array(item.ring))
	for i in range(first_vertex,part.vertices.size()):chart_indices.append(i)
	part._junction_charts.append({"center":center,"normal":-incoming.dir,"radius":incoming.r,"v":part.uvs[incoming.ring[0]].y+incoming.cut,"indices":chart_indices})

static func _field(v: Vector3, center: Vector3, incident: Array) -> float:
	var result := INF
	var blend: float = minf(incident[0].r,minf(incident[1].r,incident[2].r))*.32
	for item in incident:
		var end: Vector3 = item.center-center
		var t := clampf((v-center).dot(end)/maxf(end.length_squared(),.00000001),0,1)
		var d: float = (v-center-end*t).length()-item.r
		if result == INF: result=d
		else:
			var h := maxf(blend-absf(result-d),0)/maxf(blend,.00000001)
			result=minf(result,d)-h*h*blend*.25
	return result

static func _project(v: Vector3, center: Vector3, incident: Array) -> Vector3:
	var dir := (v-center).normalized()
	if dir.length_squared()<.5: return v
	var hi := 0.0
	for item in incident: hi=maxf(hi,center.distance_to(item.center)+item.r*1.5)
	for item in incident:
		var plane := dir.dot(item.dir)
		if plane>.0001: hi=minf(hi,(item.center-center).dot(item.dir)/plane)
	var lo := 0.0
	for iteration in 9:
		var mid := (lo+hi)*.5
		if _field(center+dir*mid,center,incident)<0: lo=mid
		else: hi=mid
	return center+dir*((lo+hi)*.5)

static func _recompute_normals(part: Dictionary) -> void:
	part.normals.resize(part.vertices.size()); part.normals.fill(Vector3.ZERO)
	for i in range(0,part.indices.size(),3):
		var a: int=part.indices[i]; var b: int=part.indices[i+1]; var c: int=part.indices[i+2]
		var normal: Vector3=(part.vertices[c]-part.vertices[a]).cross(part.vertices[b]-part.vertices[a]).normalized()
		for ids in [Vector3i(a,b,c),Vector3i(b,c,a),Vector3i(c,a,b)]:
			var u: Vector3=(part.vertices[ids.y]-part.vertices[ids.x]).normalized()
			var v: Vector3=(part.vertices[ids.z]-part.vertices[ids.x]).normalized()
			part.normals[ids.x]+=normal*acos(clampf(u.dot(v),-1,1))
	for i in part.normals.size():
		part.normals[i]=part.normals[i].normalized() if part.normals[i].length_squared()>.00000000000001 else Vector3.UP

static func _orient(part: Dictionary) -> void:
	var uses: Dictionary={}
	var adjacency: Array=[]
	for fi in part.indices.size()/3: adjacency.append([])
	for fi in part.indices.size()/3:
		for j in 3:
			var a: int=part.indices[fi*3+j]; var b: int=part.indices[fi*3+(j+1)%3]
			var key:=Vector2i(mini(a,b),maxi(a,b))
			if uses.has(key):
				var prior: Vector2i=uses[key]
				var same: bool=(a<b)==(prior.y==1)
				adjacency[fi].append(Vector2i(prior.x,1 if same else 0))
				adjacency[prior.x].append(Vector2i(fi,1 if same else 0))
			else: uses[key]=Vector2i(fi,1 if a<b else 0)
	var state:=PackedInt32Array(); state.resize(adjacency.size()); state.fill(-1)
	for first in adjacency.size():
		if state[first]>=0: continue
		state[first]=0
		var queue: Array[int]=[first]
		var at:=0
		while at<queue.size():
			var current:=queue[at]; at+=1
			for next in adjacency[current]:
				if state[next.x]>=0: continue
				state[next.x]=state[current]^next.y; queue.append(next.x)
	for fi in state.size():
		if state[fi]==1:
			var swap: int=part.indices[fi*3+1]
			part.indices[fi*3+1]=part.indices[fi*3+2]; part.indices[fi*3+2]=swap

static func _face(part: Dictionary, a: int, b: int, c: int) -> void:
	var cross: Vector3=(part.vertices[b]-part.vertices[a]).cross(part.vertices[c]-part.vertices[a])
	if cross.length_squared()<1.0e-22: return
	if cross.dot(part.normals[a]+part.normals[b]+part.normals[c])>0:
		part.indices.append_array(PackedInt32Array([a,c,b]))
	else: part.indices.append_array(PackedInt32Array([a,b,c]))

static func _quad(part: Dictionary, a: int, b: int, c: int, d: int) -> void:
	_face(part,a,b,c); _face(part,a,c,d)

static func _update_uv_links(part: Dictionary) -> void:
	for link in part._uv_links:
		var uv:=Vector2.ZERO;var period:=0.0
		var anchor: float=part.uvs[link.parents[0]].x
		for i in link.parents.size():
			var index: int=link.parents[i]
			var value: Vector2=part.uvs[index]
			var local_period: float=part._uv_period.get(index,1.0)
			value.x+=round((anchor-value.x)/maxf(local_period,.000001))*local_period
			uv+=value*float(link.weights[i]);period+=local_period*float(link.weights[i])
		part.uvs[link.index]=uv;part._uv_period[link.index]=period

static func _split_uv_seams(part: Dictionary) -> void:
	# UV charts require duplicate ATTRIBUTE vertices, never disconnected geometry.
	# Duplication is after angle-weighted normals, so welded positions/normals stay
	# identical and a positional topology audit still sees the closed woody skin.
	var duplicates: Dictionary={}
	for fi in range(0,part.indices.size(),3):
		var ids:=PackedInt32Array([part.indices[fi],part.indices[fi+1],part.indices[fi+2]])
		var anchor: float=part.uvs[ids[0]].x
		for j in range(1,3):
			var idx:=ids[j];var uv: Vector2=part.uvs[idx]
			var period: float=part._uv_period.get(idx,1.0)
			var shift: int=int(round((anchor-uv.x)/maxf(period,.000001)))
			if shift==0:continue
			var key:=Vector2i(idx,shift)
			if not duplicates.has(key):
				uv.x+=float(shift)*period
				duplicates[key]=G.vertex(part,part.vertices[idx],part.normals[idx],uv)
				if part.has("colors"):part.colors.append(part.colors[idx])
			part.indices[fi+j]=duplicates[key]
	part.erase("_uv_period");part.erase("_uv_links");part.erase("_junction_charts")

static func _hollow_shell(part: Dictionary, g: Dictionary, nodes: Array) -> void:
	# A thick-walled, dark recessed cavity, built from an actual removed surface
	# patch and its closed boundary. No loose insert and no arbitrary open strips.
	var hollow_path: Dictionary=g.get("hollow_reference_path",g.paths[0])
	var r: float=hollow_path.radii[0]
	var first_y: float=nodes[1].p.y
	var low:=r*(.95 if g.has("hollow_reference_path") else .45)
	var high:=minf(first_y*.84,r*.45+r*4.0)
	# An upper-axis oak keeps its opening above the basal root flare. That
	# corrugated surface is not single-valued in the extrusion plane; cutting
	# through it made the translated rim intersect itself. Upper limit and
	# cavity depth stay unchanged.
	if high-low<r*.55:return
	var mid: float=(low+high)*.5
	var half: float=(high-low)*.5
	var selected: Array[int]=[];var edges: Dictionary={};var used: Dictionary={}
	for fi in range(0,part.indices.size(),3):
		var center: Vector3=(part.vertices[part.indices[fi]]+part.vertices[part.indices[fi+1]]+part.vertices[part.indices[fi+2]])/3
		var axis: Vector3=_point(hollow_path,clampf(center.y/maxf(hollow_path.points[-1].y,.001),0,1))
		if center.z-axis.z<r*.40:continue
		if pow((center.y-mid)/half,2)+pow((center.x-axis.x)/(r*.73),2)>1.0:continue
		var front_only:=true
		for j in 3:
			var vertex: Vector3=part.vertices[part.indices[fi+j]]
			var t:=clampf(vertex.y/maxf(hollow_path.points[-1].y,.001),0,1)
			var local_axis:=_point(hollow_path,t)
			if vertex.z-local_axis.z<_radius(hollow_path,t)*.35:front_only=false
		if front_only:selected.append(fi)
	selected=_simple_surface_patch(part,selected)
	if selected.size()<3:return
	for fi in selected:
		for j in 3:
			var a: int=part.indices[fi+j];var b: int=part.indices[fi+(j+1)%3]
			used[a]=true
			var key:=Vector2i(mini(a,b),maxi(a,b))
			if edges.has(key):edges[key].count+=1
			else:edges[key]={"count":1,"a":a,"b":b}
	if g.has("hollow_reference_path"):
		_rounded_oak_cavity(part,g,hollow_path,selected,edges,r)
		return
	part.colors=PackedColorArray();part.colors.resize(part.vertices.size());part.colors.fill(Color.WHITE)
	var inside: Dictionary={}
	var cavity_depth:=r
	for old in used:
		var t:=clampf(part.vertices[old].y/maxf(hollow_path.points[-1].y,.001),0,1)
		cavity_depth=minf(cavity_depth,_radius(hollow_path,t)*.55)
	for old in used:
		var position: Vector3=part.vertices[old]
		var axis: Vector3=_point(hollow_path,clampf(position.y/maxf(hollow_path.points[-1].y,.001),0,1))
		# Parallel walls preserve the front patch's XY footprint. A radial
		# contraction makes zig-zag rim walls converge and intersect at corners.
		position.z-=cavity_depth
		var id:=G.vertex(part,position,part.normals[old],part.uvs[old])
		part.colors.append(Color(.095,.083,.067,1))
		part._uv_period[id]=part._uv_period.get(old,TAU*r)
		inside[old]=id
	for fi in selected:
		for j in 3:part.indices[fi+j]=inside[part.indices[fi+j]]
	part["_flat_rim_start"]=part.indices.size()
	for boundary in edges.values():
		if boundary.count==1:_quad(part,boundary.a,boundary.b,inside[boundary.b],inside[boundary.a])
	g["hollow_shell_faces"]=selected.size()

static func _rounded_oak_cavity(part: Dictionary, g: Dictionary, path: Dictionary, selected: Array[int], _edges: Dictionary, r: float) -> void:
	# Clip an actual oval opening through the original surface triangles. This
	# keeps the surrounding bark and UVs intact; no smoothed ring crosses a
	# coarse concave selection boundary.
	var minp:=Vector2(INF,INF);var maxp:=Vector2(-INF,-INF)
	for fi in selected:
		for j in 3:
			var v:Vector3=part.vertices[part.indices[fi+j]]
			minp=minp.min(Vector2(v.x,v.y));maxp=maxp.max(Vector2(v.x,v.y))
	var center:Vector2=(minp+maxp)*.5
	var extent:Vector2=(maxp-minp)*Vector2(.36,.38)
	var oval:=PackedVector2Array()
	var count:int=16+int(g.quality)*4
	for attempt in 12:
		oval=PackedVector2Array()
		var contained:=true
		for i in count:
			var angle:=TAU*i/count
			var point:=center+Vector2(cos(angle)*extent.x,sin(angle)*extent.y)*(1.0+.035*sin(angle*3.0+.8))
			oval.append(point)
			if _cavity_surface_sample(part,selected,point).is_empty():contained=false
		if contained:break
		extent*=.90
	# An ellipse edge can cross a coarse neighboring triangle even when its
	# sampled vertices lie inside the initial raster patch. Include every front
	# triangle overlapping the oval bounds, so no untouched face bridges the cut.
	var expanded:Array[int]=[]
	for fi in range(0,part.indices.size(),3):
		var lo:=Vector2(INF,INF);var hi:=Vector2(-INF,-INF);var front:=true
		for j in 3:
			var p:Vector3=part.vertices[part.indices[fi+j]]
			lo=lo.min(Vector2(p.x,p.y));hi=hi.max(Vector2(p.x,p.y))
			var t:=clampf(p.y/maxf(path.points[-1].y,.001),0,1)
			if p.z-_point(path,t).z<_radius(path,t)*.20:front=false
		if front and hi.x>=center.x-extent.x*1.05 and lo.x<=center.x+extent.x*1.05 and hi.y>=center.y-extent.y*1.05 and lo.y<=center.y+extent.y*1.05:expanded.append(fi)
	selected=expanded
	var removed:Dictionary={}
	for fi in selected:removed[fi]=true
	var original:PackedInt32Array=part.indices.duplicate()
	var replacements:Dictionary={};var rim_ids:Dictionary={}
	part.colors=PackedColorArray();part.colors.resize(part.vertices.size());part.colors.fill(Color.WHITE)
	var lookup:Dictionary={}
	for id in part.vertices.size():lookup[_cavity_vertex_key(part.vertices[id])]=id
	for fi in selected:
		var ids:=PackedInt32Array([original[fi],original[fi+1],original[fi+2]])
		var tri:=PackedVector2Array()
		for id in ids:tri.append(Vector2(part.vertices[id].x,part.vertices[id].y))
		var pieces:=Geometry2D.clip_polygons(tri,oval)
		var replacement:=PackedInt32Array()
		for polygon in pieces:
			var local_ids:=PackedInt32Array()
			for xy in polygon:
				var weights:=_cavity_barycentric(xy,tri[0],tri[1],tri[2])
				var p:Vector3=part.vertices[ids[0]]*weights.x+part.vertices[ids[1]]*weights.y+part.vertices[ids[2]]*weights.z
				var uv:Vector2=part.uvs[ids[0]]*weights.x+part.uvs[ids[1]]*weights.y+part.uvs[ids[2]]*weights.z
				var key:=_cavity_vertex_key(p)
				var id:int=-1
				for dx in range(-1,2):
					for dy in range(-1,2):
						for dz in range(-1,2):
							var near:int=lookup.get(key+Vector3i(dx,dy,dz),-1)
							if near>=0 and part.vertices[near].distance_to(p)<.00008:id=near
				if id<0:
					id=G.vertex(part,p,Vector3(0,0,1),uv);lookup[key]=id;part.colors.append(Color.WHITE);part._uv_period[id]=TAU*r
				local_ids.append(id)
				for k in oval.size():
					if Geometry2D.get_closest_point_to_segment(xy,oval[k],oval[(k+1)%oval.size()]).distance_to(xy)<.00002:rim_ids[id]=true;break
			var faces:=Geometry2D.triangulate_polygon(polygon)
			for id in faces:replacement.append(local_ids[id])
		replacements[fi]=replacement
	part.indices=PackedInt32Array();var remap:Dictionary={}
	for fi in range(0,original.size(),3):
		remap[fi/3]=part.indices.size()/3
		if replacements.has(fi):part.indices.append_array(replacements[fi])
		else:part.indices.append_array(PackedInt32Array([original[fi],original[fi+1],original[fi+2]]))
	remap[original.size()/3]=part.indices.size()/3
	if part.has("_qa_spans"):
		for span in part._qa_spans:span.start=remap[span.start];span.end=remap[span.end]
	# Use the actual cut's one-incidence edges, not proximity to an ideal oval.
	# Clipping quantization can put a nearby untouched vertex within a distance
	# threshold; including that vertex in the wall would create a tiny crossing.
	# Local clipping may yield sub-precision slivers. After position welding,
	# discard collapsed faces before extracting the opening's boundary loop.
	var clean:=PackedInt32Array();var clean_remap:Dictionary={}
	for fi in range(0,part.indices.size(),3):
		clean_remap[fi/3]=clean.size()/3
		var a:int=part.indices[fi];var b:int=part.indices[fi+1];var c:int=part.indices[fi+2]
		if a==b or b==c or a==c:continue
		if (part.vertices[b]-part.vertices[a]).cross(part.vertices[c]-part.vertices[a]).length_squared()<.000000000000000001:continue
		clean.append_array(PackedInt32Array([a,b,c]))
	clean_remap[part.indices.size()/3]=clean.size()/3
	if part.has("_qa_spans"):
		for span in part._qa_spans:span.start=clean_remap[span.start];span.end=clean_remap[span.end]
	part.indices=clean
	var cut_edges:Dictionary={}
	for fi in range(0,part.indices.size(),3):
		for j in 3:
			var a:int=part.indices[fi+j];var b:int=part.indices[fi+(j+1)%3]
			var key:=Vector2i(mini(a,b),maxi(a,b))
			cut_edges[key]=int(cut_edges.get(key,0))+1
	var adjacent:Dictionary={}
	for key in cut_edges:
		if cut_edges[key]!=1:continue
		if not adjacent.has(key.x):adjacent[key.x]=[]
		if not adjacent.has(key.y):adjacent[key.y]=[]
		adjacent[key.x].append(key.y);adjacent[key.y].append(key.x)
	var boundary:Array=[]
	if adjacent.is_empty():return
	var at:int=adjacent.keys()[0];var before:int=-1
	for step in adjacent.size():
		boundary.append(at)
		var neighbors:Array=adjacent[at]
		var following:int=neighbors[0] if neighbors[0]!=before else neighbors[-1]
		before=at;at=following
		if at==boundary[0]:break
	var previous:=PackedInt32Array(boundary)
	var perimeter:=0.0;var lengths:Array[float]=[]
	for i in boundary.size():lengths.append(perimeter);perimeter+=part.vertices[boundary[i]].distance_to(part.vertices[boundary[(i+1)%boundary.size()]])
	part["_cavity_chart_start"]=part.indices.size()
	part["_cavity_wall_uv"]={}
	for i in boundary.size():part._cavity_wall_uv[boundary[i]]=Vector2(lengths[i],0)
	part["_cavity_chart_period"]=perimeter
	var surface_center:=_cavity_surface_sample(part,selected,center,original)
	var zcenter:float=surface_center.get("position",Vector3(center.x,center.y,r)).z
	for layer in 3:
		if layer==2:part["_cavity_bowl_start"]=part.indices.size()
		var ring:=PackedInt32Array()
		var shrink:float=[.96,.79,.40][layer]
		var depth:float=[.10,.40,.65][layer]*r
		for i in boundary.size():
			var outer:Vector3=part.vertices[boundary[i]]
			var p:=Vector3(center.x+(outer.x-center.x)*shrink,center.y+(outer.y-center.y)*shrink,lerpf(outer.z,zcenter,1.0-shrink)-depth)
			var id:=G.vertex(part,p,Vector3(0,0,1),Vector2(lengths[i],depth))
			part.colors.append([Color(.82,.71,.55,1),Color(.62,.49,.34,1),Color(.46,.34,.23,1)][layer]);part._uv_period[id]=perimeter;ring.append(id)
		for i in ring.size():_quad(part,previous[i],previous[(i+1)%ring.size()],ring[(i+1)%ring.size()],ring[i])
		previous=ring
	var back:=G.vertex(part,Vector3(center.x,center.y,zcenter-r*.76),Vector3(0,0,1),Vector2(center.x,center.y))
	part.colors.append(Color(.40,.29,.19,1));part._uv_period[back]=perimeter
	for i in previous.size():part.indices.append_array(PackedInt32Array([previous[i],previous[(i+1)%previous.size()],back]))
	g["hollow_shell_faces"]=previous.size()*7

static func _cavity_interior_uvs(part:Dictionary)->void:
	if not part.has("_cavity_chart_start"):return
	var duplicates:Dictionary={}
	for fi in range(int(part._cavity_chart_start),part.indices.size(),3):
		var bowl:bool=fi>=int(part._cavity_bowl_start)
		for j in 3:
			var old:int=part.indices[fi+j];var key:=Vector2i(old,1 if bowl else 0)
			if not duplicates.has(key):
				var uv:Vector2=part.uvs[old]
				if bowl:uv=Vector2(part.vertices[old].x,part.vertices[old].y)
				elif part._cavity_wall_uv.has(old):uv=part._cavity_wall_uv[old]
				var id:=G.vertex(part,part.vertices[old],part.normals[old],uv)
				part.colors.append(Color(.86,.76,.61,1) if part._cavity_wall_uv.has(old) else part.colors[old])
				part._uv_period[id]=100000.0 if bowl else float(part._cavity_chart_period)
				duplicates[key]=id
			part.indices[fi+j]=duplicates[key]
	part.erase("_cavity_chart_start");part.erase("_cavity_bowl_start");part.erase("_cavity_wall_uv");part.erase("_cavity_chart_period")

static func _cavity_vertex_key(p:Vector3)->Vector3i:
	return Vector3i(roundi(p.x*10000),roundi(p.y*10000),roundi(p.z*10000))

static func _cavity_barycentric(p:Vector2,a:Vector2,b:Vector2,c:Vector2)->Vector3:
	var area:float=(b-a).cross(c-a)
	if absf(area)<.00000000001:return Vector3(-1,-1,-1)
	var wb:float=(p-a).cross(c-a)/area
	var wc:float=(b-a).cross(p-a)/area
	return Vector3(1-wb-wc,wb,wc)

static func _cavity_surface_sample(part:Dictionary,selected:Array[int],xy:Vector2,indices:PackedInt32Array=PackedInt32Array())->Dictionary:
	if indices.is_empty():indices=part.indices
	for fi in selected:
		var a:Vector3=part.vertices[indices[fi]];var b:Vector3=part.vertices[indices[fi+1]];var c:Vector3=part.vertices[indices[fi+2]]
		var w:=_cavity_barycentric(xy,Vector2(a.x,a.y),Vector2(b.x,b.y),Vector2(c.x,c.y))
		if minf(w.x,minf(w.y,w.z))>=-.00001:return {"position":a*w.x+b*w.y+c*w.z}
	return {}

static func _simple_surface_patch(part: Dictionary, candidate: Array[int]) -> Array[int]:
	# Rasterizing an ellipse over coarse triangles can produce a pinched rim:
	# two selected fans touch at only one vertex. Extruding that vertex makes
	# four walls share one radial edge. Keep a single disk with a simple rim.
	for attempt in 12:
		if candidate.is_empty():return candidate
		var edge_faces: Dictionary={};var neighbors: Dictionary={}
		for fi in candidate:
			neighbors[fi]=[]
			for j in 3:
				var a: int=part.indices[fi+j];var b: int=part.indices[fi+(j+1)%3]
				var key:=Vector2i(mini(a,b),maxi(a,b))
				if edge_faces.has(key):
					var other: int=edge_faces[key][0]
					neighbors[fi].append(other);neighbors[other].append(fi)
					edge_faces[key].append(fi)
				else:edge_faces[key]=[fi]
		var visited: Dictionary={};var largest: Array[int]=[]
		for first in candidate:
			if visited.has(first):continue
			var component: Array[int]=[first];visited[first]=true;var head:=0
			while head<component.size():
				var current:=component[head];head+=1
				for other in neighbors[current]:
					if not visited.has(other):visited[other]=true;component.append(other)
			if component.size()>largest.size():largest=component
		if largest.size()!=candidate.size():candidate=largest;continue
		var degree: Dictionary={}
		for key in edge_faces:
			if edge_faces[key].size()!=1:continue
			degree[key.x]=int(degree.get(key.x,0))+1
			degree[key.y]=int(degree.get(key.y,0))+1
		var bad: Dictionary={}
		for vertex in degree:
			if degree[vertex]!=2:bad[vertex]=true
		if bad.is_empty():return candidate
		var retained: Array[int]=[]
		for fi in candidate:
			var touches:=false
			for j in 3:touches=touches or bad.has(part.indices[fi+j])
			if not touches:retained.append(fi)
		candidate=retained
	return []

static func _compact_vertices(part: Dictionary) -> void:
	var old_v: PackedVector3Array=part.vertices;var old_n: PackedVector3Array=part.normals;var old_uv: PackedVector2Array=part.uvs
	var old_c: PackedColorArray=part.get("colors",PackedColorArray())
	part.vertices=PackedVector3Array();part.normals=PackedVector3Array();part.uvs=PackedVector2Array()
	if not old_c.is_empty():part.colors=PackedColorArray()
	var remap: Dictionary={}
	for i in part.indices.size():
		var old: int=part.indices[i]
		if not remap.has(old):
			remap[old]=G.vertex(part,old_v[old],old_n[old],old_uv[old])
			if not old_c.is_empty():part.colors.append(old_c[old])
		part.indices[i]=remap[old]

static func _fair_junction(part: Dictionary, first: int, face_start: int) -> void:
	var neighbors: Dictionary={}
	for i in range(face_start,part.indices.size(),3):
		for j in 3:
			var a: int=part.indices[i+j];var b: int=part.indices[i+(j+1)%3]
			if a>=first:
				if not neighbors.has(a):neighbors[a]={}
				neighbors[a][b]=true
			if b>=first:
				if not neighbors.has(b):neighbors[b]={}
				neighbors[b][a]=true
	for iteration in 3:
		var updates: Dictionary={}
		for idx in neighbors:
			var mean:=Vector3.ZERO
			for other in neighbors[idx]:mean+=part.vertices[other]
			mean/=neighbors[idx].size()
			updates[idx]=part.vertices[idx].lerp(mean,.28)
		for idx in updates:part.vertices[idx]=updates[idx]

static func _junction_uvs(part: Dictionary) -> void:
	# The trunk's cylindrical chart flows over the entire fork, rather than
	# averaging unrelated child angular phases into zig-zag texture triangles.
	for chart in part._junction_charts:
		var normal: Vector3=chart.normal
		var axis:=G.basis_y(normal).x;var side:=axis.cross(normal)
		for idx in chart.indices:
			var delta: Vector3=part.vertices[idx]-chart.center
			var angle:=atan2(delta.dot(side),delta.dot(axis))
			if angle<0:angle+=TAU
			part.uvs[idx]=Vector2(angle*float(chart.radius),float(chart.v)+delta.dot(normal))
			part._uv_period[idx]=TAU*float(chart.radius)

static func _conserve_pipe_area(nodes: Array, edges: Array, species_minimum_radius: float = 0.0) -> void:
	# A parent supplies the combined cross-sectional area of its two children.
	# Do not grow child+continuation cylinders independently through one another.
	var queue: Array[int]=[0];var head:=0
	var minimum_radius: float=maxf(float(edges[0].radii[0])*.004,species_minimum_radius)
	while head<queue.size():
		var node:=queue[head];head+=1
		var incoming: Dictionary={};var outgoing: Array=[]
		for ei in nodes[node].edges:
			if edges[ei].b==node:incoming=edges[ei]
			else:outgoing.append(edges[ei])
		var factor:=1.0
		if not incoming.is_empty() and not outgoing.is_empty():
			var total:=0.0
			for edge in outgoing:total+=pow(float(edge.radii[0]),2)
			factor=minf(1.0,float(incoming.radii[-1])/sqrt(maxf(total,.000000000001)))
		for edge in outgoing:
			for i in edge.radii.size():edge.radii[i]=maxf(float(edge.radii[i])*factor,minimum_radius)
			queue.append(edge.b)

static func _isolate_cavity_rim(part: Dictionary) -> void:
	if not part.has("_flat_rim_start"):return
	# A hollow's cut rim is a genuine hard surface boundary. Split only normal
	# attributes here; its identical positions remain a welded closed shell.
	for fi in range(int(part._flat_rim_start),part.indices.size(),3):
		for j in 3:
			var old: int=part.indices[fi+j]
			var idx:=G.vertex(part,part.vertices[old],part.normals[old],part.uvs[old])
			part.colors.append(part.colors[old])
			part._uv_period[idx]=part._uv_period.get(old,1.0)
			part.indices[fi+j]=idx
	part.erase("_flat_rim_start")
