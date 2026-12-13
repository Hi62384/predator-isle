extends SceneTree
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd')
func _init():call_deferred('run')
func part(r:Node3D,mesh:Mesh,label:String)->MeshInstance3D:
 var n=MeshInstance3D.new();n.name=label;n.mesh=mesh;r.add_child(n);n.owner=r;return n
func run():
 DirAccess.make_dir_recursive_absolute('res://studio_sources/PredatorIsleItemGenerator/assets/modules/repeating_archery')
 for compound in [false,true]:
  var r=Node3D.new();r.name='AuthoredRepeatingFeedCradle';r.set_meta('visual_only',true);r.set_meta('functional_mechanism',false)
  var floor=part(r,G.rounded_box(Vector3(.064,.009,.27),.003),'FloorSaddle');floor.position=Vector3(0,.022,.135)
  for side in [-1,1]:
   var outline=PackedVector2Array([Vector2(-.045,-.014),Vector2(.285,-.014),Vector2(.275,.028),Vector2(.205,.041),Vector2(.025,.041),Vector2(-.035,.022)]) if compound else PackedVector2Array([Vector2(-.038,-.018),Vector2(.282,-.018),Vector2(.282,.027),Vector2(.248,.039),Vector2(.015,.039),Vector2(-.038,.022)])
   var cheek=part(r,G.profile(outline,.008,.002),'ReceiverCheek'+str(side));cheek.rotation.y=-PI*.5;cheek.position.x=side*.035
   for z in [.025,.235]:
    var cap=part(r,G.loft([Vector3(-.002,.004,.004),Vector3(.002,.004,.004)],12),'ExteriorFastener'+str(side)+str(z));cap.rotation.z=PI*.5;cap.position=Vector3(side*.040,.004,z);cap.set_meta('fixed_material','steel')
  if compound:
   for j in range(4):
    var rib=part(r,G.rounded_box(Vector3(.073,.006,.012),.002),'HousingRib%d'%j);rib.position=Vector3(0,-.008,.055+j*.045)
  else:
   for z in [.008,.255]:
    var strap=part(r,G.rounded_box(Vector3(.078,.009,.014),.002),'CrossBinding'+str(z));strap.position=Vector3(0,-.011,z);strap.set_meta('fixed_material','bronze')
  var scene=PackedScene.new();scene.pack(r);var result=ResourceSaver.save(scene,'res://studio_sources/PredatorIsleItemGenerator/assets/modules/repeating_archery/'+('compound_cradle' if compound else 'traditional_cradle')+'.tscn');r.free()
  if result!=OK:quit(1);return
 print('REPEATING_CRADLES_BUILT');quit()
