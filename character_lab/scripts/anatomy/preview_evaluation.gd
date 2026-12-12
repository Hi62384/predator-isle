extends RefCounted
## Exact retained-stage utilities. No sampled/extrapolated anatomy or saved data.
static func canonical_dependency(values:Dictionary)->Dictionary:
 var out=values.duplicate()
 for key in ['_height_m','_shoulder_cm','height_scale','overall_scale','arm_length','neck_length','frame_breadth','_sculpt_layers']:out.erase(key)
 out['_physical_mode']=values.has('_height_m')
 return out
static func complete_tangents(prepared:Dictionary)->Dictionary:
 if not prepared.get('deferred_body_tangents',false):return prepared
 var out=prepared.duplicate();out.surfaces=prepared.surfaces.duplicate()
 var arrays:Array=prepared.surfaces.Body.duplicate();var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
 var st=SurfaceTool.new();st.create_from(mesh,0);st.generate_tangents();arrays[Mesh.ARRAY_TANGENT]=st.commit_to_arrays()[Mesh.ARRAY_TANGENT]
 out.surfaces.Body=arrays;out.deferred_body_tangents=false
 return out
static func face_selection(values:Dictionary,previous:Dictionary,fields)->PackedInt32Array:
 var allowed=['nose_extrude','nose_extrude_falloff','nose_tip_height'];var changed=false
 var keys=values.keys()
 for key in previous:
  if not values.has(key):keys.append(key)
 for key in keys:
  if values.get(key,0.)==previous.get(key,0.):continue
  if key not in allowed:return PackedInt32Array()
  changed=true
 if not changed:return PackedInt32Array()
 return PackedInt32Array(fields.nose_projection_support.keys())
static func recompose_face(source:PackedVector3Array,rest:PackedVector3Array,previous:PackedVector3Array,values:Dictionary,old_values:Dictionary,fields)->PackedVector3Array:
 var selected=face_selection(values,old_values,fields)
 if selected.is_empty():return fields.apply(source,rest,values)
 # Restrict the large pointwise pass; merge only the independently authored
 # nasal support. Coupled eye/lip results outside it are never substituted.
 var affected:PackedInt32Array=fields.affected_vertices;fields.affected_vertices=selected
 var candidate:PackedVector3Array=fields.apply(source,rest,values);fields.affected_vertices=affected
 var out=previous.duplicate()
 for i in selected:out[i]=candidate[i]
 return out
static func proxy_data(api,key:String)->Dictionary:
 var cache_key=key+'@preview'
 if api._proxy_expression_reference_cache.has(cache_key):return api._proxy_expression_reference_cache[cache_key]
 var row:Dictionary=api.metadata.meshes[key];var refs0=PackedInt32Array();var refs1=PackedInt32Array();var refs2=PackedInt32Array();var direct=PackedInt32Array();var weights=PackedVector3Array();var offsets=PackedVector3Array()
 for i in row.refs.size():
  var r:Array=row.refs[i];var w=Vector3(row.weights[i][0],row.weights[i][1],row.weights[i][2]);refs0.append(int(r[0]));refs1.append(int(r[1]));refs2.append(int(r[2]));weights.append(w)
  var d=-1
  if w==Vector3.RIGHT:d=int(r[0])
  elif w==Vector3.UP:d=int(r[1])
  elif w==Vector3(0.,0.,1.):d=int(r[2])
  direct.append(d);offsets.append(Vector3(row.offsets[i][0],row.offsets[i][1],row.offsets[i][2]))
 var out=api._proxy_expression_references(key).duplicate();out.merge({'r0':refs0,'r1':refs1,'r2':refs2,'direct':direct,'weights':weights,'offsets':offsets});api._proxy_expression_reference_cache[cache_key]=out;return out
