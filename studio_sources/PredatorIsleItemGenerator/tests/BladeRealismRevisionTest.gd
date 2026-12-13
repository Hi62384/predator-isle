extends "res://studio_sources/PredatorIsleItemGenerator/tests/MeleeMaterialRevisionTest.gd"
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/BladeWeaponProfiles.gd")
const AX=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
func run()->void:
 var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/blade_axe_profiles.json"));var cases=0
 for profile in data.blade_weapon:
  for material in ["steel","obsidian","hardwood"]:
   for variant in range(3):
    var cfg=R.default_config(profile.backend_id);cfg.profile_id=profile.id;cfg.optional_components={};cfg.parameters={};cfg.materials={"head":material,"handle":"bamboo" if variant==1 else "hardwood","fittings":"steel","wrap":"braided_natural_rope"};cfg.attachments={};cfg.lod=variant;cfg.seed=[4,731,9021][variant]
    for spec in profile.parameters:cfg.parameters[spec.id]=spec.default
    for component in profile.components:
     if not component.required:cfg.optional_components[component.id]=true
    if variant==2:
     cfg.parameters.length=profile.parameters[0].max;cfg.parameters.width=profile.parameters[1].min;cfg.parameters.thickness=.002
    var root=P.generate(R.get_blueprint(profile.backend_id),cfg);audit(root,profile.id+"/"+material+"/"+str(variant));root.free();cases+=1
 # Every exposed numeric design bound and discrete option must remain a closed mesh.
 for profile in data.blade_weapon:
  for spec in profile.parameters:
   var values:Array=spec.get("options",[spec.get("min",spec.default),spec.get("max",spec.default)])
   for value in values:
    var cfg=R.default_config(profile.backend_id);cfg.profile_id=profile.id;cfg.optional_components={"guard":true,"pommel":true,"grip_wrap":true};cfg.parameters={};cfg.materials={"head":"steel","handle":"hardwood","fittings":"steel","wrap":"leather"};cfg.attachments={};cfg.lod=0
    for parameter in profile.parameters:cfg.parameters[parameter.id]=parameter.default
    cfg.parameters[spec.id]=value
    var root=P.generate(R.get_blueprint(profile.backend_id),cfg);audit(root,profile.id+"/"+spec.id+"/"+str(value));root.free();cases+=1
 # Hook absent must remain deterministic and unchanged by unrelated blade data.
 var d=AX.design(R.default_config("axe"));var baseline=[]
 for j in range(41):baseline.append(AX.shaft(d,float(j)/40))
 var copy=d.duplicate(true);copy.unrelated_blade_test=true
 for j in range(41):
  if AX.shaft(copy,float(j)/40)!=baseline[j]:failures.append("Unrelated hook changed axe shaft")
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/blade_realism_revision.json",FileAccess.WRITE);file.store_string(JSON.stringify({"cases":cases,"checks":checks,"failures":failures},"\t"));print("BLADE_REALISM ",cases," checks ",checks," failures ",failures)
 quit(0 if failures.is_empty() else 1)
