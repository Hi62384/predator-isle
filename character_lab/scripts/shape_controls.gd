extends RefCounted
## Curated signed controls; underlying authored targets remain save-compatible, not exposed.
static func definitions()->Array:
 return [
  ["hand_size", "Hand size", "Hands", ["l-hand-scale-decr", "r-hand-scale-decr"], ["l-hand-scale-incr", "r-hand-scale-incr"], "Short/small \u2194 long/large; both sides together"],
  ["finger_length", "Finger length", "Hands", ["l-hand-fingers-length-decr", "r-hand-fingers-length-decr"], ["l-hand-fingers-length-incr", "r-hand-fingers-length-incr"], "Short/small \u2194 long/large; both sides together"],
  ["foot_size", "Foot size", "Feet", ["l-foot-scale-decr", "r-foot-scale-decr"], ["l-foot-scale-incr", "r-foot-scale-incr"], "Short/small \u2194 long/large; both sides together"],
  ["upperarm_length", "Upper arm length", "Arms", ["l-upperarm-scale-vert-decr", "r-upperarm-scale-vert-decr"], ["l-upperarm-scale-vert-incr", "r-upperarm-scale-vert-incr"], "Short/small \u2194 long/large; both sides together"],
  ["forearm_length", "Forearm length", "Arms", ["l-lowerarm-scale-vert-decr", "r-lowerarm-scale-vert-decr"], ["l-lowerarm-scale-vert-incr", "r-lowerarm-scale-vert-incr"], "Short/small \u2194 long/large; both sides together"],
  ["thigh_length", "Thigh length", "Legs", ["l-upperleg-scale-vert-decr", "r-upperleg-scale-vert-decr"], ["l-upperleg-scale-vert-incr", "r-upperleg-scale-vert-incr"], "Short/small \u2194 long/large; both sides together"],
  ["shin_length", "Lower leg length", "Legs", ["l-lowerleg-scale-vert-decr", "r-lowerleg-scale-vert-decr"], ["l-lowerleg-scale-vert-incr", "r-lowerleg-scale-vert-incr"], "Short/small \u2194 long/large; both sides together"],
  ["head_width","Head width","Face",["head-scale-horiz-decr"],["head-scale-horiz-incr"],"Narrow to wide"],
  ["head_height","Head height","Face",["head-scale-vert-decr"],["head-scale-vert-incr"],"Short to long"],
  ["head_depth","Head depth","Face",["head-scale-depth-decr"],["head-scale-depth-incr"],"Shallow to deep"],
  ["face_fullness","Face fullness","Face",["head-fat-decr"],["head-fat-incr"],"Lean to full"],
  ["jaw_width","Jaw width","Face",["chin-width-decr"],["chin-width-incr"],"Narrow to wide"],
  ["chin_height","Chin height","Face",["chin-height-decr"],["chin-height-incr"],"Short to long"],
  ["chin_projection","Chin projection","Face",["chin-prominent-decr"],["chin-prominent-incr"],"Recessed to prominent"],
  ["cheek_fullness","Cheek fullness","Face",["l-cheek-volume-decr","r-cheek-volume-decr"],["l-cheek-volume-incr","r-cheek-volume-incr"],"Hollow to full"],
  ["cheekbones","Cheekbones","Face",["l-cheek-bones-decr","r-cheek-bones-decr"],["l-cheek-bones-incr","r-cheek-bones-incr"],"Soft to prominent"],
  ["forehead_height","Forehead height","Face",["forehead-scale-vert-decr"],["forehead-scale-vert-incr"],"Low to high"],
  ["eye_height","Eye height","Face",["l-eye-trans-down","r-eye-trans-down"],["l-eye-trans-up","r-eye-trans-up"],"Lower to higher eye position; lids and fitted eyes follow"],
  ["nose_height","Nose height","Face",["nose-trans-down"],["nose-trans-up"],"Move the nose lower or higher without lengthening it"],
  ["mouth_height","Mouth height","Face",["mouth-trans-down"],["mouth-trans-up"],"Lower to higher mouth position"],
  ["mouth_profile","Mouth extrude","Face",["mouth-trans-backward"],["mouth-trans-forward"],"Recessed to forward lips and mouth region"],
  ["ear_height","Ear height","Face",["l-ear-trans-down","r-ear-trans-down"],["l-ear-trans-up","r-ear-trans-up"],"Lower to higher ears"],
  ["nose_width","Nose size width","Face",["nose-scale-horiz-decr"],["nose-scale-horiz-incr"],"Narrow to wide"],
  ["nose_length","Nose size height","Face",["nose-scale-vert-decr"],["nose-scale-vert-incr"],"Short to long"],
  ["nose_projection","Nose extrude","Face",["nose-scale-depth-decr"],["nose-scale-depth-incr"],"Shallow to pronounced"],
  ["nose_bridge","Nose bridge curve","Face",["nose-curve-concave"],["nose-curve-convex"],"Concave to convex"],
  ["nose_tip","Nose tip angle","Face",["nose-point-down"],["nose-point-up"],"Downturned to upturned"],
  ["nostrils","Nostril width","Face",["nose-nostrils-width-decr"],["nose-nostrils-width-incr"],"Narrow to wide"],
  ["mouth_width","Mouth size width","Face",["mouth-scale-horiz-decr"],["mouth-scale-horiz-incr"],"Narrow to wide"],
  ["upper_lip","Upper lip fullness","Face",["mouth-upperlip-volume-decr"],["mouth-upperlip-volume-incr"],"Thin to full"],
  ["lower_lip","Lower lip fullness","Face",["mouth-lowerlip-volume-decr"],["mouth-lowerlip-volume-incr"],"Thin to full"],
  ["mouth_corners","Mouth corners","Face",["mouth-angles-down"],["mouth-angles-up"],"Downturned to upturned"],
  ["eye_size","Eye size","Face",["l-eye-scale-decr","r-eye-scale-decr"],["l-eye-scale-incr","r-eye-scale-incr"],"Small to large"],
  ["eye_spacing","Eye spacing","Face",["l-eye-trans-in","r-eye-trans-in"],["l-eye-trans-out","r-eye-trans-out"],"Close to wide-set"],
  ["eye_tilt","Outer eye angle","Face",["l-eye-corner2-down","r-eye-corner2-down"],["l-eye-corner2-up","r-eye-corner2-up"],"Downward to upward"],
  ["ear_size","Ear size","Face",["l-ear-scale-decr","r-ear-scale-decr"],["l-ear-scale-incr","r-ear-scale-incr"],"Small to large"],
  ["lid_crease","Lid crease height","Face",["l-eye-eyefold-down","r-eye-eyefold-down"],["l-eye-eyefold-up","r-eye-eyefold-up"],"Low to high upper-lid crease; separate from the lash rim and eye opening"],
  ["lid_hood","Upper lid hood","Face",["l-eye-eyefold-concave","r-eye-eyefold-concave"],["l-eye-eyefold-convex","r-eye-eyefold-convex"],"Recessed crease to fuller upper-lid fold; does not scale the eyeball"],
  ["inner_fold","Inner corner fold","Face",["l-eye-epicanthus-in","r-eye-epicanthus-in"],["l-eye-epicanthus-out","r-eye-epicanthus-out"],"Exposed to covered inner corner; local skin fold, not whole-eye spacing"],
  ["eye_inner_angle","Inner eye angle","Face",["l-eye-corner1-down","r-eye-corner1-down"],["l-eye-corner1-up","r-eye-corner1-up"],"Lower to higher inner tear-duct corners; outer corners remain separate"],
  ["mouth_size_height","Mouth size height","Face",["mouth-scale-vert-decr"],["mouth-scale-vert-incr"],"Short to tall mouth region; not jaw opening"],
  ["cupids_bow","Upper lip Cupid's bow","Face",["mouth-cupidsbow-decr"],["mouth-cupidsbow-incr"],"Shallow to pronounced central upper-lip bow"],
  ["upper_lip_profile","Upper lip profile","Face",["mouth-upperlip-middle-down"],["mouth-upperlip-middle-up"],"Lower to higher central upper-lip contour, distinct from lip fullness"],
  ["lower_lip_profile","Lower lip profile","Face",["mouth-lowerlip-middle-down"],["mouth-lowerlip-middle-up"],"Lower to higher central lower-lip contour, distinct from lip fullness"],
  ["ear_pointiness","Ear pointiness","Face",["l-ear-shape-round","r-ear-shape-round"],["l-ear-shape-pointed","r-ear-shape-pointed"],"Rounded to pointed upper ear rim"],
  ["ear_angle","Ear angle","Face",["l-ear-rot-backward","r-ear-rot-backward"],["l-ear-rot-forward","r-ear-rot-forward"],"Back to forward"]]
