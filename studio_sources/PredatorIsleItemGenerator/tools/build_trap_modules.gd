extends SceneTree
const G=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd')
func _init():call_deferred('run')
func add(r:Node3D,mesh:Mesh,label:String):
 var n=MeshInstance3D.new();n.name=label;n.mesh=mesh;r.add_child(n);n.owner=r
func run():
 DirAccess.make_dir_recursive_absolute('res://studio_sources/PredatorIsleItemGenerator/assets/modules/traps')
 for id in ['round_opening','round_opening_small','round_opening_large','framed_panel']:
  var r=Node3D.new();r.name=id.to_pascal_case();r.set_meta('original_authored_exterior',true);r.set_meta('nonfunctional_visual_module',true)
  if id.begins_with('round_opening'):
   var mesh=G.pipe([Vector3(-.5,0,0),Vector3(.5,0,0)],.5,.11 if id.ends_with('small') else .025 if id.ends_with('large') else .045,32);add(r,mesh,'OpenCollar')
  else:
   for z in [-.475,.475]:
    var n=G.rounded_box(Vector3(1,.95,.05),.015);add(r,n,'Side'+str(z));r.get_child(r.get_child_count()-1).position.z=z
   for y in [-.475,.475]:
    add(r,G.rounded_box(Vector3(1,.05,.95),.015),'Rail'+str(y));r.get_child(r.get_child_count()-1).position.y=y
   for i in range(7):
    add(r,G.rounded_box(Vector3(.32,.90,.018),.006),'InsetBar%d'%i);r.get_child(r.get_child_count()-1).position.z=(i-3)*.125
  var scene=PackedScene.new();scene.pack(r);var error=ResourceSaver.save(scene,'res://studio_sources/PredatorIsleItemGenerator/assets/modules/traps/'+id+'.tscn');r.free()
  if error!=OK:quit(1);return
 print('TRAP_MODULES_OK');quit()
