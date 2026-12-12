class_name PredatorLabAnatomicalFaceFields
extends RefCounted
static var use_fullness_corrective=false
static var use_fullness_jaw_transfer=false
var jaw_transfer:Dictionary
var fullness:Dictionary
var lip_profiles:Dictionary
var lip_translation:Dictionary
var lip_alignment_support:Dictionary
var age_soft_tissue:Dictionary
var ear_details:Dictionary
var nostril_details:Dictionary
var data:Dictionary
var philtrum_projection_support:Dictionary={}
var lip_roll_hinges:Array=[]
var chin_volume:Dictionary={}
var nose_projection_support:Dictionary={}
var lid_margin_support:Dictionary={}
var lid_rest_clearance:Dictionary={}
var eye_helper_indices:Dictionary={1:[], -1:[]}
var affected_vertices:=PackedInt32Array()
func _init():
 var philtrum_data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/philtrum_projection_support.json'))
 for row in philtrum_data.records:philtrum_projection_support[int(row[0])]=float(row[1])
 lip_roll_hinges=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/lip_roll_hinges.json')).records
 chin_volume=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/chin_volume.json')).fields
 var nose_data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/nose_projection_support.json'))
 for row in nose_data.records:nose_projection_support[int(row[0])]=row
 var lid_data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/lid_margin_support.json'))
 for row in lid_data.records:lid_margin_support[int(row[0])]=row
 lip_translation=JSON.parse_string(FileAccess.get_file_as_string("res://character_lab/assets/anatomy/regions/lip_translation.json"))
 lip_alignment_support=JSON.parse_string(FileAccess.get_file_as_string("res://character_lab/assets/anatomy/regions/lip_alignment_support.json"))
 age_soft_tissue=JSON.parse_string(FileAccess.get_file_as_string("res://character_lab/assets/anatomy/regions/age_soft_tissue.json"))
 ear_details=JSON.parse_string(FileAccess.get_file_as_string("res://character_lab/assets/anatomy/regions/ear_details.json"))
 nostril_details=JSON.parse_string(FileAccess.get_file_as_string("res://character_lab/assets/anatomy/regions/nostril_details.json"))
 lip_profiles=JSON.parse_string(FileAccess.get_file_as_string("res://character_lab/assets/anatomy/regions/lip_profiles.json"))
 data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/face_fields.json'))
 var anatomy=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/anatomy_meta.json'))
 data.orbital_support=[];data.source_sides=[]
 for row in anatomy.source_positions:
  var p=Vector3(row[0],row[1],row[2]);var c=data.eye_centers[0 if p.x>0 else 1]
  data.orbital_support.append(orbital_support(p,Vector3(c[0],c[1],c[2])));data.source_sides.append("left" if p.x>=0. else "right")
  var i:int=data.orbital_support.size()-1
  var needed=absf(float(data.face[i]))>0. or absf(float(data.jaw[i]))>0. or float(data.eye_helper[i])>.5 or data.orbital_support[i]>0. or float(data.eye_planar_mask[i])>0.
  for field in ['ear_incr','ear_decr','age','eye_warp']:
   var delta:Array=data[field][i]
   needed=needed or float(delta[0])!=0. or float(delta[1])!=0. or float(delta[2])!=0.
  needed=needed or (p.y>1.48 and p.y<1.63 and p.z>.09 and absf(p.x)<.05)
  needed=needed or (p.y>1.59 and p.y<1.72 and p.z>.025 and absf(p.x)<.09)
  if float(data.eye_helper[i])>.5:eye_helper_indices[1 if p.x>=0. else -1].append(i)
  if needed or lid_margin_support.has(i):affected_vertices.append(i)
 # Preserve the authored separation of the outer eyelid and its inner
 # lining. A shared absolute globe ceiling collapsed both sheets together.
 for side in eye_helper_indices:
  var low=Vector3(INF,INF,INF);var high=Vector3(-INF,-INF,-INF)
  for vi in eye_helper_indices[side]:
   var row:Array=anatomy.source_positions[vi];var point=Vector3(row[0],row[1],row[2]);low=low.min(point);high=high.max(point)
  var center=(low+high)*.5;var radii=(high-low)*.5
  if radii.x<.001 or radii.y<.001 or radii.z<.001:continue
  for vi in lid_margin_support:
   var row:Array=anatomy.source_positions[vi];var point=Vector3(row[0],row[1],row[2])
   if point.x*float(side)<=0. or point.z<center.z:continue
   var q=point-center;var radial=pow(q.x/radii.x,2.)+pow(q.y/radii.y,2.)
   if radial<1.:lid_rest_clearance[vi]=point.z-(center.z+radii.z*sqrt(maxf(0.,1.-radial)))
 fullness=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/face_fullness_corrective.json'))
 jaw_transfer=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/face_fullness_jaw_transfer.json'))
