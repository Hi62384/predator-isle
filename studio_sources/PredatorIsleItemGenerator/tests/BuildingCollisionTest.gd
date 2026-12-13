extends SceneTree
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Generator=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
const Collision=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/StaticCollisionBuilder.gd")
var failures:Array=[]
var checked:=0
func _init()->void:call_deferred("run")
func check(ok:bool,label:String)->void:
	checked+=1
	if not ok:failures.append(label);printerr("FAIL ",label)
func run()->void:
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/building_collisions")
	for id in ["foundation","floor","stairs","ramp","wall","roof","fence","door","gate","platform","bridge"]:
		var result=Generator.generate(Registry.default_config("building_module",id))
		check(result.root!=null,id+" current profile generates")
		if result.root==null:continue
		var path="res://studio_sources/PredatorIsleItemGenerator/reports/building_collisions/"+id+".tscn"
		var exported=IO.export_item(result,ProjectSettings.globalize_path(path))
		result.root.free();check(exported.get("ok",false),id+" exports")
		if not exported.get("ok",false):continue
		var packed=load(path) as PackedScene;check(packed!=null,id+" scene reloads")
		if packed==null:continue
		var node=packed.instantiate();get_root().add_child(node)
		var shape=node.get_node_or_null("StaticBuildingCollision/VisualTriangleCollision")
		check(shape is CollisionShape3D,id+" collider node retained")
		if shape is CollisionShape3D:
			check(shape.shape is ConcavePolygonShape3D,id+" static triangle shape retained")
			check(shape.shape.get_faces()==Collision.faces(node),id+" collision exactly matches transformed visual triangles")
		await physics_frame;await physics_frame
		if id in ["foundation","floor","stairs","ramp"]:
			var bounds=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd").bounds_of(node)
			var center:Vector3=bounds.get_center()
			var query=PhysicsRayQueryParameters3D.create(Vector3(center.x,bounds.end.y+1,center.z),Vector3(center.x,bounds.position.y-1,center.z))
			var hit:Dictionary=node.get_world_3d().direct_space_state.intersect_ray(query)
			check(not hit.is_empty(),id+" reloaded collider receives a vertical physics ray")
		var metadata=JSON.parse_string(FileAccess.get_file_as_string(path.get_basename()+".item.json"))
		check(metadata.collision.generated,id+" collision sidecar truthful")
		node.queue_free();await process_frame
	var report={"checks":checked,"failures":failures,"passed":failures.is_empty(),"scope":"Static Godot scene collision parity and vertical ray smoke checks; not character-controller traversal certification."}
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/building_collision_test.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"\t"));print(JSON.stringify(report));quit(0 if failures.is_empty() else 1)
