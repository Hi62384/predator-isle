extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
func _init():call_deferred("run")
func mesh(root:Node3D,m:Mesh,name:String)->MeshInstance3D:
 var node=MeshInstance3D.new();node.name=name;node.mesh=m;root.add_child(node);node.owner=root;node.set_meta("component_id","cam_modules");return node
func cam(name:String,radius:float):
 var root=Node3D.new();root.name="AuthoredCamModule";root.set_meta("visual_only",true);root.set_meta("authored_module_id",name);root.set_meta("animation_clips",false)
 # Fixed exterior open wheel, rim and central hub; no working groove or timing geometry.
 var rim=mesh(root,G.pipe([Vector3(0,-.004,0),Vector3(0,.004,0)],radius,.008,40),"RoundedOuterRim");rim.rotation.x=PI*.5
 var hub=mesh(root,G.pipe([Vector3(0,-.007,0),Vector3(0,.007,0)],.013,.007,24),"AxleHub");hub.rotation.x=PI*.5
 for i in range(3):
  var base=TAU*i/3;var outline=PackedVector2Array()
  for side in [-1.0,1.0]:
   for j in range(13):
    var t=float(j)/12 if side<0 else 1-float(j)/12;var r=lerpf(.010,radius-.003,t);var a=base+.42*sin(t*PI*.5)+side*(.44-.20*t)
    outline.append(Vector2(cos(a)*r,sin(a)*r))
  mesh(root,G.profile(outline,.007,.0006),"SweptMachinedWeb"+str(i))
 root.set_meta("fixed_visual_radius_m",radius)
 var scene=PackedScene.new();scene.pack(root);assert(ResourceSaver.save(scene,"res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+name+".tscn")==OK);root.free()
func run():
 cam("cam_compact",.050);cam("cam_hunting",.061)
 var root=Node3D.new();root.name="AuthoredReleaseExterior";root.set_meta("visual_only",true);root.set_meta("animation_clips",false)
 mesh(root,G.rounded_box(Vector3(.037,.026,.065),.006),"ReleaseHousing")
 var guard=mesh(root,G.tube([Vector3(0,-.008,-.025),Vector3(0,-.033,-.030),Vector3(0,-.043,-.016),Vector3(0,-.043,.020),Vector3(0,-.030,.034),Vector3(0,-.008,.029)],.003,8),"TriggerGuard")
 var trigger=mesh(root,G.tube([Vector3(0,0,.012),Vector3(0,-.026,.008),Vector3(0,-.033,.002)],.0028,8),"Trigger");trigger.set_meta("moving",true);trigger.set_meta("hinge_axis","X")
 var scene=PackedScene.new();scene.pack(root);assert(ResourceSaver.save(scene,"res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/release_exterior.tscn")==OK);root.free()
 print("ARCHERY_AUTHORED_MODULES_COMPLETE");quit()
