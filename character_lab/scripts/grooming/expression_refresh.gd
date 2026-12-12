extends RefCounted
## Recover expression targets for groom nodes created during a shape preview.
## Immutable snapshots in, replacement meshes out; no scene access on the worker.
static func prepare(records:Array,body:ArrayMesh)->Array:
 var results=[];var G=load('res://character_lab/scripts/grooming/groom_builder.gd')
 for record in records:
  var actions=G._root_expression_shapes(record.arrays,body,record.refs,record.weights,record.follow_all)
  var mesh=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
  for name_ in actions.names:mesh.add_blend_shape(name_)
  mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,record.arrays,actions.shapes,record.lods,Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,record.material)
  var bases=[]
  for shape in actions.shapes:
   var output:Array=shape.duplicate();var points:PackedVector3Array=shape[Mesh.ARRAY_VERTEX].duplicate();var normals:PackedVector3Array=shape[Mesh.ARRAY_NORMAL].duplicate()
   for i in points.size():
    points[i]+=record.base[Mesh.ARRAY_VERTEX][i]-record.arrays[Mesh.ARRAY_VERTEX][i]
    normals[i]=(normals[i]+record.base[Mesh.ARRAY_NORMAL][i]-record.arrays[Mesh.ARRAY_NORMAL][i]).normalized()
   output[Mesh.ARRAY_VERTEX]=points;output[Mesh.ARRAY_NORMAL]=normals;bases.append(output)
  results.append({'id':record.id,'rid':record.rid,'mesh':mesh,'base_shapes':bases})
 return results
