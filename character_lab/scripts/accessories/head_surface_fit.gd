extends RefCounted
## Opt-in head contact for cloth and retaining straps. Fits the entire ribbon,
## not just its centre line; rigid/dangling accessories do not use this warper.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const Q=preload('res://character_lab/scripts/surface_query.gd')
static func context(fit:Dictionary)->Dictionary:
 var faces=PackedVector3Array()
 for arrays in fit.get('hair_arrays',[]):
  var points:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
  var ids:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var colors=arrays[Mesh.ARRAY_COLOR]
  for i in range(0,ids.size(),3):
   if colors!=null and colors.size()==points.size() and maxf(colors[ids[i]].a,maxf(colors[ids[i+1]].a,colors[ids[i+2]].a))<.1:continue
   for k in 3:faces.append(points[ids[i+k]])
 return {'skin':fit.get('visible_query',fit.query),'hair':Q.from_faces(faces) if not faces.is_empty() else null,'supports':[]}
static func front_hit(xy:Vector2,fit:Dictionary,ctx:Dictionary)->Dictionary:
 var best={}
 for dx in [0.,-.0005,.0005]:
  var hit:Dictionary=ctx.skin.intersect_segment(Vector3(xy.x+dx,xy.y,float(fit.front)+.30),Vector3(xy.x+dx,xy.y,float(fit.center.z)+.008))
  if not hit.is_empty() and (best.is_empty() or hit.position.z>best.position.z):best=hit
 return best
static func globe_front(xy:Vector2,fit:Dictionary,margin:float=0.)->float:
 var z=-INF
 for bounds:AABB in fit.get('eye_bounds',[]):
  var center=bounds.get_center();var radius=bounds.size*.5+Vector3.ONE*margin
  var q=pow((xy.x-center.x)/maxf(radius.x,.001),2.)+pow((xy.y-center.y)/maxf(radius.y,.001),2.)
  if q<1.:z=maxf(z,center.z+radius.z*sqrt(1.-q))
 return z
static func front_min(point:Vector3,fit:Dictionary,ctx:Dictionary,clearance:float,eyes:bool=false)->float:
 var hit=front_hit(Vector2(point.x,point.y),fit,ctx);var z=-INF
 if not hit.is_empty():z=float(hit.position.z)+clearance
 if eyes:z=maxf(z,globe_front(Vector2(point.x,point.y),fit,clearance))
 return z
static func radial_hit(point:Vector3,fit:Dictionary,ctx:Dictionary,hair:bool=true)->Dictionary:
 var origin=Vector3(fit.center.x,point.y,fit.center.z);var direction=(point-origin).normalized()
 if direction.length_squared()<.5:direction=Vector3.BACK
 var best={};var reach=maxf(.45,point.distance_to(origin)+.05)
 var queries=[ctx.skin,ctx.hair] if hair and ctx.hair!=null else [ctx.skin]
 queries.append_array(ctx.get('supports',[]))
 for query in queries:
  var hit:Dictionary=query.intersect_segment(origin+direction*reach,origin)
  if not hit.is_empty() and (best.is_empty() or (hit.position-origin).dot(direction)>(best.position-origin).dot(direction)):best=hit
 # Eyeballs are separate meshes. Skin-only rays through an eye opening hit
 # the deep socket, which made a band dip through the globe between brow rows.
 for bounds:AABB in fit.get('eye_bounds',[]):
  var center=bounds.get_center();var radii=(bounds.size*.5).max(Vector3.ONE*.001);var relative=(origin-center)/radii;var ray=direction/radii
  var qa=ray.dot(ray);var qb=2.*relative.dot(ray);var qc=relative.dot(relative)-1.;var discriminant=qb*qb-4.*qa*qc
  if discriminant<0.:continue
  var distance_=(-qb+sqrt(discriminant))/(2.*qa)
  if distance_>0. and (best.is_empty() or distance_>(best.position-origin).dot(direction)):best={'position':origin+direction*distance_}
 if not best.is_empty():
  best=best.duplicate();best.direction=direction
 return best
static func fit_radial(point:Vector3,fit:Dictionary,ctx:Dictionary,clearance:float,keep_outside:bool=false,hair:bool=true)->Vector3:
 var hit=radial_hit(point,fit,ctx,hair)
 if hit.is_empty():return point
 var fitted:Vector3=hit.position+hit.direction*clearance
 if keep_outside and (point-fitted).dot(hit.direction)>0.:return point
 return fitted
