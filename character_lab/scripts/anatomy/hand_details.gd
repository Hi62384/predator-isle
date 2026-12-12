extends RefCounted
## Authored palm anatomy, without adding hand muscle/softness controls.
var data:Dictionary=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/hand_details.json'))
func apply(source:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 var age=smoothstep(.2,1.,clampf(float(values.get('face_age',0.)),0.,1.))
 for record in data.palm:source[int(record[0])]+=Vector3(record[1],record[2],record[3])
 for record in data.knuckle:source[int(record[0])]+=Vector3(record[1],record[2],record[3])*lerpf(.4,1.,age)
 return source
