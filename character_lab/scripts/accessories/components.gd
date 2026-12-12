extends RefCounted
## Shared swept profiles and closed thin surfaces, not family-specific model copies.
static func sweep(path:PackedVector3Array,radius:float,bone:int,profile:String='Round',detail:int=2,flat_ratio:float=.45)->ArrayMesh:
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
 if path.size()<2:return st.commit()
 var sides=8 if profile=='Squared' else [6,8,10][clampi(detail,0,2)];var rings=[];var distance_=0.;var lengths=[];var closed=path[0].is_equal_approx(path[-1]);var stations=path.size()-1 if closed else path.size()
 for i in path.size():
  if i>0:distance_+=path[i].distance_to(path[i-1])
  lengths.append(distance_)
  # Closed paths have one duplicated station, not two independent ends.
  # One-sided tangents produced different uncapped rings and a visible slit.
  if closed and i==stations:rings.append(rings[0]);continue
  var before=(i-1+stations)%stations if closed else maxi(0,i-1);var after=(i+1)%stations if closed else mini(i+1,path.size()-1)
  var tangent=(path[after]-path[before]).normalized()
  var axis=Vector3.UP if absf(tangent.dot(Vector3.UP))<.9 else Vector3.RIGHT
  var x=tangent.cross(axis).normalized();var y=tangent.cross(x).normalized();var ring=[]
  for j in sides:
   var angle=TAU*j/sides;var cx=cos(angle);var cy=sin(angle)
   if profile=='Squared':cx=signf(cx)*pow(absf(cx),.3);cy=signf(cy)*pow(absf(cy),.3)
   if profile=='Flat':cy*=clampf(flat_ratio,.04,1.)
   ring.append(path[i]+(x*cx+y*cy)*radius)
  rings.append(ring)
 for i in range(path.size()-1):
  for j in sides:
   var k=(j+1)%sides
   var points=[rings[i][j],rings[i+1][j],rings[i][k],rings[i][k],rings[i+1][j],rings[i+1][k]]
   var tex=[Vector2(float(j)/sides,lengths[i]*20),Vector2(float(j)/sides,lengths[i+1]*20),Vector2(float(j+1)/sides,lengths[i]*20),Vector2(float(j+1)/sides,lengths[i]*20),Vector2(float(j)/sides,lengths[i+1]*20),Vector2(float(j+1)/sides,lengths[i+1]*20)]
   for k2 in 6:_vertex(st,points[k2],tex[k2],bone)
 for end in ([] if closed else [0,path.size()-1]):
  for j in sides:
   var k=(j+1)%sides
   var triangle=[path[end],rings[end][j],rings[end][k]] if end==0 else [path[end],rings[end][k],rings[end][j]]
   for point in triangle:_vertex(st,point,Vector2.ZERO,bone)
 st.generate_normals();st.index();return st.commit()
static func sheet(rim:PackedVector3Array,center:Vector3,thickness:float,bulge:float,bone:int)->ArrayMesh:
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
 if rim.size()<4:return st.commit()
 var lo=Vector2(INF,INF);var hi=Vector2(-INF,-INF)
 for p in rim:lo=lo.min(Vector2(p.x,p.y));hi=hi.max(Vector2(p.x,p.y))
 var size_=(hi-lo).max(Vector2.ONE*.0001)
 var rings=[]
 for t in [0.,.5,1.]:
  var row=[]
  for p in rim:row.append(center.lerp(p,t)+Vector3(0,0,bulge*(1.-t*t)))
  rings.append(row)
 for back in [false,true]:
  var offset=Vector3(0,0,-thickness if back else 0.)
  for band in 2:
   for j in range(rim.size()-1):
    var pts=[rings[band][j],rings[band+1][j+1],rings[band+1][j],rings[band][j],rings[band][j+1],rings[band+1][j+1]]
    if band==0:pts=pts.slice(0,3)
    if back:pts.reverse()
    for p in pts:_vertex(st,p+offset,(Vector2(p.x,p.y)-lo)/size_,bone)
 for j in range(rim.size()-1):
  var a=rim[j];var b=rim[j+1];var z=Vector3(0,0,-thickness)
  for p in [a,b,b+z,a,b+z,a+z]:_vertex(st,p,(Vector2(p.x,p.y)-lo)/size_,bone)
 st.generate_normals();st.index();return st.commit()