static func proxy_vertices(api,key:String,source:PackedVector3Array,vertices:PackedVector3Array,selected:Dictionary,tissues:PackedFloat32Array,values:Dictionary,factors:Dictionary)->PackedVector3Array:
 var data=proxy_data(api,key);var r0:PackedInt32Array=data.r0;var r1:PackedInt32Array=data.r1;var r2:PackedInt32Array=data.r2;var direct:PackedInt32Array=data.direct;var weights:PackedVector3Array=data.weights;var offsets:PackedVector3Array=data.offsets
 var references:PackedVector3Array=data.positions;var arms:PackedFloat32Array=data.arm_weights;var body=key=='Body';var eyes=key=='Eyes';var eye_scale=Vector3(clampf(float(values.get('eye_scale',1.)),.65,1.5),clampf(float(values.get('eye_scale',1.)),.65,1.5),1.);var physical=not factors.is_empty()
 var fat:float=float(values.get('_curves',{}).get('torso',{}).get('fat',0.));var soft:PackedFloat32Array=api.muscle_soft_values
 for i in selected:
  var w:Vector3=weights[i];var p:Vector3=source[direct[i]] if direct[i]>=0 else source[r0[i]]*w.x+source[r1[i]]*w.y+source[r2[i]]*w.z
  var offset:Vector3=offsets[i]
  if body:
   var amount:float=tissues[r0[i]]*w.x+tissues[r1[i]]*w.y+tissues[r2[i]]*w.z
   if amount==0.:vertices[i]=p;continue
   if fat>0. and i*4+3<soft.size():offset=offset.lerp(Vector3(soft[i*4],soft[i*4+1],soft[i*4+2]),clampf(fat*soft[i*4+3]*.95,0.,.95))
   offset*=amount
  elif eyes:offset*=eye_scale
  if physical and offset.length_squared()>1.e-18:offset=api.physical_dimensions.transform_offset(offset,references[i],arms[i],factors)
  vertices[i]=p+offset
 return vertices
static var plan_cache:Dictionary={}
static func support_plan(api,previous:Dictionary,attachments:Dictionary,detail:Dictionary,values:Dictionary,coarse_attachments:Dictionary={})->Dictionary:
 if previous.is_empty() or int(previous.get('quality',4))>=2:return {}
 # Coarse sculpt retains its existing exact two-ring path. Fine sculpt is
 # supported below; no authored deltas are erased or downsampled.
 if api.Sculpt.enabled(values.get('_sculpt_layers',{})):return {}
 var key=hash([previous.visible_indices,previous.get('garment_indices',{}),attachments,detail,coarse_attachments])
 if plan_cache.has(key):return plan_cache[key]
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');D.initialize();var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');K.initialize()
 var required:Dictionary=load('res://character_lab/scripts/sculpt/dense_refiner.gd').evaluation_support(previous,attachments,detail).duplicate();var normal_dense:Dictionary=previous.get('garment_indices',{}).duplicate();var sums:Dictionary=K.local_sum(detail)
 var fine_normals={}
 for w in sums:
  for i in K.duplicates[w]:normal_dense[int(i)]=true
 for face in K.local_faces(sums):
  for corner in 3:fine_normals[int(K.data.normal_vertex_map[int(K.data.indices[face+corner])])]=true
 for w in fine_normals:
  for face in K.incident[w]:
   for corner in 3:required[int(K.data.indices[face+corner])]=true
 var body=coarse_attachments.duplicate();var targets={}
 for i in required:
  for ref in D.refs[i]:body[int(ref)]=true
 for i in normal_dense:
  for ref in D.refs[i]:targets[int(ref)]=true
 var topology:Dictionary=api.expression_surface_normals.topology(api.preview_meshes.Body,api.metadata.meshes.Body.normal_vertex_map)
 var normal_groups={}
 for i in targets:normal_groups[int(topology.groups[i])]=true
 for w in normal_groups:
  for i in topology.members[w]:targets[int(i)]=true
  for face in topology.incident[w]:
   for corner in 3:body[int(topology.indices[face+corner])]=true
 for i in api.lip_contact.cache_indices:body[int(i)]=true
 for i in api.lip_contact.translation_weights:body[int(i)]=true
 var out={'key':key,'body':body,'normals':targets,'normal_dense':normal_dense,'dense':required,'fine_sums':sums,'normal_groups':normal_groups}
 if plan_cache.size()>=6:plan_cache.erase(plan_cache.keys()[0])
 plan_cache[key]=out;return out
