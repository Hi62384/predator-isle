extends SceneTree
const T=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/RepeatingArcheryProfiles.gd')
var errors=[];var checks=0
func _init():call_deferred('run')
func digest(c:Dictionary)->String:
 var r=T.generate({'id':c['_backend']},c);var bytes=PackedByteArray()
 if r==null:errors.append('null '+str(c));return ''
 for node in r.find_children('*','MeshInstance3D',true,false):
  bytes.append_array(var_to_bytes(node.transform))
  for i in node.mesh.get_surface_count():bytes.append_array(var_to_bytes(node.mesh.surface_get_arrays(i)[Mesh.ARRAY_VERTEX]))
 r.free();return bytes.hex_encode().sha256_text()
func run():
 var profiles=[]
 for family in JSON.parse_string(FileAccess.get_file_as_string('res://studio_sources/PredatorIsleItemGenerator/tools/repeating_archery_profiles.json')).profile_patches.values():profiles.append_array(family)
 for profile in profiles:
  var c={'_backend':profile.backend_id,'profile_id':profile.id,'parameters':{},'materials':{},'optional_components':{},'attachments':{},'seed':731,'condition':.92,'quality':.8,'lod':1}
  for p in profile.parameters:c.parameters[p.id]=p.default
  for component in profile.components:
   c.materials[component.backend_material]=component.default_material
   if not component.required:c.optional_components[component.id]=component.enabled_default
  c.attachments.bolt_magazine=true
  c.attachment_settings={'bolt_magazine':{'capacity':6}}
  var baseline=digest(c)
  if baseline!=digest(c):errors.append([profile.id,'repeat instability'])
  for p in profile.parameters:
   var changed=c.duplicate(true);changed.parameters[p.id]=p.max
   if digest(changed)==baseline:errors.append([profile.id,p.id,'inert parameter'])
   checks+=1
  for seed_value in [1,73,9021]:
   var changed=c.duplicate(true);changed.seed=seed_value
   if digest(changed)==baseline:errors.append([profile.id,seed_value,'inert seed'])
   checks+=1
  for attachment in profile.attachments:
   if attachment.available:
    var changed=c.duplicate(true);changed.attachments[attachment.id]=false
    if digest(changed)==baseline:errors.append([profile.id,attachment.id,'inert attachment'])
    checks+=1
  for component in profile.components:
   if not component.required and component.get('available',true):
    var changed=c.duplicate(true);changed.optional_components[component.id]=not c.optional_components.get(component.id,false)
    if component.id=='crank_reload':changed.optional_components.lever_reload=false
    if component.id=='lever_reload':changed.optional_components.crank_reload=false
    if digest(changed)==baseline:errors.append([profile.id,component.id,'inert optional'])
    checks+=1
 print('REPEATING_MUTATION ',checks,' ',errors);quit(0 if errors.is_empty() else 1)
