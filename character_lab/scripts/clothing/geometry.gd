extends RefCounted
## Immutable authored UV/topology; exact dense-triangle roots, absolute refits.
const D=preload('res://character_lab/scripts/sculpt/dense_surface.gd')
const K=preload('res://character_lab/scripts/sculpt/dense_detail_kernel.gd')
const GloveFit=preload('res://character_lab/scripts/clothing/glove_fit.gd')
static var layouts={}
static var canonical=PackedVector3Array()
static var hashes={}

static func layout(slot:String,style_id:String,source:Array)->Dictionary:
 var key=slot+':'+style_id
 if layouts.has(key):return layouts[key]
 var path='res://character_lab/assets/clothing/'+slot+'_'+style_id+'.json'
 if not FileAccess.file_exists(path):return {}
 var data=JSON.parse_string(FileAccess.get_file_as_string(path))
 if not data is Dictionary or int(data.get('version',0))!=1:return {}
 if hashes.is_empty():hashes={'surface_sha256':FileAccess.get_sha256('res://character_lab/assets/anatomy/muscle_surface.res'),'dense_sha256':FileAccess.get_sha256('res://character_lab/assets/anatomy/dense_stencils.json')}
 for field in hashes:
  if data.get(field,'')!=hashes[field]:push_warning('Clothing authoring data is stale: '+key);return {}
 if int(data.dense_vertices)!=source[Mesh.ARRAY_VERTEX].size():return {}
 K.initialize()
 if canonical.is_empty():
  for point in K.data.vertices:canonical.append(Vector3(point[0],point[1],point[2]))
 var result={'slot':slot,'style_id':style_id,'uv_layout_version':int(data.uv_layout_version),'components':[],'evaluation_dependencies':{}}
 for authored in data.components:
  var refs:Array=authored.refs;var weights:Array=authored.weights;var uv=PackedVector2Array();var bones=PackedInt32Array();var skin_weights=PackedFloat32Array();var reverse={};var offsets=PackedVector3Array();var coefficients=PackedVector3Array();var edge_lengths=PackedVector2Array();var direct_roots=PackedInt32Array()
  for i in refs.size():
   uv.append(Vector2(authored.uv[i][0],authored.uv[i][1]));offsets.append(Vector3(authored.offsets[i][0],authored.offsets[i][1],authored.offsets[i][2]));coefficients.append(Vector3(authored.coefficients[i][0],authored.coefficients[i][1],authored.coefficients[i][2]))
   var direct=-1
   if absf(offsets[i].x)+absf(offsets[i].y)<=1.e-9:
    for j in 3:
     if float(weights[i][j])==1. and float(weights[i][(j+1)%3])==0. and float(weights[i][(j+2)%3])==0.:direct=int(refs[i][j]);break
   direct_roots.append(direct)
   var totals={}
   for j in 3:
    var index=int(refs[i][j]);var weight=float(weights[i][j])
    if not reverse.has(index):reverse[index]=[]
    reverse[index].append(i);result.evaluation_dependencies[index]=true
    # Ordinary fittings read only these three exact root positions/normals;
    # PreviewEvaluation separately retains the upstream normal support. Gloves
    # additionally recompute posed source triangle normals and need this halo.
    if slot=='gloves':
     for face in K.incident[int(K.data.normal_vertex_map[index])]:
      for corner in 3:result.evaluation_dependencies[int(K.data.indices[face+corner])]=true
    for k in 4:
     var bone=int(source[Mesh.ARRAY_BONES][index*4+k]);totals[bone]=float(totals.get(bone,0.))+float(source[Mesh.ARRAY_WEIGHTS][index*4+k])*weight
   var keys=totals.keys();keys.sort_custom(func(a,b):return totals[a]>totals[b]);var total=0.
   for j in mini(4,keys.size()):total+=float(totals[keys[j]])
   for j in 4:bones.append(int(keys[j]) if j<keys.size() else 0);skin_weights.append(float(totals[keys[j]])/maxf(total,.000001) if j<keys.size() else 0.)
   var e1=canonical[int(refs[i][1])]-canonical[int(refs[i][0])];var e2=canonical[int(refs[i][2])]-canonical[int(refs[i][0])]
   edge_lengths.append(Vector2(maxf(e1.length(),1.e-8),maxf(e1.cross(e2).length()/maxf(e1.length(),1.e-8),1.e-8)))
  var arrays=[];arrays.resize(Mesh.ARRAY_MAX);arrays[Mesh.ARRAY_TEX_UV]=uv;arrays[Mesh.ARRAY_BONES]=bones;arrays[Mesh.ARRAY_WEIGHTS]=skin_weights;arrays[Mesh.ARRAY_INDEX]=PackedInt32Array(authored.indices)
  var normal_map=PackedInt32Array(authored.normal_map);var incident={};var duplicates={}
  for i in normal_map.size():
   var weld=int(normal_map[i])
   if not duplicates.has(weld):duplicates[weld]=[];incident[weld]=[]
   duplicates[weld].append(i)
  for at in range(0,arrays[Mesh.ARRAY_INDEX].size(),3):
   for corner in 3:
    var weld=int(normal_map[arrays[Mesh.ARRAY_INDEX][at+corner]])
    if not at in incident[weld]:incident[weld].append(at)
  var mean_x=0.
  for i in refs.size():
   for j in 3:mean_x+=canonical[int(refs[i][j])].x*float(weights[i][j])
  result.components.append({'side':signf(mean_x),'component_id':str(authored.id),'role':str(authored.role),'kind':str(authored.kind),'arrays':arrays,'refs':refs,'weights':weights,'offsets':offsets,'coefficients':coefficients,'edge_lengths':edge_lengths,'reverse':reverse,'normal_map':normal_map,'incident':incident,'duplicates':duplicates,'direct_roots':direct_roots})
 if slot=='gloves' and not GloveFit.extend_dependencies(result):return {}
 layouts[key]=result;return result

