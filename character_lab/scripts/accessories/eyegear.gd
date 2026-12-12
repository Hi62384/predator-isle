extends RefCounted
## Fitted occlusive patches and open-aperture goggle housings. Shared components,
## independent materials and no body edits. Straps follow the current head shell.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const G=preload('res://character_lab/scripts/accessories/glasses.gd')
const H=preload('res://character_lab/scripts/accessories/head_surface_fit.gd')
static func contour(a:float,p:Dictionary)->Vector2:
 var xy=G.profile(a,'Rectangle' if p.profile=='Shield' else str(p.profile),float(p.roundness),1.)
 if p.profile=='Shield':xy.x*=1.+xy.y*.15;xy.y-=maxf(0.,-xy.y)*.12
 return xy
static func fit_front(points:PackedVector3Array,fit:Dictionary,clearance:float)->float:
 var query=fit.get('visible_query',fit.query);var z=-INF
 for point in points:
  var hit:Dictionary=query.intersect_segment(Vector3(point.x,point.y,float(fit.front)+.2),Vector3(point.x,point.y,float(fit.front)-.2))
  if not hit.is_empty():z=maxf(z,float(hit.position.z)+clearance)
 return maxf(z,float(fit.front)-.015+clearance)
static func patch_surface(rim:PackedVector3Array,center:Vector3,p:Dictionary,fit:Dictionary,ctx:Dictionary,bone:int)->Dictionary:
 var clearance=float(p.clearance)*.001;var thickness=float(p.thickness)*.001;var pad=float(p.padding_width)*.0005 if p.padding else 0.
 var support=clearance+thickness+pad+.0008;var zs=[];var average=0.;var count=0
 for point in rim:
  var z=H.front_min(point,fit,ctx,support,true);zs.append(z)
  if is_finite(z):average+=z;count+=1
 average=average/maxi(count,1) if count>0 else float(fit.front)+support
 for j in rim.size():rim[j].z=float(zs[j]) if is_finite(float(zs[j])) else average
 var front=H.front_min(center,fit,ctx,support,true);center.z=front if is_finite(front) else average
 var plane=Vector3(0,0,average)
 if p.construction=='Rigid':
  # A rigid cover keeps a fitted plane rather than inheriting the highest
  # nose/brow point as one flat, forward-floating disc.
  var xx=0.;var yy=0.;var xy=0.;var x=0.;var y=0.;var xz=0.;var yz=0.;var z=0.
  for point in rim:
   var dx=point.x-center.x;var dy=point.y-center.y;xx+=dx*dx;yy+=dy*dy;xy+=dx*dy;x+=dx;y+=dy;xz+=dx*point.z;yz+=dy*point.z;z+=point.z
  var matrix=Basis(Vector3(xx,xy,x),Vector3(xy,yy,y),Vector3(x,y,rim.size()))
  if absf(matrix.determinant())>1.e-12:plane=matrix.inverse()*Vector3(xz,yz,z)
 var rows=[];var bulge=float(p.curvature)*.001*(1.25 if p.construction=='Padded' else 1.);var raise=0.
 for band in range(13):
  var t=float(band)/12.;var row=PackedVector3Array()
  for j in rim.size():
   var point=center.lerp(rim[j],t)
   if p.construction=='Rigid':point.z=plane.z+plane.x*(point.x-center.x)+plane.y*(point.y-center.y)
   point.z+=bulge*(1.-t*t)
   if p.construction=='Cloth':point.z+=sin(TAU*j/(rim.size()-1)*7.+t*2.)*.0005*pow(t,3.)
   var minimum=H.front_min(point,fit,ctx,support,true)
   if is_finite(minimum):
    if p.construction=='Rigid':raise=maxf(raise,minimum-point.z)
    else:point.z=maxf(point.z,minimum)
   row.append(point)
  rows.append(row)
 if raise>0.:
  for row in rows:
   for j in row.size():row[j].z+=raise
 rim=rows[-1];center=rows[0][0]
 return {'mesh':C.shell_grid(rows,thickness,bone,true,false),'rim':rim,'center':center}
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var patch=item.family=='Eyepatch';var detail=int(item.detail);var steps=[24,40,56][detail];var bone=int(fit.head_binding);var out={};var pieces={};var p:Dictionary=item.parameters;var single=not patch and p.construction=='Single visor'
 var signs=[0.] if single else [-1.,1.] if (not patch or item.symmetrical) else [1. if item.side=='Left' else -1.]
 var strap_ends=[];var bridge_ends=[];var ctx=H.context(fit)
 for sign_ in signs:
  p=item.parameters.duplicate();p.merge(item.get('side_parameters',{}).get('left' if sign_>0. else 'right',{}),true)
  var center:Vector3=(fit.eyes[0]+fit.eyes[1])*.5 if single else fit.eyes[0 if sign_<0. else 1]
  var width=float(p.width)*.0005*(float(p.coverage) if patch else 1.);var height=float(p.height)*.0005*(float(p.coverage) if patch else 1.)
  if not patch and not single:center.x+=sign_*float(p.spacing)*.0005
  if single:width=maxf(width,absf(fit.eyes[1].x-fit.eyes[0].x)*.5+.018)
  var rim=PackedVector3Array()
  for j in steps+1:
   var xy=contour(TAU*j/steps,p);rim.append(Vector3(center.x+xy.x*width,center.y+xy.y*height,float(fit.front)))
  var contact=0.;var front=0.;pieces={};var suffix='' if single else '_Left' if sign_>0. else '_Right'
  if patch:
   var surface=patch_surface(rim,center,p,fit,ctx,bone);rim=surface.rim;center=surface.center;front=center.z;contact=front;pieces.Body=[surface.mesh]
  else:
   var fit_samples=rim.duplicate();fit_samples.append(center)
   contact=fit_front(fit_samples,fit,float(p.clearance)*.001+float(p.thickness)*.001+(float(p.padding_width)*.0005 if p.padding else 0.));front=contact+float(p.depth)*.001;center.z=front
   for j in rim.size():rim[j].z=front
   var rear=PackedVector3Array()
   for point in rim:rear.append(Vector3(point.x,point.y,contact))
   if p.get('ventilation',false):
    var housing=ventilated_housing(p,center,contact,front,width,height,sign_,bone,detail);pieces.Frame=[housing.frame,C.sweep(rim,float(p.rim_width)*.0005,bone,'Round',detail)];pieces.Vents=[housing.trim]
   else:pieces.Frame=[C.shell_grid([rear,rim],float(p.thickness)*.001,bone,true,true),C.sweep(rim,float(p.rim_width)*.0005,bone,'Round',detail)]
   pieces.Lenses=[C.sheet(rim,center, float(p.thickness)*.0005,float(p.curvature)*.001,bone)]
   bridge_ends.append(center+Vector3(-sign_*width,0,0))
  if p.padding:
   var pad=rim.duplicate()
   for j in pad.size():pad[j].z=(rim[j].z if patch else contact)-float(p.thickness)*.001
   pieces.Padding=[C.sweep(pad,float(p.padding_width)*.0005,bone,'Round',detail)]
  if p.edge_trim:pieces.Trim=[C.sweep(rim,float(p.edge_width)*.0005,bone,'Round',detail)]
  if patch:
   strap_ends.append([rim[0],rim[steps/2],suffix,p,rim])
  elif single:strap_ends.append([rim[0],rim[steps/2],'',p,rim])
  else:strap_ends.append([center+Vector3(sign_*width,0,-float(p.depth)*.0005),suffix])
  for part in pieces:
   if parts.is_empty() or part in parts:out[part+suffix]=C.merge(pieces[part])
  for optional in (['Padding','Trim'] if patch else ['Padding','Trim','Vents']):
   if not pieces.has(optional) and (parts.is_empty() or optional in parts):out[optional+suffix]=null
 p=item.parameters
 if not patch and not single:
  var a:Vector3=bridge_ends[0];var b:Vector3=bridge_ends[1]
  var path=C.bezier(a,a+Vector3(.006,float(p.bridge_height)*.001,0),b+Vector3(-.006,float(p.bridge_height)*.001,0),b,steps/3)
  if parts.is_empty() or 'Bridge' in parts:out.Bridge=C.sweep(path,float(p.rim_width)*.0005,bone,'Round',detail)
  # Start on the character's left outer eyepiece, travel around the back.
  strap_ends=[[strap_ends[1][0],strap_ends[0][0],'',p]]
 elif not patch and (parts.is_empty() or 'Bridge' in parts):out.Bridge=null
 for row in strap_ends:
  p=row[3];var suffix:String=row[2];var straps=[];var buckles=[]
  if p.straps:
   var offsets=[0.] if p.strap_layout=='Single' else [-float(p.strap_spacing)*.0005,float(p.strap_spacing)*.0005]
   for layer in offsets.size():
    var offset=float(offsets[layer]);var a:Vector3=row[0]+Vector3.UP*offset;var b:Vector3=row[1]+Vector3.UP*offset
    if row.size()>4:
     var bounds=AABB(row[4][0],Vector3.ZERO)
     for point in row[4]:bounds=bounds.expand(point)
     var y=clampf((row[0].y+row[1].y)*.5+offset,bounds.position.y+bounds.size.y*.13,bounds.end.y-bounds.size.y*.13)
     a=H.rim_anchor(row[4],y,1.);b=H.rim_anchor(row[4],y,-1.)
    var path=H.strap_path(a,b,fit,ctx,tan(deg_to_rad(float(p.strap_angle)))*.10,maxi(72,steps*2))
    # Every later band fits over earlier bands where they actually overlap,
    # rather than relying on spacing alone or coplanar crossing ribbons.
    var ribbon=H.ribbon(path,float(p.strap_width)*.001,float(p.strap_thickness)*.001,.0015,fit,ctx,bone)
    straps.append(ribbon.mesh);path=ribbon.path;ctx.supports.append(load('res://character_lab/scripts/surface_query.gd').from_faces(ribbon.mesh.get_faces()))
    if p.buckle:
     var at=path[path.size()/3];var tangent=(path[path.size()/3+1]-path[path.size()/3-1]).normalized();var side=tangent.cross(Vector3.UP).normalized();var size_=float(p.buckle_size)*.0005;var loop=PackedVector3Array()
     for j in 5:
      var corners=[Vector2(-1,-1),Vector2(1,-1),Vector2(1,1),Vector2(-1,1),Vector2(-1,-1)];loop.append(at+tangent*corners[j].x*size_+Vector3.UP*corners[j].y*float(p.strap_width)*.0006+side*.002)
     buckles.append(C.sweep(loop,.0008,bone,'Round',detail))
  if parts.is_empty() or 'Straps' in parts:out['Straps'+suffix]=C.merge(straps) if not straps.is_empty() else null
  if item.get('audit_contacts',false) and out.get('Straps'+suffix)!=null:
   var band_arrays=[]
   for band in straps:band_arrays.append(band.surface_get_arrays(0))
   out['Straps'+suffix].set_meta('retaining_band_arrays',band_arrays)
  if parts.is_empty() or 'Buckle' in parts:out['Buckle'+suffix]=C.merge(buckles) if not buckles.is_empty() else null
 return out

