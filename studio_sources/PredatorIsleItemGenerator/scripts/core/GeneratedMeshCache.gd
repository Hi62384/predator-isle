extends RefCounted
## Small process-local LRU. PackedScene templates never escape; meshes/materials are
## duplicated on retrieval. Textures remain shared immutable input resources.
static var entries:Dictionary={}
const MAX_ENTRIES=4
const MAX_TRIANGLES=100000
static func clear()->void:entries.clear()
static func fetch(key:String)->Dictionary:
 if not entries.has(key):return {}
 var entry:Dictionary=entries[key];entries.erase(key);entries[key]=entry
 var root:Node3D=entry.scene.instantiate();_isolate(root,{},{})
 return {"root":root,"triangles":entry.triangles,"stats":entry.stats.duplicate(true),"warnings":entry.warnings.duplicate(true)}
static func store_result(key:String,root:Node3D,triangles:int,stats:Dictionary,warnings:Array)->void:
 if triangles<=0 or triangles>MAX_TRIANGLES:return
 var copy:Node3D=root.duplicate(7);_isolate(copy,{},{});_owners(copy,copy)
 var packed:=PackedScene.new();var error=packed.pack(copy);copy.free()
 if error!=OK:return
 entries[key]={"scene":packed,"triangles":triangles,"stats":stats.duplicate(true),"warnings":warnings.duplicate(true)}
 while entries.size()>MAX_ENTRIES or _total_triangles()>MAX_TRIANGLES:entries.erase(entries.keys()[0])
static func _total_triangles()->int:
 var total=0
 for entry in entries.values():total+=int(entry.triangles)
 return total
static func _owners(node:Node,root:Node)->void:
 for child in node.get_children():child.owner=root;_owners(child,root)
static func _isolate(node:Node,meshes:Dictionary,materials:Dictionary)->void:
 # Flatten authored scene provenance: cache the assembled tree, never reinstance
 # a source module with stale owner/override children during pack/duplicate.
 node.scene_file_path=""
 for meta in node.get_meta_list():
  var value=node.get_meta(meta)
  if value is Dictionary or value is Array:node.set_meta(meta,value.duplicate(true))
 if node is MeshInstance3D and node.mesh:
  var original:Mesh=node.mesh;var mesh_key=original.get_instance_id()
  if not meshes.has(mesh_key):meshes[mesh_key]=original.duplicate()
  node.mesh=meshes[mesh_key]
  var refs=[]
  for surface in node.mesh.get_surface_count():
   var material:Material=node.get_active_material(surface)
   if material:
    var key=material.get_instance_id()
    if not materials.has(key):materials[key]=material.duplicate()
    node.set_surface_override_material(surface,materials[key]);refs.append(materials[key])
  if node.material_override:
   var key=node.material_override.get_instance_id()
   if not materials.has(key):materials[key]=node.material_override.duplicate()
   node.material_override=materials[key]
  node.set_meta("_studio_material_refs",refs)
 for child in node.get_children():_isolate(child,meshes,materials)
