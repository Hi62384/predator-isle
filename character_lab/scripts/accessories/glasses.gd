extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const Outline=preload('res://character_lab/scripts/accessories/profile_editor.gd')
static func profile(angle:float,shape:String,roundness:float,side:float)->Vector2:
 var x=cos(angle);var y=sin(angle)
 if shape in ['Rectangle','Square','Browline','Wayfarer']:
  var exponent=lerpf(.18,.9,roundness);x=signf(x)*pow(absf(x),exponent);y=signf(y)*pow(absf(y),exponent)
 if shape=='Oval':y*=.78
 if shape=='Rectangle':y*=.8
 if shape=='Aviator':y-=maxf(0.,-sin(angle))*.25;x*=1.-maxf(0.,-sin(angle))*.16
 if shape=='Cat-eye':y+=pow(maxf(0.,x*side),2.)*.42
 if shape=='Browline':y+=maxf(0.,sin(angle))*.16
 if shape=='Wayfarer':x*=1.+y*.14;y*=.88
 return Vector2(x,y)
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var p:Dictionary=item.parameters;var detail=int(item.detail);var steps=[24,40,64][detail];var bone=int(fit.head_binding);var output={};var frame=[];var lenses=[];var bridges=[];var temples=[];var pads=[];var accents=[];var inner=[];var centers=[]
 var ey=float(fit.eye_y);var front=float(fit.front)+float(p.frame_depth)*.001;var sx=float(p.frame_width)*.01;var sy=float(p.frame_height)*.01
 var sides=[-1.,1.] if item.family!='Monocle' or item.symmetrical else [1. if item.side=='Left' else -1.]
 for sign_ in sides:
  p=item.parameters.duplicate();p.merge(item.get("side_parameters",{}).get("left" if sign_>0. else "right",{}),true)
  sx=float(p.frame_width)*.01;sy=float(p.frame_height)*.01;front=float(fit.front)+float(p.frame_depth)*.001
  frame=[];lenses=[];temples=[];pads=[];accents=[];var tips=[];var hinges=[]
  var index=0 if sign_<0. else 1;var eye:Vector3=fit.eyes[index]
  var center=Vector3(eye.x+sign_*float(p.lens_spacing)*.0005,ey,front);centers.append(center)
  var width=float(p.lens_width)*.0005*sx;var height=float(p.lens_height)*.0005*sy;var rim=PackedVector3Array();var lens_rim=PackedVector3Array()
  for j in steps+1:
   var angle=TAU*j/steps;var primary=profile(angle,str(p.frame_shape),float(p.corner_roundness),sign_)
   if p.frame_shape=='Custom':primary*=Outline.radius(p.custom_profile,angle if sign_>0. else PI-angle)
   var xy=primary.lerp(profile(angle,str(p.blend_shape),float(p.corner_roundness),sign_),float(p.shape_blend))
   xy.y+=(float(p.upper_curve) if xy.y>=0. else float(p.lower_curve))*.28*pow(maxf(0.,1.-xy.x*xy.x),2.)
   var offset=Vector3(xy.x*width,xy.y*height,-xy.x*xy.x*float(p.frame_curvature)*.001)
   rim.append(center+offset)
   var lens_xy=xy if p.lens_shape=='Follow frame' else profile(angle,str(p.lens_shape),float(p.corner_roundness),sign_)
   lens_rim.append(center+Vector3(lens_xy.x*width,lens_xy.y*height,-lens_xy.x*lens_xy.x*float(p.frame_curvature)*.001-float(p.lens_inset)*.001))
  # Fit a rigid eyepiece plane against the actual visible brow/cheek surface.
  # Width changes dimensions about the eye, never the eye anchor itself.
  var query=fit.get('visible_query',fit.query);var shift=0.;var clearance=maxf(.002,float(p.frame_thickness)*.0005+.001)
  var samples=rim.duplicate();samples.append_array(lens_rim);samples.append(center)
  for sample in samples:
   var hit:Dictionary=query.intersect_segment(Vector3(sample.x,sample.y,front+.20),Vector3(sample.x,sample.y,front-.15))
   if not hit.is_empty():shift=maxf(shift,float(hit.position.z)+clearance+float(p.lens_thickness)*.001-sample.z)
  center.z+=shift;centers[-1]=center
  for j in rim.size():rim[j].z+=shift;lens_rim[j].z+=shift
  var coverage=float(p.rim_coverage)
  if coverage>.01 and (parts.is_empty() or 'Frame' in parts):frame.append(C.sweep(rim.slice(0,maxi(2,int(steps*coverage)+1)),float(p.frame_thickness)*.0005,bone,str(p.rim_profile),detail))
  if p.lenses and (parts.is_empty() or 'Lenses' in parts):lenses.append(C.sheet(lens_rim,center-Vector3(0,0,float(p.lens_inset)*.001),float(p.lens_thickness)*.001,float(p.lens_curvature)*.001,bone))
  var near=center+Vector3(-sign_*width,float(p.bridge_position)*.001,0);inner.append(near)
  var hinge=center+Vector3(sign_*width,float(p.hinge_position)*.001,-float(p.frame_curvature)*.001)
  if p.temples and (parts.is_empty() or 'Temples' in parts or 'Tips' in parts or 'Hinges' in parts):
   var ear:Vector3=fit.ears[index];ear=hinge+(ear-hinge)*float(p.temple_length)*.01;ear.y+=tan(deg_to_rad(float(p.temple_angle)))*absf(ear.z-hinge.z)
   var path=C.bezier(hinge,hinge+Vector3(sign_*float(p.temple_curve)*.001,0,-.03),ear+Vector3(0,.003,.035),ear,steps/3)
   var hook=float(p.ear_hook);var tip=C.bezier(ear,ear+Vector3(0,0,-.012*hook),ear+Vector3(-sign_*.003,-.022*hook,-.01*hook),ear+Vector3(-sign_*.003,-.026*hook,.002),steps/5)
   if parts.is_empty() or 'Temples' in parts:temples.append(C.sweep(path,float(p.temple_thickness)*.0005,bone,'Flat',detail))
   if parts.is_empty() or 'Tips' in parts:tips.append(tip_mesh(tip,float(p.tip_thickness)*.0005,bone,detail,str(p.get('tip_profile','Flat')),float(p.get('tip_taper',.6))))
   if p.get('hinges',false) and (parts.is_empty() or 'Hinges' in parts):
    var height_=float(p.hinge_size)*.001
    for segment in 3:
     var y=height_*(float(segment)/3.-.5);var axis=PackedVector3Array([hinge+Vector3(0,y,0),hinge+Vector3(0,y+height_*.28,0)]);hinges.append(C.sweep(axis,height_*.19,bone,'Round',detail))
  if p.nose_pads and (parts.is_empty() or 'Pads' in parts):
   var support=rim.slice(0,maxi(2,int(steps*coverage)+1)) if coverage>.01 else lens_rim if p.lenses else PackedVector3Array([near]) if item.family!='Monocle' or item.symmetrical else PackedVector3Array()
   pads.append(nose_pad(sign_,ey,fit,support,bone,detail))
  if p.rim_accents and (parts.is_empty() or 'Accents' in parts):accents.append(C.sweep(rim.slice(0,steps/2+1),float(p.frame_thickness)*.00045,bone,'Round',detail))
  if p.side_panels and (parts.is_empty() or 'Accents' in parts):accents.append(C.ellipsoid(hinge+Vector3(sign_*.001,0,-.007),Vector3(.0018,.004,.008),bone,detail))
  var chains=[]
  if item.family=='Monocle' and p.get('chain_enabled',false) and (parts.is_empty() or 'Chain' in parts):
   var angle_=deg_to_rad(float(p.chain_attach));var a=fposmod(angle_ if sign_>0. else PI-angle_,TAU)/TAU*steps;var j=int(a);var start=rim[j].lerp(rim[j+1],a-j)
   var end=Vector3(sign_*float(p.chain_spread)*.001,float(fit.neck_center.y)-float(p.chain_height)*.001,fit.neck_center.z)
   var chain_clearance=float(p.chain_wire)*.0005+.0015+(float(p.chain_link)*.0005 if p.chain_style=='Linked' else 0.);var outer=load('res://character_lab/scripts/accessories/neckwear.gd').outer_query(fit);var hit:Dictionary=outer.intersect_segment(end+Vector3.BACK*.4,end-Vector3.BACK*.15);end=hit.get('position',end)+Vector3.BACK*chain_clearance
   var path=retaining_path(start,end,float(p.chain_length)*.001,outer,chain_clearance)
   chains.append(C.chain(path,float(p.chain_link)*.001,float(p.chain_wire)*.0005,bone,detail,false) if p.chain_style=='Linked' else C.sweep(path,float(p.chain_wire)*.0005,bone,'Round',detail))
  var suffix='_Left' if sign_>0. else '_Right'
  for part in {'Frame':frame,'Lenses':lenses,'Temples':temples,'Tips':tips,'Hinges':hinges,'Pads':pads,'Accents':accents,'Chain':chains}:
   if part=='Chain' and item.family!='Monocle':continue
   if not parts.is_empty() and not part in parts:continue
   var meshes:Array={'Frame':frame,'Lenses':lenses,'Temples':temples,'Tips':tips,'Hinges':hinges,'Pads':pads,'Accents':accents,'Chain':chains}[part]
   output[part+suffix]=C.merge(meshes) if not meshes.is_empty() else null
 p=item.parameters;accents=[]
 for center in centers:front=maxf(front,center.z)
 if inner.size()==2 and (parts.is_empty() or 'Bridge' in parts or 'Accents' in parts):
  var a:Vector3=inner[0];var b:Vector3=inner[1];var h=float(p.bridge_height)*.001;var w=float(p.bridge_width)*.01;var z=float(p.bridge_curve)*.005
  var path=C.bezier(a,Vector3(a.x*w,ey+h,front+z),Vector3(b.x*w,ey+h,front+z),b,steps/3)
  if p.bridge_shape=='Straight':path=PackedVector3Array([a,b])
  if p.bridge_shape=='Keyhole':path=C.bezier(a,a+Vector3(.002,.009,z),b+Vector3(-.002,.009,z),b,steps/3)
  bridges.append(C.sweep(path,float(p.bridge_thickness)*.0005,bone,'Round',detail))
  if p.double_bridge:bridges.append(C.sweep(C.bezier(a+Vector3(0,.007,0),Vector3(a.x,ey+h+.012,front),Vector3(b.x,ey+h+.012,front),b+Vector3(0,.007,0),steps/3),float(p.bridge_thickness)*.0008,bone,'Round',detail))
  if p.brow_bar:accents.append(C.sweep(C.bezier(centers[0]+Vector3(-.025,.025,0),Vector3(-.02,ey+.027,front),Vector3(.02,ey+.027,front),centers[1]+Vector3(.025,.025,0),steps),.0012,bone,'Round',detail))
 var groups={'Bridge':bridges,'Accents':accents}
 for key in groups:
  if not parts.is_empty() and not key in parts:continue
  output[key]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return output

