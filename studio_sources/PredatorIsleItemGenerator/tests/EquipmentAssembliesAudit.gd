extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
func _init():
 for module in [P,H]:
  for id in module.SUPPORTED:
   var bp=R.get_blueprint(id);var n=module.generate(bp,R.default_config(id));var assemblies=n.get_meta("assemblies",{})
   var missing=[]
   for c in bp.get("required_components",[]):
    if not assemblies.has(c):missing.append(c)
   if missing.size():print(id," ",missing)
   n.free()
 quit()
