extends RefCounted
## Opt-in smoothing for continuous curved extrusions. Flat panels and deliberate
## chamfer creases are retained; geometry, UV islands and winding are unchanged.
static func smooth_curves(mesh:Mesh,max_angle_degrees:float=30.0)->ArrayMesh:
 var result=ArrayMesh.new();var limit=cos(deg_to_rad(max_angle_degrees))
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var vertices:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var groups={}
  for i in vertices.size():
   var v=vertices[i];var key="%d,%d,%d"%[roundi(v.x*10000000),roundi(v.y*10000000),roundi(v.z*10000000)]
   if not groups.has(key):groups[key]=[]
   groups[key].append(i)
  var output=normals.duplicate()
  for indices in groups.values():
   for i in indices:
    var sum=Vector3.ZERO;var unique=[]
    for j in indices:
     var n=normals[j]
     if normals[i].dot(n)<limit:continue
     var found=false
     for other in unique:
      if other.dot(n)>.999999:found=true;break
     if not found:unique.append(n);sum+=n
    if sum.length_squared()>.1:output[i]=sum.normalized()
  a[Mesh.ARRAY_NORMAL]=output
  # Regenerate tangent frames using the preserved UVs and new normals.
  var temporary=ArrayMesh.new();temporary.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
  var st=SurfaceTool.new();st.create_from(temporary,0);st.generate_tangents();st.commit(result)
  result.surface_set_material(surface,mesh.surface_get_material(surface))
 return result
