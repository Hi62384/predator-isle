extends RefCounted
const C=preload('res://character_lab/scripts/accessories/components.gd')
const R=preload('res://character_lab/scripts/accessories/rings.gd')
static func contour(p:Dictionary,scale_:float=1.)->PackedVector3Array:
 var rim=PackedVector3Array();var width=float(p.width)*.0005*scale_;var height=float(p.length)*.0005*scale_
 for i in 65:
  var a=TAU*i/64.;var x=cos(a);var y=sin(a);var shape=str(p.profile)
  if shape=='Rectangle':
   var exponent=lerpf(.12,.95,float(p.roundness));x=signf(x)*pow(absf(x),exponent);y=signf(y)*pow(absf(y),exponent)
  elif shape=='Diamond':x=signf(x)*pow(absf(x),1.7);y=signf(y)*pow(absf(y),1.7)
  elif shape=='Shield':
   x=signf(x)*pow(absf(x),.35)*(1.-.7*pow(maxf(0.,-y),1.4));y=signf(y)*pow(absf(y),.5)
  elif shape=='Flower':var radius=1.+.12*cos(a*6.);x*=radius;y*=radius
  # Roundness also modifies nonrectangular contours without changing their type.
  if shape!='Rectangle':x=lerpf(x,cos(a),float(p.roundness)*.3);y=lerpf(y,sin(a),float(p.roundness)*.3)
  rim.append(Vector3(x*width,y*height,0))
 return rim
static func surface_mesh(mesh:ArrayMesh,origin:Vector3,basis:Basis,normal:Vector3,query,clearance:float)->ArrayMesh:
 var arrays=mesh.surface_get_arrays(0);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
 for i in vertices.size():
  var local=vertices[i];var base=origin+basis*Vector3(local.x,local.y,0);var hit:Dictionary=query.intersect_segment(base+normal*.4,base-normal*.2)
  vertices[i]=hit.get('position',base)+normal*(clearance+local.z)
 arrays[Mesh.ARRAY_VERTEX]=vertices;var normals=PackedVector3Array();normals.resize(vertices.size());var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
 for i in range(0,indices.size(),3):
  var a=indices[i];var b=indices[i+1];var c=indices[i+2];var n=(vertices[c]-vertices[a]).cross(vertices[b]-vertices[a]);normals[a]+=n;normals[b]+=n;normals[c]+=n
 for i in normals.size():normals[i]=normals[i].normalized()
 arrays[Mesh.ARRAY_NORMAL]=normals;var final=ArrayMesh.new();final.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);load('res://character_lab/scripts/accessories/shell_lods.gd').propagate(mesh,final)
 return C.physical_uv(final)
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 var result={};var query=load('res://character_lab/scripts/accessories/neckwear.gd').outer_query(fit);var bone=int(fit.torso.bone);var detail=int(item.detail)
 for side in (['Left','Right'] if item.symmetrical else [item.side]):
  var p:Dictionary=item.parameters.duplicate();p.merge(item.side_parameters.get(side.to_lower(),{}),true);var sign_=1. if side=='Left' else -1.;var angle=deg_to_rad(float(p.angle))*sign_;var normal=Vector3(sin(angle),0,cos(angle));var tangent=Vector3.UP.cross(normal).normalized();var basis=Basis(tangent,Vector3.UP,normal)
  var origin:Vector3=fit.torso.hip.lerp(fit.neck_center,float(p.height)*.88);origin.x=sign_*float(p.offset)*.001;var clear=float(p.clearance)*.001;var depth=float(p.depth)*.001;var rim=contour(p);var groups={'Body':[],'Trim':[],'Ornament':[],'Fastener':[],'Flap':[]};var pouch=p.construction=='Pouch';var curvature=float(p.dome)*(.18 if p.construction=='Badge' else 1.)
  if parts.is_empty() or 'Body' in parts:
   var mesh=C.sheet(rim,Vector3.ZERO,depth,curvature*minf(float(p.width),float(p.length))*.00013,bone)
   # Place the entire closed volume in front of fitted backing, never sink its thickness into skin.
   mesh=R._transform(mesh,Transform3D(Basis.IDENTITY,Vector3(0,0,depth)))
   groups.Body.append(surface_mesh(mesh,origin,basis,normal,query,clear))
  if p.rim and (parts.is_empty() or 'Trim' in parts):
   var edge=rim.duplicate()
   for i in edge.size():edge[i].z=depth+.0005
   groups.Trim.append(surface_mesh(C.sweep(edge,float(p.rim_width)*.0005,bone,'Round',detail),origin,basis,normal,query,clear))
  if pouch and (parts.is_empty() or 'Flap' in parts):
   var rows=[];var h=float(p.length)*.001;var w=float(p.width)*.001
   for j in 13:
    var t=float(j)/12.;var row=[]
    for i in 17:
     var u=float(i)/16.-.5;row.append(Vector3(u*w*.94,h*.48-t*h*float(p.flap),depth+.0015+sin(t*PI)*float(p.fold)*.008+sin(u*PI)*.0006))
    rows.append(row)
   groups.Flap.append(surface_mesh(C.shell_grid(rows,.001,bone,false,true),origin,basis,normal,query,clear))
  if p.ornament and (parts.is_empty() or 'Ornament' in parts):
   var size_=float(p.ornament_size)*.001;var z=depth+curvature*minf(float(p.width),float(p.length))*.00013+.001;var mesh:ArrayMesh
   if p.ornament_profile=='Cabochon':z=maxf(z,size_*.2+.001)
   if p.ornament_profile=='Cabochon':mesh=C.ellipsoid(Vector3(0,0,z),Vector3(size_*.5,size_*.6,size_*.2),bone,detail)
   elif p.ornament_profile=='Bar':
    var path=PackedVector3Array([Vector3(-size_*.5,0,z),Vector3(size_*.5,0,z)]);mesh=C.strap(path,size_*.22,.001,bone,Vector3.UP)
   else:
    var star=PackedVector3Array()
    for i in 11:
     var a=PI*.5+TAU*i/10.;var radius=size_*(.5 if i%2==0 else .22);star.append(Vector3(cos(a)*radius,sin(a)*radius,z))
    mesh=C.sheet(star,Vector3(0,0,z),.0015,.002,bone)
   groups.Ornament.append(surface_mesh(mesh,origin,basis,normal,query,clear))
  if p.fastener and (parts.is_empty() or 'Fastener' in parts):
   var w=float(p.fastener_width)*.001
   if pouch:
    for x in [-w*.5,w*.5]:
     var path=PackedVector3Array([Vector3(x,float(p.length)*.0005-.015,0),Vector3(x,float(p.length)*.0005+.012,.003),Vector3(x,float(p.length)*.0005+.019,depth*.3),Vector3(x,float(p.length)*.0005,depth*.6)])
     groups.Fastener.append(surface_mesh(C.strap(path,.008,.0012,bone,Vector3.RIGHT),origin,basis,normal,query,clear))
   else:
    groups.Fastener.append(surface_mesh(C.sweep(PackedVector3Array([Vector3(-w*.5,0,-.001),Vector3(w*.5,0,-.001)]),.0006,bone,'Round',detail),origin,basis,normal,query,clear))
  for part in groups:
   if parts.is_empty() or part in parts:result[part+'_'+side]=C.merge(groups[part]) if not groups[part].is_empty() else null
 return result
