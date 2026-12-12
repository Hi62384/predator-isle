extends RefCounted
## Preserve authored jaw action while moving customized oral tissue coherently.
var data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/jaw_action_frame.json'))
var rotation:Basis
var translation:Vector3
var pivot:Vector3
func _init():
 var c=data.rotation_columns;rotation=Basis(Vector3(c[0][0],c[0][1],c[0][2]),Vector3(c[1][0],c[1][1],c[1][2]),Vector3(c[2][0],c[2][1],c[2][2]));var t=data.translation;translation=Vector3(t[0],t[1],t[2]);var p=data.pivot;pivot=Vector3(p[0],p[1],p[2])
func current_pivot(source:PackedVector3Array)->Vector3:
 var value=Vector3.ZERO
 for i in data.refs:value+=source[int(i)]
 return value/data.refs.size()
func transport(original:Vector3,custom:Vector3,authored_delta:Vector3,current:Vector3,head_scale:float)->Vector3:
 var rigid=rotation*original+translation-original
 var weight=clampf(authored_delta.dot(rigid)/maxf(rigid.length_squared(),1.e-10),0.,1.)
 var residual=authored_delta-rigid*weight
 var offset=custom-current
 var pivot_motion=(rotation*pivot+translation-pivot)*head_scale
 return (rotation*offset-offset+pivot_motion)*weight+residual*head_scale
