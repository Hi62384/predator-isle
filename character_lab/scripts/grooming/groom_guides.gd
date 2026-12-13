extends RefCounted
## Versioned vertex-anchored editable guide curves, evaluated before strand tessellation.
const MAX_GUIDES=32
static func defaults()->Dictionary:return {'version':1,'guides':[]}
static func validate(data)->Dictionary:
 if not data is Dictionary or data.get('version',1)!=1 or not data.get('guides',[]) is Array:return {'ok':false,'error':'Invalid groom guide layer.'}
 if data.get('guides',[]).size()>MAX_GUIDES:return {'ok':false,'error':'Too many groom guides (maximum 32).'}
 var result=defaults()
 for source in data.get('guides',[]):
  if not source is Dictionary:return {'ok':false,'error':'Invalid groom guide.'}
  var target=str(source.get('target','scalp'))
  if not target in ['scalp','beard']:return {'ok':false,'error':'Invalid groom guide target.'}
  var vertex=source.get('vertex',-1)
  if not (vertex is int or vertex is float) or int(vertex)<0 or int(vertex)>100000:return {'ok':false,'error':'Invalid groom root vertex.'}
  var points=source.get('points',[])
  if not points is Array or points.size()<3 or points.size()>8:return {'ok':false,'error':'Groom guides require 3–8 control points.'}
  var clean=[]
  for point in points:
   if not point is Array or point.size()!=3:return {'ok':false,'error':'Invalid groom guide point.'}
   var v=[]
   for number in point:
    if not (number is int or number is float) or not is_finite(float(number)):return {'ok':false,'error':'Non-finite groom guide point.'}
    v.append(clampf(float(number),-.4,.4))
   clean.append(v)
  clean[0]=[0.,0.,0.]
  for key in ['radius','strength']:
   if not (source.get(key,1.) is int or source.get(key,1.) is float) or not is_finite(float(source.get(key,1.))):return {'ok':false,'error':'Invalid groom guide influence.'}
  result.guides.append({'target':target,'vertex':int(vertex),'points':clean,'radius':clampf(float(source.get('radius',.045)),.005,.15),'strength':clampf(float(source.get('strength',1.)),0.,1.)})
 return {'ok':true,'data':result}
static func frame(normal:Vector3)->Basis:
 var z=normal.normalized();var x=Vector3.RIGHT-z*z.x
 if x.length_squared()<.05:x=Vector3.BACK-z*z.z
 x=x.normalized();return Basis(x,z.cross(x).normalized(),z)
static func prepare(layer:Dictionary,vertices:PackedVector3Array,normals:PackedVector3Array,scale:float,target:String)->Array:
 var out=[]
 for guide in layer.get('guides',[]):
  if guide.target!=target or int(guide.vertex)>=vertices.size():continue
  var g=guide.duplicate(true);g.root=vertices[int(g.vertex)];g.frame=frame(normals[int(g.vertex)]);g.scale=scale;out.append(g)
 return out
static func curve(points:Array,t:float)->Vector3:
 var f=clampf(t,0.,1.)*(points.size()-1);var i=mini(int(f),points.size()-2);f-=i
 var p0=Vector3(points[maxi(i-1,0)][0],points[maxi(i-1,0)][1],points[maxi(i-1,0)][2])
 var p1=Vector3(points[i][0],points[i][1],points[i][2]);var p2=Vector3(points[i+1][0],points[i+1][1],points[i+1][2]);var last=points[mini(i+2,points.size()-1)];var p3=Vector3(last[0],last[1],last[2])
 return p1.cubic_interpolate(p2,p0,p3,f)
static func edit_path(path:PackedVector3Array,guides:Array)->PackedVector3Array:
 if guides.is_empty() or path.size()<2:return path
 var result=path.duplicate();var root=path[0]
 for g in guides:
  var distance_=root.distance_to(g.root)/(float(g.radius)*float(g.scale))
  if distance_>=1.:continue
  var weight=pow(1.-distance_*distance_,2.)*float(g.strength)
  for j in range(1,result.size()):
   var t=float(j)/float(result.size()-1);var point=root+g.frame*(curve(g.points,t)*float(g.scale))
   result[j]=result[j].lerp(point,weight)
 return result
