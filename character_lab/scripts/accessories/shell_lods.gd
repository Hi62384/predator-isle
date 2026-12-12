extends RefCounted
## Authored grid decimation: retain both shell skins and rebuild only boundary walls.
## No new vertices, attachment anchors, UVs, weights or close-up geometry.
static func key(point:Vector3)->Vector3i:return Vector3i((point/.000001).round())
static func lookup(points:PackedVector3Array)->Dictionary:
 var out={}
 for i in points.size():
  var k=key(points[i])
  if not out.has(k):out[k]=[]
  out[k].append(i)
 return out
static func index_at(table:Dictionary,point:Vector3,normals:PackedVector3Array,normal:Vector3)->int:
 var best=-1;var score=-INF
 for i in table.get(key(point),[]):
  var dot_=normals[i].dot(normal)
  if dot_>score:score=dot_;best=i
 return best
static func steps(count:int,stride:int)->Array:
 var out=[]
 for i in range(0,count-1,stride):out.append(i)
 out.append(count-1);return out
static func triangle(out:PackedInt32Array,a:int,b:int,c:int,points:PackedVector3Array)->void:
 if a<0 or b<0 or c<0 or a==b or b==c or a==c:return
 if (points[b]-points[a]).cross(points[c]-points[a]).length_squared()<1e-20:return
 out.append_array(PackedInt32Array([a,b,c]))
static func closed(indices:PackedInt32Array,points:PackedVector3Array)->bool:
 var ids={};var weld=PackedInt32Array()
 for point in points:
  var k=key(point)
  if not ids.has(k):ids[k]=ids.size()
  weld.append(ids[k])
 var edges={}
 for i in range(0,indices.size(),3):
  for k in 3:
   var a=weld[indices[i+k]];var b=weld[indices[i+(k+1)%3]];var edge=Vector2i(mini(a,b),maxi(a,b));edges[edge]=int(edges.get(edge,0))+1
 for count in edges.values():
  if count!=2:return false
 return not indices.is_empty()
static func build(grids:Array,front:Array,final:Array,thickness:float)->Dictionary:
 var result={};var fp:PackedVector3Array=front[Mesh.ARRAY_VERTEX];var fn:PackedVector3Array=front[Mesh.ARRAY_NORMAL];var points:PackedVector3Array=final[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=final[Mesh.ARRAY_NORMAL];var ft=lookup(fp);var table=lookup(points)
 for stride in [2,4]:
  var outer=PackedInt32Array();var inner={};var valid=true
  for grid in grids:
   var rows:Array=grid.rows;var js=steps(rows.size(),stride);var is_=steps(rows[0].size(),stride);var mapped={}
   for j in js:
    for i in is_:
     var point:Vector3=rows[j][i];var candidates:Array=ft.get(key(point),[])
     if candidates.is_empty():valid=false;continue
     var source=int(candidates[0]);var a=index_at(table,point,normals,fn[source]);var b=index_at(table,point-fn[source]*thickness,normals,-fn[source]);mapped[Vector2i(j,i)]=a;inner[a]=b
     if a<0 or b<0:valid=false
   if not valid:break
   for y in js.size()-1:
    for x in is_.size()-1:
     var a=int(mapped[Vector2i(js[y],is_[x])]);var b=int(mapped[Vector2i(js[y+1],is_[x])]);var c=int(mapped[Vector2i(js[y+1],is_[x+1])]);var d=int(mapped[Vector2i(js[y],is_[x+1])])
     if grid.get('reverse',false):triangle(outer,a,b,c,points);triangle(outer,a,c,d,points)
     else:triangle(outer,c,b,a,points);triangle(outer,d,c,a,points)
  if not valid or outer.is_empty():continue
  var indices=outer.duplicate();var edges={}
  for i in range(0,outer.size(),3):
   triangle(indices,inner[outer[i+2]],inner[outer[i+1]],inner[outer[i]],points)
   for k in 3:
    var a=int(outer[i+k]);var b=int(outer[i+(k+1)%3]);var ka=key(points[a]);var kb=key(points[b]);var edge=[ka,kb] if str(ka)<str(kb) else [kb,ka]
    if edges.has(edge):edges.erase(edge)
    else:edges[edge]=[a,b]
  for pair in edges.values():
   var a=int(pair[0]);var b=int(pair[1]);var ia=int(inner[a]);var ib=int(inner[b]);var wall=(points[b]-points[a]).cross(points[ia]-points[a]).normalized()
   var wa=index_at(table,points[a],normals,wall);var wb=index_at(table,points[b],normals,wall);var wia=index_at(table,points[ia],normals,wall);var wib=index_at(table,points[ib],normals,wall)
   triangle(indices,wa,wb,wib,points);triangle(indices,wa,wib,wia,points)
  # Reject incompatible joins rather than ship cracks or collapse shell thickness.
  if indices.size()<final[Mesh.ARRAY_INDEX].size()*.92 and closed(indices,points):result[1.5 if stride==2 else 4.0]=indices
 return result
static func propagate(source:ArrayMesh,result:ArrayMesh)->ArrayMesh:
 if source.has_meta('authored_shell_lods'):result.set_meta('authored_shell_lods',source.get_meta('authored_shell_lods'))
 return result