static func ellipsoid(center:Vector3,radius:Vector3,bone:int,detail:int=2)->ArrayMesh:
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES);var cols=[12,16,24][clampi(detail,0,2)];var rows=cols/2
 for j in rows:
  for i in cols:
   for corner in [[0,0],[1,1],[1,0],[0,0],[0,1],[1,1]]:
    var uv=Vector2(float(i+corner[0])/cols,float(j+corner[1])/rows);var a=uv.x*TAU;var b=uv.y*PI;var n=Vector3(cos(a)*sin(b),cos(b),sin(a)*sin(b));_vertex(st,center+n*radius,uv,bone)
 st.generate_normals();st.index();return st.commit()
static func bezier(a:Vector3,b:Vector3,c:Vector3,d:Vector3,steps:int)->PackedVector3Array:
 var out=PackedVector3Array()
 for i in steps+1:
  var t=float(i)/steps;var u=1.-t;out.append(a*u*u*u+b*3.*u*u*t+c*3.*u*t*t+d*t*t*t)
 return out
static func merge(meshes:Array)->ArrayMesh:
 if meshes.size()==1:return meshes[0]
 var protected_shell=false
 for mesh in meshes:
  if mesh is ArrayMesh and mesh.get_meta('protected_thickness_shell',false):protected_shell=true
 var contains_authored=false
 for mesh in meshes:
  if mesh is ArrayMesh and not mesh.get_meta('authored_shell_lods',{}).is_empty():contains_authored=true;break
 if not contains_authored:
  var simple=SurfaceTool.new();simple.begin(Mesh.PRIMITIVE_TRIANGLES)
  for mesh in meshes:
   if mesh is ArrayMesh and mesh.get_surface_count()>0:simple.append_from(mesh,0,Transform3D.IDENTITY)
  simple.index();var merged=simple.commit()
  if protected_shell:merged.set_meta('protected_thickness_shell',true)
  return merged
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES);var has_authored=false;var source_points=PackedVector3Array();var levels={1.5:PackedInt32Array(),4.0:PackedInt32Array()};var offset=0
 for mesh in meshes:
  if mesh is ArrayMesh and mesh.get_surface_count()>0:
   var arrays=mesh.surface_get_arrays(0);st.append_from(mesh,0,Transform3D.IDENTITY);var authored:Dictionary=mesh.get_meta('authored_shell_lods',{});has_authored=has_authored or not authored.is_empty();source_points.append_array(arrays[Mesh.ARRAY_VERTEX])
   for level in levels:
    var indices:PackedInt32Array=authored.get(level,arrays[Mesh.ARRAY_INDEX]);var shifted=indices.duplicate()
    for i in shifted.size():shifted[i]+=offset
    levels[level].append_array(shifted)
   offset+=arrays[Mesh.ARRAY_VERTEX].size()
 if not has_authored:st.index()
 var result=st.commit()
 if protected_shell:result.set_meta('protected_thickness_shell',true)
 if has_authored and result.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]==source_points:result.set_meta('authored_shell_lods',levels)
 return result
static func _vertex(st:SurfaceTool,p:Vector3,uv:Vector2,bone:int)->void:
 st.set_uv(uv);st.set_bones(PackedInt32Array([bone,0,0,0]));st.set_weights(PackedFloat32Array([1.,0.,0.,0.]));st.add_vertex(p)

static func shell_grid(rows:Array,thickness:float,bone:int,closed_u:bool=true,reverse:bool=false)->ArrayMesh:
 return shell_grids([{'rows':rows,'reverse':reverse}],thickness,bone)