static func instantiate(component:Dictionary,node:MeshInstance3D,source:Array,item:Dictionary,slot:String,glove_fit:Dictionary={})->Dictionary:
 var result=component.duplicate();result.arrays=component.arrays.duplicate();result.arrays[Mesh.ARRAY_VERTEX]=PackedVector3Array();result.arrays[Mesh.ARRAY_VERTEX].resize(component.refs.size());result.arrays[Mesh.ARRAY_NORMAL]=PackedVector3Array();result.arrays[Mesh.ARRAY_NORMAL].resize(component.refs.size());result.node=node;result.bounds=AABB();result.mesh_revision=0;result.slot=slot;result.item=item
 if slot=='gloves':GloveFit.bind(result,glove_fit)
 evaluate(result,source,{})
 var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,result.arrays,[],{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);node.mesh=mesh;node.custom_aabb=result.bounds
 return result

static func _point(component:Dictionary,source:Array,i:int)->Vector3:
 var points:PackedVector3Array=source[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=source[Mesh.ARRAY_NORMAL];var r=component.refs[i];var w=component.weights[i];var root=Vector3.ZERO;var normal=Vector3.ZERO
 for j in 3:root+=points[int(r[j])]*float(w[j]);normal+=normals[int(r[j])]*float(w[j])
 normal=normal.normalized()
 if normal.length_squared()<.5:normal=(points[int(r[2])]-points[int(r[0])]).cross(points[int(r[1])]-points[int(r[0])]).normalized()
 var off:Vector3=component.offsets[i];var point=root+normal*off.z
 # Most garment vertices are exact normal-offset skin shells. Constructing a
 # tangent frame and measuring two edges for those zero tangential offsets is
 # redundant; retain the full transport only for authored construction detail.
 if absf(off.x)+absf(off.y)>1.e-9:
  var e1=points[int(r[1])]-points[int(r[0])];var e2=points[int(r[2])]-points[int(r[0])];var tangent=e1-normal*e1.dot(normal)
  if tangent.length_squared()<1.e-20:tangent=normal.cross(Vector3.UP if absf(normal.y)<.99 else Vector3.RIGHT)
  tangent=tangent.normalized();var bitangent=normal.cross(tangent)
  var sx=clampf(e1.length()/component.edge_lengths[i].x,.65,1.65);var sy=clampf(e1.cross(e2).length()/maxf(e1.length(),1.e-8)/component.edge_lengths[i].y,.65,1.65)
  if component.kind=='rigid_detail':sx=1.;sy=1.
  point+=tangent*off.x*sx+bitangent*off.y*sy
 var fit:Dictionary=component.item.fit;var coeff:Vector3=component.coefficients[i];var thickness=.0036+float(fit.get('thickness',.35))*.003
 var ease=float(fit.get('ease',.35));var extra=0.
 match component.slot:
  'top':extra=coeff.x*ease*.017+coeff.y*float(fit.get('sleeve_volume',0.))*.014
  'pants':extra=coeff.x*ease*.009+coeff.y*float(fit.get('leg_volume',.3))*.022
  'gloves':extra=coeff.x*ease*.0015+coeff.y*float(fit.get('cuff',.25))*.007;thickness=.0012+float(fit.get('thickness',.35))*.0018
  'shoes':extra=coeff.x*ease*.005;point.y-=coeff.z*float(fit.get('sole',.35))*.012
 point+=normal*(thickness+extra)
 # Each leg keeps its allotted half of the medial gap. This is an inward-only
 # shell contact transport; outer leg volume and every painted vertex remain.
 if component.slot=='pants' and root.y<1.0 and root.y>.22 and point.x*root.x>=0. and absf(point.x)<absf(root.x):
  var inward=absf(root.x)-absf(point.x);var room=maxf(absf(root.x)-.0008,1.e-7)
  point.x=signf(root.x)*(absf(root.x)-room*(1.-exp(-inward/room)))
 return GloveFit.point(component,i,root,point) if component.slot=='gloves' else point

static func evaluate(component:Dictionary,source:Array,selected:Dictionary)->Dictionary:
 var started=Time.get_ticks_usec();var full=selected.is_empty();var points:PackedVector3Array=component.arrays[Mesh.ARRAY_VERTEX];var touched={}
 var direct:PackedInt32Array=component.direct_roots;var source_points:PackedVector3Array=source[Mesh.ARRAY_VERTEX];var source_normals:PackedVector3Array=source[Mesh.ARRAY_NORMAL];var offsets:PackedVector3Array=component.offsets;var slot:String=component.slot
 var fit_key=hash(component.item.fit)
 if component.get('distance_fit_key',-1)!=fit_key:
  var distances=PackedFloat64Array();distances.resize(points.size());var fit:Dictionary=component.item.fit;var thickness=.0012+float(fit.get('thickness',.35))*.0018 if slot=='gloves' else .0036+float(fit.get('thickness',.35))*.003;var ease=float(fit.get('ease',.35));var first=0.;var second=0.
  match slot:
   'top':first=ease*.017;second=float(fit.get('sleeve_volume',0.))*.014
   'pants':first=ease*.009;second=float(fit.get('leg_volume',.3))*.022
   'gloves':first=ease*.0015;second=float(fit.get('cuff',.25))*.007
   'shoes':first=ease*.005
  for i in points.size():var coeff:Vector3=component.coefficients[i];distances[i]=thickness+coeff.x*first+coeff.y*second
  component.fit_distances=distances;component.distance_fit_key=fit_key
 var distances:PackedFloat64Array=component.fit_distances;var glove:Dictionary=component.get('glove_fit',{});var glove_points:PackedVector3Array=glove.get('points',PackedVector3Array());var glove_normals:PackedVector3Array=glove.get('normals',PackedVector3Array());var inverses:Array=component.get('glove_inverse',[]);var shoe_drop=float(component.item.fit.get('sole',.35))*.012
 var corridor_limits:PackedFloat64Array=glove.get('corridor_limits',PackedFloat64Array())
 for index in range(points.size()) if full else selected.keys():
  var root_index:int=direct[index];var point:Vector3
  if root_index<0:point=_point(component,source,int(index))
  else:
   var root=source_points[root_index];var normal=source_normals[root_index].normalized()
   if normal.length_squared()<.5:points[index]=_point(component,source,int(index));touched[int(index)]=true;continue
   point=root+normal*offsets[index].z;point+=normal*distances[index]
   if slot=='pants' and root.y<1.0 and root.y>.22 and point.x*root.x>=0. and absf(point.x)<absf(root.x):
    var inward=absf(root.x)-absf(point.x);var room=maxf(absf(root.x)-.0008,1.e-7);point.x=signf(root.x)*(absf(root.x)-room*(1.-exp(-inward/room)))
   elif slot=='shoes':point.y-=component.coefficients[index].z*shoe_drop
   elif slot=='gloves' and not glove.is_empty() and glove_normals[root_index].length_squared()>=.1:point=inverses[index]*(glove_points[root_index]+glove_normals[root_index].normalized()*GloveFit.distance(point.distance_to(root),corridor_limits[root_index] if not corridor_limits.is_empty() else INF))
  points[index]=point;touched[int(index)]=true
 var points_done=Time.get_ticks_usec();component.arrays[Mesh.ARRAY_VERTEX]=points;component.bounds=_bounds(component,points,touched,full);var bounds_done=Time.get_ticks_usec()
 var normals_changed=_normals(component,touched,full);component.mesh_revision=int(component.mesh_revision)+1
 component.last_evaluate={'point_ms':(points_done-started)/1000.,'bounds_ms':(bounds_done-points_done)/1000.,'normal_ms':(Time.get_ticks_usec()-bounds_done)/1000.,'vertices':touched.size(),'full':full}
 return {'positions':touched,'normals':normals_changed}

static func _bounds(component:Dictionary,points:PackedVector3Array,changed:Dictionary,full:bool)->AABB:
 # Exact shrink/reset bounds without a whole-surface scan for a local dab.
 # Only dirty 128-vertex chunks are rescanned; merging boxes is O(chunks).
 var chunks:Array=component.get('bounds_chunks',[]);var count=ceili(float(points.size())/128.);var dirty={}
 if chunks.size()!=count:chunks.resize(count);full=true
 if full:
  for chunk in count:dirty[chunk]=true
 else:
  for index in changed:dirty[int(index)/128]=true
 for chunk in dirty:
  var first:int=chunk*128;var box=AABB(points[first],Vector3.ZERO)
  for index in range(first+1,mini(first+128,points.size())):box=box.expand(points[index])
  chunks[chunk]=box
 var result:AABB=chunks[0]
 for i in range(1,chunks.size()):result=result.merge(chunks[i])
 component.bounds_chunks=chunks;return result

static func _normals(component:Dictionary,changed:Dictionary,full:bool)->Dictionary:
 var affected={};var faces={};var indices:PackedInt32Array=component.arrays[Mesh.ARRAY_INDEX];var points:PackedVector3Array=component.arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=component.arrays[Mesh.ARRAY_NORMAL];var face_normals:PackedVector3Array=component.get('face_normals',PackedVector3Array())
 if face_normals.size()!=indices.size()/3:face_normals.resize(indices.size()/3);full=true
 if full:
  # Face-index accumulation preserves the authored area-weighted sum order.
  # Avoid rebuilding full face/weld dictionaries and incident-list traversal.
  var normal_map:PackedInt32Array=component.normal_map;var count=int(component.get('full_normal_weld_count',0))
  if count==0:
   for weld in component.duplicates:count=maxi(count,int(weld)+1)
   component.full_normal_weld_count=count
  var sums=PackedVector3Array();sums.resize(count)
  for face in range(0,indices.size(),3):
   var a:int=indices[face];var b:int=indices[face+1];var c:int=indices[face+2];var normal=(points[c]-points[a]).cross(points[b]-points[a]);face_normals[face/3]=normal
   var wa:int=normal_map[a];var wb:int=normal_map[b];var wc:int=normal_map[c];sums[wa]+=normal
   if wb!=wa:sums[wb]+=normal
   if wc!=wa and wc!=wb:sums[wc]+=normal
  for weld in component.duplicates:
   var n:Vector3=sums[int(weld)].normalized()
   if n.length_squared()<.5:n=Vector3.UP
   sums[int(weld)]=n
  var all_changed=changed.size()==points.size();var full_updated=changed.duplicate() if all_changed else {}
  for index in points.size():
   normals[index]=sums[normal_map[index]]
   if not all_changed:full_updated[index]=true
  component.face_normals=face_normals;component.arrays[Mesh.ARRAY_NORMAL]=normals;return full_updated
 for index in changed:
  for face in component.incident[int(component.normal_map[int(index)])]:
   faces[face]=true
   for corner in 3:affected[int(component.normal_map[indices[face+corner]])]=true
 # Each dirty triangle's cross product is evaluated once, not once per corner
 # and again for each UV duplicate. Unchanged incident normals stay cached.
 for face in faces:
  var a:int=indices[face];var b:int=indices[face+1];var c:int=indices[face+2];face_normals[int(face)/3]=(points[c]-points[a]).cross(points[b]-points[a])
 var updated={}
 for weld in affected:
  var sum_=Vector3.ZERO
  for face in component.incident[weld]:sum_+=face_normals[int(face)/3]
  sum_=sum_.normalized()
  if sum_.length_squared()<.5:sum_=Vector3.UP
  for index in component.duplicates[weld]:normals[index]=sum_;updated[int(index)]=true
 component.face_normals=face_normals;component.arrays[Mesh.ARRAY_NORMAL]=normals;return updated

static func update(component:Dictionary,source:Array,changed:Dictionary={},normal_changed:Dictionary={})->bool:
 if not is_instance_valid(component.node):return false
 var selected={};var full=changed.is_empty() and normal_changed.is_empty()
 if not full:
  var reverse:Dictionary=component.reverse
  if changed.size()+normal_changed.size()>=reverse.size():
   full=true
   for index in reverse:
    if not changed.has(index) and not normal_changed.has(index):full=false;break
  if not full:
   if reverse.size()<changed.size()+normal_changed.size():
    for index in reverse:
     if changed.has(index) or normal_changed.has(index):
      for vertex in reverse[index]:selected[int(vertex)]=true
   else:
    for index in changed:
     for vertex in reverse.get(int(index),[]):selected[int(vertex)]=true
    for index in normal_changed:
     for vertex in reverse.get(int(index),[]):selected[int(vertex)]=true
   if selected.is_empty():return false
 var result=evaluate(component,source,{} if full else selected);var upload_start=Time.get_ticks_usec()
 D.upload_positions(component.node.mesh,component.arrays[Mesh.ARRAY_VERTEX],result.positions);D.upload_normals(component.node.mesh,component.arrays[Mesh.ARRAY_NORMAL],result.normals);D.invalidate_skin_cache(component.node);component.node.custom_aabb=component.bounds;component.node.set_meta('clothing_geometry_revision',component.mesh_revision)
 component.last_evaluate.upload_ms=(Time.get_ticks_usec()-upload_start)/1000.
 return true
