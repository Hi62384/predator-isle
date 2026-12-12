extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const R=preload('res://character_lab/scripts/accessories/rings.gd')
static func profile(angle:float,shape:String,roundness:float)->Vector2:
 var p=Vector2(cos(angle),sin(angle))
 if shape=='Oval':p.x*=.82
 if shape in ['Square','Rectangle']:
  # Fractional powers amplify trig residue at cardinal axes and the closing
  # endpoint. Preserve the analytic zero before constructing a superellipse.
  if absf(p.x)<.0000001:p.x=0.
  if absf(p.y)<.0000001:p.y=0.
  p=Vector2(signf(p.x)*pow(absf(p.x),roundness),signf(p.y)*pow(absf(p.y),roundness))
 elif shape=='Octagonal':
  var radius=cos(PI/8.)/cos(fposmod(angle+PI/8.,PI/4.)-PI/8.);p*=radius
 return p
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var strap=item.duplicate(true);strap.family='Bracelet';var out=load('res://character_lab/scripts/accessories/bands.gd').build(strap,fit,parts);var detail=int(item.detail);var steps=[32,48,64][detail]
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true);var limb:Dictionary=fit.limbs['Bracelet'+side.left(1)];var axis:Vector3=(limb.b-limb.a).normalized();var center:Vector3=limb.a.lerp(limb.b,lerpf(.72,.97,float(p.position)));var normal=(Vector3.FORWARD-axis*axis.dot(Vector3.FORWARD)).normalized();var tangent=axis.cross(normal).normalized();var basis=Basis(tangent,axis,normal);var bone=int(limb.bone);var hit:Dictionary=fit.query.intersect_segment(center,center+normal*.1)
  if hit.is_empty():hit=fit.query.intersect_segment(center+normal*.1,center)
  center=hit.get('position',center+normal*.03)+normal*(float(p.fit_allowance)+float(p.thickness))*.001
  var width=float(p.case_width)*.0005;var height=float(p.case_height)*.0005;var depth=float(p.case_thickness)*.001;var bezel=float(p.bezel_width)*.001;var groups={'Case':[],'Dial':[],'Hands':[],'Glass':[],'Buttons':[]};var rows=[];var front_rim=PackedVector3Array()
  for section in [[0.,.92],[.001,1.],[depth-.001,1.],[depth,.95]]:
   var row=PackedVector3Array()
   for i in steps+1:
    var xy=profile(TAU*i/steps,str(p.case_shape),float(p.corner_roundness));row.append(Vector3(xy.x*width*section[1],xy.y*height*section[1],section[0]))
   rows.append(row)
  for i in steps+1:
   var xy=profile(TAU*i/steps,str(p.case_shape),float(p.corner_roundness));front_rim.append(Vector3(xy.x*maxf(.003,width-bezel),xy.y*maxf(.003,height-bezel),depth-.0008))
  if parts.is_empty() or 'Case' in parts:
   groups.Case.append(C.shell_grid(rows,.001,bone,true,true));groups.Case.append(C.shell_grid([front_rim,rows[-1]],.0008,bone,true,false))
  if parts.is_empty() or 'Dial' in parts:groups.Dial.append(C.sheet(front_rim,Vector3(0,0,depth-.0008),.0007,0.,bone))
  var radius=minf(width,height)-bezel-.002
  if parts.is_empty() or 'Hands' in parts:
   if p.face_style!='Digital':
    var count=12 if p.face_style=='Analog' else 4
    for i in count:
     var a=TAU*i/count;var start=Vector3(sin(a),cos(a),0)*radius;var end=start.normalized()*(radius-.0025*float(p.marker_size));start.z=depth;end.z=depth;groups.Hands.append(C.sweep(PackedVector3Array([start,end]),.00045,bone,'Flat',0))
    for data in [[TAU*(float(p.hours)+float(p.minutes)/60.)/12.,radius*.55,.00065],[TAU*float(p.minutes)/60.,radius*.83,.00045]]:
     groups.Hands.append(C.sweep(PackedVector3Array([Vector3(0,0,depth+.0003),Vector3(sin(data[0])*data[1],cos(data[0])*data[1],depth+.0003)]),data[2],bone,'Flat',detail))
    groups.Hands.append(C.ellipsoid(Vector3(0,0,depth+.0003),Vector3(.001,.001,.0005),bone,detail))
   else:
    var digits='%02d%02d'%[int(p.hours),int(p.minutes)];var size_=radius*.34
    for i in 4:
     var x=(i-1.5)*size_*1.2;var segments=_digit(int(digits[i]));var lines=[[Vector2(-.4,1),Vector2(.4,1)],[Vector2(.4,1),Vector2(.4,0)],[Vector2(.4,0),Vector2(.4,-1)],[Vector2(-.4,-1),Vector2(.4,-1)],[Vector2(-.4,0),Vector2(-.4,-1)],[Vector2(-.4,1),Vector2(-.4,0)],[Vector2(-.4,0),Vector2(.4,0)]]
     for segment in segments:
      var line=lines[segment];groups.Hands.append(C.sweep(PackedVector3Array([Vector3(x+line[0].x*size_,line[0].y*size_,depth),Vector3(x+line[1].x*size_,line[1].y*size_,depth)]),.0004,bone,'Flat',0))
  if parts.is_empty() or 'Glass' in parts:
   var rim=front_rim.duplicate()
   for i in rim.size():rim[i].z=depth+.001
   groups.Glass.append(C.sheet(rim,Vector3(0,0,depth+.001),.0005,.0004,bone))
  if parts.is_empty() or 'Buttons' in parts:
   var size_=float(p.button_size)*.0005;groups.Buttons.append(C.ellipsoid(Vector3(width+size_*.5,0,depth*.5),Vector3(size_*.7,size_,size_),bone,detail))
  for part in groups:
   if not parts.is_empty() and not part in parts:continue
   var mesh=C.merge(groups[part]) if not groups[part].is_empty() else null
   out[part+'_'+side]=R._transform(mesh,Transform3D(basis,center)) if mesh!=null else null
 return out
static func _digit(number:int)->Array:return [[0,1,2,3,4,5],[1,2],[0,1,6,4,3],[0,1,6,2,3],[5,6,1,2],[0,5,6,2,3],[0,5,6,4,2,3],[0,1,2],[0,1,2,3,4,5,6],[0,1,2,3,5,6]][clampi(number,0,9)]