static func ventilated_housing(p:Dictionary,center:Vector3,contact:float,front:float,width:float,height:float,sign_:float,bone:int,detail:int)->Dictionary:
 var count=int(p.vent_count);var base=PI*.5 if p.vent_position=='Upper' or sign_==0. else 0. if sign_>0. else PI
 var span=deg_to_rad(float(p.vent_spread));var half=span/count*float(p.vent_width)*.005;var centers=[];var angles=[0.,TAU]
 for i in count:
  var angle=fposmod(base+(float(i)+.5)/count*span-span*.5,TAU);centers.append(angle);angles.append(fposmod(angle-half,TAU));angles.append(fposmod(angle+half,TAU))
 for i in [24,40,56][detail]:angles.append(TAU*i/[24,40,56][detail])
 angles.sort();var unique=[]
 for angle in angles:
  if unique.is_empty() or absf(angle-float(unique[-1]))>.000001:unique.append(angle)
 var depth=front-contact;var low=contact+depth*(1.-float(p.vent_depth)*.01)*.5;var high=front-depth*(1.-float(p.vent_depth)*.01)*.5
 var grids=[];var trims=[];var holes=[]
 for i in unique.size()-1:
  var a=float(unique[i]);var b=float(unique[i+1]);var middle=(a+b)*.5;var hole=false
  for angle in centers:
   if absf(wrapf(middle-float(angle),-PI,PI))<half:hole=true;break
  var qa=contour(fposmod(a,TAU),p);var qb=contour(fposmod(b,TAU),p)
  for interval in ([[contact,low],[high,front]] if hole else [[contact,low],[low,high],[high,front]]):
   var rows=[]
   for z in interval:rows.append(PackedVector3Array([Vector3(center.x+qa.x*width,center.y+qa.y*height,z),Vector3(center.x+qb.x*width,center.y+qb.y*height,z)]))
   grids.append({'rows':rows,'reverse':true})
 for angle in centers:
  var qa=contour(float(angle)-half,p);var qb=contour(float(angle)+half,p);var qc=contour(float(angle),p)
  var a=Vector3(center.x+qa.x*width,center.y+qa.y*height,low);var b=Vector3(center.x+qb.x*width,center.y+qb.y*height,low);var c=Vector3(b.x,b.y,high);var d=Vector3(a.x,a.y,high)
  var radius=minf(.00045,minf(a.distance_to(b),high-low)*.12);trims.append(C.sweep(PackedVector3Array([a,b,c,d,a]),radius,bone,'Round',detail));holes.append(Vector3(center.x+qc.x*width,center.y+qc.y*height,(low+high)*.5))
 return {'frame':C.shell_grids(grids,float(p.thickness)*.001,bone),'trim':C.merge(trims),'openings':holes}
