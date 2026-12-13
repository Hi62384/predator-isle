extends "res://studio_sources/PredatorIsleItemGenerator/tests/UtilityMaterialRevisionTest.gd"
func config_for(prof:Dictionary)->Dictionary:
	var c={"blueprint_id":prof.backend_id,"profile_id":prof.id,"seed":731,"quality":.8,"condition":.92,"lod":1,"materials":{"head":"steel","handle":"hardwood","body":"hardwood","fittings":"steel","wrap":"leather"},"parameters":{},"attachments":{},"optional_components":{}}
	for parameter in prof.parameters:c.parameters[parameter.id]=parameter.default
	for component in prof.components:
		c.materials[component.backend_material_key]=component.default_material
		if not component.required:c.optional_components[component.id]=component.enabled_default
	return c
func run()->void:
	var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/utility_family_profiles.json"));var records:Array=[]
	for family in data.families:
		for prof in data.families[family]:
			var cfg=config_for(prof);var bp={"id":prof.backend_id};var model=U.generate(bp,cfg);inspect(model,prof.id+"/default");cases+=1;var initial=digest(model);model.free()
			for parameter in prof.parameters:
				var hashes:Array=[]
				for endpoint in ["min","max"]:
					var c=cfg.duplicate(true);c.parameters[parameter.id]=parameter[endpoint];var root=U.generate(bp,c);inspect(root,prof.id+"/"+parameter.id+"/"+endpoint);cases+=1;hashes.append(digest(root));root.free()
				if hashes[0]==hashes[1]:failures.append(prof.id+" inactive_parameter "+parameter.id)
			for component in prof.components:
				if component.required:continue
				var c=cfg.duplicate(true);c.optional_components[component.id]=not component.enabled_default;var root=U.generate(bp,c);inspect(root,prof.id+"/toggle/"+component.id);cases+=1
				if digest(root)==initial:failures.append(prof.id+" inactive_optional "+component.id)
				root.free()
			records.append({"family":family,"profile":prof.id,"default_digest":initial})
	var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/utility_family_contract.json",FileAccess.WRITE);file.store_string(JSON.stringify({"cases":cases,"triangles_checked":triangle_count,"failures":failures,"records":records},"\t"));print("UTILITY_FAMILY_CONTRACT ",cases," failures ",failures.size())
	for failure in failures.slice(0,40):print(failure)
	quit(0 if failures.is_empty() else 1)
