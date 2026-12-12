extends RefCounted
## Topology-preserving, index-only preview simplification. Existing authoring
## vertices and UVs survive untouched. Built once per visible cut topology.
static func build(points:PackedVector3Array,indices:PackedInt32Array,weld:Array,extra_locked:Dictionary={})->Dictionary:
 var faces=[];var incident={};var aliases={};var edges={};var locked=extra_locked.duplicate();var parent={}
 for i in indices:
  var w=int(weld[i]);parent[w]=w
  if not aliases.has(w):aliases[w]={};incident[w]={}
  aliases[w][int(i)]=true
 for f in range(0,indices.size(),3):
  var tri=Vector3i(int(weld[indices[f]]),int(weld[indices[f+1]]),int(weld[indices[f+2]]));var id=faces.size();faces.append(tri)
  for k in 3:
   var a=tri[k];var b=tri[(k+1)%3];incident[a][id]=true;var edge=Vector2i(mini(a,b),maxi(a,b));edges[edge]=int(edges.get(edge,0))+1
 for w in aliases:
  if aliases[w].size()>1:locked[w]=true
 for edge in edges:
  if edges[edge]!=2:locked[edge.x]=true;locked[edge.y]=true
 var positions={};var representatives={}
 for w in aliases:representatives[w]=int(aliases[w].keys()[0]);positions[w]=points[representatives[w]]
 var count=faces.size();var result={}
 for setting in [[2.,6800],[1.,3400]]:
  var target=int(setting[1]);var progress=true
  while count>target and progress:
   progress=false;var candidates=[];var found={}
   for triangle in faces:
    if triangle.x<0:continue
    for k in 3:
     var a:int=triangle[k];var b:int=triangle[(k+1)%3]
     if locked.has(a) or locked.has(b):continue
     var edge=Vector2i(mini(a,b),maxi(a,b))
     if found.has(edge):continue
     found[edge]=true;candidates.append([positions[a].distance_squared_to(positions[b]),edge.x,edge.y])
   candidates.sort_custom(func(a,b):return a[0]<b[0])
   var changed={}
   for candidate in candidates:
    if count<=target:break
    var a=int(candidate[1]);var b=int(candidate[2])
    if changed.has(a) or changed.has(b) or parent[a]!=a or parent[b]!=b:continue
    var na=_neighbors(a,faces,incident);var nb=_neighbors(b,faces,incident);var common=[]
    for n in na:if nb.has(n):common.append(n)
    # Closed manifold link condition: the two endpoints share exactly the
    # opposite vertices of their two incident edge faces. No handle collapse.
    var shared=[]
    for f in incident[a]:
     var t:Vector3i=faces[f]
     if t.x==b or t.y==b or t.z==b:shared.append(f)
    if common.size()!=2 or shared.size()!=2:continue
    var safe=true
    for f in incident[a]:
     if f in shared:continue
     var t:Vector3i=faces[f];var old=(positions[t.y]-positions[t.x]).cross(positions[t.z]-positions[t.x]);var next=t
     for k in 3:if next[k]==a:next[k]=b
     var normal=(positions[next.y]-positions[next.x]).cross(positions[next.z]-positions[next.x])
     if normal.length_squared()<1.e-18 or old.normalized().dot(normal.normalized())<.2:safe=false;break
    if not safe:continue
    for f in incident[a].keys():
     var old:Vector3i=faces[f]
     for k in 3:incident[old[k]].erase(f)
     var next=old
     for k in 3:if next[k]==a:next[k]=b
     if next.x==next.y or next.y==next.z or next.z==next.x:faces[f]=Vector3i(-1,-1,-1);count-=1
     else:
      faces[f]=next
      for k in 3:incident[next[k]][f]=true
    parent[a]=b;changed[a]=true;changed[b]=true
    for n in na:changed[n]=true
    for n in nb:changed[n]=true
    progress=true
  var output=PackedInt32Array()
  for face in faces.size():
   if faces[face].x<0:continue
   for k in 3:
    var old=int(indices[face*3+k]);var w=int(weld[old]);var root=w
    while parent[root]!=root:root=int(parent[root])
    output.append(old if root==w else int(representatives[root]))
  if output.size()<indices.size():result[float(setting[0])]=output
 return result
static func _neighbors(vertex:int,faces:Array,incident:Dictionary)->Dictionary:
 var out={}
 for f in incident[vertex]:
  var t:Vector3i=faces[f]
  for k in 3:if t[k]!=vertex:out[t[k]]=true
 return out
