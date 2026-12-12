extends GLTFDocumentExtension
## Preserve scalar dielectric reflection through standard KHR_materials_specular.
## Godot's 0.5 specular is glTF's default factor 1. Only scalar factors are emitted.
func _get_supported_extensions()->PackedStringArray:
 return PackedStringArray(['KHR_materials_specular'])
func _export_post(state:GLTFState)->Error:
 var data=state.json;var materials=state.get_materials();var json_materials=data.get('materials',[]);var used=false
 for i in mini(materials.size(),json_materials.size()):
  var material=materials[i]
  if not material is BaseMaterial3D:continue
  if is_equal_approx(material.metallic_specular,.5):continue
  var extensions=json_materials[i].get('extensions',{})
  extensions['KHR_materials_specular']={'specularFactor':clampf(material.metallic_specular*2.,0.,1.)}
  json_materials[i]['extensions']=extensions;used=true
 if used:
  var extensions=data.get('extensionsUsed',[])
  if not 'KHR_materials_specular' in extensions:extensions.append('KHR_materials_specular')
  data['extensionsUsed']=extensions
 state.json=data
 return OK
func _import_post_parse(state:GLTFState)->Error:
 var materials=state.get_materials();var definitions=state.json.get('materials',[])
 for i in mini(materials.size(),definitions.size()):
  var spec=definitions[i].get('extensions',{}).get('KHR_materials_specular',{})
  if spec.is_empty() or not materials[i] is BaseMaterial3D:continue
  if spec.has('specularTexture') or spec.has('specularColorTexture') or spec.has('specularColorFactor'):
   push_warning('Character Lab scalar specular importer does not reproduce colored/textured specular extensions.')
  materials[i].metallic_specular=clampf(float(spec.get('specularFactor',1.))*.5,0.,.5)
 return OK
