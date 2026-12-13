extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
func _init()->void:call_deferred("run")
func run()->void:
	var records:Array=[]
	var energy_roles={"portable_generator":"fuel_generator","solar_power_unit":"solar_source","battery_pack":"energy_storage","power_distribution_box":"distribution","cable_assembly":"distribution"}
	var failures:Array=[]
	var limits={"canteen":3.0,"water_collector":20.0,"sleeping_mat":5.0,"hammock":5.0,"storage_case":5.0,"waterskin":2.0,"round_shield":12.0}
	for bp in R.all():
		var item=G.generate(R.default_config(bp.id))
		if item.root==null:
			failures.append(str(bp.id)+": missing")
			continue
		if not is_finite(float(item.stats.mass_kg)) or float(item.stats.mass_kg)<=0:failures.append(str(bp.id)+": invalid mass")
		if limits.has(bp.id) and float(item.stats.mass_kg)>limits[bp.id]:failures.append(str(bp.id)+": excessive shell mass")
		if energy_roles.has(bp.id):
			if item.stats.get("energy_role","")!=energy_roles[bp.id] or item.stats.has("operating_hours") or item.stats.has("power_watts"):failures.append(str(bp.id)+": inappropriate energy role/runtime")
			if bp.id!="battery_pack" and item.stats.has("battery_wh"):failures.append(str(bp.id)+": inappropriate battery capacity")
		records.append({"id":bp.id,"category":bp.category,"family":bp.family,"mass_kg":item.stats.mass_kg,"capacity_litres":item.stats.get("capacity_litres",0),"bounds_m":item.stats.bounds_m})
		item.root.free()
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/stat_sanity_audit.json",FileAccess.WRITE);f.store_string(JSON.stringify(records,"\t"));print("STAT_CENSUS ",records.size()," failures=",failures);quit(0 if failures.is_empty() and records.size()==154 else 1)
