extends RefCounted
## Presentation only: every precise control remains available in Advanced/search.
const BASIC={
 'Head':['sculpt.head_width','sculpt.head_height','sculpt.face_fullness','morphs.forehead_slope','sculpt.cheekbones','sculpt.cheek_fullness','morphs.jaw_width','morphs.chin_size','morphs.head_shape_chin_outline'],
 'Eyes':['morphs.eye_width','morphs.eye_height_scale','sculpt.eye_spacing','morphs.eye_depth','sculpt.eye_tilt','morphs.eye_opening'],
 'Nose':['sculpt.nose_width','sculpt.nose_length','sculpt.nose_projection','morphs.nose_tip_height','sculpt.nose_bridge','sculpt.nose_tip','sculpt.nostrils'],
 'Mouth':['sculpt.mouth_width','sculpt.mouth_size_height','sculpt.upper_lip','sculpt.lower_lip','sculpt.mouth_corners','skin.lip_tint','skin.lip_tint_strength'],
 'Eye Texture':['eyes.mode','eyes.iris_color','eyes.iris_size','eyes.pupil_shape','eyes.pupil_size','eyes.sclera_color','eyes.solid_color','eyes.emission']
}
static func basic(section:String,id:String)->bool:return not BASIC.has(section) or id in BASIC[section]
static func advanced_count(section:String,entries:Array)->int:
 var count=0
 for entry in entries:
  for id in entry[1]:
   if not basic(section,str(id)):count+=1
 return count
