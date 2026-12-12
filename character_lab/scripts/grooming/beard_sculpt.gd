extends RefCounted
## Surface-anchored brush layers survive clump density/style regeneration.
const REGIONS=['mustache','chin','jawline','sideburns','cheeks','neck','soul_patch']
static func defaults()->Dictionary:return {'version':1,'regions':{}}
static func validate(raw)->Dictionary:
 if not raw is Dictionary or not raw.get('regions',{}) is Dictionary:return {'ok':false,'error':'Invalid facial hair sculpt layers.'}
 var out=defaults()
 for region in REGIONS:
  var strokes=raw.get('regions',{}).get(region,[])
  if not strokes is Array or strokes.size()>1024:return {'ok':false,'error':'Facial hair region exceeds 1024 sculpt stamps.'}
  out.regions[region]=[]
  for s in strokes:
   if not s is Dictionary:return {'ok':false,'error':'Invalid facial hair sculpt stamp.'}
   for key in ['refs','weights','offset','delta']:
    if not s.get(key) is Array or s[key].size()!=3:return {'ok':false,'error':'Invalid facial hair sculpt anchor.'}
    for n in s[key]:
     if not (n is int or n is float) or not is_finite(float(n)):return {'ok':false,'error':'Invalid facial hair sculpt number.'}
   if not s.get('radius',0.) is float and not s.get('radius',0.) is int:return {'ok':false,'error':'Invalid facial hair radius.'}
   var item=s.duplicate(true);item.radius=clampf(float(s.radius),.005,.12);item.mode=str(s.get('mode','Move'))
   if not item.mode in ['Move','Expand','Contract','Smooth','Thin','Fill']:return {'ok':false,'error':'Invalid facial hair sculpt action.'}
   for i in 3:item.refs[i]=clampi(int(item.refs[i]),0,1000000);item.weights[i]=clampf(float(item.weights[i]),0.,1.)
   var sum_:float=item.weights[0]+item.weights[1]+item.weights[2]
   if sum_<.01:return {'ok':false,'error':'Empty facial hair anchor.'}
   for i in 3:item.weights[i]/=sum_
   if not (s.get('opacity',0.) is int or s.get('opacity',0.) is float) or not is_finite(float(s.get('opacity',0.))):return {'ok':false,'error':'Invalid facial hair coverage.'}
   item.opacity=clampf(float(s.get('opacity',0.)),0.,1.)
   out.regions[region].append(item)
 return {'ok':true,'data':out}
static func center(stroke:Dictionary,surface:PackedVector3Array)->Vector3:
 var p=Vector3(stroke.offset[0],stroke.offset[1],stroke.offset[2])
 for i in 3:
  if int(stroke.refs[i])<surface.size():p+=surface[int(stroke.refs[i])]*float(stroke.weights[i])
 return p
static func apply(vertices:PackedVector3Array,colors:PackedColorArray,strokes:Array,surface:PackedVector3Array,undercoat:bool=false,indices:PackedInt32Array=PackedInt32Array(),cached_neighbors:Array=[])->void:
 if strokes.is_empty():return
 var needs_neighbors=false
 for stroke in strokes:needs_neighbors=needs_neighbors or stroke.mode=="Smooth"
 var neighbors:Array=cached_neighbors if not cached_neighbors.is_empty() else (load("res://character_lab/scripts/grooming/hair_mesh_layers.gd").neighbors(vertices.size(),indices) if needs_neighbors and not indices.is_empty() else [])
 for stroke in strokes:
  var p=center(stroke,surface);var radius=float(stroke.radius);var delta=Vector3(stroke.delta[0],stroke.delta[1],stroke.delta[2]);var mode=str(stroke.mode)
  for i in vertices.size():
   var local_delta=delta;var distance_=vertices[i].distance_to(p)
   if stroke.get('symmetry',false):
    var other=vertices[i].distance_to(Vector3(-p.x,p.y,p.z))
    if other<distance_:distance_=other;local_delta.x=-local_delta.x
   elif stroke.has('side') and (vertices[i].x>.0005 if stroke.side=='Right' else vertices[i].x<-.0005):continue
   if distance_>=radius:continue
   var w=1.-smoothstep(0.,radius,distance_)
   if mode in ['Thin','Fill']:colors[i].a=clampf(colors[i].a+float(stroke.opacity)*w*(-1. if mode=='Thin' else 1.),0.,1.)
   elif not undercoat:
    if mode=='Smooth' and not neighbors.is_empty():
     var average=Vector3.ZERO
     for j in neighbors[i]:average+=vertices[int(j)]
     if not neighbors[i].is_empty():vertices[i]=vertices[i].lerp(average/neighbors[i].size(),clampf(float(stroke.opacity)*w*3.,0.,1.))
    else:vertices[i]+=local_delta*w
static func append(settings:Dictionary,region:String,stroke:Dictionary)->bool:
 if not settings.regions.has(region):settings.regions[region]=[]
 var list:Array=settings.regions[region]
 # Repeated stationary dabs accumulate, without growing an unbounded stamp list.
 if not list.is_empty():
  var last:Dictionary=list[-1]
  if last.get('symmetry',false)==stroke.get('symmetry',false) and last.get('side','')==stroke.get('side','') and last.refs==stroke.refs and last.mode==stroke.mode and absf(float(last.radius)-float(stroke.radius))<.001 and Vector3(last.offset[0],last.offset[1],last.offset[2]).distance_to(Vector3(stroke.offset[0],stroke.offset[1],stroke.offset[2]))<float(stroke.radius)*.08:
   for i in 3:last.delta[i]+=float(stroke.delta[i])
   last.opacity=minf(1.,float(last.opacity)+float(stroke.opacity));return true
 if list.size()>=1024:return false
 list.append(stroke);return true