static func shell_grids(grids:Array,thickness:float,bone:int)->ArrayMesh:
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
 for grid in grids:
  var rows:Array=grid.rows;var reverse=bool(grid.get('reverse',false))
  if rows.size()<2 or rows[0].size()<2:continue
  var cols:int=rows[0].size()
  for j in rows.size()-1:
   for i in cols-1:
    var corners=[[j,i],[j+1,i],[j+1,i+1],[j,i],[j+1,i+1],[j,i+1]]
    if not reverse:corners.reverse()
    for face in [0,3]:
     var a:Vector3=rows[corners[face][0]][corners[face][1]];var b:Vector3=rows[corners[face+1][0]][corners[face+1][1]];var c_:Vector3=rows[corners[face+2][0]][corners[face+2][1]]
     if (b-a).cross(c_-a).length_squared()<.00000000000000000001:continue
     for index in range(face,face+3):
      var c=corners[index];_vertex(st,rows[c[0]][c[1]],Vector2(float(c[1])/(cols-1),float(c[0])/(rows.size()-1)),bone)
 st.generate_normals();st.index();var front=st.commit();var arrays=front.surface_get_arrays(0);var verts:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var uvs:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV];var ids:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
 # UV seam duplicates must share the offset normal even for one closed grid.
 # Otherwise its inner shell separates where UV wraps, despite welded outer points.
 if not grids.is_empty():
  var shared_normals={}
  for i in verts.size():
   var key=Vector3i((verts[i]/.000001).round());shared_normals[key]=shared_normals.get(key,Vector3.ZERO)+normals[i]
  for i in verts.size():normals[i]=shared_normals[Vector3i((verts[i]/.000001).round())].normalized()
  arrays[Mesh.ARRAY_NORMAL]=normals;front=ArrayMesh.new();front.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
 var shell=SurfaceTool.new();shell.begin(Mesh.PRIMITIVE_TRIANGLES);shell.append_from(front,0,Transform3D.IDENTITY);shell.deindex()
 for i in range(0,ids.size(),3):
  for k in [2,1,0]:
   var id=ids[i+k];shell.set_normal(-normals[id]);_vertex(shell,verts[id]-normals[id]*thickness,uvs[id],bone)
 # Seal the open boundaries; thickness stays behind the visible outer skin.
 var edges={};var welded={};var weld_ids=PackedInt32Array()
 for point in verts:
  var key=Vector3i((point/.000001).round())
  if not welded.has(key):welded[key]=welded.size()
  weld_ids.append(welded[key])
 for i in range(0,ids.size(),3):
  for k in 3:
   var a=ids[i+k];var b=ids[i+(k+1)%3];var key=Vector2i(mini(weld_ids[a],weld_ids[b]),maxi(weld_ids[a],weld_ids[b]))
   if edges.has(key):edges.erase(key)
   else:edges[key]=[a,b]
 for pair in edges.values():
  var a=int(pair[0]);var b=int(pair[1]);var pa=verts[a];var pb=verts[b];var qa=pa-normals[a]*thickness;var qb=pb-normals[b]*thickness
  var normal=(pb-pa).cross(qa-pa).normalized()
  for point in [pa,pb,qb,pa,qb,qa]:shell.set_normal(normal);_vertex(shell,point,Vector2.ZERO,bone)
 shell.index();var result=shell.commit();result.set_meta('authored_shell_lods',load('res://character_lab/scripts/accessories/shell_lods.gd').build(grids,arrays,result.surface_get_arrays(0),thickness));return result

static func tangent_arrays(arrays:Array)->void:
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var ts=PackedVector3Array();var bs=PackedVector3Array();ts.resize(vertices.size());bs.resize(vertices.size())
 for i in range(0,indices.size(),3):
  var a=indices[i];var b=indices[i+1];var c=indices[i+2];var e1=vertices[b]-vertices[a];var e2=vertices[c]-vertices[a];var u1=uv[b]-uv[a];var u2=uv[c]-uv[a];var det=u1.x*u2.y-u1.y*u2.x
  if absf(det)<.00000001:continue
  var t=(e1*u2.y-e2*u1.y)/det;var bit=(e2*u1.x-e1*u2.x)/det
  for index in [a,b,c]:ts[index]+=t;bs[index]+=bit
 var tangents=PackedFloat32Array();tangents.resize(vertices.size()*4)
 for i in vertices.size():
  var n=normals[i].normalized();var t=(ts[i]-n*n.dot(ts[i])).normalized()
  if t.length_squared()<.1:t=n.cross(Vector3.UP if absf(n.y)<.9 else Vector3.RIGHT).normalized()
  tangents[i*4]=t.x;tangents[i*4+1]=t.y;tangents[i*4+2]=t.z;tangents[i*4+3]=-1. if n.cross(t).dot(bs[i])<0. else 1.
 arrays[Mesh.ARRAY_TANGENT]=tangents

