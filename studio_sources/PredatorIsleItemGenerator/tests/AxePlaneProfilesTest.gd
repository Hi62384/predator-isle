extends "res://studio_sources/PredatorIsleItemGenerator/tests/MeleeMaterialRevisionTest.gd"
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
func run():
 var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/blade_axe_profiles.json"));var cases=0
 for profile in data.axe:
  for material in ["steel","obsidian","hardwood"]:
   for variant in range(3):
    var cfg={"profile_id":profile.id,"blueprint_id":"axe","seed":[4,731,9021][variant],"quality":[1.0,.8,.25][variant],"condition":[1.0,.92,.3][variant],"lod":variant,"parameters":{},"materials":{"head":material,"handle":"hardwood","fittings":"steel","wrap":"leather"},"optional_components":{}}
    for spec in profile.parameters:cfg.parameters[spec.id]=spec.default
    cfg.parameters.thickness=[.018,.039,.060][variant]
    for c in profile.components:
     if not c.required:cfg.optional_components[c.id]=c.enabled_default
    var root=Node3D.new();AX.build(root,cfg);audit(root,profile.id+"/"+material+"/"+str(variant));root.free();cases+=1
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/axe_plane_profiles.json",FileAccess.WRITE);file.store_string(JSON.stringify({"cases":cases,"checks":checks,"failures":failures},"\t"))
 print("AXE PLANE PROFILES ",cases," checks ",checks," failures ",failures)
 quit(0 if failures.is_empty() else 1)