static func get_controls()->Array:
 var out=[]
 for d in definitions():out.append({"id":"sculpt."+d[0],"label":d[1],"group":d[2],"type":"float","min":-1.0,"max":1.0,"default":0.0,"step":0.02,"description":d[5]+". 0 is neutral; one slider combines both directions."})
 for c in out:
  if c.id=="sculpt.chin_projection":c.min=-1.5;c.max=2.5
  if c.id in ["sculpt.nose_length","sculpt.nose_projection","sculpt.nose_bridge","sculpt.face_fullness"]:c.max=2.0
  if c.id=="sculpt.nose_projection":c.min=-1.;c.max=5.
  if c.id in ["sculpt.mouth_height","sculpt.mouth_profile"]:c.min=-2.;c.max=2.
  if c.id=="sculpt.nose_tip":c.min=-1.5
  if c.id=="sculpt.nose_height":c.min=-2.5;c.max=2.5
 return out
static func get_value(config:Dictionary,id:String)->float:
 var morphs:Dictionary=config.get("morphs",{})
 if id=="sculpt.nose_projection" and not is_zero_approx(float(morphs.get("nose_extrude",0.))):return float(morphs.nose_extrude)
 if id=="sculpt.lower_lip_profile" and not is_zero_approx(float(morphs.get("lower_lip_contour",0.))):return float(morphs.lower_lip_contour)
 for d in definitions():
  if id=="sculpt."+d[0]:
   var a=0.0;var b=0.0
   var neg=_side_keys(config,d[3]);var pos=_side_keys(config,d[4])
   for k in neg:a+=float(morphs.get(k,0.0))/neg.size()
   for k in pos:b+=float(morphs.get(k,0.0))/pos.size()
   return b-a
 return 0.0
