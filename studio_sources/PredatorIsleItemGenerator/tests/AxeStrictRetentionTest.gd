extends "res://studio_sources/PredatorIsleItemGenerator/tests/MeleeMaterialRevisionTest.gd"
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
func run()->void:
	var count:=0;var records:Array=[]
	for detail in [0,1,2]:
		for handle in ["hardwood","bone","horn"]:
			for head in ["stone","obsidian"]:
				for fitting in ["woven_rope","leather","steel"]:
					for diameter in [.018,.031,.055]:
						var cfg:Dictionary=R.default_config("axe");cfg.materials.handle=handle;cfg.materials.head=head;cfg.materials.fittings=fitting;cfg.parameters.thickness=diameter;cfg.lod=detail
						var root:=P.generate(R.get_blueprint("axe"),cfg);var label:String="%s/%s/%s/%.3f/LOD%d"%[handle,head,fitting,diameter,detail];audit(root,label);var triangles:=0
						for n in root.find_children("*","MeshInstance3D",true,false):
							for si in n.mesh.get_surface_count():
								var a=n.mesh.surface_get_arrays(si);triangles+=(a[Mesh.ARRAY_INDEX].size() if a[Mesh.ARRAY_INDEX]!=null and a[Mesh.ARRAY_INDEX].size()>0 else a[Mesh.ARRAY_VERTEX].size())/3
						records.append({"case":label,"triangles":triangles});root.free();count+=1
	var file:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/axe_strict_retention.json",FileAccess.WRITE);file.store_string(JSON.stringify({"cases":count,"checks":checks,"records":records,"failures":failures},"\t"));print("AXE STRICT RETENTION ",count," failures ",failures.size())
	for failure in failures.slice(0,20):print(failure)
	quit(0 if failures.is_empty() else 1)
