extends SceneTree
const T=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/RepeatingArcheryProfiles.gd')
func _init():call_deferred('run')
func run():
 var families=JSON.parse_string(FileAccess.get_file_as_string('res://studio_sources/PredatorIsleItemGenerator/tools/repeating_archery_profiles.json')).profile_patches;var errors=[]
 DirAccess.make_dir_recursive_absolute('res://studio_sources/PredatorIsleItemGenerator/reports/revision/repeating_exports')
 for family in families:
  var profile=families[family][0];var c={'profile_id':'repeating','parameters':{},'materials':{},'optional_components':{},'attachments':{'bolt_magazine':true},'attachment_settings':{'bolt_magazine':{'capacity':6}},'seed':731,'condition':.92,'quality':.8,'lod':1}
  for p in profile.parameters:c.parameters[p.id]=p.default
  for component in profile.components:
   c.materials[component.backend_material]=component.default_material
   if not component.required:c.optional_components[component.id]=component.enabled_default
  var r=T.generate({'id':profile.backend_id},c)
  if r==null:errors.append(family);continue
  var doc=GLTFDocument.new();var state=GLTFState.new();var e=doc.append_from_scene(r,state)
  if e==OK:e=doc.write_to_filesystem(state,'res://studio_sources/PredatorIsleItemGenerator/reports/revision/repeating_exports/'+family+'.glb')
  if e!=OK:errors.append([family,e])
  r.free()
 print('REPEATING_EXPORT ',errors);quit(0 if errors.is_empty() else 1)
