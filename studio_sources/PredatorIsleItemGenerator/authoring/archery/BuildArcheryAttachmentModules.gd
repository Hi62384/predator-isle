extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
func _init():call_deferred("run")
func part(r:Node3D,m:Mesh,name:String,material:String)->MeshInstance3D:
 var n=MeshInstance3D.new();n.name=name;n.mesh=m;n.set_meta("default_material",material);r.add_child(n);n.owner=r;return n
func projectile(r:Node3D,at:Vector3,is_bolt:bool,i:int):
 var length=.245 if is_bolt else .45
 var shaft=part(r,G.loft([Vector3(0,.003,.003),Vector3(length,.0027,.0027)],8),"VisibleProjectileShaft"+str(i),"hardwood");shaft.rotation.x=PI*.5 if is_bolt else 0;shaft.rotation.z=0 if is_bolt else -PI*.5;shaft.position=at
 var tip=part(r,G.loft([Vector3(length-.005,.0035,.0035),Vector3(length+(.012 if is_bolt else .025),.0003,.0003)],8),"VisibleProjectilePoint"+str(i),"steel");tip.rotation=shaft.rotation;tip.position=at
 for side in [-1.0,1.0]:
  var fin=part(r,G.rounded_box(Vector3(.001,.035,.010),.00035),"ProjectileVane"+str(i)+str(side),"hard_polymer")
  fin.position=at+(Vector3(0,side*.006,.045) if is_bolt else Vector3(.045,0,side*.006));fin.rotation.x=PI*.5 if is_bolt else 0;fin.rotation.z=0 if is_bolt else -PI*.5
func feed(name:String,capacity:int,bolt:bool):
 var r=Node3D.new();r.name="AuthoredProjectileFeedExterior";r.set_meta("visual_only",true);r.set_meta("authored_module_id",name);r.set_meta("animation_clips",false);r.set_meta("feed_simulation",false);r.set_meta("capacity",capacity)
 var height=.018+capacity*.010
 # Original external feed-envelope artwork, not internal operating machinery.
 for side in [-1.0,1.0]:
  var wall=part(r,G.rounded_box(Vector3(.008,height,.25) if bolt else Vector3(.19,height,.008),.003),"MagazineSideWall"+str(side),"aluminum_alloy");wall.position=Vector3(side*.020,height*.5,.135) if bolt else Vector3(.19,height*.5,side*.018)
 var floor=part(r,G.rounded_box(Vector3(.052,.011,.26) if bolt else Vector3(.20,.009,.044),.003),"MagazineFloor","aluminum_alloy");floor.position=Vector3(0,0,.135) if bolt else Vector3(.19,0,0)
 var cover=part(r,G.rounded_box(Vector3(.052,.009,.19) if bolt else Vector3(.12,.007,.044),.003),"MagazineCover","hard_polymer");cover.position=Vector3(0,height,.135) if bolt else Vector3(.20,height,0)
 for i in range(capacity):
  projectile(r,Vector3(0,.012+i*.010,0),bolt,i)
  var shelf=part(r,G.rounded_box(Vector3(.038,.003,.15) if bolt else Vector3(.15,.003,.038),.0007),"ProjectileRetentionShelf"+str(i),"hard_polymer");shelf.position=Vector3(0,.0075+i*.010,.14) if bolt else Vector3(.19,.0075+i*.010,0)
 var mouth=part(r,G.pipe([Vector3(0,-.006,0),Vector3(0,.006,0)],.010,.003,12),"FeedGuideCollar","steel");mouth.rotation.x=PI*.5 if bolt else 0;mouth.rotation.z=0 if bolt else -PI*.5;mouth.position=Vector3(0,.012,.045) if bolt else Vector3(.085,.012,0)
 var scene=PackedScene.new();scene.pack(r);assert(ResourceSaver.save(scene,"res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+name+".tscn")==OK);r.free()
func run():
 for capacity in [2,4,6]:feed("arrow_feed_"+str(capacity),capacity,false)
 for capacity in [2,6,12]:feed("bolt_feed_"+str(capacity),capacity,true)
 print("ARCHERY_FEED_MODULES_COMPLETE");quit()
