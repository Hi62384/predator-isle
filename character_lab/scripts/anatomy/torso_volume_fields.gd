extends RefCounted
## Paired anatomical compartments; mass never reuses the whole-body weight target.
static var dorsi_shapes:Dictionary={}
static var proportion_masks:Dictionary={}
static var rectus_shapes:Dictionary={}
static func band(a:float,b:float,c:float,d:float,x:float)->float:
 return smoothstep(a,b,x)*(1.-smoothstep(c,d,x))
static func apply(source:PackedVector3Array,rest:PackedVector3Array,core:Dictionary,regions:Dictionary)->void:
 var lats=float(core.get('back',0.));var mid=float(core.get('back_depth',0.));var lumbar=float(core.get('lower_back',0.));var waist=float(core.get('waist',0.))
 var back_muscle=clampf(float(regions.get('Back',0.)),0.,1.)*(1.-float(core.get('fat',0.))*.85)
 var abdomen_muscle=clampf(float(regions.get('Abdomen',0.)),0.,1.)
 var abdomen_definition=abdomen_muscle*pow(1.-clampf(float(core.get('fat',0.)),0.,1.),2.)
 var hip_size=float(core.get('hips',0.));var hip_reach=clampf(float(core.get('hip_reach',0.)),0.,3.)
 if proportion_masks.is_empty():proportion_masks=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/proportion_masks.json'))
 # Chest/rib/breast composition is evaluated together by chest_fields.gd
 # before this cached regional pass; never add a second pectoral mass here.
 if not is_zero_approx(lats) or back_muscle>.00001:
  if dorsi_shapes.is_empty():dorsi_shapes=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/dorsi_shapes.json'))
  var volume=maxf(lats,0.)*1.5+back_muscle*.35
  for row in dorsi_shapes.records:
   source[int(row[0])]+=Vector3(row[1],row[2],row[3]).lerp(Vector3(row[4],row[5],row[6]),back_muscle)*volume
   if lats<0.:source[int(row[0])]+=Vector3(row[7],row[8],row[9])*(-lats)*1.5
 if abdomen_muscle>.00001:
  if rectus_shapes.is_empty():rectus_shapes=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/rectus_shapes.json'))
  for row in rectus_shapes.records:
   # Fat covers the definition while preserving underlying contractile volume.
   source[int(row[0])]+=Vector3(row[1],row[2],row[3]).lerp(Vector3(row[4],row[5],row[6]),abdomen_definition)*abdomen_muscle
 load('res://character_lab/scripts/anatomy/torso_adipose_fields.gd').apply(source,rest,core)
 if is_zero_approx(hip_size) and is_zero_approx(mid) and is_zero_approx(lumbar) and is_zero_approx(float(core.get('glute_down',0.))) and is_zero_approx(back_muscle):return
 for i in mini(13380,source.size()):
  var p=rest[i];var x=absf(p.x);var side=signf(p.x)
  if p.y<.49 or p.y>1.43 or x>.25:continue
  # Inferior tissue growth keeps the upper pelvic root fixed.
  var reach_fraction=hip_reach/3.
  var hip_bottom=lerpf(.69,.45,reach_fraction)
  var hip_support=smoothstep(hip_bottom,.91,p.y)*(1.-smoothstep(.96,1.10,p.y))
  var hip_side=smoothstep(.025,.085,x)*(1.-smoothstep(.20,.25,x))
  source[i].x+=side*hip_size*.035*hip_support*hip_side
  var glute_down=float(core.get('glute_down',0.))
  var rear_glute=band(.010,.035,.145,.205,x)*(1.-smoothstep(-.04,.01,p.z))
  var inferior=band(.62,.78,.85,.94,p.y)*rear_glute
  var extension=smoothstep(0.,.12,maxf(0.,.94-p.y))
  source[i].y-=glute_down*.045*inferior*extension
  source[i].z-=glute_down*.018*inferior
  if p.y<.77:continue
  var torso=(1.-smoothstep(.18,.25,x))*(1.-smoothstep(.005,.18,float(proportion_masks.arm[i])))*(1.-smoothstep(1.28,1.35,p.y))
  var front=smoothstep(.005,.055,p.z)
  var rear=1.-smoothstep(-.025,.035,p.z)
  var scapular=band(1.12,1.22,1.32,1.39,p.y)*band(.014,.035,.12,.18,x)*rear
  var lumbar_field=band(.88,.98,1.09,1.22,p.y)*band(.006,.025,.09,.14,x)*rear
  source[i].z-=mid*.022*scapular+lumbar*.018*lumbar_field
  # Distinct paired scapular and erector/lat forms, continuous across their insertions.
  var scapula_edge=.065+(1.32-p.y)*.22
  var scapula=band(scapula_edge-.04,scapula_edge-.02,scapula_edge+.015,scapula_edge+.045,x)*band(1.13,1.21,1.31,1.36,p.y)*rear
  var erector=band(.008,.022,.036,.058,x)*band(.96,1.05,1.28,1.36,p.y)*rear
  source[i].z-=back_muscle*(.010*scapula+.007*erector)


