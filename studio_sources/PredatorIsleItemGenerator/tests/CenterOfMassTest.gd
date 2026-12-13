extends SceneTree
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
var errors=[]
func cube(parent:Node3D,position:Vector3,volume:float=0.0)->MeshInstance3D:
 var n=MeshInstance3D.new();n.mesh=BoxMesh.new();n.position=position
 if volume>0:n.set_meta("volume_m3",volume)
 parent.add_child(n);return n
func expect_center(root:Node3D,expected:Vector3,label:String):
 var v=S._component_volumes(root,1000.0)
 if v.mass<=0 or (v.moment/v.mass).distance_to(expected)>.00001:errors.append(label+": "+str(v))
func _init():
 var root=Node3D.new();cube(root,Vector3(-1,0,0));cube(root,Vector3(1,0,0))
 expect_center(root,Vector3.ZERO,"Equal closed volumes")
 root.get_child(1).set_meta("volume_m3",3.0)
 expect_center(root,Vector3(.5,0,0),"Explicit mass weighting")
 root.position=Vector3(4,2,-1);root.scale=Vector3(-2,3,1)
 expect_center(root,Vector3(3,2,-1),"Mirrored nonuniform parent transform")
 root.get_child(1).set_meta("preview_only",true)
 expect_center(root,Vector3(6,2,-1),"Preview-only excluded")
 root.free()
 var report={"passed":errors.is_empty(),"errors":errors,"cases":4}
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/center_of_mass_test.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"));print(report);quit(0 if errors.is_empty() else 1)