func get_controls()->Array:
 return [
  {'id':'morphs.chin_size','label':'Chin size','group':'Face','type':'float','min':-.9,'max':3.,'default':0.,'step':.01,'description':'Local chin volume from small to strongly exaggerated; does not scale the whole jaw or head'},
  {"id":"morphs.nose_extrude","label":"Nose projection backing","group":"Face","type":"float","min":-1.,"max":5.,"default":0.,"hidden":true},
  {"id":"morphs.lower_lip_contour","label":"Lower lip contour backing","group":"Face","type":"float","min":-1.,"max":1.,"default":0.,"hidden":true},
  {'id': 'morphs.philtrum_width', 'label': 'Philtrum width', 'group': 'Face', 'type': 'float', 'min': -1.0, 'max': 1.0, 'default': 0.0, 'step': 0.01, 'description': 'Narrow to broad philtral columns; does not widen the mouth'},
  {'id': 'morphs.philtrum_height', 'label': 'Philtrum height', 'group': 'Face', 'type': 'float', 'min': -1.0, 'max': 1.0, 'default': 0.0, 'step': 0.01, 'description': 'Short to long skin span between nose and upper lip'},
  {'id': 'morphs.philtrum_projection', 'label': 'Philtrum projection', 'group': 'Face', 'type': 'float', 'min': -1.0, 'max': 1.0, 'default': 0.0, 'step': 0.01, 'description': 'Recessed to forward philtral skin, independent of the lips'},
  {'id': 'morphs.philtrum_groove', 'label': 'Philtrum groove depth', 'group': 'Face', 'type': 'float', 'min': -1.0, 'max': 1.0, 'default': 0.0, 'step': 0.01, 'description': 'Smooth to defined central groove and paired columns'},
  {'id':'morphs.nose_tip_height','label':'Nose tip height','group':'Face','type':'float','min':-1.,'max':1.,'default':0.,'step':.01,'description':'Lower to higher tip position, without rotating the nose or moving its bridge, root, nostril base or mouth'},
  {'id': 'morphs.nose_extrude_falloff', 'label': 'Nose extrude falloff', 'group': 'Face', 'type': 'float', 'min': 0.0, 'max': 1.0, 'default': 0.0, 'step': 0.01, 'description': 'Tip stays primary; larger falloff spreads projection gradually into the bridge and surrounding nose'},
  {"id":"morphs.nostril_definition","label":"Nostril definition","group":"Face","type":"float","min":0.,"max":2.5,"default":.3,"step":.01,"description":"Shallow to defined nostril cavities and rounded alar rims; does not widen or enlarge the nose."},
  {"id":"morphs.upper_lip_roll","label":"Upper lip roll","group":"Face","type":"float","min":-1.,"max":1.,"default":0.,"step":.01,"description":"Roll the upper lip inward or outward in side view, independently of fullness, front contour and lip position."},
  {"id":"morphs.lower_lip_roll","label":"Lower lip roll","group":"Face","type":"float","min":-1.,"max":1.,"default":0.,"step":.01,"description":"Roll the lower lip inward or outward in side view, independently of fullness, front contour and lip position."},
  {"id":"morphs.lip_alignment","label":"Lips togetherness","group":"Face","type":"float","min":-1.,"max":1.,"default":0.,"step":.01,"description":"Side-view alignment: negative lower lip forward, zero aligned, positive upper lip forward. Does not open the mouth."},
  {"id":"morphs.eye_depth","label":"Eye depth","group":"Face","type":"float","min":-1.,"max":1.,"default":0.,"step":.01,"description":"Deep-set to projecting orbit: moves globe and surrounding lid support together, not eye size"},
  {"id":"morphs.upper_lid_arch","label":"Upper lid contour","group":"Face","type":"float","min":-1.,"max":1.,"default":0.,"step":.01,"description":"Flatter to rounded central upper-lid arch; corners and lower lid stay independent"},
  {"id":"morphs.lower_lid_arch","label":"Lower lid contour","group":"Face","type":"float","min":-1.,"max":1.,"default":0.,"step":.01,"description":"Flatter to rounded central lower-lid arch; separate from overall opening and upper lid"},
  {"id":"morphs.eye_width","label":"Eye size width","group":"Face","type":"float","min":.7,"max":1.4,"default":1.,"step":.01,"description":"Horizontal orbital and eyeball scale, separate from lid opening"},
  {"id":"morphs.eye_height_scale","label":"Eye size height","group":"Face","type":"float","min":.75,"max":1.35,"default":1.,"step":.01,"description":"Vertical orbital and eyeball scale, separate from squint"},
  {"id":"morphs.eye_opening","label":"Eye opening height","group":"Face","type":"float","min":-.8,"max":.5,"default":0.,"step":.01,"description":"Narrow to open eyelids without changing eyeball size"},
  {"id":"morphs.forehead_slope","label":"Forehead slope","group":"Face","type":"float","min":-1.,"max":1.,"default":0.,"step":.01,"description":"Back-sloping to upright forehead above the brow; does not change forehead height"},
  {'id':'morphs.nose_size','label':'Nose size','group':'Face','type':'float','min':-.65,'max':.85,'default':0.,'step':.01,'description':'Small to large nose: coordinated length, depth and width; height only moves its position'},
  {'id':'morphs.face_length','label':'Face length','group':'Face','type':'float','min':.75,'max':1.5,'default':1.,'step':.01,'description':'Short to elongated lower face; skull height stays independent'},
  {'id':'morphs.jaw_width','label':'Jaw width','group':'Face','type':'float','min':.65,'max':1.65,'default':1.,'step':.01,'description':'Narrow to broad mandible, including jaw angles rather than just chin'},
  {'id':'morphs.eye_scale','label':'Eye size','group':'Face','type':'float','min':.65,'max':1.5,'default':1.,'step':.01,'description':'Fits both eyeballs and orbital eyelid rims together'},
  {'id':'morphs.ear_size','label':'Ear size','group':'Face','type':'float','min':.6,'max':1.8,'default':1.,'step':.01,'description':'Scales the auricle around its attachment, not the whole head'},
  {'id':'morphs.face_age','label':'Facial age','group':'Face','type':'float','min':0.,'max':1.,'default':0.,'step':.01,'description':'Authored adult-to-aged facial structure; skin age controls fine wrinkles'}]