static func chain(path:PackedVector3Array,link_size:float,wire:float,bone:int,detail:int=1,closed:bool=true)->ArrayMesh:
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
 if path.size()<2:return st.commit()
 var lengths=PackedFloat32Array([0.]);var total=0.
 for i in range(1,path.size()):total+=path[i].distance_to(path[i-1]);lengths.append(total)
 var count=clampi(int(total/maxf(link_size*.72,.001)),3,160);var index=1;var steps=[8,10,14][clampi(detail,0,2)];var radius=minf(wire,link_size*.15)
 # One CPU-side surface, not hundreds of transient mesh RIDs per chain.
 for i in count:
  var distance_=total*(float(i)/count if closed else float(i)/maxi(count-1,1))
  while index<path.size()-1 and lengths[index]<distance_:index+=1
  var t=(distance_-lengths[index-1])/maxf(lengths[index]-lengths[index-1],.000001);var center=path[index-1].lerp(path[index],t);var tangent=(path[index]-path[index-1]).normalized();var x=tangent.cross(Vector3.UP if absf(tangent.y)<.9 else Vector3.RIGHT).normalized();var y=tangent.cross(x).normalized();var radial=x if i%2 else y;var rings=[];var normals=[]
  for j in steps+1:
   var a=TAU*j/steps;var point=center+tangent*cos(a)*link_size*.5+radial*sin(a)*link_size*.32;var along=(-tangent*sin(a)+radial*cos(a)*.64).normalized();var cross=along.cross(tangent.cross(radial)).normalized();var second=along.cross(cross).normalized();var ring=[];var nr=[]
   for k in 6:
    var angle=TAU*k/6.;var normal=cross*cos(angle)+second*sin(angle);ring.append(point+normal*radius);nr.append(normal)
   rings.append(ring);normals.append(nr)
  for j in steps:
   for k in 6:
    var next=(k+1)%6
    for corner in [[j,k],[j+1,k],[j,next],[j,next],[j+1,k],[j+1,next]]:
     st.set_normal(normals[corner[0]][corner[1]]);_vertex(st,rings[corner[0]][corner[1]],Vector2(float(corner[1])/6.,float(corner[0])/steps),bone)
 st.index();return st.commit()

static func strap(path:PackedVector3Array,width:float,thickness:float,bone:int,up:Vector3=Vector3.UP)->ArrayMesh:
 ## A rectangular band whose width follows the supplied surface direction.
 ## Unlike a generic flattened tube, head straps are broad vertically and thin
 ## radially, so increasing width does not push a thick block off the scalp.
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
 if path.size()<2:return st.commit()
 var rows=[];var lengths=[0.];var corners=[Vector2(-1,-1),Vector2(1,-1),Vector2(1,1),Vector2(-1,1)]
 for i in path.size():
  var tangent=(path[mini(i+1,path.size()-1)]-path[maxi(i-1,0)]).normalized();var wide=(up-tangent*tangent.dot(up)).normalized()
  if wide.length_squared()<.1:wide=tangent.cross(Vector3.BACK).normalized()
  var normal=tangent.cross(wide).normalized();var row=[]
  for c in corners:row.append(path[i]+wide*c.x*width*.5+normal*c.y*thickness*.5)
  rows.append(row)
  if i>0:lengths.append(lengths[-1]+path[i].distance_to(path[i-1]))
 for i in path.size()-1:
  for j in 4:
   var k=(j+1)%4
   for pair in [[i,j],[i+1,j],[i,k],[i,k],[i+1,j],[i+1,k]]:_vertex(st,rows[pair[0]][pair[1]],Vector2(float(pair[1])/4.,lengths[pair[0]]*20.),bone)
 for e in [0,path.size()-1]:
  var ids=[0,1,2,0,2,3] if e==0 else [2,1,0,3,2,0]
  for i in ids:_vertex(st,rows[e][i],Vector2.ZERO,bone)
 st.generate_normals();st.index();return st.commit()

static func physical_uv(mesh:ArrayMesh,tile_meters:float=.016)->ArrayMesh:
 ## Keep material weave at a physical density across broad caps and narrow ties.
 ## The two existing UV axes are retained, only their metric scale changes.
 if mesh==null or mesh.get_surface_count()==0:return mesh
 var a=mesh.surface_get_arrays(0);var points:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV];var ids:PackedInt32Array=a[Mesh.ARRAY_INDEX];var metric=Vector2.ZERO;var area_sum=0.
 for f in range(0,ids.size(),3):
  var i=ids[f];var j=ids[f+1];var k=ids[f+2];var x=points[j]-points[i];var y=points[k]-points[i];var u=uv[j]-uv[i];var v=uv[k]-uv[i];var det=u.x*v.y-u.y*v.x;var area=x.cross(y).length()
  if absf(det)<.000000001 or area<.0000000001:continue
  metric+=Vector2(((x*v.y-y*u.y)/det).length(),((y*u.x-x*v.x)/det).length())*area;area_sum+=area
 if area_sum<=0.:return mesh
 metric/=area_sum*maxf(tile_meters,.001)
 for i in uv.size():uv[i]*=metric
 a[Mesh.ARRAY_TEX_UV]=uv;var result=ArrayMesh.new();result.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
 if mesh.get_meta('protected_thickness_shell',false):result.set_meta('protected_thickness_shell',true)
 return load('res://character_lab/scripts/accessories/shell_lods.gd').propagate(mesh,result)
