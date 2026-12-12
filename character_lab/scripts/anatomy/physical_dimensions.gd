extends RefCounted
## Physical stature in canonical anatomy, with shape-preserving terminal parts.
## This is not a node scale: joints/segments and radial proportions change together.
var meta:Dictionary
var arm_weights:Array
var foot_weights:Array
var anchors:Dictionary={}
var breadth_field:PackedFloat32Array
func _init():
 meta=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/anatomy_meta.json'))
 var masks=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/proportion_masks.json'))
 arm_weights=masks.arm;foot_weights=masks.foot
 # Blend the torso/arm cages over a continuous shoulder transition, not a hard
 # classification seam. The previous narrow mask folds the armpit at low stature.
 var adjacency=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/curve_adjacency.json'))
 var shoulder_indices=[]
 for i in meta.source_positions.size():
  var p:Array=meta.source_positions[i]
  if float(p[1])>1.22 and float(p[1])<1.43 and absf(float(p[0]))>.10 and absf(float(p[0]))<.27:shoulder_indices.append(i)
 for iteration in 12:
  var next=arm_weights.duplicate()
  for i in shoulder_indices:
   var start=int(adjacency.indptr[i]);var end=int(adjacency.indptr[i+1]);var sum_=0.
   for j in range(start,end):sum_+=float(arm_weights[int(adjacency.indices[j])])
   if end>start:next[i]=float(arm_weights[i])*.35+sum_/float(end-start)*.65
  arm_weights=next
 for bone in meta.bones:anchors[bone.name]=bone.head_vertices
 breadth_field.resize(meta.source_positions.size())
 for i in breadth_field.size():
  var row:Array=meta.source_positions[i];var p=Vector3(row[0],row[1],row[2])
  var factor=.38+.25*exp(-pow((p.y-1.25)/.16,2.))+.12*exp(-pow((p.y-.89)/.13,2.))
  var dx=p.x*factor*(1.-smoothstep(1.36,1.46,p.y))
  dx=lerpf(dx,signf(p.x)*.075,float(masks.leg[i]));dx=lerpf(dx,signf(p.x)*.12,float(arm_weights[i]))
  breadth_field[i]=dx
func point(source:PackedVector3Array,key:String)->Vector3:
 var p=Vector3.ZERO
 for i in anchors[key]:p+=source[int(i)]
 return p/anchors[key].size()
