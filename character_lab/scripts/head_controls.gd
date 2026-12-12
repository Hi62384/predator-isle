extends RefCounted
## Edit-time limits only: legacy serialized targets remain untouched on loading.
const RANGES={
 "sculpt.chin_height":Vector2(-.55,.7),"sculpt.face_fullness":Vector2(-.7,1.2),
 "sculpt.head_depth":Vector2(-.65,.85),"sculpt.head_height":Vector2(-.7,.75),
 "sculpt.head_width":Vector2(-.7,.85),"sculpt.forehead_height":Vector2(-.55,.65),
 "sculpt.cheekbones":Vector2(-.6,.85),"sculpt.cheek_fullness":Vector2(-.65,.85),
 "sculpt.chin_projection":Vector2(-1.5,2.5),"morphs.jaw_width":Vector2(.82,1.27),
 "sculpt.eye_height":Vector2(-.65,.65),"sculpt.nose_height":Vector2(-2.5,2.5),
 "sculpt.mouth_height":Vector2(-2.,2.),"sculpt.mouth_profile":Vector2(-2.,2.),
 "sculpt.ear_height":Vector2(-.8,.8)}
static func limits(config:Dictionary,id:String)->Vector2:
 var r:Vector2=RANGES[id]
 var shapes=preload('res://character_lab/scripts/shape_controls.gd')
 if id=='morphs.jaw_width':
  var width=shapes.get_value(config,'sculpt.head_width')
  r.y-=maxf(width,0.)*.09+maxf(shapes.get_value(config,'sculpt.face_fullness'),0.)*.035
  r.x+=maxf(-width,0.)*.04
 return r
static func constrain(config:Dictionary,id:String,value):
 if not RANGES.has(id):return value
 var r=limits(config,id);return clampf(float(value),r.x,r.y)
