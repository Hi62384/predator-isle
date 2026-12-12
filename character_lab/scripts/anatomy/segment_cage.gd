class_name PredatorLabAnatomicalSegmentCage
extends RefCounted
## Bone-local axial deformation. Cross sections, head, hands and feet are not
## globally scaled. Rigid endpoints drive smooth skin-weighted tissue support.
var data:Dictionary
func _init():data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/segment_cage.json'))
func v(a:Array)->Vector3:return Vector3(a[0],a[1],a[2])
func trunk(p:Vector3,dh:float,breadth:float)->Vector3:
 var q=p
 q.y+=dh*(.7*clampf((p.y-.09)/.79,0.,1.)+.3*clampf((p.y-.88)/.52,0.,1.))
 q.x*=1.+breadth*(.45+.12*exp(-pow((p.y-1.22)/.22,2.)))
 return q
func map_joint(p:Vector3,group:String,dh:float,arm_ratio:float,neck_ratio:float,breadth:float)->Vector3:
 var sign_=1. if p.x>=0 else -1.
 var shoulder=Vector3(.172*sign_,1.336,.021)
 var wrist=Vector3(.456*sign_,1.031,.184)
 var shoulder_new=trunk(shoulder,dh,breadth)
 if group=='head':return p+Vector3(0,dh+.17*(neck_ratio-1.),0)
 if group=='arm':return shoulder_new+(p-shoulder)*arm_ratio
 if group=='hand':return p+shoulder_new+(wrist-shoulder)*arm_ratio-wrist
 if group=='foot':return p+Vector3(sign_*.075*breadth,0,0)
 if group=='leg':
  return Vector3(p.x+sign_*.075*breadth,.09+(p.y-.09)*(1.+.7*dh/.79),p.z)
 var q=trunk(p,dh,breadth)
 if group=='neck':q.x=p.x;q.y+=.17*(neck_ratio-1.)*clampf((p.y-1.36)/.17,0.,1.)
 return q
func apply(source:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 var height=clampf(float(values.get('height_scale',1.)),.55,1.6)
 var arm=clampf(float(values.get('arm_length',1.)),.55,1.8)*height
 var neck=clampf(float(values.get('neck_length',1.)),.85,1.2)
 var breadth=clampf(float(values.get('frame_breadth',0.)),-.6,1.5)
 if is_equal_approx(height,1.) and is_equal_approx(arm,1.) and is_equal_approx(neck,1.) and is_zero_approx(breadth):return source
 var dh=(height-1.)*1.67601
 var transforms:Array[Transform3D]=[]
 for bone in data.bones:
  var h=v(bone.head);var t=v(bone.tail);var nh=map_joint(h,bone.group,dh,arm,neck,breadth);var nt=map_joint(t,bone.group,dh,arm,neck,breadth)
  var old_axis=(t-h).normalized();var new_axis=(nt-nh).normalized()
  var ratio=nt.distance_to(nh)/maxf(t.distance_to(h),.000001)
  var rotation=Basis(Quaternion(old_axis,new_axis))
  var axial=Basis.IDENTITY
  # Outer product constructs an axial scale without flattening muscle radius.
  axial.x+=old_axis*old_axis.x*(ratio-1.);axial.y+=old_axis*old_axis.y*(ratio-1.);axial.z+=old_axis*old_axis.z*(ratio-1.)
  if bone.group=='torso':
   var factor=.45+.12*exp(-pow((h.y-1.22)/.22,2.))
   axial.x*=1.+breadth*factor
  if bone.group in ['head','hand','foot']:rotation=Basis.IDENTITY;axial=Basis.IDENTITY
  var basis=rotation*axial
  transforms.append(Transform3D(basis,nh-basis*h))
 var result=PackedVector3Array();result.resize(source.size())
 for i in source.size():
  var point=Vector3.ZERO
  for j in 4:point+=(transforms[int(data.indices[i][j])]*source[i])*float(data.weights[i][j])
  result[i]=point
 return result
