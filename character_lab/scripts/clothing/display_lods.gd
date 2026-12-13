extends RefCounted
## Compact display components are never artwork/export authoring descriptors.
## Source authoring IDs remain immutable and are explicitly mapped both ways.
static func clone(value):
 if value is PackedVector3Array or value is PackedVector2Array or value is PackedInt32Array or value is PackedFloat32Array or value is PackedFloat64Array or value is PackedByteArray or value is PackedColorArray or value is PackedInt64Array or value is PackedStringArray:return value.duplicate()
 if value is Array:
  var out=[]
  for entry in value:out.append(clone(entry))
  return out
 if value is Dictionary:
  var out={}
  for key in value:out[key]=clone(value[key])
  return out
 return value
static func project(component:Dictionary,indices:PackedInt32Array)->Dictionary:
 if component.slot=='gloves':return {'ok':false,'reason':'Reduced glove opposing-face/corridor support requires its own contract; no speculative truncation.'}
 var count=component.arrays[Mesh.ARRAY_VERTEX].size();var used={}
 for index in indices:
  if index<0 or index>=count:return {'ok':false,'reason':'Preview index is not an authored component ID.'}
  used[int(index)]=true
 var ids=PackedInt32Array(used.keys());ids.sort();var reverse={}
 for i in ids.size():reverse[int(ids[i])]=i
 var proxy={}
 for key in ['side','component_id','role','kind','slot','item','node','material','materials','transform']:
  if component.has(key):proxy[key]=component[key]
 proxy.arrays=[];proxy.arrays.resize(Mesh.ARRAY_MAX)
 for slot in [Mesh.ARRAY_VERTEX,Mesh.ARRAY_NORMAL,Mesh.ARRAY_TEX_UV,Mesh.ARRAY_TEX_UV2,Mesh.ARRAY_COLOR,Mesh.ARRAY_TANGENT,Mesh.ARRAY_BONES,Mesh.ARRAY_WEIGHTS]:
  var original=component.arrays[slot]
  if original==null:continue
  var values=original.duplicate();values.resize(0);var width=4 if slot in [Mesh.ARRAY_TANGENT,Mesh.ARRAY_BONES,Mesh.ARRAY_WEIGHTS] else 1
  for id in ids:
   for j in width:values.append(original[int(id)*width+j])
  proxy.arrays[slot]=values
 var compact=PackedInt32Array()
 for index in indices:compact.append(reverse[int(index)])
 proxy.arrays[Mesh.ARRAY_INDEX]=compact
 for field in ['refs','weights','offsets','coefficients','edge_lengths','direct_roots']:
  var original=component[field];var values=original.duplicate();values.resize(0)
  for id in ids:values.append(clone(original[id]))
  proxy[field]=values
 proxy.normal_map=PackedInt32Array();proxy.incident={};proxy.duplicates={};proxy.reverse={};proxy.evaluation_dependencies={};var groups={}
 for i in ids.size():
  var full_weld=int(component.normal_map[int(ids[i])])
  if not groups.has(full_weld):groups[full_weld]=groups.size()
  var w=int(groups[full_weld]);proxy.normal_map.append(w)
  if not proxy.duplicates.has(w):proxy.duplicates[w]=[];proxy.incident[w]=[]
  proxy.duplicates[w].append(i)
  for root in proxy.refs[i]:
   var index=int(root)
   if not proxy.reverse.has(index):proxy.reverse[index]=[]
   proxy.reverse[index].append(i);proxy.evaluation_dependencies[index]=true
 for face in range(0,compact.size(),3):
  for corner in 3:
   var w=int(proxy.normal_map[compact[face+corner]])
   if not face in proxy.incident[w]:proxy.incident[w].append(face)
 proxy.mesh_revision=int(component.get('mesh_revision',0));proxy.bounds=AABB();proxy.authoring_ids=ids;proxy.authoring_to_display=reverse;proxy.render_only=true;proxy.support_revision=hash([component.component_id,ids,compact]);return {'ok':true,'component':proxy}

static var manifest={}
static var loaded=false
static var style_cache={}
static var plan_cache={}
static func _style(layout:Dictionary)->Dictionary:
 if not loaded:
  loaded=true
  var path='res://character_lab/assets/clothing/preview/manifest.json'
  if FileAccess.file_exists(path):
   var data=JSON.parse_string(FileAccess.get_file_as_string(path))
   if data is Dictionary and int(data.get('version',0))==1 and data.get('dense_surface_sha256','')==FileAccess.get_sha256('res://character_lab/assets/anatomy/dense_sculpt_surface.json'):manifest=data
 var key=str(layout.get('slot',''))+':'+str(layout.get('style_id',''))
 # This cohort has contact/boundary evidence for one style only. A future
 # manifest entry cannot silently opt gloves or another construction in.
 if key!='top:crew_tee':return {}
 if style_cache.has(key):return style_cache[key]
 var row:Dictionary=manifest.get('styles',{}).get(key,{})
 if row.is_empty():return {}
 var source='res://character_lab/assets/clothing/'+str(layout.slot)+'_'+str(layout.style_id)+'.json'
 if row.get('asset_sha256','')!=FileAccess.get_sha256(source):style_cache[key]={};return {}
 var indices={}
 for component in layout.get('all_components',layout.components):
  var authored:Dictionary=row.get('components',{}).get(str(component.component_id),{})
  if authored.is_empty():continue
  var packed=PackedInt32Array(authored.get('indices',[]))
  if int(authored.get('full_vertex_count',0))!=component.refs.size() or packed.is_empty() or packed.size()%3!=0:style_cache[key]={};return {}
  for index in packed:
   if index<0 or index>=component.refs.size():style_cache[key]={};return {}
  indices[str(component.component_id)]=packed
 style_cache[key]=indices;return indices
static func plan(layout:Dictionary,quality:int)->Dictionary:
 var full:Dictionary=layout.get('authoring_dependencies',layout.evaluation_dependencies)
 if quality!=0:return {'quality':4,'dependencies':full,'indices':{}}
 var key=str(layout.slot)+':'+str(layout.style_id)
 if plan_cache.has(key):return plan_cache[key]
 var selected=_style(layout)
 if selected.is_empty():return {'quality':4,'dependencies':full,'indices':{}}
 var dependencies={}
 for component in layout.get('all_components',layout.components):
  var id=str(component.component_id)
  if selected.has(id):
   var seen={}
   for index in selected[id]:seen[int(index)]=true
   for index in seen:
    for root in component.refs[index]:dependencies[int(root)]=true
  else:
   for root in component.reverse:dependencies[int(root)]=true
 var result={'quality':0,'dependencies':dependencies,'indices':selected};plan_cache[key]=result;return result
static func install_mesh(component:Dictionary)->void:
 var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,component.arrays,[],{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE)
 if component.get('material') is Material:mesh.surface_set_material(0,component.material)
 component.node.mesh=mesh;component.node.custom_aabb=component.bounds
 component.node.set_meta('clothing_geometry_revision',component.mesh_revision)
 load('res://character_lab/scripts/sculpt/dense_surface.gd').invalidate_skin_cache(component.node)
