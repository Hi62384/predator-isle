extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
func _init():
 var report=[]
 for id in ["canteen","water_carrier","cooking_pot","kettle","frying_pan","waterskin","sleeping_mat","hammock","water_collector","storage_case","round_shield","portable_stretcher"]:
  var bp=R.get_blueprint(id);var cfg=R.default_config(id);var n=P.generate(bp,cfg) if P.supports(id) else H.generate(bp,cfg);var mass=S._component_volumes(n,1000).mass
  n.position=Vector3(100,-50,200);var shifted=S._component_volumes(n,1000).mass
  report.append({"id":id,"mass_kg":mass,"translation_invariant":absf(mass-shifted)<.000001,"body_capacity_litres":n.get_meta("capacity_litres") if n.has_meta("capacity_litres") else null});n.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/equipment_shell_stat_audit.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"  "));print(report);quit()