func apply(source:PackedVector3Array,values:Dictionary,measured:Dictionary={},selected:Dictionary={})->PackedVector3Array:
 var factors=offset_factors(values,source) if measured.is_empty() else measured
 var ratio=float(factors.ratio)
 if is_equal_approx(ratio,1.) and is_equal_approx(float(factors.axial),1.):return apply_breadth(source,values)
 var bottom=float(factors.bottom);var ankle=float(factors.ankle);var neck=float(factors.neck)
 var head_scale=float(factors.head);var foot_scale=float(factors.foot);var axial=float(factors.axial)
 var radial=float(factors.radial);var arm_length=float(factors.arm)
 var out=source.duplicate()
 # Segment frames depend on this source solve, not on the vertex. Keep them
 # per-call (never stale across shape edits), outside the arm vertex loop.
 var arm_frames:Array=[];var hand_scale=pow(ratio,.65)
 for side in ['L','R']:
  var shoulder=point(source,'upperarm01.'+side);var elbow=point(source,'lowerarm01.'+side);var wrist=point(source,'wrist.'+side)
  var u=elbow-shoulder;var v=wrist-elbow
  var new_shoulder=Vector3(shoulder.x*radial,_map_y(shoulder.y-bottom,ankle,neck,axial,head_scale,foot_scale),shoulder.z*radial)
  arm_frames.append([shoulder,elbow,wrist,u,v,v.normalized(),u.length_squared(),v.length_squared(),new_shoulder])
 for i in (selected.keys() if not selected.is_empty() else range(source.size())):
  var p=source[i];var y=p.y-bottom
  var r=radial
  if y<ankle+.09:r=lerpf(foot_scale,radial,smoothstep(ankle,ankle+.09,y))
  elif y>neck-.10:r=lerpf(radial,head_scale,smoothstep(neck-.10,neck,y))
  var mapped_y=_map_y(y,ankle,neck,axial,head_scale,foot_scale)
  # Foot and shank centers move with the pelvic frame, while foot shape scales uniformly.
  var center_x=signf(p.x)*lerpf(.18,.10,smoothstep(ankle,.88,y))*(1.-smoothstep(.70,.95,y))
  var center_z=.035
  var q=Vector3(center_x*radial+(p.x-center_x)*r,mapped_y,center_z*radial+(p.z-center_z)*r)
  if y>=neck:
   var head_center=Vector3(0.,neck+bottom,.025)
   q.x=(p.x-head_center.x)*head_scale
   q.z=.025*radial+(p.z-head_center.z)*head_scale
  var aw=float(arm_weights[i])
  if aw>0.:
   var frame:Array=arm_frames[0 if p.x>=0 else 1]
   var shoulder:Vector3=frame[0];var elbow:Vector3=frame[1];var wrist:Vector3=frame[2];var u:Vector3=frame[3];var v:Vector3=frame[4]
   var t1=clampf((p-shoulder).dot(u)/float(frame[6]),0.,1.);var t2=clampf((p-elbow).dot(v)/float(frame[7]),0.,1.)
   var c1=shoulder+t1*u;var c2=elbow+t2*v
   var center=c1 if p.distance_squared_to(c1)<p.distance_squared_to(c2) else c2
   # Beyond the wrist preserve fingers as a uniformly scaled terminal region.
   var terminal=clampf((p-wrist).dot(frame[5])/.045,0.,1.)
   center=center.lerp(wrist,terminal)
   var ar=lerpf(radial,hand_scale,terminal)
   var new_shoulder:Vector3=frame[8]
   var arm_p=new_shoulder+(center-shoulder)*arm_length+(p-center)*ar
   q=q.lerp(arm_p,aw)
  out[i]=q
 return apply_breadth(out,values)
func _map_y(y:float,ankle:float,neck:float,axial:float,head_scale:float,foot_scale:float)->float:
 if y<=ankle:return y*foot_scale
 if y>=neck:return ankle*foot_scale+(neck-ankle)*axial+(y-neck)*head_scale
 return ankle*foot_scale+(y-ankle)*axial
func offset_factors(values:Dictionary,source:PackedVector3Array=PackedVector3Array())->Dictionary:
 if not values.has('_height_m'):return {}
 # The exact same solve drives the source surface and its proxy offsets.
 # Do not substitute nominal adult dimensions after head/neck/shape edits.
 var supplied=not source.is_empty()
 if source.is_empty():
  source.resize(meta.source_positions.size())
  for i in source.size():
   var p:Array=meta.source_positions[i];source[i]=Vector3(p[0],p[1],p[2])
 var bottom=INF;var top=-INF
 for vi in meta.meshes.Body.source_vertex_map:
  bottom=minf(bottom,source[int(vi)].y);top=maxf(top,source[int(vi)].y)
 var height=top-bottom;var target=clampf(float(values._height_m),.8,2.25)
 # Neck length is a segment change, not a new head-size reference. The final
 # height constraint may redistribute trunk length, but cannot shrink the face.
 var neck_delta=.17*(clampf(float(values.get('neck_length',1.)),.85,1.2)-1.) if supplied else 0.
 var ratio=target/maxf(height-neck_delta,.001)
 var ankle=point(source,'foot.L').y-bottom;var neck=point(source,'neck01').y-bottom
 var head=pow(ratio,.30);var foot=pow(ratio,.40)
 var axial=(target-(height-neck)*head-ankle*foot)/maxf(neck-ankle,.001)
 return {'head':head,'foot':foot,'axial':axial,'radial':pow(maxf(axial,.001),.72),'arm':pow(ratio,.78),'hand':pow(ratio,.65),'ratio':ratio,'bottom':bottom,'ankle':ankle,'neck':neck}