func apply(source:PackedVector3Array,rest:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 var length=clampf(float(values.get('face_length',1.)),.75,1.5)
 var jaw=clampf(float(values.get('jaw_width',1.)),.65,1.65)
 var ear=clampf(float(values.get('ear_size',1.)),.6,1.8)
 var eye=clampf(float(values.get('eye_scale',1.)),.65,1.5)
 var width=float(values.get('eye_width',1.));var height=float(values.get('eye_height_scale',1.));var opening=float(values.get('eye_opening',0.));var slope=float(values.get('forehead_slope',0.))
 var depth=clampf(float(values.get('eye_depth',0.)),-1.,1.);var upper_arch=clampf(float(values.get('upper_lid_arch',0.)),-1.,1.);var lower_arch=clampf(float(values.get('lower_lid_arch',0.)),-1.,1.)
 var age=clampf(float(values.get('face_age',0.)),0.,1.)
 var aging=smoothstep(.2,1.,age)
 if aging>.00001:
  var fullness=clampf(float(values.get('head-fat-incr',0.)),0.,1.)
  for record in age_soft_tissue.jowl:source[int(record[0])]+=Vector3(float(record[1]),float(record[2]),float(record[3]))*aging
  for record in age_soft_tissue.cheek:source[int(record[0])]+=Vector3(float(record[1]),float(record[2]),float(record[3]))*aging*lerpf(1.,.3,fullness)
 for record in ear_details.records:source[int(record[0])]+=Vector3(float(record[1]),float(record[2]),float(record[3]))*clampf(ear,.75,1.5)
 var nostril_definition=clampf(float(values.get('nostril_definition',0.)),0.,2.5)
 if nostril_definition>.00001:
  # Preserve subtle legacy/default response, then develop independent authored
  # cavity, rounded alar rim and crease components rather than enlarging nose.
  var development=smoothstep(.3,2.5,nostril_definition)
  var gains={'jujube_nostril_deepen':lerpf(.35,.50,development),'habanero_nostril_alar_rounding':lerpf(.25,.40,development),'mindfront_nose_alar_crease':lerpf(.30,.60,development)}
  for component in gains:
   for record in nostril_details.components[component]:source[int(record[0])]+=Vector3(float(record[1]),float(record[2]),float(record[3]))*nostril_definition*float(gains[component])
 var shared={'eye_width':width,'eye_height_scale':height,'eye_opening':opening,'eye_depth':depth,'upper_lid_arch':upper_arch,'lower_lid_arch':lower_arch,'ear_size':ear,'eye_scale':eye}
 for i in affected_vertices:
  var p=rest[i];var local:Dictionary=values.get('_face_sides',{}).get('left' if p.x>=0. else 'right',{})
  width=float(local.get('eye_width',shared.eye_width));height=float(local.get('eye_height_scale',shared.eye_height_scale));opening=float(local.get('eye_opening',shared.eye_opening))
  depth=float(local.get('eye_depth',shared.eye_depth));upper_arch=float(local.get('upper_lid_arch',shared.upper_lid_arch));lower_arch=float(local.get('lower_lid_arch',shared.lower_lid_arch));ear=float(local.get('ear_size',shared.ear_size));eye=float(local.get('eye_scale',shared.eye_scale))
  var front=smoothstep(.09,.125,p.z)
  var philtrum=(1.-smoothstep(.009,.024,absf(p.x)))*smoothstep(1.503,1.510,p.y)*(1.-smoothstep(1.530,1.543,p.y))*front
  source[i].x+=p.x*float(values.get('philtrum_width',0.))*.65*philtrum
  source[i].y+=(p.y-1.535)*float(values.get('philtrum_height',0.))*.42*philtrum
  source[i].z+=float(values.get('philtrum_projection',0.))*.006*float(philtrum_projection_support.get(i,0.))
  var groove=exp(-pow(p.x/.0028,2.))-.42*exp(-pow((absf(p.x)-.0045)/.002,2.))
  source[i].z-=float(values.get('philtrum_groove',0.))*.0025*groove*philtrum
  var extrusion=float(values.get('nose_extrude',0.))
  if not is_zero_approx(extrusion) and nose_projection_support.has(i):
   var field:Array=nose_projection_support[i];var spread=clampf(float(values.get('nose_extrude_falloff',0.)),0.,1.)
   # The authored nasal support excludes lips, brow and cheeks; alar openings
   # remain attached. Falloff spreads along the dorsum without moving the root.
   source[i].z+=extrusion*(.014 if extrusion>0. else .008)*lerpf(float(field[1]),float(field[2]),spread)

  if nose_projection_support.has(i):
   var tip_support:Array=nose_projection_support[i]
   var common_tip=clampf(float(values.get('nose_tip_height',0.)),-1.,1.)
   var tip_sides:Dictionary=values.get('_face_sides',{})
   var tip_left=clampf(float(tip_sides.get('left',{}).get('nose_tip_height',common_tip)),-1.,1.)
   var tip_right=clampf(float(tip_sides.get('right',{}).get('nose_tip_height',common_tip)),-1.,1.)
   # Smooth side transition through the shared center instead of splitting the
   # tip at x=0. The unchanged scalar path remains a vertical translation only.
   var tip_amount=lerpf(tip_right,tip_left,smoothstep(-.004,.004,p.x))
   if tip_support.size()>3:source[i].y+=tip_amount*.009*float(tip_support[3])

  source[i].y+=(p.y-1.595)*(length-1.)*float(data.face[i])
  source[i].x+=p.x*(jaw-1.)*.7*float(data.jaw[i])
  var ear_delta:Array=data.ear_incr[i] if ear>=1. else data.ear_decr[i]
  source[i]+=Vector3(ear_delta[0],ear_delta[1],ear_delta[2])*Vector3(3.0,1.3,1.8)*absf(ear-1.)
  if not is_zero_approx(age):
   var a:Array=data.age[i];source[i]+=Vector3(a[0],a[1],a[2])*age
  if not is_zero_approx(slope):
   var mask=smoothstep(1.59,1.62,p.y)*(1.-smoothstep(1.69,1.72,p.y))*smoothstep(.025,.075,p.z)*(1.-smoothstep(.05,.09,absf(p.x)))
   source[i].z+=slope*(p.y-1.59)*.32*mask
  if not is_equal_approx(width,1.) or not is_equal_approx(height,1.) or not is_zero_approx(opening) or not is_zero_approx(depth) or not is_zero_approx(upper_arch) or not is_zero_approx(lower_arch):
   var c:Array=data.eye_centers[0 if p.x>0 else 1];var helper=float(data.eye_helper[i])>.5;var center=Vector3(c[0],c[1],c[2])
   # The previous rectangular field reached across x=0, where switching eye
   # centers produced a discontinuous split down the nose. Orbital support must
   # vanish at the nasal bridge and blend smoothly outside the lid annulus.
   var mask=1. if helper else orbital_support(p,center)
   source[i]+=(p-center)*Vector3(width-1.,height-1.,0.)*mask
   source[i].z+=depth*.006*mask
  if not is_equal_approx(eye,1.):
   var side=0 if p.x>0 else 1
   var c:Array=data.eye_centers[side]
   var mask=1.0 if float(data.eye_helper[i])>.5 else float(data.eye_planar_mask[i])
   var center=Vector3(c[0],c[1],c[2])
   if float(data.eye_helper[i])>.5:
    source[i]+=((p-center)*Vector3(1.,1.,0.)+Vector3(signf(p.x)*.010,0,0))*(eye-1.)
   else:
    var warp:Array=data.eye_warp[i]
    source[i]+=Vector3(warp[0],warp[1],warp[2])*(eye-1.)

 # Fold targets can otherwise recess upper skin through the existing globe.
 # Keep the actual current helper envelope; do not shrink eyes to hide clipping.
 for side in eye_helper_indices:
  var lower=Vector3(INF,INF,INF);var upper=Vector3(-INF,-INF,-INF)
  for vi in eye_helper_indices[side]:lower=lower.min(source[vi]);upper=upper.max(source[vi])
  var center=(lower+upper)*.5;var radii=(upper-lower)*.5
  if radii.x<.001 or radii.y<.001 or radii.z<.001:continue
  var local:Dictionary=values.get('_face_sides',{}).get('left' if int(side)>0 else 'right',{})
  var current_opening=float(local.get('eye_opening',shared.eye_opening))
  var current_upper=float(local.get('upper_lid_arch',shared.upper_lid_arch));var current_lower=float(local.get('lower_lid_arch',shared.lower_lid_arch))
  for vi in lid_margin_support:
   if rest[vi].x*float(side)<=0.:continue
   var support:Array=lid_margin_support[vi];var lid=float(support[2]);var is_upper=int(support[1])>0
   # Apply after BOTH globe and surrounding face dimensions/position are
   # composed. A fixed neutral eye pivot rotates shifted lids around the wrong
   # location, then the collision guard flattens that error against the globe.
   var relative:Vector3=source[vi]-center
   var radius=sqrt(relative.y*relative.y+relative.z*relative.z);var angle=atan2(relative.y,relative.z)
   var arch=current_upper if is_upper else current_lower
   var angular_change=angle*current_opening*lid+(1. if is_upper else -1.)*arch*.14*lid
   if not is_zero_approx(angular_change):
    source[vi].y+=radius*(sin(angle+angular_change)-sin(angle))
    source[vi].z+=radius*(cos(angle+angular_change)-cos(angle))
   if source[vi].z<center.z:continue
   var q=source[vi]-center;var radial=pow(q.x/radii.x,2.)+pow(q.y/radii.y,2.)
   if radial<1. and lid_rest_clearance.has(vi):
    var front=center.z+radii.z*sqrt(maxf(0.,1.-radial))+float(lid_rest_clearance[vi])
    source[vi].z=maxf(source[vi].z,front)
 var chin_size=clampf(float(values.get('chin_size',0.)),-.9,3.)
 if not is_zero_approx(chin_size):
  for row in chin_volume['incr' if chin_size>0. else 'decr']:source[int(row[0])]+=Vector3(row[1],row[2],row[3])*absf(chin_size)
 source=load('res://character_lab/scripts/anatomy/lip_shapes.gd').repair_position(source,values)
 source=load('res://character_lab/scripts/anatomy/lip_shapes.gd').repair_fullness(source,values)
 source=load('res://character_lab/scripts/anatomy/lip_shapes.gd').apply_target_sides(source,rest,values)
 var lower_profile=float(values.get('lower_lip_contour',0.))
 if not is_zero_approx(lower_profile) or values.get('_face_sides',{}).get('left',{}).has('lower_lip_contour') or values.get('_face_sides',{}).get('right',{}).has('lower_lip_contour'):
  for j in lip_alignment_support.indices.size():
   var vi=int(lip_alignment_support.indices[j]);var p=rest[vi]
   var left_profile=float(values.get('_face_sides',{}).get('left',{}).get('lower_lip_contour',lower_profile));var right_profile=float(values.get('_face_sides',{}).get('right',{}).get('lower_lip_contour',lower_profile));var local_profile=lerpf(right_profile,left_profile,smoothstep(-.003,.003,p.x))
   var center=pow(maxf(0.,1.-pow(absf(p.x)/.033,2.)),2.)
   var lower_weight=maxf(0.,-float(lip_alignment_support.weights[j]))
   # Center fullness descends, corners stay thin. Negative flattens the lower
   # vermilion toward the contact height without moving the upper lip.
   var dy=-.005*local_profile if local_profile>0. else (1.5022-p.y)*absf(local_profile)*.82
   var rim_preservation=smoothstep(.0004,.0045,1.5022-p.y)
   source[vi].y+=dy*lower_weight*center*rim_preservation
 source=load('res://character_lab/scripts/anatomy/lip_shapes.gd').apply_profiles(source,rest,values)
 # Eversion is anchored to each current lip's own contact line, not an
 # arbitrary plane behind both lips. Pin the contact band, roll outer tissue.
 var roll_base=source.duplicate()
 for j in lip_profiles.indices.size():
  var hinge:Array=lip_roll_hinges[j];var vi=int(hinge[0]);var upper_lip=bool(hinge[4])
  var roll_key='upper_lip_roll' if upper_lip else 'lower_lip_roll'
  var local:Dictionary=values.get('_face_sides',{}).get('left' if rest[vi].x>=0. else 'right',{})
  var roll=float(local.get(roll_key,values.get(roll_key,0.)))
  if is_zero_approx(roll):continue
  var support=maxf(float(lip_profiles.upper[j]),float(lip_profiles.lower[j]))
  var taper=1.-smoothstep(.025,.039,absf(rest[vi].x))
  var angle=roll*.55*support*taper*float(hinge[3])*(1. if upper_lip else -1.)
  var pivot=Vector3.ZERO
  for k in hinge[1].size():pivot+=roll_base[int(hinge[1][k])]*float(hinge[2][k])
  pivot.x=roll_base[vi].x
  source[vi]=pivot+(roll_base[vi]-pivot).rotated(Vector3.RIGHT,angle)
 source=load('res://character_lab/scripts/anatomy/head_shapes.gd').apply(source,rest,values)
 source=load('res://character_lab/scripts/anatomy/face_details.gd').apply(source,rest,values)
 # Signed lid fullness changes tissue away from the margin, but a negative
 # value must not move that tissue through the current (possibly enlarged) eye.
 for side in eye_helper_indices:
  var local:Dictionary=values.get('_face_sides',{}).get('left' if int(side)>0 else 'right',{})
  if float(local.get('detail_lid_fullness',values.get('detail_lid_fullness',0.)))>=0.:continue
  var lower=Vector3(INF,INF,INF);var upper=Vector3(-INF,-INF,-INF)
  for vi in eye_helper_indices[side]:lower=lower.min(source[vi]);upper=upper.max(source[vi])
  var center=(lower+upper)*.5;var radii=(upper-lower)*.5
  if radii.x<.001 or radii.y<.001 or radii.z<.001:continue
  for vi in lid_margin_support:
   if rest[vi].x*float(side)<=0. or source[vi].z<center.z:continue
   var q=source[vi]-center;var radial=pow(q.x/radii.x,2.)+pow(q.y/radii.y,2.)
   if radial<1. and lid_rest_clearance.has(vi):source[vi].z=maxf(source[vi].z,center.z+radii.z*sqrt(maxf(0.,1.-radial))+float(lid_rest_clearance[vi]))

 if use_fullness_corrective:
  var amount=clampf(float(values.get('head-fat-incr',0.)),0.,2.)
  if amount>0.:
   for j in fullness.indices.size():
    var d=fullness.deltas[j];source[int(fullness.indices[j])]+=Vector3(d[0],d[1],d[2])*amount
 return source
func transform_expression_delta(index:int,delta:Vector3,values:Dictionary)->Vector3:
 if index<0 or index>=data.face.size():return delta
 var length=clampf(float(values.get('face_length',1.)),.75,1.5)
 var jaw=clampf(float(values.get('jaw_width',1.)),.65,1.65)
 var eye=clampf(float(values.get('eye_scale',1.)),.65,1.5)
 var local:Dictionary=values.get('_face_sides',{}).get(data.source_sides[index],{})
 var ear=clampf(float(local.get('ear_size',values.get('ear_size',1.))),.6,1.8)
 delta.y*=1.+(length-1.)*float(data.face[index])
 delta.x*=1.+(jaw-1.)*.7*float(data.jaw[index])
 # Expression scales use the same corrected source support, cached at initialization.
 var ew=float(data.get('orbital_support',data.eye_planar_mask)[index])
 delta*=Vector3(1.+(eye-1.+float(local.get("eye_width",values.get("eye_width",1.)))-1.)*ew,1.+(eye-1.+float(local.get("eye_height_scale",values.get("eye_height_scale",1.)))-1.)*ew,1.)
 delta*=1.+(ear-1.)*float(data.ear[index])
 return delta
func get_expression_scales(values:Dictionary)->PackedVector3Array:
 var out=PackedVector3Array();out.resize(data.face.size())
 for i in out.size():out[i]=transform_expression_delta(i,Vector3.ONE,values)
 return out

func orbital_support(p:Vector3,center:Vector3)->float:
 var dx=absf(p.x-center.x);var dy=absf(p.y-center.y)
 var radius=sqrt(pow(dx/.024,2.)+pow(dy/.019,2.))
 return (1.-smoothstep(.65,1.75,radius))*smoothstep(.002,.012,absf(p.x))*smoothstep(.085,.12,p.z)
