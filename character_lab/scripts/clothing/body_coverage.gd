extends RefCounted
## Nondestructive occlusion, not collision correction. Only authored complete
## canonical cells under visible main shells may disappear; openings stay skin.
const D=preload('res://character_lab/scripts/sculpt/dense_surface.gd')
static var manifest:Dictionary={}
static var checked=false
static var valid_styles={}
static var parent_keys=[]
static var selections={}
static var filtered={}
static func _key(a:int,b:int,c:int)->Vector3i:
 var low=mini(a,mini(b,c));var high=maxi(a,maxi(b,c));return Vector3i(low,a+b+c-low-high,high)
static func initialize()->void:
 if checked:return
 checked=true;var path='res://character_lab/assets/clothing/coverage/manifest.json'
 if not FileAccess.file_exists(path):return
 var data=JSON.parse_string(FileAccess.get_file_as_string(path))
 if not data is Dictionary or int(data.get('version',0))!=1:return
 for pair in [['dense_surface_sha256','dense_sculpt_surface.json'],['dense_stencils_sha256','dense_stencils.json'],['muscle_surface_sha256','muscle_surface.res']]:
  if data.get(pair[0],'')!=FileAccess.get_sha256('res://character_lab/assets/anatomy/'+pair[1]):return
 D.initialize()
 for at in range(0,D.data.indices.size(),12):parent_keys.append(_key(int(D.data.indices[at]),int(D.data.indices[at+3]),int(D.data.indices[at+6])))
 manifest=data
static func _style(key:String)->Dictionary:
 initialize()
 if manifest.is_empty():return {}
 if not valid_styles.has(key):
  var row:Dictionary=manifest.get('styles',{}).get(key,{})
  valid_styles[key]=row if not row.is_empty() and row.get('asset_sha256','')==FileAccess.get_sha256('res://character_lab/assets/clothing/'+key.replace(':','_')+'.json') else {}
 return valid_styles[key]
static func _selection(records:Array)->Dictionary:
 var signatures=[]
 for record in records:
  var ids=[]
  for component in record.get('components',[]):
   if component.has('node') and is_instance_valid(component.node) and (not component.node.visible or bool(component.node.get_meta('clothing_compatibility_hidden',false))):continue
   ids.append(str(component.component_id))
  ids.sort();signatures.append([str(record.slot)+':'+str(record.style_id),ids])
 signatures.sort_custom(func(a,b):return a[0]<b[0]);var signature=hash(signatures)
 if selections.has(signature) and selections[signature].signature==signatures:return selections[signature]
 var hidden={};var parents={};var notices=[]
 for entry in signatures:
  var style=_style(entry[0])
  if style.is_empty():notices.append('No validated coverage for '+entry[0]);continue
  if not style.get('supported',false):continue
  # Per-component parent coverage preserves Left/Right/hidden-component identity.
  for component in style.get('components',[]):
   if not str(component.component_id) in entry[1]:continue
   for parent in component.get('full_coarse_parent_ids',[]):
    var index=int(parent)
    if index>=0 and index<parent_keys.size():hidden[parent_keys[index]]=true;parents[index]=true
 var result={'signature':signatures,'hidden':hidden,'parents':parents,'notices':notices}
 if selections.size()>=32:selections.erase(selections.keys()[0])
 selections[signature]=result;return result
static func compose(base:PackedInt32Array,records:Array)->Dictionary:
 var selected=_selection(records);var strict=not selected.hidden.is_empty();var key=hash([base,selected.signature,strict])
 if filtered.has(key) and filtered[key].base==base and filtered[key].selection==selected.signature:return filtered[key].result
 var visible=PackedInt32Array();var inherited=base
 if not strict:visible=base
 else:
  # Preserve the existing underwear/prosthetic boundary dilation exactly,
  # THEN remove only clothing's proved cells. Strict expansion must not
  # accidentally tighten an unrelated lower-leg/underwear boundary.
  var expanded=D.visible_topology(base,false);inherited=PackedInt32Array()
  for at in range(0,expanded.size(),12):inherited.append_array(PackedInt32Array([expanded[at],expanded[at+3],expanded[at+6]]))
  for at in range(0,inherited.size(),3):
   if not selected.hidden.has(_key(inherited[at],inherited[at+1],inherited[at+2])):visible.append_array(inherited.slice(at,at+3))
 var result={'indices':visible,'strict':strict,'key':hash([visible,strict]),'hidden_parent_ids':selected.parents,'hidden_cells':(inherited.size()-visible.size())/3,'notices':selected.notices}
 if filtered.size()>=16:filtered.erase(filtered.keys()[0])
 filtered[key]={'base':base,'selection':selected.signature,'result':result};return result
static func visible(character:Node3D,config:Dictionary,records:Array)->Dictionary:
 var info:Dictionary=character.get_meta('anatomy');var body:MeshInstance3D=info.body;var underwear=character.get_node_or_null('FittedUnderwear')
 # Reconstruct the uncombined base every time. A removed garment must never
 # inherit its own previous mask through underwear_visible_indices.
 var base:PackedInt32Array=underwear.get_meta('projection_template').visible if underwear!=null and underwear.has_meta('projection_template') else info.arrays[Mesh.ARRAY_INDEX]
 if str(config.get('prosthesis',{}).get('side','None'))!='None':base=body.get_meta('prosthesis_visible_indices',base)
 var result=compose(base,records);body.set_meta('underwear_visible_indices',result.indices);body.set_meta('clothing_strict_visibility',result.strict);body.set_meta('clothing_visibility_key',result.key);return result
static func install_coarse(body:MeshInstance3D,indices:PackedInt32Array)->void:
 if body.mesh==null or body.mesh.get_surface_count()!=1:return
 var arrays=body.mesh.surface_get_arrays(0)
 if arrays[Mesh.ARRAY_INDEX]==indices:return
 arrays[Mesh.ARRAY_INDEX]=indices;var mesh=ArrayMesh.new();mesh.blend_shape_mode=body.mesh.blend_shape_mode
 for i in body.mesh.get_blend_shape_count():mesh.add_blend_shape(body.mesh.get_blend_shape_name(i))
 mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,body.mesh.surface_get_blend_shape_arrays(0));mesh.surface_set_material(0,body.mesh.surface_get_material(0));body.mesh=mesh