static func nose_pad(side:float,eye_y:float,fit:Dictionary,rim:PackedVector3Array,bone:int,detail:int)->ArrayMesh:
 # A rigid pad seats on its own nose wall, independently of frame depth.
 # The former fixed ellipsoid cut through the nose and did not follow the
 # fitted eyepiece. Fit its whole footprint, not merely its centre.
 var query=fit.get('visible_query',fit.query);var direction=Vector3(side*.65,0,.75).normalized();var target=Vector3(side*.009,eye_y-.007,float(fit.front)-.005)
 var hit:Dictionary=query.intersect_segment(target+direction*.05,target-direction*.035)
 if hit.is_empty():hit=query.intersect_segment(target+Vector3.BACK*.05,target-Vector3.BACK*.035)
 var contact:Vector3=hit.get('position',target);var normal:Vector3=hit.get('normal',direction).normalized()
 if normal.dot(direction)<0.:normal=-normal
 var up=(Vector3.UP-normal*normal.y).normalized();var right=up.cross(normal).normalized();var basis=Basis(right,up,normal).orthonormalized();var center=contact+normal*.00165
 var local=C.ellipsoid(Vector3.ZERO,Vector3(.0025,.0045,.0015),bone,detail);var arrays=local.surface_get_arrays(0);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var ids:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var samples=PackedVector3Array()
 for vertex in vertices:samples.append(center+basis*vertex)
 for i in range(0,ids.size(),3):
  var a:Vector3=center+basis*vertices[ids[i]];var b:Vector3=center+basis*vertices[ids[i+1]];var c:Vector3=center+basis*vertices[ids[i+2]]
  samples.append_array(PackedVector3Array([(a+b+c)/3.,(a+b)*.5,(b+c)*.5,(c+a)*.5]))
 var lift=0.
 for sample in samples:
  var surface:Dictionary=query.intersect_segment(sample+normal*.03,sample-normal*.03)
  if not surface.is_empty():lift=maxf(lift,.00015-(sample-surface.position).dot(normal))
 center+=normal*lift
 var pad=load('res://character_lab/scripts/accessories/rings.gd')._transform(local,Transform3D(basis,center))
 if rim.is_empty():
  # Explicitly removing both the single monocle's rim and lens leaves no
  # eyepiece/bridge. Keep the requested seated pad, not a stem into empty space.
  pad.set_meta('nose_pad_support',{'contact':contact,'normal':normal,'center':center,'rigid_lift':lift,'path':PackedVector3Array(),'connection':'skin_only_without_eyepiece'})
  return pad
 # Connect to the nearest actual retained rim/lens edge. This follows partial
 # rim coverage and remains in the existing independently editable Pads part.
 var end=center+normal*.0011;var anchor=rim[0];var distance_=INF
 for i in maxi(1,rim.size()-1):
  var a:Vector3=rim[i];var b:Vector3=rim[mini(i+1,rim.size()-1)];var edge=b-a;var point=a+edge*clampf((end-a).dot(edge)/maxf(edge.length_squared(),1.e-12),0.,1.);var d=point.distance_squared_to(end)
  if d<distance_:distance_=d;anchor=point
 var path=PackedVector3Array()
 for i in 9:
  var point=anchor.lerp(end,float(i)/8.);var push=0.
  for offset in [Vector3.ZERO,right*.00035,-right*.00035,up*.00035,-up*.00035]:
   var sample=point+offset;var surface:Dictionary=query.intersect_segment(sample+normal*.03,sample-normal*.03)
   if not surface.is_empty():push=maxf(push,.00045-(sample-surface.position).dot(normal))
  # The rim and pad endpoints are already fitted rigid supports. Keep the
  # connection exact while intermediate stations follow the nose clearance.
  if i>0 and i<8:point+=normal*push
  path.append(point)
 var mesh=C.merge([pad,C.sweep(path,.0003,bone,'Round',detail)])
 mesh.set_meta('nose_pad_support',{'contact':contact,'normal':normal,'center':center,'rigid_lift':lift,'rim_anchor':anchor,'pad_endpoint':end,'path':path,'connection':'retained_eyepiece'})
 return mesh

