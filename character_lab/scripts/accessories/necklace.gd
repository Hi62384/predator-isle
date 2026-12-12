extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const E=preload('res://character_lab/scripts/accessories/earrings.gd')
static func drape(p:Dictionary,fit:Dictionary)->PackedVector3Array:
 var path=PackedVector3Array();var center:Vector3=fit.get('neck_center',fit.center);center.y=maxf(center.y+.025,float(fit.eye_y)-.135)+float(p.neck_height)*.001
 var drop=maxf(0.,float(p.length_cm)*.01-.29)*.5*float(p.drop_bias);var query=fit.get('visible_query',fit.query)
 var radii=[.05,.05]
 for side in 2:
  var sign_=-1. if side==0 else 1.;var hit:Dictionary=query.intersect_segment(center+Vector3(sign_*.20,0,0),center)
  if not hit.is_empty():radii[side]=clampf(absf(hit.position.x-center.x),.025,.10)
 var clearance=float(p.clearance)*.001+float(p.thickness)*.0005
 for i in 97:
  var angle=TAU*float(i)/96.;var x=sin(angle);var front=maxf(0.,cos(angle));var radius=float(radii[0 if x<0. else 1])
  # A hanging front curve is projected forward onto the chest, never radially
  # out toward the shoulders. The old radial rays created the visible S bend.
  var point=center+Vector3(x*(radius+drop*.25*front),-drop*pow(front,1.4),cos(angle)*radius)
  var hit:Dictionary
  if cos(angle)>=0.:hit=query.intersect_segment(Vector3(point.x,point.y,center.z+.35),Vector3(point.x,point.y,center.z-.05))
  else:
   var direction=Vector3(x,0,cos(angle));hit=query.intersect_segment(point+direction*.14,point-direction*.08)
  if not hit.is_empty():point=hit.position+hit.normal*clearance
  path.append(point)
 # Equal arc-length samples keep chain links and beads consistently spaced.
 var lengths=PackedFloat32Array([0.]);var total=0.
 for i in range(1,path.size()):total+=path[i].distance_to(path[i-1]);lengths.append(total)
 var even=PackedVector3Array();var index=1
 for i in path.size():
  var distance_=total*float(i)/(path.size()-1)
  while index<path.size()-1 and lengths[index]<distance_:index+=1
  even.append(path[index-1].lerp(path[index],(distance_-lengths[index-1])/maxf(lengths[index]-lengths[index-1],.000001)))
 return even
static func sample(path:PackedVector3Array,t:float)->Vector3:
 var scaled=fposmod(t,1.)*(path.size()-1);var index=int(scaled);return path[index].lerp(path[index+1],scaled-index)
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var p:Dictionary=item.parameters;var detail=int(item.detail);var bone=int(fit.neck_binding);var path=drape(p,fit);var groups={'Chain':[],'Pendant':[],'Beads':[],'Clasp':[]};var length_=0.
 for i in range(1,path.size()):length_+=path[i].distance_to(path[i-1])
 if parts.is_empty() or 'Chain' in parts:
  if p.construction=='Chain':
   var link=float(p.link_size)*.001;var count=clampi(int(length_/(link*.72*float(p.link_spacing))),16,160);var steps=[8,10,14][detail]
   for i in count:
    var t=float(i)/count;var center=sample(path,t);var tangent=(sample(path,t+.002)-sample(path,t-.002)).normalized();var outward=Vector3(center.x,0,center.z-fit.center.z).normalized();var cross=tangent.cross(outward).normalized();var radial=outward if i%2 else cross;var ring=PackedVector3Array()
    for j in steps+1:
     var a=TAU*j/steps;var x=cos(a);var y=sin(a)
     if p.link_shape=='Squared':x=signf(x)*pow(absf(x),.4);y=signf(y)*pow(absf(y),.4)
     ring.append(center+tangent*x*link*.5+radial*y*link*(.5 if p.link_shape=='Round' else .32))
    groups.Chain.append(C.sweep(ring,minf(float(p.thickness)*.0005,link*.18),bone,'Round',0))
  else:groups.Chain.append(C.sweep(path,float(p.thickness)*.0005,bone,'Flat' if p.construction=='Choker' else 'Round',detail))
 if (p.beads or p.construction=='Beads') and (parts.is_empty() or 'Beads' in parts):
  var count=int(p.bead_count);var coverage=float(p.bead_spacing)
  for i in count:groups.Beads.append(C.ellipsoid(sample(path,(float(i)/count-.5)*coverage),Vector3.ONE*float(p.bead_size)*.0005,bone,0 if count>50 else detail))
 if p.pendant and (parts.is_empty() or 'Pendant' in parts):
  var size_=float(p.pendant_size)*.0005;var anchor=sample(path,float(p.pendant_position));var center=anchor-Vector3(0,size_+.002,0)+Vector3(0,0,.003);var radius=Vector3(size_*.65,size_,float(p.pendant_thickness)*.0005)
  var shape=str(p.pendant_shape)
  if shape=='Disc' or shape=='Locket':radius.x=size_
  elif shape=='Bar':radius.x=size_*.2
  groups.Pendant.append(C.sweep(E.loop(anchor-Vector3(0,.002,0),.002,.003,0,1.,16),.0006,bone,'Round',detail))
  if shape in ['Dog tag','Bar']:
   var rim=PackedVector3Array()
   for i in 33:
    var a=TAU*i/32.;rim.append(center+Vector3(signf(cos(a))*pow(absf(cos(a)),.3)*radius.x,signf(sin(a))*pow(absf(sin(a)),.3)*radius.y,0))
   groups.Pendant.append(C.sheet(rim,center,radius.z*2.,.0004,bone))
  else:groups.Pendant.append(C.ellipsoid(center,radius,bone,0 if shape=='Gem' else detail))
 if p.clasp and (parts.is_empty() or 'Clasp' in parts):groups.Clasp.append(C.sweep(E.loop(sample(path,.5),.0035,.005,0,.88,20),.0009,bone,'Round',detail))
 var out={}
 for key in groups:
  if not parts.is_empty() and not key in parts:continue
  out[key]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return out
