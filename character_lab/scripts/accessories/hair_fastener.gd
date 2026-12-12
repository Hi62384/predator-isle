extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const B=preload('res://character_lab/scripts/accessories/hair_bundle.gd')
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var bundle=B.choose(item,fit);var result={}
 if bundle.is_empty():
  for part in ['Band','Trim','Ornaments','Chain']:
   if parts.is_empty() or part in parts:result[part]=null
  return result
 if item.parameters.construction=='Hair sticks':return sticks(item,bundle,fit,parts)
 var p:Dictionary=item.parameters;var bone=int(fit.head_binding);var detail=int(item.detail);var groups={'Band':[],'Trim':[],'Ornaments':[],'Chain':[]};var quantity=1 if p.construction in ['Hair tie','Scrunchie'] else int(p.quantity);var start=B.sample(bundle,float(p.position));var centers=[];var width=float(p.width)*.001;var thickness=float(p.thickness)*.001;var allowance=float(p.fit)*.001;var rotation=deg_to_rad(float(p.rotation));var steps=8 if p.construction=='Beads' and p.bead_shape=='Faceted' else [32,48,64][detail]
 for index in quantity:
  var distance_=start.distance+index*float(p.spacing)*.001
  if distance_>bundle.length:break
  var anchor=B.sample_distance(bundle,distance_)
  if float(anchor.coverage)<.1:continue
  var rows=[]
  for j in 9:
   var across=float(j)/8.-.5;var target_distance=distance_+across*width;var sample=B.sample_distance(bundle,target_distance);var origin:Vector3=sample.center
   if target_distance<0.:origin+=sample.axis*target_distance
   elif target_distance>bundle.length:origin+=sample.axis*(target_distance-bundle.length)
   var row=[];var bulge=sin(float(j)/8.*PI)
   for i in steps+1:
    var angle=TAU*i/steps+rotation;var radial:Vector3=sample.x*cos(angle)+sample.y*sin(angle);var relief=thickness
    if p.construction=='Scrunchie':relief+=float(p.ruffle_depth)*.001*(.55+.45*cos(angle*int(p.ruffle_count)+across*2.))*bulge
    elif p.construction=='Hair tie':relief+=thickness*.6*bulge
    elif p.construction=='Beads':relief+=width*(.18 if p.bead_shape=='Barrel' else .35)*bulge
    row.append(origin+sample.x*cos(angle)*(sample.rx+allowance)+sample.y*sin(angle)*(sample.ry+allowance)+radial*relief)
   rows.append(row)
  if parts.is_empty() or 'Band' in parts:groups.Band.append(C.physical_uv(C.shell_grid(rows,thickness,bone,true,false)))
  if p.trim and (parts.is_empty() or 'Trim' in parts):
   for row in [rows[0],rows[-1]]:groups.Trim.append(C.sweep(PackedVector3Array(row),float(p.trim_width)*.0005,bone,'Round',0))
  if p.ornaments and (parts.is_empty() or 'Ornaments' in parts):
   for i in int(p.ornament_count):
    var at=int(float(i)/int(p.ornament_count)*steps);var point:Vector3=rows[4][at];var normal=(point-anchor.center).normalized();groups.Ornaments.append(C.ellipsoid(point+normal*float(p.ornament_size)*.00025,Vector3.ONE*float(p.ornament_size)*.0005,bone,0))
  centers.append({'distance':distance_,'anchor':anchor})
 if p.construction=='Linked cuffs' and centers.size()>1 and (parts.is_empty() or 'Chain' in parts):
  var path=PackedVector3Array()
  for i in 49:
   var distance_=lerpf(float(centers[0].distance),float(centers[-1].distance),float(i)/48.);var section=B.sample_distance(bundle,distance_);var radial=section.x*cos(rotation)+section.y*sin(rotation);path.append(section.center+section.x*cos(rotation)*(section.rx+allowance)+section.y*sin(rotation)*(section.ry+allowance)+radial*(thickness+float(p.link_size)*.0004))
  groups.Chain.append(C.chain(path,float(p.link_size)*.001,float(p.wire)*.0005,bone,detail,false))
 for part in groups:
  if parts.is_empty() or part in parts:result[part]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return result

static func sticks(item:Dictionary,bundle:Dictionary,fit:Dictionary,parts:Array)->Dictionary:
 var p:Dictionary=item.parameters;var groups={'Band':[],'Trim':[],'Ornaments':[],'Chain':[]};var bone=int(fit.head_binding);var detail=int(item.detail);var section:Dictionary=bundle.sections[0]
 var count=int(p.quantity);var length_=float(p.stick_length)*.001;var radius=float(p.stick_width)*.0005
 for stick in count:
  var angle=deg_to_rad(float(p.rotation)+float(p.stick_angle)+(float(stick)/maxf(count-1.,1.)-.5)*float(p.stick_spread))
  var axis=Vector3(cos(angle),sin(angle),0.);var cross=Vector3(-sin(angle),cos(angle),0.);var origin:Vector3=section.center+Vector3(0,0,-float(p.fit)*.001)
  var path=PackedVector3Array()
  for i in 33:
   var t=float(i)/32.;path.append(origin+axis*((t-.5)*length_)+cross*sin(t*PI)*float(p.stick_curve)*.012)
  if parts.is_empty() or 'Band' in parts:
   var mesh=C.sweep(path,radius,bone,'Round',detail);var arrays=mesh.surface_get_arrays(0);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
   for i in vertices.size():
    var t=clampf((vertices[i]-origin).dot(axis)/length_+.5,0.,1.);var center=origin+axis*((t-.5)*length_)+cross*sin(t*PI)*float(p.stick_curve)*.012
    vertices[i]=center+(vertices[i]-center)*lerpf(.12,1.,smoothstep(0.,.7,t))
   arrays[Mesh.ARRAY_VERTEX]=vertices;mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);var st=SurfaceTool.new();st.create_from(mesh,0);st.generate_normals();groups.Band.append(C.physical_uv(st.commit()))
  if p.trim and (parts.is_empty() or 'Trim' in parts):
   var ring=PackedVector3Array();var center:Vector3=path[29]
   for i in 25:var a=TAU*i/24.;ring.append(center+cross*cos(a)*radius*1.15+Vector3.BACK*sin(a)*radius*1.15)
   groups.Trim.append(C.sweep(ring,float(p.trim_width)*.0005,bone,'Round',detail))
  if p.ornaments and (parts.is_empty() or 'Ornaments' in parts):
   for n in int(p.ornament_count):
    var center:Vector3=path[32]+axis*float(n)*float(p.ornament_size)*.0008
    groups.Ornaments.append(C.ellipsoid(center,Vector3.ONE*float(p.ornament_size)*.0005,bone,detail))
 var result={}
 for part in groups:
  if parts.is_empty() or part in parts:result[part]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return result