static func set_value(config:Dictionary,id:String,value:float)->void:
 if not config.has("morphs"):config.morphs={}
 if id=="sculpt.lower_lip_profile":
  config.morphs.lower_lip_contour=value;config.morphs["mouth-lowerlip-middle-up"]=0.;config.morphs["mouth-lowerlip-middle-down"]=0.;return
 if id=="sculpt.nose_projection":
  config.morphs.nose_extrude=value;config.morphs["nose-scale-depth-incr"]=0.;config.morphs["nose-scale-depth-decr"]=0.;return
 for d in definitions():
  if id=="sculpt."+d[0]:
   for k in _side_keys(config,d[3]):config.morphs[k]=maxf(0.0,-value)
   for k in _side_keys(config,d[4]):config.morphs[k]=maxf(0.0,value)

static func _side_keys(config:Dictionary,keys:Array)->Array:
 if not keys.is_empty() and ('-hand-' in str(keys[0]) or '-foot-' in str(keys[0])):
  var group='arms' if '-hand-' in str(keys[0]) else 'legs';var target=str(config.get('limb_controls',{}).get(group,{}).get('target','Both'))
  if target!='Both':
   var selected=[];var prefix='l-' if target=='Left' else 'r-'
   for key in keys:
    if str(key).begins_with(prefix):selected.append(key)
   return selected
 if config.get('face_symmetry',true) or config.get('face_edit_side','Both')=='Both':return keys
 var prefix='l-' if config.face_edit_side=='Left' else 'r-';var selected=[]
 for key in keys:
  var facial='eye-' in key or 'ear-' in key or 'cheek-' in key
  if not facial or not (key.begins_with('l-') or key.begins_with('r-')) or key.begins_with(prefix):selected.append(key)
 return selected

static func backing_target_maxima()->Dictionary:
 # Curated signed ranges are stored in separate positive authored targets.
 # Hidden target metadata must not truncate those values during persistence.
 var ranges={}
 for control in get_controls():ranges[str(control.id)]=control
 var maxima={}
 for definition in definitions():
  var control:Dictionary=ranges.get("sculpt."+str(definition[0]),{})
  for key in definition[3]:maxima["morphs."+str(key)]=maxf(float(maxima.get("morphs."+str(key),0.)),maxf(0.,-float(control.get("min",-1.))))
  for key in definition[4]:maxima["morphs."+str(key)]=maxf(float(maxima.get("morphs."+str(key),0.)),maxf(0.,float(control.get("max",1.))))
 return maxima
