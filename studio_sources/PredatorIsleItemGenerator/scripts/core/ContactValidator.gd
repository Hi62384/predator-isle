extends RefCounted
## Explicit intended contacts use root-local endpoint and a target MeshInstance path.
## Validation measures actual triangle distance, not node presence or an AABB overlap.
static func validate(root: Node3D) -> Dictionary:
	var failures: Array=[]
	var records: Array=[]
	for contact in root.get_meta("intended_contacts",[]):
		var id: String=str(contact.get("id","contact"))
		var target=root.get_node_or_null(NodePath(str(contact.get("target_path",""))))
		if not target is MeshInstance3D or target.mesh==null:
			failures.append(id+": target mesh missing");continue
		var p: Array=contact.get("point",[])
		if p.size()!=3:failures.append(id+": endpoint missing");continue
		var point:=Vector3(float(p[0]),float(p[1]),float(p[2]))
		var limit:=float(contact.get("max_gap_m",.003))
		if not point.is_finite() or not is_finite(limit) or limit<0 or limit>.05:
			failures.append(id+": invalid contact tolerance");continue
		var transform_value: Transform3D=target.transform
		var parent: Node=target.get_parent()
		while parent!=root and parent is Node3D:
			transform_value=parent.transform*transform_value;parent=parent.get_parent()
		var gap:=INF
		for surface in target.mesh.get_surface_count():
			var arrays: Array=target.mesh.surface_get_arrays(surface)
			var vertices: PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
			var indices: PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
			var count:=indices.size() if not indices.is_empty() else vertices.size()
			for i in range(0,count-2,3):
				var a: Vector3=transform_value*vertices[indices[i] if not indices.is_empty() else i]
				var b: Vector3=transform_value*vertices[indices[i+1] if not indices.is_empty() else i+1]
				var c: Vector3=transform_value*vertices[indices[i+2] if not indices.is_empty() else i+2]
				gap=minf(gap,_triangle_distance(point,a,b,c))
		records.append({"id":id,"gap_m":gap,"allowed_gap_m":limit})
		if gap>limit:failures.append(id+": endpoint exceeds contact gap "+str(gap))
	return {"passed":failures.is_empty(),"checked":records.size(),"failures":failures,"contacts":records}

static func _triangle_distance(p: Vector3,a: Vector3,b: Vector3,c: Vector3)->float:
	var n: Vector3=(b-a).cross(c-a)
	if n.length_squared()>1e-20:
		n=n.normalized()
		var projected:=p-n*(p-a).dot(n)
		var x: float=(b-a).cross(projected-a).dot(n)
		var y: float=(c-b).cross(projected-b).dot(n)
		var z: float=(a-c).cross(projected-c).dot(n)
		if x>=-1e-10 and y>=-1e-10 and z>=-1e-10:return absf((p-a).dot(n))
	return minf(p.distance_to(Geometry3D.get_closest_point_to_segment(p,a,b)),minf(p.distance_to(Geometry3D.get_closest_point_to_segment(p,b,c)),p.distance_to(Geometry3D.get_closest_point_to_segment(p,c,a))))
