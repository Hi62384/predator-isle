extends SceneTree
func _initialize():
 call_deferred("run")
func run():
 var anatomy=load("res://character_lab/scripts/anatomy/character_anatomy.gd").new()
 var human=anatomy.load_character();root.add_child(human)
 var info=anatomy.apply_morphs(human,{})
 var injected=info.duplicate()
 injected.surface_vertices=info.arrays[Mesh.ARRAY_VERTEX]
 injected.surface_normals=info.arrays[Mesh.ARRAY_NORMAL]
 injected.surface_indices=info.arrays[Mesh.ARRAY_INDEX]
 injected.surface_bones=info.arrays[Mesh.ARRAY_BONES]
 injected.surface_weights=info.arrays[Mesh.ARRAY_WEIGHTS]
 var api=load("res://character_lab/scripts/grooming/groom_builder.gd")
 var results=[]
 for style in api.STYLES:
  var config={"seed":57,"quality":0,"hair":{"style":style,"density":0.85,"quality":"Balanced","color":"#39291b"},"_anatomy":injected}
  var started=Time.get_ticks_msec()
  var groom=api.build(info.body,config);human.add_child(groom);api.bind_to_skeleton(groom,info.body,info.skeleton)
  var stats=check(groom)
  stats.style=style;stats.ms=Time.get_ticks_msec()-started
  results.append(stats)
  groom.free()
 var config={"seed":57,"quality":0,"hair":{"style":"Bald"},"body_hair":{"density":0.2},"facial_hair":{"style":"Full beard"},"_anatomy":injected}
 var g=api.build(info.body,config);human.add_child(g);api.bind_to_skeleton(g,info.body,info.skeleton);var r=check(g);r.style="beard_body";results.append(r);g.free()
 var out=FileAccess.open("user://character_lab_groom_test.json",FileAccess.WRITE);out.store_string(JSON.stringify(results,"  "));out.close()
 print(JSON.stringify(results))
 human.free();quit()
func check(node: Node) -> Dictionary:
 var meshes=0;var vertices=0;var triangles=0;var valid=true
 if node is MeshInstance3D:
  meshes+=1
  var a=node.mesh.surface_get_arrays(0)
  vertices+=a[Mesh.ARRAY_VERTEX].size();triangles+=a[Mesh.ARRAY_INDEX].size()/3
  for v in a[Mesh.ARRAY_VERTEX]:valid=valid and v.is_finite()
  valid=valid and a[Mesh.ARRAY_BONES].size()==a[Mesh.ARRAY_VERTEX].size()*4 and node.skin!=null
 for c in node.get_children():
  var r=check(c);meshes+=r.meshes;vertices+=r.vertices;triangles+=r.triangles;valid=valid and r.valid
 return {"meshes":meshes,"vertices":vertices,"triangles":triangles,"valid":valid}
