extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const R=preload('res://character_lab/scripts/accessories/rings.gd')
static func project(point:Vector3,normal:Vector3,query,clearance:float)->Vector3:
 var hit:Dictionary=query.intersect_segment(point+normal*(.07 if normal.y>.25 else .45),point-normal*.18)
 return hit.get('position',point)+normal*clearance
static func ribbon(path:PackedVector3Array,normals:PackedVector3Array,width:float,thickness:float,bone:int,query,clearance:float)->ArrayMesh:
 var rows=[]
 for j in 5:
  var row=[]
  for i in path.size():
   var tangent=(path[mini(i+1,path.size()-1)]-path[maxi(i-1,0)]).normalized();var across=tangent.cross(normals[i]).normalized();row.append(project(path[i]+across*(float(j)/4.-.5)*width,normals[i],query,clearance))
  rows.append(row)
 return C.physical_uv(C.shell_grid(rows,thickness,bone,false,false))
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var result={};var query=load('res://character_lab/scripts/accessories/neckwear.gd').outer_query(fit);var bone=int(fit.torso.bone);var detail=int(item.detail)
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true);var sign_=1. if side=='Left' else -1.;var shoulder:Vector3=fit.limbs['Arm band'+side.left(1)].a;var lower:Vector3=fit.torso.hip.lerp(fit.torso.waist,float(p.waist_height));var x=absf(shoulder.x)*float(p.shoulder_position)*sign_;var waist_hit:Dictionary=fit.visible_query.intersect_segment(lower,lower+Vector3(sign_*.4,0,0));var waist_radius=absf(waist_hit.get('position',lower+Vector3(sign_*.14,0,0)).x);var low_x=waist_radius*.88*float(p.front_spread)*sign_;var top_y=shoulder.y+.025;var thickness=float(p.strap_thickness)*.001;var clear=float(p.clearance)*.001+(float(p.link_size)*.0004 if p.construction=='Chains' else thickness);var z=float(fit.neck_center.z);var path=PackedVector3Array();var normals=PackedVector3Array();var groups={'Paths':[],'Waistband':[],'Connectors':[],'Ornament':[]};var join=Vector3(sign_*.008,lerpf(lower.y,top_y,float(p.join_height)),z)
  # Front and back paths join through an actual over-shoulder arc.
  for i in 25:
   var t=float(i)/24.;var start=Vector3(-low_x if p.layout=='Crossed front' else low_x,lower.y,z);var point=start.lerp(Vector3(x,top_y-.025,z),t)
   if p.layout=='V front':point=start.lerp(join,t*2.) if t<.5 else join.lerp(Vector3(x,top_y-.025,z),(t-.5)*2.)
   point.x+=float(p.curve)*.001*sign_*sin(t*PI);path.append(project(point,Vector3.BACK,query,clear+(thickness*1.3 if p.layout=='Crossed front' and sign_<0. else 0.)));normals.append(Vector3.BACK)
  for i in range(1,17):
   var a=PI*i/16.;var normal=Vector3(0,sin(a),cos(a));var point=Vector3(x,top_y-.025+sin(a)*.075,z+cos(a)*.09);path.append(project(point,normal,query,clear));normals.append(normal)
  for i in range(1,25):
   var t=float(i)/24.;var point=Vector3(x,top_y-.025,z).lerp(Vector3(low_x,lower.y,z),t);path.append(project(point,Vector3.FORWARD,query,clear));normals.append(Vector3.FORWARD)
  if parts.is_empty() or 'Paths' in parts:groups.Paths.append(C.chain(path,float(p.link_size)*.001,float(p.wire)*.0005,bone,detail,false) if p.construction=='Chains' else ribbon(path,normals,float(p.strap_width)*.001,thickness,bone,query,clear))
  if p.waistband and (parts.is_empty() or 'Waistband' in parts):
   var waist=PackedVector3Array();var outward=PackedVector3Array()
   for i in 49:
    var a=PI*i/48.;var normal=Vector3(sign_*sin(a),0,cos(a));waist.append(project(lower,normal,query,clear));outward.append(normal)
   groups.Waistband.append(C.chain(waist,float(p.link_size)*.001,float(p.wire)*.0005,bone,detail,false) if p.construction=='Chains' else ribbon(waist,outward,float(p.waist_width)*.001,thickness,bone,query,clear))
  if p.connectors and (parts.is_empty() or 'Connectors' in parts):
   for index in [0,path.size()-1]:
    var normal=normals[index];var tangent=Vector3.UP.cross(normal).normalized();var center=path[index]+normal*.001;var loop=PackedVector3Array()
    for i in 25:
     var a=TAU*i/24.;loop.append(center+(tangent*cos(a)+Vector3.UP*sin(a))*float(p.connector_size)*.0005)
    groups.Connectors.append(C.sweep(loop,.0008,bone,'Round',detail))
  if p.ornament and (parts.is_empty() or 'Ornament' in parts):
   var center=path[12]+Vector3(0,0,.002);var size_=float(p.ornament_size)*.0005;var rim=PackedVector3Array();var steps=4 if p.ornament_shape=='Diamond' else 32
   for i in steps:
    var a=TAU*i/steps;rim.append(Vector3(cos(a)*size_,sin(a)*size_*(1.4 if p.ornament_shape=='Oval' else 1.),0))
   groups.Ornament.append(R._transform(C.sheet(rim,Vector3.ZERO,.0015,.001,bone),Transform3D(Basis.IDENTITY,center)))
  for part in groups:
   if parts.is_empty() or part in parts:result[part+'_'+side]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return result
