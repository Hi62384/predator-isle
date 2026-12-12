extends SceneTree
const T=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/TrapFamilyProfiles.gd')
func _init():call_deferred('run')
func run():
 var profiles=JSON.parse_string(FileAccess.get_file_as_string('res://studio_sources/PredatorIsleItemGenerator/tools/trap_family_profiles.json')).families.trap;var errors=[]
 DirAccess.make_dir_recursive_absolute('res://studio_sources/PredatorIsleItemGenerator/reports/revision/trap_exports')
 for profile in profiles:
  var c={'profile_id':profile.id,'parameters':{},'materials':{},'optional_components':{},'attachments':{},'seed':731,'condition':.92,'quality':.8,'lod':1}
  for p in profile.parameters:c.parameters[p.id]=p.default
  for component in profile.components:c.materials[component.backend_material]=component.default_material
  var r=T.generate({'id':'trap_profile_backend'},c)
  if r==null:errors.append(profile.id);continue
  var doc=GLTFDocument.new();var state=GLTFState.new();var e=doc.append_from_scene(r,state)
  if e==OK:e=doc.write_to_filesystem(state,'res://studio_sources/PredatorIsleItemGenerator/reports/revision/trap_exports/'+profile.id+'.glb')
  if e!=OK:errors.append([profile.id,e])
  r.free()
 print('TRAP_EXPORT ',errors);quit(0 if errors.is_empty() else 1)
