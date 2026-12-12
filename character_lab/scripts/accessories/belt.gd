extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var p:Dictionary=item.parameters;var detail=int(item.detail);var steps=[64,96,128][detail];var bone=int(fit.torso.bone);var center:Vector3=fit.torso.hip.lerp(fit.torso.waist,float(p.height));var width=float(p.width)*.001;var rows=[];var groups={'Band':[],'Buckle':[],'Trim':[],'Studs':[],'Chain':[],'Keepers':[],'SlotEdges':[]}
 for row_index in 5:
  var row=PackedVector3Array();var offset=(float(row_index)/4.-.5)*width
  for i in steps+1:
   var a=TAU*i/steps;var direction=Vector3(sin(a),0,cos(a));var front=maxf(0.,cos(a));var y=center.y+offset-float(p.front_drop)*.001*front*front+float(p.back_height)*.001*pow(maxf(0.,-cos(a)),2.);var origin=Vector3(0,y,center.z);var hit:Dictionary=fit.query.intersect_segment(origin,origin+direction*.5)
   if hit.is_empty():hit=fit.query.intersect_segment(origin+direction*.5,origin)
   var point:Vector3=hit.get('position',origin+direction*.15);point+=direction*(float(p.clearance)+float(p.thickness))*.001
   if p.construction=='Fabric sash':point+=direction*sin(float(row_index)/4.*TAU*2.+a*.8)*.002
   row.append(point)
  rows.append(row)
 var path:PackedVector3Array=rows[2]
 if p.construction=='Leather belt' and p.get('slots',false) and (parts.is_empty() or 'Band' in parts or 'SlotEdges' in parts):
  var slotted=load('res://character_lab/scripts/accessories/belt_slots.gd').build(rows,p,bone,detail)
  for key in ['Band','SlotEdges']:
   if parts.is_empty() or key in parts:groups[key].append(slotted[key])
 elif p.construction!='Waist chain' and (parts.is_empty() or 'Band' in parts):groups.Band.append(C.shell_grid(rows,float(p.thickness)*.001,bone,true,true))
 if p.construction=='Waist chain' and (parts.is_empty() or 'Chain' in parts):groups.Chain.append(C.chain(path,float(p.chain_size)*.001,float(p.chain_thickness)*.0005,bone,detail))
 var at=fposmod(float(p.buckle_offset),1.)*steps;var index=int(at);var front:Vector3=path[index].lerp(path[index+1],at-index);var normal=Vector3(front.x,0,front.z-center.z).normalized();var tangent=Vector3.UP.cross(normal).normalized();var basis=Basis(tangent,Vector3.UP,normal)
 if p.buckle and (parts.is_empty() or 'Buckle' in parts):
  var rim=PackedVector3Array();var w=float(p.buckle_width)*.0005;var h=float(p.buckle_height)*.0005
  if p.buckle_shape=='Round':h=w
  for i in 33:
   var a=TAU*i/32.;var x=cos(a);var y=sin(a)
   if p.buckle_shape in ['Rectangle','Plate']:x=signf(x)*pow(absf(x),.25);y=signf(y)*pow(absf(y),.25)
   rim.append(Vector3(x*w,y*h,0))
  # The superellipse's quarter-power amplifies sin(TAU) roundoff into a
  # visible seam; close the actual ring before building its thickness walls.
  rim[-1]=rim[0]
  var gauge=float(p.buckle_thickness)*.001
  var mesh=C.sheet(rim,Vector3.ZERO,gauge,.001,bone) if p.buckle_shape=='Plate' else C.sweep(rim,gauge*.5,bone,'Squared',detail)
  # Thickness grows outward from the belt contact, not backwards into skin.
  var mount=gauge if p.buckle_shape=='Plate' else maxf(.003,gauge*.5)
  groups.Buckle.append(load('res://character_lab/scripts/accessories/rings.gd')._transform(mesh,Transform3D(basis,front+normal*mount)))
  if p.buckle_shape!='Plate':groups.Buckle.append(C.sweep(PackedVector3Array([front-Vector3.UP*h,front+Vector3.UP*h]),.0015,bone,'Round',detail))
 if p.get('keepers',false) and p.construction!='Waist chain' and (parts.is_empty() or 'Keepers' in parts):
  var lengths=PackedFloat32Array([0.]);var perimeter=0.
  for k in range(1,path.size()):perimeter+=path[k].distance_to(path[k-1]);lengths.append(perimeter)
  var start=lerpf(lengths[index],lengths[index+1],at-index)
  # Fit a closed keeper around the belt cross-section, not around the body.
  # Bound its underside thickness by the user's actual skin clearance.
  var gauge=minf(float(p.keeper_thickness)*.001,float(p.clearance)*.0008)
  for loop in int(p.keeper_count):
   var distance_=fposmod(start+(float(p.buckle_width)*.5+float(p.keeper_distance)+loop*float(p.keeper_spacing))*.001,perimeter)
   var segment=0
   while segment<steps-1 and lengths[segment+1]<distance_:segment+=1
   var t=(distance_-lengths[segment])/maxf(lengths[segment+1]-lengths[segment],.000001)
   var position=path[segment].lerp(path[segment+1],t)
   var outward=Vector3(position.x,0,position.z-center.z).normalized();var across=Vector3.UP.cross(outward).normalized()
   var depth=float(p.thickness)*.001;var midpoint=position-outward*depth*.5
   var loop_rows=[]
   for edge in [-1.,1.]:
    var row=PackedVector3Array()
    for k in 33:
     var angle=TAU*(k%32)/32.;var sy=sin(angle);var sz=cos(angle)
     var yy=signf(sy)*pow(absf(sy),.32)*(width*.5+gauge+.0006)
     var zz=signf(sz)*pow(absf(sz),.32)*(depth*.5+gauge+.0004)
     row.append(midpoint+across*edge*float(p.keeper_width)*.0005+Vector3.UP*yy+outward*zz)
    loop_rows.append(row)
   groups.Keepers.append(C.shell_grid(loop_rows,gauge,bone,true,true))
 if p.edge_trim and (parts.is_empty() or 'Trim' in parts):
  for row in [rows[0],rows[-1]]:groups.Trim.append(C.sweep(row,.0006,bone,'Round',0))
 if p.studs and (parts.is_empty() or 'Studs' in parts):
  var length_=0.
  for i in range(1,path.size()):length_+=path[i].distance_to(path[i-1])
  var count=clampi(int(length_/(float(p.stud_spacing)*.001)),8,100)
  for i in count:
   var at_=float(i)/count*steps;var k=int(at_);var point=path[k].lerp(path[k+1],at_-k);groups.Studs.append(C.ellipsoid(point,Vector3.ONE*float(p.stud_size)*.0005,bone,0))
 if p.drop_chain and (parts.is_empty() or 'Chain' in parts):
  var a:Vector3=path[int(steps*.12)];var b:Vector3=path[int(steps*.38)];var drop=float(p.drop_chain_depth)*.001;var chain=C.bezier(a,a-Vector3(0,drop,0)+Vector3(.025,0,0),b-Vector3(0,drop,0)+Vector3(.025,0,0),b,64);groups.Chain.append(C.chain(chain,float(p.chain_size)*.001,float(p.chain_thickness)*.0005,bone,detail,false))
 var out={}
 for key in groups:
  if not parts.is_empty() and not key in parts:continue
  out[key]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return out
