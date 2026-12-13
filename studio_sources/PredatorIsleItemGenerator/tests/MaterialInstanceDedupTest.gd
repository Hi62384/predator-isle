extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var errors=[]
func _init():call_deferred("run")
func materials(root:Node)->Array:
 var result=[]
 for node in root.find_children("*","MeshInstance3D",true,false):
  for surface in node.mesh.get_surface_count():
   var material=node.get_active_material(surface)
   if material is StandardMaterial3D:result.append(material)
 return result
func run():
 var cfg=R.default_config("traditional_bow","recurve")
 var first=G.generate(cfg);var second=G.generate(cfg)
 if first.root==null or second.root==null:errors.append("generation failed")
 else:
  var a=materials(first.root);var b=materials(second.root);var unique={};var repeated=0
  for mat in a:
   if unique.has(mat.get_instance_id()):repeated+=1
   unique[mat.get_instance_id()]=true
  if repeated==0:errors.append("no within-root material deduplication")
  for mat in b:
   if unique.has(mat.get_instance_id()):errors.append("mutable material shared between independently generated roots")
  var before=[]
  for mat in b:before.append(mat.roughness)
  a[0].roughness=.99
  for i in b.size():
   if b[i].roughness!=before[i]:errors.append("editing one root mutated another")
  var exported=IO.export_item(second,"user://deduplicated_recurve.glb")
  if not exported.get("ok",false):errors.append(exported)
  else:print("DEDUPLICATED_RECURVE_BYTES ",exported.bytes," materials ",unique.size()," slots ",a.size())
  first.root.free();second.root.free()
 print("MATERIAL_INSTANCE_DEDUP errors ",errors)
 quit(0 if errors.is_empty() else 1)
