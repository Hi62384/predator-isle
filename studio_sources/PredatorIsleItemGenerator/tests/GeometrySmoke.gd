extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
func _init():
 for module in [P,H]:
  for id in module.SUPPORTED:
   var node=module.generate({"id":id},{"seed":42,"parameters":{},"materials":{},"attachments":{}})
   print(id," ",node.get_child_count() if node else -1)
   if node: node.free()
 quit()
