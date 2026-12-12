class_name PredatorLabCharacterGLBImport
extends RefCounted
## Runtime GLTFDocument in Godot 4.6.3 parses morph defaults but does not apply
## them to generated MeshInstance3D nodes. Preserve declared expression defaults.
## Keep constant pose tracks: they are needed when switching back from another clip.
static var _specular_extension:GLTFDocumentExtension
static func register_material_extension()->void:
 if _specular_extension==null:
  _specular_extension=load('res://character_lab/scripts/character_gltf_specular.gd').new()
  GLTFDocument.register_gltf_document_extension(_specular_extension)
static func load_scene(path:String)->Node3D:
 register_material_extension()
 var document=GLTFDocument.new();var state=GLTFState.new()
 if document.append_from_file(path,state)!=OK:return null
 var scene=document.generate_scene(state,30,false,false)
 apply_expression_defaults(scene,state)
 return scene
static func apply_expression_defaults(scene:Node,state:GLTFState)->void:
 for node in state.get_nodes():
  if node.mesh<0:continue
  var target=scene.find_child(str(node.resource_name),true,false)
  if target is MeshInstance3D:
   var weights:PackedFloat32Array=state.get_meshes()[node.mesh].blend_weights
   for i in mini(weights.size(),target.mesh.get_blend_shape_count()):target.set_blend_shape_value(i,weights[i])
