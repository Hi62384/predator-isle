extends SceneTree
const M=preload('res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd')
func _initialize():
	var failures:Array=[]
	var defs=M.definitions()
	var pools=JSON.parse_string(FileAccess.get_file_as_string('res://studio_sources/PredatorIsleItemGenerator/definitions/material_pools.json'))
	var aliases=JSON.parse_string(FileAccess.get_file_as_string('res://studio_sources/PredatorIsleItemGenerator/definitions/material_aliases.json'))
	if pools.metals.size()!=15:failures.append('Expected exactly 15 public metals')
	for id in defs:
		var d=defs[id]
		for prop in ['density','hardness','toughness','strength','stiffness','flexibility','wear_resistance','heat_resistance','corrosion_resistance','appearance','processing_requirements']:
			if not d.has(prop):failures.append(id+': missing '+prop)
		for prop in ['hardness','toughness','strength','stiffness','flexibility','wear_resistance','heat_resistance','corrosion_resistance']:
			if not is_finite(float(d[prop])) or float(d[prop])<0 or float(d[prop])>1:failures.append(id+': invalid '+prop)
		if id.ends_with('_ore') or id in ['coal','sulfur','quartz','salt']:failures.append('Resource leaked into materials')
		var mat=M.make(id,1,731,1)
		if mat.get_meta('material_id')!=id:failures.append(id+': noncanonical metadata')
		if M.make(id,1,731,1)!=mat:failures.append(id+': cache unstable')
	for alias in aliases:
		if defs.has(alias):failures.append(alias+': duplicate public alias')
		if M.get_definition(alias).get('id','')!=aliases[alias]:failures.append(alias+': resolution')
	for id in ['gold','glass','tungsten','hardwood','granite']:
		var c=M.compatibility(id,'blade','cutting')
		if not c.constructible or c.warnings.is_empty():failures.append(id+': experimental material forbidden or lacks drawbacks')
	var report={'canonical_count':defs.size(),'metal_count':pools.metals.size(),'aliases':aliases.size(),'failures':failures}
	var f=FileAccess.open('res://studio_sources/PredatorIsleItemGenerator/reports/revision/overhaul_material_test.json',FileAccess.WRITE);f.store_string(JSON.stringify(report,'\t'));f.close()
	print(JSON.stringify(report));quit(0 if failures.is_empty() else 1)
