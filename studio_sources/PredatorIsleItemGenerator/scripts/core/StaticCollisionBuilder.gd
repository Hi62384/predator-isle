extends RefCounted
## Static building scenes only. Never attach concave shapes to moving rigid bodies.
static func faces(root: Node3D)->PackedVector3Array:
	var output:=PackedVector3Array()
	_collect(root,Transform3D.IDENTITY,output)
	return output
static func attach(root: Node3D)->Dictionary:
	var vertices:=faces(root)
	if vertices.is_empty():return {"generated":false,"reason":"No visual triangles"}
	var body:=StaticBody3D.new();body.name="StaticBuildingCollision";root.add_child(body);body.owner=root
	var collider:=CollisionShape3D.new();collider.name="VisualTriangleCollision"
	var shape:=ConcavePolygonShape3D.new();shape.set_faces(vertices);shape.backface_collision=true
	collider.shape=shape;body.add_child(collider);collider.owner=root
	return {"generated":true,"strategy":"concave_static_visual_triangles","triangles":vertices.size()/3,"layer":1,"mask":1,"backface_collision":true,"note":"Static building geometry only. Configure layers and character traversal in the game; not for moving rigid bodies."}
static func _collect(node:Node,transform_value:Transform3D,output:PackedVector3Array)->void:
	if bool(node.get_meta("preview_only",false)) or bool(node.get_meta("moving",false)):return
	if node is Node3D:transform_value=transform_value*node.transform
	if node is MeshInstance3D and node.mesh:
		for surface in node.mesh.get_surface_count():
			var arrays:Array=node.mesh.surface_get_arrays(surface)
			var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
			var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
			if indices.is_empty():
				for p in vertices:output.append(transform_value*p)
			else:
				for index in indices:output.append(transform_value*vertices[index])
	for child in node.get_children():_collect(child,transform_value,output)
