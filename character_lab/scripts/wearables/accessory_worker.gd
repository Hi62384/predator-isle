extends RefCounted
## Isolated snapshot: no worker access to live SceneTree, skeleton or BVH cache.
static func prepare(job:Dictionary)->Node3D:
 var host=Node3D.new();host.name='AccessorySnapshot';var sk=Skeleton3D.new();sk.name='Skeleton';host.add_child(sk)
 for bone in job.bones:sk.add_bone(bone.name)
 for i in job.bones.size():sk.set_bone_parent(i,job.bones[i].parent);sk.set_bone_rest(i,job.bones[i].rest)
 var body=MeshInstance3D.new();body.name='Body';host.add_child(body);body.skeleton=body.get_path_to(sk);body.skin=job.skin;body.transform=job.transform
 var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,job.arrays);body.mesh=mesh;host.set_meta('anatomy',{'arrays':job.arrays})
 if not job.eyes.is_empty():
  var eyes=MeshInstance3D.new();eyes.name='Eyes';var eye_mesh=ArrayMesh.new();eye_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,job.eyes);eyes.mesh=eye_mesh;host.add_child(eyes)
 var faces=PackedVector3Array();var vertices:PackedVector3Array=job.arrays[Mesh.ARRAY_VERTEX]
 for index in job.arrays[Mesh.ARRAY_INDEX]:faces.append(vertices[index])
 var query=load('res://character_lab/scripts/surface_query.gd').from_faces(faces);host.set_meta('accessory_query',query)
 var result=load('res://character_lab/scripts/wearables/wearables.gd').build(host,job.config);host.remove_child(result);host.free();return result