static func strap_path(a:Vector3,b:Vector3,fit:Dictionary,ctx:Dictionary,slope:float,steps:int)->PackedVector3Array:
 var center:Vector3=fit.center;var aa=atan2(a.x-center.x,a.z-center.z);var ab=atan2(b.x-center.x,b.z-center.z)
 while ab<=aa:ab+=TAU
 # Patch right edge to medial edge must traverse the back, never the face.
 if ab-aa<PI:ab+=TAU
 var path=PackedVector3Array()
 for i in steps+1:
  var t=float(i)/steps;var angle=lerpf(aa,ab,t);var direction=Vector3(sin(angle),0,cos(angle))
  var point=Vector3(center.x,lerpf(a.y,b.y,t)+sin(PI*t)*slope,center.z)+direction*.1
  point=fit_radial(point,fit,ctx,0.)
  # Endpoint blending precedes, never follows, full-width clearance fitting.
  if t<.12:point=a.lerp(point,smoothstep(0.,.12,t))
  elif t>.88:point=b.lerp(point,smoothstep(0.,.12,1.-t))
  path.append(point)
 return path
static func ribbon(path:PackedVector3Array,width:float,thickness:float,clearance:float,fit:Dictionary,ctx:Dictionary,bone:int,layer:float=0.,keep_shape:bool=false)->Dictionary:
 var across=maxi(4,ceili(width/.0025));var rows=[];var centerline=PackedVector3Array()
 for j in across+1:
  var row=PackedVector3Array()
  for i in path.size():
   var tangent=(path[mini(i+1,path.size()-1)]-path[maxi(0,i-1)]).normalized();var wide=(Vector3.UP-tangent*tangent.y).normalized()
   if wide.length_squared()<.1:
    var origin=Vector3(fit.center.x,path[i].y,fit.center.z);wide=(path[i]-origin).normalized().cross(tangent).normalized()
   var point=path[i]+wide*(float(j)/across-.5)*width
   var edge_keep=keep_shape or i==0 or i==path.size()-1
   var target=fit_radial(point,fit,ctx,clearance+thickness+layer,edge_keep)
   row.append(target)
  rows.append(row)
 rows=envelope(rows,clearance,thickness,fit,ctx,true,layer)
 for i in path.size():centerline.append(rows[across/2][i])
 var tangent=rows[across/2][1]-rows[across/2][0];var wide=rows[-1][0]-rows[0][0];var radial=rows[across/2][0]-Vector3(fit.center.x,rows[across/2][0].y,fit.center.z)
 var reverse=tangent.cross(wide).dot(radial)>0.
 return {'mesh':_radial_shell(rows,thickness,fit,bone,reverse),'path':centerline,'rows':rows}
static func envelope(rows:Array,clearance:float,thickness:float,fit:Dictionary,ctx:Dictionary,hair:bool=true,layer:float=0.)->Array:
 # Bound each surface cell against the actual support, not only its corners.
 # This catches narrow brows/hair edges between stations, before shell creation.
 for pass_ in 4:
  var delta=[];var largest=0.
  for row in rows:
   var values=PackedFloat32Array();values.resize(row.size());delta.append(values)
  for j in rows.size()-1:
   for i in rows[j].size()-1:
    for tri in [[[j,i],[j+1,i],[j+1,i+1]],[[j,i],[j+1,i+1],[j,i+1]]]:
     var a:Vector3=rows[tri[0][0]][tri[0][1]];var b:Vector3=rows[tri[1][0]][tri[1][1]];var c:Vector3=rows[tri[2][0]][tri[2][1]];var push=0.
     for depth in [0.,thickness*.5,thickness]:
      var aa=a-(a-Vector3(fit.center.x,a.y,fit.center.z)).normalized()*depth;var bb=b-(b-Vector3(fit.center.x,b.y,fit.center.z)).normalized()*depth;var cc=c-(c-Vector3(fit.center.x,c.y,fit.center.z)).normalized()*depth
      for sample in [(aa+bb+cc)/3.,(aa+bb)*.5,(bb+cc)*.5,(cc+aa)*.5,aa.lerp(bb,1./3.),aa.lerp(bb,2./3.),bb.lerp(cc,1./3.),bb.lerp(cc,2./3.),cc.lerp(aa,1./3.),cc.lerp(aa,2./3.)]:
       var hit=radial_hit(sample,fit,ctx,hair)
       if not hit.is_empty():push=maxf(push,clearance+thickness-depth+layer-(sample-hit.position).dot(hit.direction))
     if push>.00002:
      largest=maxf(largest,push)
      for corner in tri:delta[corner[0]][corner[1]]=maxf(delta[corner[0]][corner[1]],push+.0002)
  if largest<=.00002:break
  for j in rows.size():
   for i in rows[j].size():
    var origin=Vector3(fit.center.x,rows[j][i].y,fit.center.z);rows[j][i]+=(rows[j][i]-origin).normalized()*delta[j][i]
 return rows