static func supported_normals(api,vertices:PackedVector3Array,previous:PackedVector3Array,plan:Dictionary,changed=null)->Dictionary:
 var data:Dictionary=api.expression_surface_normals.topology(api.preview_meshes.Body,api.metadata.meshes.Body.normal_vertex_map);var out=previous.duplicate();var touched=PackedInt32Array();var faces={}
 var groups:Dictionary=plan.normal_groups
 if changed!=null:
  groups={};var source_groups={}
  for i in changed:source_groups[int(data.groups[i])]=true
  for w in source_groups:
   for face in data.incident[w]:
    for corner in 3:
     var neighbor=int(data.groups[int(data.indices[face+corner])])
     if plan.normal_groups.has(neighbor):groups[neighbor]=true
 for w in groups:
  var total=Vector3.ZERO
  for face in data.incident[w]:
   if not faces.has(face):
    var a:int=data.indices[face];var b:int=data.indices[face+1];var c:int=data.indices[face+2];faces[face]=(vertices[c]-vertices[a]).cross(vertices[b]-vertices[a])
   total+=faces[face]
  var normal=total.normalized()
  for i in data.members[w]:
   if normal!=previous[i]:out[i]=normal;touched.append(i)
 return {'normals':out,'indices':touched}
static func complete_authoring(api,values:Dictionary,prepared:Dictionary)->Dictionary:
 if prepared.get('partial_body_authoring',false):return api.compute_preview(values,{},4)
 return complete_tangents(prepared)
static func transform_dependency(values:Dictionary)->Array:
 var core:Dictionary=values.get('_curves',{}).get('torso',{}).get('core',{});var out=[]
 for key in ['_height_m','_shoulder_cm','height_scale','overall_scale','arm_length','neck_length','frame_breadth']:out.append(values.get(key,null))
 for key in ['leg_length','leg_separation','shoulder_separation']:out.append(core.get(key,0.))
 return out
static func local_physical(api,source:PackedVector3Array,values:Dictionary)->Dictionary:
 var cache:Dictionary=api.source_transform_cache
 if cache.is_empty() or cache.get('staged',PackedVector3Array()).size()!=source.size() or transform_dependency(values)!=transform_dependency(api.canonical_values_cache):return {}
 var changed={};var staged:PackedVector3Array=cache.staged.duplicate()
 for i in source.size():
  if source[i]!=api.canonical_source_cache[i]:changed[i]=true;staged[i]+=source[i]-api.canonical_source_cache[i]
 var f:Dictionary=api.physical_dimensions.offset_factors(values,staged)
 if f!=cache.factors:return {}
 var selected=changed.duplicate()
 for ids in api.physical_dimensions.anchors.values():
  for i in ids:
   if staged[int(i)]!=cache.staged[int(i)]:return {}
   selected[int(i)]=true
 var candidate:PackedVector3Array=api.physical_dimensions.apply(staged,values,f,selected)
 candidate=api.physical_dimensions.apply_leg_length(candidate,values)
 candidate=api.region_fields.apply_spacing(candidate,api.source_base,values)
 var output:PackedVector3Array=cache.output.duplicate();var floor_:float=float(cache.get('floor',0.))
 for i in changed:output[i]=candidate[i]-Vector3(0.,floor_,0.)
 return {'staged':staged,'factors':f,'output':output,'floor':floor_}
static func stream_eyes(node:MeshInstance3D,arrays:Array)->bool:
 if not node.get_meta('appearance_eye_stream_ready',false) or node.mesh.get_blend_shape_count()!=0 or node.mesh.get_surface_count()!=2:return false
 if int(node.get_meta('appearance_eye_vertex_count',-1))!=arrays[Mesh.ARRAY_VERTEX].size():return false
 # Native packing preserves exact normal/tangent encoding. The materialized
 # pair stays installed; only its identical-layout vertex buffers are updated.
 var raw=ArrayMesh.new();raw.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,[],{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE)
 var encoded:Dictionary=RenderingServer.mesh_get_surface(raw.get_rid(),0)
 if not encoded.has('vertex_data') or (encoded.vertex_data as PackedByteArray).is_empty():return false
 for surface in node.mesh.get_surface_count():node.mesh.surface_update_vertex_region(surface,0,encoded.vertex_data)
 node.custom_aabb=raw.get_aabb()
 node.set_meta('appearance_eye_source',raw)
 load('res://character_lab/scripts/sculpt/dense_surface.gd').invalidate_skin_cache(node)
 return true
