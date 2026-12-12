extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
func _init():call_deferred("run")
func part(r:Node3D,m:Mesh,name:String)->MeshInstance3D:
 var n=MeshInstance3D.new();n.name=name;n.mesh=m;r.add_child(n);return n
func owner_tree(n:Node,root:Node):
 for c in n.get_children():c.owner=root;owner_tree(c,root)
func build(id:String,crank:bool):
 var root=Node3D.new();root.name="AuthoredReloadExterior";root.set_meta("visual_only",true);root.set_meta("functional_mechanism",false);root.set_meta("authored_module_id",id)
 part(root,G.tube([Vector3(-.025,0,0),Vector3(.012,0,0)],.012,16),"SeatedBearingHousing")
 var pivot=Node3D.new();pivot.name="VisualMovingAssembly";root.add_child(pivot);pivot.set_meta("moving",true);pivot.set_meta("hinge_axis","X")
 if crank:
  part(pivot,G.rounded_box(Vector3(.009,.061,.014),.004),"CrankArm").position=Vector3(.012,-.023,0)
  part(pivot,G.tube([Vector3(.010,-.050,0),Vector3(.045,-.050,0)],.008,12),"CrankHandGrip")
 else:
  var path=[Vector3(.005,0,0),Vector3(.010,-.035,-.025),Vector3(.010,-.055,-.070),Vector3(.010,-.055,-.145),Vector3(.010,-.030,-.180)]
  part(pivot,G.tube(path,.006,10),"ReloadLeverExterior")
  part(pivot,G.tube([Vector3(.010,-.055,-.120),Vector3(.010,-.042,-.160)],.010,12),"LeverHandGrip")
 var animation=Animation.new();animation.length=.8;var track=animation.add_track(Animation.TYPE_VALUE);animation.track_set_path(track,NodePath("VisualMovingAssembly:rotation"));animation.track_insert_key(track,0,Vector3.ZERO);animation.track_insert_key(track,.4,Vector3(-.55 if not crank else -PI,0,0));animation.track_insert_key(track,.8,Vector3.ZERO if not crank else Vector3(-TAU,0,0))
 var library=AnimationLibrary.new();library.add_animation("visual_cycle",animation);var player=AnimationPlayer.new();player.name="ExteriorAnimation";player.add_animation_library("",library);root.add_child(player)
 root.set_meta("animation_note","Illustrative external motion only; no force, timing, projectile feeding or operating mechanism simulated.");owner_tree(root,root)
 var scene=PackedScene.new();scene.pack(root);assert(ResourceSaver.save(scene,"res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+id+".tscn")==OK);root.free()
func run():
 build("lever_reload_exterior",false);build("crank_reload_exterior",true);print("ARCHERY_RELOAD_MODULES_COMPLETE");quit()
