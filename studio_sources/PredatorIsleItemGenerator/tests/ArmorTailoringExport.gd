extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
func _init():call_deferred("run")
func run():
 DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/armor_tailoring_exports")
 var failures=[]
 var groups={"armor_cloth_padded":["light_cloth","quilted","heavy_padded","insulated"],"armor_leather":["hunter","reinforced","layered","long_coat"],"armor_bone_chitin":["bone","insect_shell","mixed_scavenger","alien_shell"],"armor_rigid_plated":["wood","stone","bronze","iron","steel","titanium","heavy_segmented"],"armor_technical_protection":["tactical","heavy","cave","cold_weather","diving","chemical_biological","radiation","alien_contamination"]}
 var fragments=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/armor_family_profiles.json"));fragments=fragments.get("families",fragments)
 for family in groups:
  for profile in groups[family]:
   var cfg=R.default_config(family,profile)
   for spec in fragments[family]:
    if spec.id==profile:
     for parameter in spec.parameters:
      if cfg.parameters[parameter.id]!=parameter.default:failures.append(profile+": stale parameter default "+parameter.id)
     for component in spec.components:
      if cfg.components[component.id].material_id!=component.default_material:failures.append(profile+": stale material default "+component.id)
   var result=G.generate(cfg)
   if result.root==null:failures.append({"profile":profile,"errors":result.get("errors",[])});continue
   var output=IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/armor_tailoring_exports/"+profile+".glb")
   if output.has("error"):failures.append(output)
   result.root.free()
 print("ARMOR_TAILORING_EXPORT ",failures);quit(0 if failures.is_empty() else 1)
