extends RefCounted
## Removable exterior accessories. Feed modules are visual-only original assemblies.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static func volume(mesh:Mesh)->float:
 var value=0.0
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX]
  for i in range(0,ix.size(),3):value+=v[ix[i]].dot(v[ix[i+1]].cross(v[ix[i+2]]))/6
 return absf(value)
static func part(r:Node3D,c:Dictionary,mesh:Mesh,name:String,material:String)->MeshInstance3D:
 var n=G.mesh_node(r,mesh,name,M.make(material,float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1))),material);n.set_meta("attachment_part",true);n.set_meta("volume_m3",volume(mesh));return n
static func active(c:Dictionary,id:String)->bool:return bool(c.get("attachments",{}).get(id,false))
static func root_for(root:Node3D,id:String,socket:String)->Node3D:
 var group=Node3D.new();group.name=id;group.set_meta("attachment_id",id);group.set_meta("socket_id",socket);group.set_meta("removable",true);root.add_child(group);return group
class Bridge extends RefCounted:
 func add_part(root:Node3D,config:Dictionary,mesh:Mesh,label:String,material:String)->MeshInstance3D:
  var node=G.mesh_node(root,mesh,label,M.make(material,float(config.get("condition",1)),int(config.get("seed",731)),float(config.get("quality",1))),material)
  node.set_meta("attachment_part",true)
  node.set_meta("volume_m3",measure_volume(mesh))
  return node

 func configure_part(node:MeshInstance3D,config:Dictionary,material:String)->void:
  node.material_override=M.make(material,float(config.get("condition",1)),int(config.get("seed",731)),float(config.get("quality",1)))
  node.set_meta("material_id",material)
  node.set_meta("volume_m3",measure_volume(node.mesh))

 func measure_volume(mesh:Mesh)->float:
  var value=0.0
  for surface in mesh.get_surface_count():
   var arrays=mesh.surface_get_arrays(surface)
   var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
   var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
   for i in range(0,indices.size(),3):value+=vertices[indices[i]].dot(vertices[indices[i+1]].cross(vertices[indices[i+2]]))/6
  return absf(value)

static var bridge=Bridge.new()
static var implementation=preload("res://scripts/csharp/items/ItemArcheryAttachments.cs").new()

static func apply(root:Node3D,c:Dictionary,bow:bool,mount:Vector3,compound:bool=false)->void:
 implementation.Apply(root,c,bow,mount,compound,bridge)

static func reload_component(root:Node3D,c:Dictionary,mount:Vector3)->void:
 implementation.ReloadComponent(root,c,mount,bridge)

static func modules_available(c:Dictionary)->bool:
 return implementation.ModulesAvailable(c)
