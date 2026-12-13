extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
func digest(node:Node)->String:
 var hash=HashingContext.new();hash.start(HashingContext.HASH_SHA256);walk(node,hash);return hash.finish().hex_encode()
func walk(node:Node,hash:HashingContext)->void:
 if node is Node3D:hash.update(var_to_bytes(node.transform))
 if node is MeshInstance3D and node.mesh:
  for s in node.mesh.get_surface_count():hash.update(var_to_bytes(node.mesh.surface_get_arrays(s)))
 for child in node.get_children():walk(child,hash)
func _init():
 var tested=0;var issues=[]
 for module in [P,H]:
  for id in module.SUPPORTED:
   var bp=R.get_blueprint(id);var cfg=R.default_config(id);var base=module.generate(bp,cfg);var signature=digest(base);base.free()
   for p in bp.get("parameters",[]):
    var c=cfg.duplicate(true);c.parameters[p.id]=p.min if float(c.parameters[p.id])==float(p.max) else p.max
    var variant=module.generate(bp,c);tested+=1
    if digest(variant)==signature:issues.append({"id":id,"parameter":p.id})
    variant.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/geometry_parameter_audit.json",FileAccess.WRITE);f.store_string(JSON.stringify({"tested":tested,"issues":issues},"  "))
 print("PARAMETERS ",tested," ISSUES ",issues);quit()
