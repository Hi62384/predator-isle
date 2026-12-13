extends "res://studio_sources/PredatorIsleItemGenerator/tests/MeleeMaterialRevisionTest.gd"
func run()->void:
	var data:Dictionary=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/blade_axe_profiles.json"));var records:Array=[];var cases:=0
	for family in data:
		for profile in data[family]:
			for variant in range(3):
				var cfg:Dictionary=R.default_config(profile.backend_id);cfg.profile_id=profile.id;cfg.optional_components={};cfg.parameters={};cfg.materials={"head":"steel","handle":"hardwood","fittings":"steel","wrap":"leather"};cfg.attachments={};cfg.lod=variant
				for spec in profile.parameters:cfg.parameters[spec.id]=spec.default
				for component in profile.components:
					if not component.required:cfg.optional_components[component.id]=component.enabled_default if variant==0 else true
				if variant==1:cfg.materials.handle="bamboo";cfg.materials.fittings="braided_natural_rope";cfg.materials.wrap="braided_natural_rope"
				elif variant==2:cfg.materials.head="obsidian";cfg.materials.handle="bone";cfg.materials.fittings="rawhide";cfg.materials.wrap="canvas";cfg.condition=.2;cfg.quality=.3
				var root:=P.generate(R.get_blueprint(profile.backend_id),cfg);audit(root,family+"/"+profile.id+"/"+str(variant));var vertices:=0
				for n in root.find_children("*","MeshInstance3D",true,false):vertices+=n.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX].size()
				records.append({"family":family,"profile":profile.id,"variant":variant,"vertices":vertices});root.free();cases+=1
	var file:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/explicit_blade_axe_profiles.json",FileAccess.WRITE);file.store_string(JSON.stringify({"cases":cases,"checks":checks,"records":records,"failures":failures},"\t"));print("EXPLICIT BLADE AXE ",cases," failures ",failures.size())
	for failure in failures.slice(0,30):print(failure)
	quit(0 if failures.is_empty() else 1)
