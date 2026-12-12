extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
static func sample(rows:Array,u:float,v:float)->Vector3:
 var cols=rows[0].size()-1;var bands=rows.size()-1;var x=fposmod(u,1.)*cols;var y=clampf(v,0.,1.)*bands;var i=mini(int(x),cols-1);var j=mini(int(y),bands-1)
 return rows[j][i].lerp(rows[j][i+1],x-i).lerp(rows[j+1][i].lerp(rows[j+1][i+1],x-i),y-j)
static func at_distance(lengths:PackedFloat32Array,distance_:float)->float:
 var d=fposmod(distance_,lengths[-1]);var i=0
 while i<lengths.size()-2 and lengths[i+1]<d:i+=1
 return (i+(d-lengths[i])/maxf(lengths[i+1]-lengths[i],.000001))/(lengths.size()-1)
static func build(rows:Array,p:Dictionary,bone:int,detail:int)->Dictionary:
 var path:PackedVector3Array=rows[rows.size()/2];var lengths=PackedFloat32Array([0.]);var total=0.
 for i in range(1,path.size()):total+=path[i].distance_to(path[i-1]);lengths.append(total)
 var buckle=fposmod(float(p.buckle_offset),1.)*(path.size()-1);var index=int(buckle);var origin=lerpf(lengths[index],lengths[index+1],buckle-index);var us=[];var holes=[]
 for i in path.size():us.append(float(i)/(path.size()-1))
 for i in int(p.slot_count):
  var center=origin+(float(p.buckle_width)*.5+float(p.slot_distance)+i*float(p.slot_spacing))*.001;var half=float(p.slot_width)*.0005
  var a=at_distance(lengths,center-half);var b=at_distance(lengths,center+half);holes.append(Vector2(a,b));us.append(a);us.append(b)
 us.sort();var unique=[]
 for u in us:
  if unique.is_empty() or absf(float(u)-float(unique[-1]))>.000001:unique.append(float(u))
 var low=.5-float(p.slot_height)/float(p.width)*.5;var high=1.-low;var vs=load('res://character_lab/scripts/accessories/mask_panel.gd').coordinates(rows.size()-1,0.,1.,[low,high]);var grids=[];var edging=[];var openings=[]
 for i in unique.size()-1:
  var a=float(unique[i]);var b=float(unique[i+1]);var middle=(a+b)*.5;var hole=false
  for span in holes:
   if (middle>span.x and middle<span.y) if span.x<span.y else (middle>span.x or middle<span.y):hole=true;break
  var groups=[vs]
  if hole:groups=[vs.slice(0,vs.find(low)+1),vs.slice(vs.find(high))]
  for group in groups:
   var patch=[]
   for v in group:patch.append(PackedVector3Array([sample(rows,a,v),sample(rows,b,v)]))
   grids.append({'rows':patch,'reverse':true})
 for span in holes:
  var a=sample(rows,span.x,low);var b=sample(rows,span.y,low);var c=sample(rows,span.y,high);var d=sample(rows,span.x,high)
  edging.append(C.sweep(PackedVector3Array([a,b,c,d,a]),minf(.0003,float(p.slot_height)*.00012),bone,'Round',detail))
  var u=fposmod((span.x+span.y+(1. if span.y<span.x else 0.))*.5,1.);openings.append(sample(rows,u,.5))
 return {'Band':C.shell_grids(grids,float(p.thickness)*.001,bone),'SlotEdges':C.merge(edging),'openings':openings}
