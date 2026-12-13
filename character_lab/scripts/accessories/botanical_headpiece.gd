extends RefCounted
## Original petal/leaf/horn surfaces with fitted head/ear anchors.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const H=preload('res://character_lab/scripts/accessories/head_adornment.gd')
static func leaf(center:Vector3,tangent:Vector3,up:Vector3,normal:Vector3,length_:float,width:float,bend:float,bone:int,detail:int)->ArrayMesh:
 var rows=[];var steps=[8,12,16][detail]
 for j in steps+1:
  var t=float(j)/steps;var row=[];var taper=maxf(.015,sin(t*PI));var mid=center+up*(t-.5)*length_+normal*bend*sin(t*PI)
  for k in 5:
   var u=float(k)/4.*2.-1.;row.append(mid+tangent*u*width*.5*taper+normal*(1.-absf(u))*.0015*sin(t*PI))
  rows.append(row)
 return C.shell_grid(rows,.00035,bone,false,false)
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 if item.parameters.construction!='Ear flower':return _build_current(item,fit,parts)
 var out={}
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var selected=item.duplicate(true);selected.symmetrical=false;selected.side=side;selected.parameters.merge(item.side_parameters.get(side.to_lower(),{}),true);selected.parameters.construction='Ear flower'
  var built=_build_current(selected,fit,parts)
  for part in built:out[str(part)+'_'+side]=built[part]
 return out
static func _build_current(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var p:Dictionary=item.parameters;var groups={'Band':[],'Leaves':[],'Petals':[],'Centers':[],'Horns':[]};var bone=int(fit.head_binding);var detail=int(item.detail);var kind=str(p.construction);var clearance=float(p.clearance)*.001;var elevation=clampf(float(p.height)*.001/maxf(.05,float(fit.hair_top)-float(fit.eye_y))*.7,.06,.85)
 if kind!='Ear flower' and (parts.is_empty() or 'Band' in parts):
  var path=PackedVector3Array()
  for i in 65:path.append(H.contact(fit,TAU*i/64.,elevation,clearance))
  groups.Band.append(C.sweep(path,float(p.band_thickness)*.001,bone,'Round',detail))
 if kind=='Horn headband' and (parts.is_empty() or 'Horns' in parts):
  for side in [-1.,1.]:
   var a=PI*.5-side*.72;var root=H.contact(fit,a,elevation,clearance);var length_=float(p.horn_length)*.001;var radius=float(p.horn_radius)*.001;var curve=float(p.horn_curve);var rows=[]
   for j in 25:
    var t=float(j)/24.;var center=root+Vector3(side*length_*.24*t, length_*t,-length_*curve*t*t);var direction=Vector3(side*.24,1.,-2.*curve*t).normalized();var u=Vector3.RIGHT.cross(direction).normalized();var v=direction.cross(u);var row=[];var r=maxf(.0003,radius*pow(1.-t,1.15))
    for k in 17:var angle=TAU*k/16.;row.append(center+(u*cos(angle)+v*sin(angle))*r*(1.+.035*sin(t*PI*16.)))
    rows.append(row)
   groups.Horns.append(C.shell_grid(rows,.0005,bone,true,false))
 if kind in ['Leaf crown','Floral crown','Ear flower']:
  var count=1 if kind=='Ear flower' else int(p.ornament_count);var placements=[]
  if kind=='Ear flower':
   for side in (['Left','Right'] if item.symmetrical else [item.side]):
    var sign_=1. if side=='Left' else -1.;var point:Vector3=fit.ears[1 if sign_>0 else 0];point.y+=.018;var outward=Vector3.RIGHT*sign_;var queries=[fit.get('visible_query',fit.query),load('res://character_lab/scripts/accessories/hair_ornament.gd').hair_query(fit)]
    for query in queries:
     var hit:Dictionary=query.intersect_segment(Vector3(sign_*.4,point.y,point.z),Vector3(0,point.y,point.z))
     if not hit.is_empty() and hit.position.x*sign_>point.x*sign_:point=hit.position
    placements.append([point+outward*(clearance+.006),outward])
  else:
   for i in count:
    var a=TAU*i/count;placements.append([H.contact(fit,a,elevation,clearance+.002),Vector3(cos(a),.25,sin(a)).normalized()])
  for placement in placements:
   var center:Vector3=placement[0];var normal:Vector3=placement[1];var tangent=Vector3.UP.cross(normal).normalized();var up=normal.cross(tangent).normalized();var size_=float(p.ornament_size)*.001
   if parts.is_empty() or 'Leaves' in parts:
    for side in [-1.,1.]:groups.Leaves.append(leaf(center+tangent*side*size_*.37,(tangent*.65+up*side*.3).normalized(),(up*.65+tangent*side*.65).normalized(),normal,size_*1.15,size_*.45,float(p.leaf_bend)*.001,bone,detail))
   if kind!='Leaf crown':
    if parts.is_empty() or 'Petals' in parts:
     for petal in int(p.petal_count):
      var a=TAU*petal/int(p.petal_count);var direction=tangent*cos(a)+up*sin(a);var across=-tangent*sin(a)+up*cos(a)
      groups.Petals.append(leaf(center+direction*size_*.28+normal*.003,across,direction,normal,size_*.8,size_*.55,float(p.petal_cup)*.001,bone,detail))
    if parts.is_empty() or 'Centers' in parts:groups.Centers.append(C.ellipsoid(center+normal*.005,Vector3.ONE*size_*.16,bone,detail))
 var out={}
 for part in groups:
  if parts.is_empty() or part in parts:out[part]=C.physical_uv(C.merge(groups[part])) if not groups[part].is_empty() else null
 return out
