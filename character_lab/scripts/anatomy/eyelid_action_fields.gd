extends RefCounted
## Current-globe angular closure. Reconstructed candidate; fresh composition gates required.
static var actions:Dictionary={}
static var roots:Array=[]
static func _load()->void:
 if actions.is_empty():
  actions=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/recovery_action_source.json')).actions
  roots=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/grooming/eyelash_roots.json')).lines
static func replacement(action:String,vertex_count:int)->Dictionary:
 if vertex_count!=15804 or action not in ['eyeBlinkLeft','eyeBlinkRight']:return {}
 _load()
 var ids=PackedInt32Array(actions[action].indices);var zero=PackedVector3Array();zero.resize(ids.size())
 return {'indices':ids,'deltas':zero}
static func _margin(vertices:PackedVector3Array,side:int,upper:bool,center:Vector3,radii:Vector3)->Array:
 var out=[]
 for line in roots:
  if int(line.side)!=side or bool(line.upper)!=upper:continue
  for id in line.roots:
   var p=vertices[int(id)]-center
   out.append(Vector2(float(side)*vertices[int(id)].x,atan2(p.y/radii.y,p.z/radii.z)))
 out.sort_custom(func(a,b):return a.x<b.x)
 return out
static func _sample(points:Array,x:float)->float:
 if points.is_empty():return 0.
 if x<=points[0].x:return points[0].y
 if x>=points[-1].x:return points[-1].y
 var k=0
 while k+1<points.size() and points[k+1].x<x:k+=1
 var h=maxf(.0000001,points[k+1].x-points[k].x)
 var slope=(points[k+1].y-points[k].y)/h
 var before=slope;var after=slope
 if k>0:before=(points[k].y-points[k-1].y)/maxf(.0000001,points[k].x-points[k-1].x)
 if k+2<points.size():after=(points[k+2].y-points[k+1].y)/maxf(.0000001,points[k+2].x-points[k+1].x)
 var m0=2.*before*slope/(before+slope) if before*slope>0. else 0.
 var m1=2.*after*slope/(after+slope) if after*slope>0. else 0.
 var t=clampf((x-points[k].x)/h,0.,1.);var t2=t*t;var t3=t2*t
 return (2*t3-3*t2+1)*points[k].y+(t3-2*t2+t)*h*m0+(-2*t3+3*t2)*points[k+1].y+(t3-t2)*h*m1
static func close_current(vertices:PackedVector3Array,source:PackedVector3Array,helper_indices:Dictionary,action:String)->PackedVector3Array:
 _load()
 var side=1 if action=='eyeBlinkLeft' else -1
 var lower=Vector3(INF,INF,INF);var upper=Vector3(-INF,-INF,-INF)
 for id in helper_indices.get(side,[]):lower=lower.min(source[id]);upper=upper.max(source[id])
 var center=(lower+upper)*.5;var radii=(upper-lower)*.5
 if not center.is_finite() or minf(radii.y,radii.z)<.001:return vertices
 var top=_margin(vertices,side,true,center,radii);var bottom=_margin(vertices,side,false,center,radii)
 if top.size()<2 or bottom.size()<2:return vertices
 var xmin=maxf(top[0].x,bottom[0].x);var xmax=minf(top[-1].x,bottom[-1].x);var edge=(xmax-xmin)*.10
 var result=vertices.duplicate()
 for id in actions[action].indices:
  var i=int(id);var p=vertices[i]-center;var x=float(side)*vertices[i].x
  if x<=xmin or x>=xmax or p.z<=0.:continue
  var angle=atan2(p.y/radii.y,p.z/radii.z)
  if absf(angle)>=1.52:continue
  var hi=_sample(top,x);var lo=_sample(bottom,x);var gap=hi-lo
  if gap<=0.:continue
  var seam=lo+.16*gap;var closed=minf(.008,gap*.04)
  var target=angle
  if angle>=hi:target=angle+(seam+closed*.5-hi)*(1.-smoothstep(hi,minf(1.52,hi+1.05),angle))
  elif angle<=lo:target=angle+(seam-closed*.5-lo)*smoothstep(maxf(-1.52,lo-.85),lo,angle)
  else:target=lerpf(seam-closed*.5,seam+closed*.5,(angle-lo)/gap)
  var gain=smoothstep(xmin,xmin+edge,x)*(1.-smoothstep(xmax-edge,xmax,x))
  target=lerpf(angle,target,gain)
  var radius=Vector2(p.y/radii.y,p.z/radii.z).length()
  result[i].y=center.y+sin(target)*radius*radii.y
  result[i].z=center.z+cos(target)*radius*radii.z
 return result