func transform_offset(offset:Vector3,p:Vector3,arm_weight:float,f:Dictionary)->Vector3:
 if f.is_empty():return offset
 var radial=float(f.radial)
 if p.y<.16:radial=lerpf(float(f.foot),radial,smoothstep(.07,.16,p.y))
 elif p.y>1.33:radial=lerpf(radial,float(f.head),smoothstep(1.33,1.43,p.y))
 var longitudinal=float(f.axial)
 if p.y<.07:longitudinal=f.foot
 elif p.y>=1.43:longitudinal=f.head
 var result=offset*Vector3(radial,longitudinal,radial)
 if arm_weight>0.:
  var sign_x=1. if p.x>=0. else -1.
  var shoulder=Vector3(.17179375*sign_x,1.336485,.02114875)
  var elbow=Vector3(.334355*sign_x,1.15421125,.02198875)
  var wrist=Vector3(.45602875*sign_x,1.0305925,.1837925)
  var axis=(elbow-shoulder).normalized() if absf(p.x)<.334 else (wrist-elbow).normalized()
  var terminal=clampf((p-wrist).dot((wrist-elbow).normalized())/.045,0.,1.)
  var ar=lerpf(float(f.radial),float(f.hand),terminal)
  var along=lerpf(float(f.arm),float(f.hand),terminal)
  var parallel=axis*offset.dot(axis)
  result=result.lerp(parallel*along+(offset-parallel)*ar,arm_weight)
 return result

func apply_breadth(source:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 if not values.has('_shoulder_cm'):return source
 var current=point(source,'upperarm01.L').x-point(source,'upperarm01.R').x
 var derivative=0.
 for i in anchors['upperarm01.L']:derivative+=breadth_field[int(i)]/anchors['upperarm01.L'].size()
 for i in anchors['upperarm01.R']:derivative-=breadth_field[int(i)]/anchors['upperarm01.R'].size()
 var amount=(float(values._shoulder_cm)*.01-current)/derivative
 for i in source.size():source[i].x+=breadth_field[i]*amount
 return source

func apply_leg_length(source:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 var amount=float(values.get('_curves',{}).get('torso',{}).get('core',{}).get('leg_length',0.))
 if is_zero_approx(amount):return source
 var hip=(point(source,'upperleg01.L').y+point(source,'upperleg01.R').y)*.5
 var ankle=(point(source,'foot.L').y+point(source,'foot.R').y)*.5
 var neck=point(source,'neck01').y
 var half_pelvis=minf((hip-ankle)*.10,(neck-hip)*.18)
 var lower=hip-half_pelvis;var upper=hip+half_pelvis
 var delta=clampf(amount,-.8,.8)*minf(lower-ankle,neck-upper)*.65
 var shifts={}
 for side in ['L','R']:shifts[side]=_leg_ratio_weight(point(source,'upperarm01.'+side).y,ankle,lower,upper,neck)*delta
 for i in source.size():
  var p=source[i];var shift=_leg_ratio_weight(p.y,ankle,lower,upper,neck)*delta
  # Arms/hands translate with the shoulder, not the torso's varying length field.
  shift=lerpf(shift,float(shifts['L' if p.x>=0. else 'R']),float(arm_weights[i]))
  source[i].y+=shift
 return source
func _leg_ratio_weight(y:float,ankle:float,lower:float,upper:float,neck:float)->float:
 # Feet and head are fixed. The entire pelvic band translates rigidly.
 if y<=lower:return smoothstep(ankle+.025,lower,y)
 if y<=upper:return 1.
 return 1.-smoothstep(upper,neck,y)
