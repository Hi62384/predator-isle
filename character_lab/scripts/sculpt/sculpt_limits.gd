extends RefCounted
const Frames=preload("res://character_lab/scripts/grooming/groom_guides.gd")
## New-edit constraints only. Saved layer data is never rewritten by these limits.
static func step_factor(offset:Vector3,delta:Vector3,rest:Vector3,radius:float)->float:
 var regional=.10
 if rest.y>1.43:regional=.035
 elif absf(rest.x)>.44:regional=.025
 elif rest.y<.12:regional=.04
 var ceiling=minf(regional,maxf(.02,radius*1.25+.015))
 var distance=offset.length();var a=delta.length_squared()
 if a<1.e-18:return 1.
 var resistance=1.
 if distance>.000001 and offset.dot(delta)>0.:resistance=1.-smoothstep(ceiling*.55,ceiling,distance)
 # Exact line/sphere bound scales the whole increment, never bends its direction.
 # Existing out-of-range data is retained and can move inward.
 var allowed=maxf(ceiling,distance);var b=2.*offset.dot(delta);var c=offset.length_squared()-allowed*allowed
 var root=(-b+sqrt(maxf(0.,b*b-4.*a*c)))/(2.*a)
 return clampf(minf(resistance,root),0.,1.)
static func step(offset:Vector3,delta:Vector3,rest:Vector3,radius:float)->Vector3:
 return delta*step_factor(offset,delta,rest,radius)
static func storage_factor(old:Vector3,delta:Vector3,rest:Vector3)->float:
 var ceiling=.10 if rest.y>1.43 else (.08 if absf(rest.x)>.44 else .30)
 var a=delta.length_squared()
 if a<1.e-18:return 1.
 var b=2.*old.dot(delta);var allowed=maxf(ceiling,old.length());var c=old.length_squared()-allowed*allowed
 return clampf((-b+sqrt(maxf(0.,b*b-4.*a*c)))/(2.*a),0.,1.)
static func reflected(v:Vector3)->Vector3:return Vector3(-v.x,v.y,v.z)
static func coherent_updates(updates:Dictionary,old_values:Dictionary,representatives:PackedInt32Array,mirror:PackedInt32Array,rest:Array,base:PackedVector3Array,normals:PackedVector3Array,current:PackedVector3Array,point:Vector3,radius:float,opacity:float,symmetry:bool)->Dictionary:
 var result={};var visited={}
 for key in updates:
  var w=int(key)
  if visited.has(w):continue
  var opposite=int(mirror[w]) if symmetry else -1
  if opposite>=0 and (opposite>=mirror.size() or int(mirror[opposite])!=w):opposite=-1
  var driver=w
  if opposite>=0 and updates.has(opposite) and absf(point.x)>.00001:
   var rp=rest[representatives[w]]
   if float(rp[0])*point.x<0.:driver=opposite;opposite=w
  var i=int(representatives[driver]);var old_a=old_values.get(str(driver),[0.,0.,0.]);var old=Vector3(old_a[0],old_a[1],old_a[2]);var frame=Frames.frame(normals[i]);var world=frame*(updates[driver]-old)*opacity
  var rp=rest[i];var canonical=Vector3(rp[0],rp[1],rp[2])
  if opposite==driver:world.x=0.
  var other_old=Vector3.ZERO;var other_frame=Basis.IDENTITY;var j=-1
  if opposite>=0 and opposite!=driver:
   j=int(representatives[opposite]);var other_a=old_values.get(str(opposite),[0.,0.,0.]);other_old=Vector3(other_a[0],other_a[1],other_a[2]);other_frame=Frames.frame(normals[j])
   if absf(point.x)<=.00001 and updates.has(opposite):world=(world+reflected(other_frame*(updates[opposite]-other_old)*opacity))*.5
  var factor=minf(step_factor(current[i]-base[i],world,canonical,radius),storage_factor(old,frame.inverse()*world/maxf(opacity,.000001),canonical))
  if j>=0:
   var other_rp=rest[j];factor=minf(factor,step_factor(current[j]-base[j],reflected(world),Vector3(other_rp[0],other_rp[1],other_rp[2]),radius))
  if j>=0:
   var other_rp=rest[j];factor=minf(factor,storage_factor(other_old,other_frame.inverse()*reflected(world)/maxf(opacity,.000001),Vector3(other_rp[0],other_rp[1],other_rp[2])))
  world*=factor
  result[driver]=old+frame.inverse()*world/maxf(opacity,.000001);visited[driver]=true
  if j>=0:result[opposite]=other_old+other_frame.inverse()*reflected(world)/maxf(opacity,.000001);visited[opposite]=true
 return result
static func edge_allowed(base_a:Vector3,base_b:Vector3,before_a:Vector3,before_b:Vector3,after_a:Vector3,after_b:Vector3)->bool:
 var original=base_a.distance_squared_to(base_b)
 if original<1.e-12:return true
 var old=before_a.distance_squared_to(before_b);var fresh=after_a.distance_squared_to(after_b)
 # Accumulated edge strain is bounded relative to the unsculpted local surface,
 # not reset every dab. Existing legacy extremes may improve but not worsen.
 return fresh<=maxf(original*6.25,old*1.00001)+1.e-10 and fresh>=minf(original*.04,old*.99999)-1.e-10
