extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
func _init():
 var records=[];var checked=0;var failures=[]
 for id in ["small_backpack","expedition_backpack","heavy_cargo_pack","slingshot","hand_sling","fishing_rod","climbing_harness","flotation_vest","snowshoes","small_sailboat","bow","tent","tarp_shelter","bedroll","holster","weapon_sheath","canteen","water_carrier"]:
  var bp=R.get_blueprint(id);var base=R.default_config(id);var variants=[base]
  for p in bp.get("parameters",[]):
   for limit in [p.min,p.max]:
    var c=base.duplicate(true);c.parameters[p.id]=limit;variants.append(c)
  for cfg in variants:
   var root=P.generate(bp,cfg) if P.supports(id) else H.generate(bp,cfg);var result=C.validate(root);checked+=result.checked
   records.append({"id":id,"parameters":cfg.get("parameters",{}),"result":result})
   if not result.passed:failures.append({"id":id,"parameters":cfg.get("parameters",{}),"failures":result.failures})
   root.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/equipment_contact_audit.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checked":checked,"cases":records.size(),"failures":failures,"records":records},"  "));print("CONTACTS ",checked," CASES ",records.size()," FAILURES ",failures);quit()
