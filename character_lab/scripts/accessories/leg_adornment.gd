extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
static func fitted(center:Vector3,direction:Vector3,query,outer,clearance:float)->Vector3:
 var hit:Dictionary=query.intersect_segment(center,center+direction*.35)
 var point:Vector3=hit.get('position',center+direction*.06);var garment:Dictionary=outer.intersect_segment(point+direction*.018,point-direction*.003)
 if not garment.is_empty():point=garment.position
 return point+direction*clearance
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var result={};var query=fit.get('visible_query',fit.query);var detail=int(item.detail);var outer=load('res://character_lab/scripts/accessories/neckwear.gd').outer_query(fit)
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true);var limb:Dictionary=fit.limbs[('Thigh' if p.region=='Thigh' else 'Anklet')+side.left(1)];var axis:Vector3=(limb.b-limb.a).normalized();var t=lerpf(.76,.96,float(p.position)) if p.region=='Ankle' else lerpf(.15,.78,float(p.position));var center:Vector3=limb.a.lerp(limb.b,t);var bone=int(limb.bone);var cross=axis.cross(Vector3.BACK).normalized();var outward=cross.cross(axis).normalized();var angle_offset=deg_to_rad(float(p.rotation));var turns=1 if p.construction=='Solid band' else int(p.turns);var span=0. if p.construction=='Solid band' else minf(float(p.span)*.001,limb.a.distance_to(limb.b)*.65);var steps=[48,72,96][detail]*turns;var width=float(p.width)*.001;var thick=float(p.thickness)*.001;var clear=float(p.clearance)*.001+thick;var groups={'Band':[],'Chain':[],'Trim':[],'Fastener':[],'Ornaments':[]};var center_path=PackedVector3Array();var rows=[]
  for direction_sign in ([1.,-1.] if p.construction=='Crossed straps' else [1.]):
   rows=[]
   for j in 5:
    var row=[];var offset=(float(j)/4.-.5)*width
    for i in steps+1:
     var u=float(i)/steps;var a=TAU*u*turns*direction_sign+angle_offset;var direction=cross*sin(a)+outward*cos(a);var origin=center+axis*((u-.5)*span+offset);row.append(fitted(origin,direction,query,outer,clear+(thick*1.2 if direction_sign<0. else 0.)))
    rows.append(row)
   var path=PackedVector3Array(rows[2]);center_path=path
   if p.construction=='Chain':
    if parts.is_empty() or 'Chain' in parts:groups.Chain.append(C.chain(path,float(p.link_size)*.001,float(p.wire)*.0005,bone,detail,false))
   elif parts.is_empty() or 'Band' in parts:groups.Band.append(C.physical_uv(C.shell_grid(rows,thick,bone,p.construction=='Solid band',direction_sign>0.)))
   if p.trim and p.construction!='Chain' and (parts.is_empty() or 'Trim' in parts):
    for row in [rows[0],rows[-1]]:groups.Trim.append(C.sweep(PackedVector3Array(row),float(p.trim_width)*.0005,bone,'Round',0))
  if p.fastener and (parts.is_empty() or 'Fastener' in parts):
   var at=center_path[0];var normal=(at-(center-axis*span*.5)).normalized();var tangent=axis.cross(normal).normalized();var w=float(p.fastener_width)*.0005;var h=float(p.fastener_height)*.0005;var loop=PackedVector3Array()
   for i in 33:
    var a=TAU*i/32.;loop.append(at+normal*.002+tangent*signf(cos(a))*pow(absf(cos(a)),.3)*w+axis*signf(sin(a))*pow(absf(sin(a)),.3)*h)
   groups.Fastener.append(C.sweep(loop,.0008,bone,'Round',detail));groups.Fastener.append(C.sweep(PackedVector3Array([at-axis*h+normal*.002,at+axis*h+normal*.002]),.0006,bone,'Round',detail))
  if p.ornaments and (parts.is_empty() or 'Ornaments' in parts):
   for i in int(p.ornament_count):
    var index=clampi(int(float(i)/int(p.ornament_count)*steps),0,steps);var at=center_path[index];var origin=center+axis*(float(index)/steps-.5)*span;var normal=(at-origin).normalized();groups.Ornaments.append(C.ellipsoid(at+normal*float(p.ornament_size)*.00025,Vector3.ONE*float(p.ornament_size)*.0005,bone,0))
  for part in groups:
   if parts.is_empty() or part in parts:result[part+'_'+side]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return result
