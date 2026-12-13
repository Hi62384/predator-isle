extends "res://studio_sources/PredatorIsleItemGenerator/tests/UtilityMaterialRevisionTest.gd"
func run()->void:
	var groups={"pickaxe":["short_mining_pick","long_pickaxe","double_pick","pick_chisel"],"hammer_weapon":["club","mallet","utility_hammer","warhammer","mace"],"shovel":["digging_stick","hoe","shovel","scoop","spade"]}
	var records:Array=[]
	for backend in groups:
		for chosen in groups[backend]:
			for seed_value in [1,731,1234]:
				for extreme in [false,true]:
					var c={"blueprint_id":backend,"profile_id":chosen,"seed":seed_value,"quality":.8,"condition":.92,"lod":2 if extreme else 0,"materials":{"head":"steel","handle":"hardwood","body":"hardwood","fittings":"steel","wrap":"leather"},"parameters":{"length":.65 if backend=="hammer_weapon" else 1.05,"thickness":.045 if extreme else .028,"head_size":.19 if backend=="hammer_weapon" else .25,"face_width":.065,"head_depth":.065,"arm_span":.65,"blade_width":.26,"dish_depth":.035,"curvature":.015,"flange_count":8 if extreme else 4},"attachments":{},"optional_components":{"grip":extreme,"counterweight":extreme,"auxiliary_grip":extreme,"footrest":extreme,"reinforced_edge":extreme,"flanges":true}}
					if chosen=="club":c.parameters.length=.65;c.parameters.thickness=.04
					if chosen=="short_mining_pick":c.parameters.length=.45
					if chosen=="utility_hammer":c.parameters.length=.34;c.parameters.head_size=.13;c.parameters.face_width=.035;c.parameters.head_depth=.04
					if chosen=="mallet":c.materials.head="hardwood"
					var model=U.generate({"id":backend},c);cases+=1;inspect(model,chosen+"/"+str(seed_value)+"/"+str(extreme))
					records.append({"profile":chosen,"seed":seed_value,"extreme":extreme,"digest":digest(model),"parts":model.get_child_count()});model.free()
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/utility_family_profiles.json",FileAccess.WRITE);f.store_string(JSON.stringify({"cases":cases,"triangles_checked":triangle_count,"failures":failures,"records":records},"\t"));print("UTILITY_FAMILY_PROFILES ",cases," failures ",failures.size())
	for failure in failures.slice(0,30):print(failure)
	quit(0 if failures.is_empty() else 1)
