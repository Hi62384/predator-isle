extends RefCounted
## A fitted opaque wrap bridges the separate eye globes instead of falling into
## orbital skin holes. Optional apertures are absent geometry, with shell walls.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const H=preload('res://character_lab/scripts/accessories/hair_ornament.gd')
static func _eye_bounds(fit:Dictionary)->Array:
 var bounds:Array=fit.get('eye_bounds',[])
 if not bounds.is_empty():return bounds
 var fallback=[]
 for eye in fit.eyes:fallback.append(AABB(eye-Vector3(.013,.013,.013),Vector3(.026,.026,.026)))
 return fallback
static func _point(angle:float,y:float,fit:Dictionary,p:Dictionary,context:Dictionary)->Vector3:
 var origin:Vector3=context.center;origin.y=y
 var direction=Vector3(cos(angle),0.,sin(angle));var hit:Dictionary=context.query.intersect_segment(origin+direction*.35,origin)
 var radius=maxf(.01,(hit.get('position',origin+direction*.08)-origin).dot(direction))
 if direction.z<.35:
  var contact:Dictionary=context.hair.intersect_segment(origin+direction*.35,origin)
  if not contact.is_empty():radius=maxf(radius,(contact.position-origin).dot(direction))
 var clearance=float(p.clearance)*.001;var thick=float(p.thickness)*.001
 radius+=clearance+thick
 if direction.z>0.:
  # A conservative expanded eye envelope uses the actual current Eyes mesh,
  # not an assumed skin socket depth. Extra padding covers triangle chord sag.
  for bounds:AABB in context.eyes:
   var center=bounds.get_center();var radii=bounds.size*.5+Vector3.ONE*(clearance+thick+.0015)
   var q=(origin-center)/radii;var d=direction/radii
   var a=d.dot(d);var b=2.*q.dot(d);var c=q.dot(q)-1.;var discriminant=b*b-4.*a*c
   if discriminant>=0. and a>.00001:
    var outer=(-b+sqrt(discriminant))/(2.*a)
    if outer>0.:radius=maxf(radius,outer)
 var u=clampf((y-(context.center.y-context.width*.5))/context.width,0.,1.)
 var fold=float(p.fold_depth)*.001*sin(u*PI)*(.6+.4*sin(angle*int(p.fold_count)+u*4.))
 return origin+direction*(radius+fold)
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var p:Dictionary=item.parameters;var bone=int(fit.head_binding);var thick=float(p.thickness)*.001
 var center:Vector3=fit.center;center.y=float(fit.eye_y)+float(p.height)*.001
 var width=float(p.width)*.001;var steps=[40,64,80][int(item.detail)];var eyes=_eye_bounds(fit)
 var context={'center':center,'width':width,'eyes':eyes,'query':fit.get('visible_query',fit.query),'hair':H.hair_query(fit)}
 var openings=bool(p.get('eye_openings',false));var eye_spans=[];var angles=[]
 for i in steps+1:angles.append(TAU*float(i)/steps)
 for bounds:AABB in eyes:
  var eye=bounds.get_center();var front=bounds.end.z+(float(p.clearance)+float(p.thickness))* .001+.0015
  var center_a=atan2(front-center.z,eye.x-center.x)
  var half_width=clampf(bounds.size.x*.46,.008,.021)
  var tip_a=atan2(front-center.z,eye.x+half_width-center.x)
  var radius_a=maxf(.04,absf(center_a-tip_a))
  var seam_y=clampf(eye.y+float(p.height)*.001,center.y-width*.14,center.y+width*.14)
  var radius_y=minf(clampf(bounds.size.y*.28,.004,.010),width*.40-absf(seam_y-center.y))
  eye_spans.append({'angle':center_a,'radius_a':radius_a,'y':seam_y,'radius_y':maxf(.0015,radius_y)})
  # Extra topology follows each eye even at low accessory detail, so a coarse
  # ring chord cannot cut through a globe between protected vertices.
  for t in [-1.5,-1.25,-1.,-.95,-.8,-.6,-.3,0.,.3,.6,.8,.95,1.,1.25,1.5]:angles.append(center_a+radius_a*t)
 angles.sort();var unique=[]
 for angle in angles:
  if unique.is_empty() or absf(angle-float(unique[-1]))>.000001:unique.append(angle)
 angles=unique
 var grids=[];var bottom=[];var top=[]
 for half in ([0,1] if openings else [0]):
  var rows=[];var bands=4 if openings else 8
  for j in bands+1:
   var t=float(j)/bands;var row=[]
   for angle in angles:
    var seam=center.y;var opening=0.
    if openings:
     for eye in eye_spans:
      var u=(float(angle)-float(eye.angle))/float(eye.radius_a)
      if absf(u)<=1.000001:
       seam=float(eye.y);opening=sqrt(maxf(0.,1.-u*u))*float(eye.radius_y);break
    var y=lerpf(center.y-width*.5,seam-opening,t) if openings and half==0 else lerpf(seam+opening,center.y+width*.5,t) if openings else center.y+(t-.5)*width
    row.append(_point(float(angle),y,fit,p,context))
   rows.append(row)
  grids.append({'rows':rows,'reverse':true})
  if half==0:bottom=rows[0]
  top=rows[-1]
 var groups={'Fabric':[],'Trim':[],'Knot':[],'Tails':[]}
 if parts.is_empty() or 'Fabric' in parts:groups.Fabric.append(C.physical_uv(C.shell_grids(grids,thick,bone)))
 if p.trim and (parts.is_empty() or 'Trim' in parts):
  for line in [bottom,top]:groups.Trim.append(C.sweep(PackedVector3Array(line),float(p.trim_width)*.0005,bone,'Round',0))
  if openings:
   for eye in eye_spans:
    var rim=PackedVector3Array()
    for i in 41:
     var a=TAU*float(i)/40.;rim.append(_point(float(eye.angle)+cos(a)*float(eye.radius_a),float(eye.y)+sin(a)*float(eye.radius_y),fit,p,context))
    groups.Trim.append(C.sweep(rim,float(p.trim_width)*.0005,bone,'Round',0))
 var anchor=_point(PI*1.5,center.y,fit,p,context);var knot_size=float(p.knot_size)*.001
 if p.knot and (parts.is_empty() or 'Knot' in parts):groups.Knot.append(C.ellipsoid(anchor+Vector3(0,0,-knot_size*.2),Vector3(knot_size*.5,knot_size*.32,knot_size*.28),bone,int(item.detail)))
 if p.tails and (parts.is_empty() or 'Tails' in parts):
  for side in [-1.,1.]:
   var tail=[]
   for j in 17:
    var t=float(j)/16.;var row=[]
    for k in 5:
     var u=float(k)/4.-.5;row.append(anchor+Vector3(side*(knot_size*.2+float(p.tail_spread)*.001*t)+u*width*.5*(1.-t*.5),-float(p.tail_length)*.001*t,-.004-sin(t*PI)*.018-float(p.fold_depth)*.001*sin(t*PI*3.+u*3.)))
    tail.append(row)
   groups.Tails.append(C.physical_uv(C.shell_grid(tail,thick,bone,false,false)))
 var out={}
 for part in groups:
  if parts.is_empty() or part in parts:out[part]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return out
