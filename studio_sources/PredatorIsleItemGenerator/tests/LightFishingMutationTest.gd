extends SceneTree
const S=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/LightFishingProfiles.gd')
var errors=[]
func _init():call_deferred('run')
func digest(root:Node3D)->String:
 var bytes=PackedByteArray()
 for node in root.find_children('*','MeshInstance3D',true,false):
  bytes.append_array(str(node.transform).to_utf8_buffer())
  for surface in node.mesh.get_surface_count():bytes.append_array(node.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX].to_byte_array())
 return bytes.hex_encode().sha256_text()
func run():
 var families=JSON.parse_string(FileAccess.get_file_as_string('res://studio_sources/PredatorIsleItemGenerator/tools/light_fishing_profiles.json')).families;var checks=0
 for family in families:
  for profile in families[family]:
   var c={'profile_id':profile.id,'parameters':{},'materials':{},'optional_components':{},'attachments':{},'seed':731,'quality':.8,'condition':.92,'lod':1}
   for p in profile.parameters:c.parameters[p.id]=p.default
   for component in profile.components:
    c.materials[component.id]=component.default_material
    c.optional_components[component.id]=component.enabled_default
   var root=S.generate({'id':profile.backend_id},c);var baseline=digest(root);root.free()
   root=S.generate({'id':profile.backend_id},c);if digest(root)!=baseline:errors.append([profile.id,'not deterministic'])
   root.free()
   for p in profile.parameters:
    if p.id=='reel_position' and not c.optional_components.reel:continue
    var changed=c.duplicate(true);changed.parameters[p.id]=p.min if p.default==p.max else p.max
    root=S.generate({'id':profile.backend_id},changed);if digest(root)==baseline:errors.append([profile.id,p.id,'inert maximum'])
    root.free();checks+=1
   var changed=c.duplicate(true);changed.seed=9021
   root=S.generate({'id':profile.backend_id},changed);if digest(root)==baseline:errors.append([profile.id,'inert seed'])
   root.free()
   for component in profile.components:
    if component.required:continue
    changed=c.duplicate(true);changed.optional_components[component.id]=not changed.optional_components[component.id]
    root=S.generate({'id':profile.backend_id},changed);if digest(root)==baseline:errors.append([profile.id,component.id,'inert optional component'])
    root.free();checks+=1
 print('LIGHT_FISHING_MUTATION ',checks,' errors ',errors);quit(0 if errors.is_empty() else 1)