static func retaining_path(start:Vector3,end:Vector3,length_:float,query,clearance:float)->PackedVector3Array:
 var low=0.;var high=maxf(length_,.05);var target=maxf(length_,start.distance_to(end)*1.02);var path=PackedVector3Array()
 for iteration in 13:
  var drop=(low+high)*.5;path=C.bezier(start,start+Vector3(0,-drop,.012),end+Vector3(0,-drop,.012),end,48);var current=0.
  for i in range(1,path.size()):current+=path[i].distance_to(path[i-1])
  if current<target:low=drop
  else:high=drop
 # Project only penetrating segments outward; preserve the free-hanging arc.
 for i in range(1,path.size()-1):
  var point=path[i];var hit:Dictionary=query.intersect_segment(point+Vector3.BACK*.4,point-Vector3.BACK*.2)
  if not hit.is_empty():point.z=maxf(point.z,hit.position.z+clearance)
  path[i]=point
 return path

static func tip_mesh(path:PackedVector3Array,radius:float,bone:int,detail:int,profile_:String,taper:float)->ArrayMesh:
 var mesh=C.sweep(path,radius,bone,'Flat' if profile_=='Flat' else 'Round',detail)
 if profile_!='Tapered':return mesh
 var arrays=mesh.surface_get_arrays(0);var points:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
 for i in points.size():
  var best=INF;var center=path[0];var along=0.
  for j in path.size()-1:
   var segment=path[j+1]-path[j];var t=clampf((points[i]-path[j]).dot(segment)/maxf(segment.length_squared(),.00000001),0.,1.);var sample=path[j]+segment*t;var distance_=points[i].distance_squared_to(sample)
   if distance_<best:best=distance_;center=sample;along=(j+t)/(path.size()-1)
  points[i]=center+(points[i]-center)*(1.-taper*smoothstep(.15,1.,along))
 arrays[Mesh.ARRAY_VERTEX]=points;mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);var st=SurfaceTool.new();st.create_from(mesh,0);st.generate_normals();return st.commit()
