extends "res://studio_sources/PredatorIsleItemGenerator/tests/MeleeMaterialRevisionTest.gd"
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
func run()->void:
	var records:Array=[];var cases:=0
	for id in ["axe","knife","club","improvised_melee_weapon"]:
		var bp:Dictionary=R.get_blueprint(id)
		if bp.is_empty():failures.append("missing "+id);continue
		for wrap in ["woven_rope","plant_fiber","leather","hide","rubber","heavy_fabric"]:
			for extreme in [false,true]:
				var cfg:Dictionary=R.default_config(id);cfg.materials.wrap=wrap;cfg.seed=4 if extreme else 731;cfg.attachments.grip_wrap=true;cfg.attachments.lanyard=true;cfg.materials.fittings="steel"
				if extreme:
					for spec in bp.parameters:
						if spec.id in ["length","thickness"]:cfg.parameters[spec.id]=spec.max
				var root:=P.generate(bp,cfg);var label:String=id+"/"+wrap+"/"+str(extreme);audit(root,label);var found:=false;var triangles:=0
				for n in root.find_children("*","MeshInstance3D",true,false):
					for si in n.mesh.get_surface_count():
						var ar=n.mesh.surface_get_arrays(si);triangles+=(ar[Mesh.ARRAY_INDEX].size() if ar[Mesh.ARRAY_INDEX]!=null and ar[Mesh.ARRAY_INDEX].size()>0 else ar[Mesh.ARRAY_VERTEX].size())/3
					if str(n.name) in ["GripWrap","GripSleeve"]:
						found=true
						if str(n.get_meta("material_id",""))!=wrap:failures.append(label+" incorrect grip material")
				if not found:failures.append(label+" missing grip")
				records.append({"case":label,"triangles":triangles});root.free();cases+=1
	var cfg:Dictionary=R.default_config("axe");var signatures:Array=[];var seed_profiles:Array=[]
	for seed_value in [4,73,731,9021]:
		cfg.seed=seed_value;var d:=AX.design(cfg);var h:=AX.head_design(d);var profile:Array=[]
		for j in range(h.sections.size()):
			for angle in [0.0,PI*.5,PI,PI*1.5]:profile.append(AX.head_point(h,j,angle,d))
		seed_profiles.append(profile);signatures.append(JSON.stringify(profile))
	for i in range(signatures.size()):
		for j in range(i):
			var delta:=0.0
			for k in range(seed_profiles[i].size()):delta=maxf(delta,seed_profiles[i][k].distance_to(seed_profiles[j][k]))
			if delta<.004:failures.append("structural seed silhouette differs by less than 4mm")
	var qc:Array=[];cfg.seed=731
	for q in [.3,1.0]:
		for c in [.2,1.0]:
			cfg.quality=q;cfg.condition=c;var d:=AX.design(cfg);var h:=AX.head_design(d);var points:Array=[]
			for t in [.08,.2,.4,.7]:
				for angle in [0.0,PI*.25,PI*.5]:points.append(AX.shaft_point(d,t,angle))
			for j in range(h.sections.size()):points.append(AX.head_point(h,j,PI*.25,d))
			qc.append({"quality":q,"condition":c,"geometry":JSON.stringify(points)})
	for i in range(qc.size()):
		for j in range(i):
			if qc[i].geometry==qc[j].geometry:failures.append("inert quality/condition geometry")
	var file:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/wrap_variation_revision.json",FileAccess.WRITE);file.store_string(JSON.stringify({"cases":cases,"checks":checks,"records":records,"seed_profiles":seed_profiles,"quality_condition":qc,"failures":failures},"\t"));print("WRAP VARIATION ",cases," cases failures ",failures.size())
	for failure in failures.slice(0,15):print(failure)
	quit(0 if failures.is_empty() else 1)
