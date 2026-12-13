extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const R=preload('res://character_lab/scripts/accessories/rings.gd')
static func ring_path(center:Vector3,axis:Vector3,query,clearance:float)->PackedVector3Array:
 var x=axis.cross(Vector3.UP).normalized()
 if x.length_squared()<.1:x=axis.cross(Vector3.RIGHT).normalized()
 var y=axis.cross(x).normalized();var result=PackedVector3Array()
 for i in 49:
  var a=TAU*i/48.;var direction=x*cos(a)+y*sin(a);var hit:Dictionary=query.intersect_segment(center,center+direction*.08)
  result.append(hit.get('position',center+direction*.01)+direction*clearance)
 return result
static func dorsal(path:PackedVector3Array)->Vector3:
 var point=path[0]
 for p in path:
  if p.z<point.z:point=p
 return point
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var result={};var query=fit.get('visible_query',fit.query)
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true);var number=['Thumb','Index','Middle','Ring','Little'].find(p.finger)+1;var finger:Dictionary=fit.fingers[str(number)+side.left(1)];var limb:Dictionary=fit.limbs['Bracelet'+side.left(1)];var bone=int(limb.bone);var size_=float(p.link_size)*.001;var wire=float(p.wire)*.0005;var clearance=float(p.clearance)*.001+size_*.35+wire;var wrist:Vector3=limb.a.lerp(limb.b,lerpf(.87,.98,float(p.wrist_position)));var finger_center:Vector3=finger.a.lerp(finger.b,float(p.finger_position));var finger_axis:Vector3=(finger.b-finger.a).normalized();var wrist_path=ring_path(wrist,(limb.b-limb.a).normalized(),query,clearance);var finger_path=ring_path(finger_center,finger_axis,query,clearance);var start=dorsal(wrist_path);var end=dorsal(finger_path);var along=(end-start).normalized();var normal:Vector3=fit.fingertips[str(number)+side.left(1)].normal;var lateral=along.cross(normal).normalized();start=wrist_path[0];end=finger_path[0]
  for point in wrist_path:
   if point.dot(normal)>start.dot(normal):start=point
  for point in finger_path:
   if point.dot(normal)>end.dot(normal):end=point
  along=(end-start).normalized();lateral=along.cross(normal).normalized()
  var groups={'Wrist':[],'Ring':[],'Chains':[],'Charm':[]};var central=PackedVector3Array()
  if parts.is_empty() or 'Wrist' in parts:groups.Wrist.append(C.chain(wrist_path,size_,wire,bone,item.detail))
  if parts.is_empty() or 'Ring' in parts:
   var rows=[]
   for j in 3:
    var row=[]
    for v in finger_path:row.append(v+finger_axis*(float(j)/2.-.5)*float(p.ring_width)*.001)
    rows.append(row)
   groups.Ring.append(C.shell_grid(rows,wire*2.,int(finger.bone),true,true))
  for strand in int(p.strands):
   var path=PackedVector3Array();var offset=(strand-(int(p.strands)-1)*.5)*float(p.spread)*.001
   for i in 33:
    var t=float(i)/32.;var point=start.lerp(end,t)+lateral*(offset*sin(t*PI)+float(p.curve)*.001*sin(t*PI));var lift=-INF
    # Fit the whole link footprint, not just its center on curved knuckles.
    for offset_ in [Vector3.ZERO,along*size_*.6,-along*size_*.6,lateral*size_*.4,-lateral*size_*.4]:
     var hit:Dictionary=query.intersect_segment(point+offset_+normal*.12,point+offset_-normal*.04)
     if not hit.is_empty():lift=maxf(lift,(hit.position-point-offset_).dot(normal))
    if is_finite(lift):point+=normal*(lift+clearance)
    path.append(point)
   if strand==int(p.strands)/2:central=path
   if parts.is_empty() or 'Chains' in parts:groups.Chains.append(C.chain(path,size_,wire,bone,item.detail,false))
  if p.charm and (parts.is_empty() or 'Charm' in parts):
   var index=clampi(int(float(p.charm_position)*32.),0,32);var center=central[index]+normal*size_*.25;var radius=float(p.charm_size)*.0005;var rim=PackedVector3Array();var oval=1.45 if p.charm_shape=='Oval' else 1.;var steps=4 if p.charm_shape=='Diamond' else 32
   for i in steps:
    var a=TAU*i/steps;rim.append(Vector3(cos(a)*radius,sin(a)*radius*oval,0))
   var basis=Basis(lateral,along,normal).orthonormalized();groups.Charm.append(R._transform(C.sheet(rim,Vector3.ZERO,.001,.0006,bone),Transform3D(basis,center)))
  for part in groups:
   if parts.is_empty() or part in parts:result[part+'_'+side]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return result