static func _radial_shell(rows:Array,thickness:float,fit:Dictionary,bone:int,reverse:bool)->ArrayMesh:
 return radial_shell_grids([{'rows':rows,'reverse':reverse}],thickness,fit,bone)
static func radial_shell_grids(grids:Array,thickness:float,fit:Dictionary,bone:int,inner_positions:Dictionary={})->ArrayMesh:
 # Radial thickness keeps a fitted ray's angle/height. Normal extrusion can
 # cross a brow/hair discontinuity. Shared grid seams are welded before walls.
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
 for grid in grids:
  var rows:Array=grid.rows;var count:int=rows[0].size()
  for j in rows.size()-1:
   for i in count-1:
    var corners=[[j,i],[j+1,i],[j+1,i+1],[j,i],[j+1,i+1],[j,i+1]]
    if not grid.get('reverse',false):corners.reverse()
    for face in [0,3]:
     var a:Vector3=rows[corners[face][0]][corners[face][1]];var b:Vector3=rows[corners[face+1][0]][corners[face+1][1]];var c_:Vector3=rows[corners[face+2][0]][corners[face+2][1]]
     if (b-a).cross(c_-a).length_squared()<1.e-20:continue
     for k in range(face,face+3):
      var c=corners[k];C._vertex(st,rows[c[0]][c[1]],Vector2(float(c[1])/(count-1),float(c[0])/(rows.size()-1)),bone)
 st.generate_normals();st.index();var front=st.commit();var a=front.surface_get_arrays(0);var points:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var uvs:PackedVector2Array=a[Mesh.ARRAY_TEX_UV];var ids:PackedInt32Array=a[Mesh.ARRAY_INDEX];var inner=PackedVector3Array()
 for point in points:
  var origin=Vector3(fit.center.x,point.y,fit.center.z);inner.append(inner_positions.get(point,point-(point-origin).normalized()*thickness))
 var shell=SurfaceTool.new();shell.begin(Mesh.PRIMITIVE_TRIANGLES);shell.append_from(front,0,Transform3D.IDENTITY);shell.deindex()
 for i in range(0,ids.size(),3):
  for k in [2,1,0]:
   var index=ids[i+k];shell.set_normal(-normals[index]);C._vertex(shell,inner[index],uvs[index],bone)
 var welded={};var weld_ids=PackedInt32Array();var edges={}
 for point in points:
  var key=Vector3i((point/.000001).round())
  if not welded.has(key):welded[key]=welded.size()
  weld_ids.append(welded[key])
 for i in range(0,ids.size(),3):
  for k in 3:
   var x=ids[i+k];var y=ids[i+(k+1)%3];var key=Vector2i(mini(weld_ids[x],weld_ids[y]),maxi(weld_ids[x],weld_ids[y]))
   if edges.has(key):edges.erase(key)
   else:edges[key]=[x,y]
 for edge in edges.values():
  var x=int(edge[0]);var y=int(edge[1]);var ps=[points[x],points[y],inner[y],points[x],inner[y],inner[x]];var normal=(points[y]-points[x]).cross(inner[x]-points[x]).normalized()
  for point in ps:shell.set_normal(normal);C._vertex(shell,point,Vector2.ZERO,bone)
 shell.index();var mesh=shell.commit();mesh.set_meta('protected_thickness_shell',true);return mesh

static func rim_anchor(rim:PackedVector3Array,y:float,side:float)->Vector3:
 var best=rim[0];var found=false
 for i in rim.size()-1:
  var a=rim[i];var b=rim[i+1]
  if y<minf(a.y,b.y)-.000001 or y>maxf(a.y,b.y)+.000001:continue
  var point=a.lerp(b,clampf((y-a.y)/maxf(absf(b.y-a.y),.00000001)*(1. if b.y>=a.y else -1.),0.,1.))
  if not found or point.x*side>best.x*side:best=point;found=true
 if not found:
  var distance_=INF
  for point in rim:
   var d=absf(point.y-y)+maxf(0.,-point.x*side)*10.
   if d<distance_:distance_=d;best=point
 return best
