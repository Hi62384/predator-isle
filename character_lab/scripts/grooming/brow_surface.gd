extends RefCounted
## Bounded linear tessellation preserves the authored UV pattern; surface fitting
## supplies curvature instead of letting broad transparent triangles cut skin.
static func subdivide(geometry:Dictionary,passes:int=2)->Dictionary:
 var arrays:Array=geometry.arrays;var roots:PackedVector3Array=geometry.roots
 for pass_ in passes:
  var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV];var colors:PackedColorArray=arrays[Mesh.ARRAY_COLOR];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var out=PackedInt32Array();var edges={}
  for f in range(0,indices.size(),3):
   var corners=[int(indices[f]),int(indices[f+1]),int(indices[f+2])];var mids=[]
   for k in 3:
    var a=int(corners[k]);var b=int(corners[(k+1)%3]);var key=Vector2i(mini(a,b),maxi(a,b))
    if not edges.has(key):
     edges[key]=vertices.size();vertices.append((vertices[a]+vertices[b])*.5);uv.append((uv[a]+uv[b])*.5);colors.append(colors[a].lerp(colors[b],.5));roots.append((roots[a]+roots[b])*.5)
    mids.append(int(edges[key]))
   out.append_array(PackedInt32Array([corners[0],mids[0],mids[2],mids[0],corners[1],mids[1],mids[2],mids[1],corners[2],mids[0],mids[1],mids[2]]))
  arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_TEX_UV]=uv;arrays[Mesh.ARRAY_COLOR]=colors;arrays[Mesh.ARRAY_INDEX]=out
 arrays[Mesh.ARRAY_NORMAL]=load('res://character_lab/scripts/grooming/hair_mesh_layers.gd').normals(arrays[Mesh.ARRAY_VERTEX],arrays[Mesh.ARRAY_INDEX]);geometry.arrays=arrays;geometry.roots=roots;return geometry
static func fit(arrays:Array,roots:PackedVector3Array)->Dictionary:
 var bounds=AABB(roots[0],Vector3.ZERO)
 for point in roots:bounds=bounds.expand(point)
 bounds=bounds.grow(.035);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var local=PackedInt32Array()
 for f in range(0,indices.size(),3):
  if _triangle_overlaps(bounds,vertices[indices[f]],vertices[indices[f+1]],vertices[indices[f+2]]):local.append_array(indices.slice(f,f+3))
 var surface=arrays.duplicate();surface[Mesh.ARRAY_INDEX]=local;var query=load('res://character_lab/scripts/surface_query.gd').for_arrays(surface,hash([vertices,local]));var refs=[];var weights=[]
 for point in roots:
  var hit:Dictionary=query.intersect_segment(point+Vector3(0,0,.045),point-Vector3(0,0,.045))
  if hit.is_empty():refs.append(PackedInt32Array());weights.append(PackedFloat32Array());continue
  var anchor=load('res://character_lab/scripts/markings/paint_layers.gd').anchor(surface,hit);refs.append(PackedInt32Array(anchor.refs));weights.append(PackedFloat32Array(anchor.weights))
 return {'refs':refs,'weights':weights,'surface_hash':hash([arrays[Mesh.ARRAY_VERTEX],arrays[Mesh.ARRAY_INDEX]])}

static func patch_indices(vertices:PackedVector3Array,indices:PackedInt32Array,points:PackedVector3Array)->PackedInt32Array:
 var bounds=AABB(points[0],Vector3.ZERO)
 for p in points:bounds=bounds.expand(p)
 bounds=bounds.grow(.045);var selected=PackedInt32Array()
 for f in range(0,indices.size(),3):
  if _triangle_overlaps(bounds,vertices[indices[f]],vertices[indices[f+1]],vertices[indices[f+2]]):selected.append_array(indices.slice(f,f+3))
 return selected
static func clear_surface(vertices:PackedVector3Array,indices:PackedInt32Array,points:PackedVector3Array,selected:Dictionary)->void:
 if indices.is_empty() or selected.is_empty():return
 var arrays=[];arrays.resize(Mesh.ARRAY_MAX);arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_INDEX]=indices
 var query=load('res://character_lab/scripts/surface_query.gd').for_arrays(arrays,hash([vertices,indices]))
 for i in selected:
  var hit=load('res://character_lab/scripts/surface_query.gd').project(query,points[i],Vector3.BACK,.045)
  if hit.is_empty():continue
  # Retain the authored arch/width in the face plane. Follow the current skin
  # depth with millimetre clearance, not a large floating global offset.
  points[i].z=hit.position.z+.0012/maxf(.4,hit.normal.z)

static func _triangle_overlaps(bounds:AABB,a:Vector3,b:Vector3,c:Vector3)->bool:
 # A coarse triangle may cross the complete brow patch with all three corners
 # outside it. Vertex-containment alone drops that visible skin from fitting.
 var low=a.min(b).min(c);var high=a.max(b).max(c);var end=bounds.end
 return low.x<=end.x and high.x>=bounds.position.x and low.y<=end.y and high.y>=bounds.position.y and low.z<=end.z and high.z>=bounds.position.z

static func project_root(query,point:Vector3,reach:float=.06)->Dictionary:
 # The underside of the supraorbital ridge is steep but still valid skin.
 # The generic .25-facing threshold left four medial roots completely
 # unbound at the exposed -8 mm brow-height endpoint.
 var hit=load('res://character_lab/scripts/surface_query.gd').project(query,point,Vector3.BACK,reach)
 if not hit.is_empty():return hit
 hit=query.intersect_segment(point+Vector3.BACK*reach,point-Vector3.BACK*reach)
 if hit.is_empty() or hit.normal.z<=.025:return {}
 return hit
