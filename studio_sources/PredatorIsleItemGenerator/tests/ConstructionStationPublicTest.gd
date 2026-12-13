extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_exports")
 var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/construction_station_profiles.json"))
 var records=[]
 for family in data.families:
  for profile in data.families[family]:
   var cfg=R.default_config(family,profile.id)
   var result=G.generate(cfg)
   if result.get("root")==null:errors.append([family,profile.id,result.get("validation")]);continue
   var output=IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_exports/"+profile.id+".glb")
   if not output.get("ok",false):errors.append([profile.id,output])
   records.append({"family":family,"profile":profile.id,"triangles":result.get("triangles"),"generation_ms":result.get("generation_ms"),"export":output})
   if family=="building_module":
    var sceneout=IO.export_item(result,"user://construction_"+profile.id+".tscn")
    if not sceneout.get("ok",false):errors.append([profile.id,"scene export",sceneout])
    else:
     var scene=load(sceneout.path)
     if scene==null:errors.append([profile.id,"scene load failed"])
     else:
      var instance=scene.instantiate()
      if instance.find_children("*","StaticBody3D",true,false).is_empty():errors.append([profile.id,"collision absent"])
      instance.free()
   result.root.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_public_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"errors":errors},"  "));f.close()
 print("CONSTRUCTION_PUBLIC ",records.size()," errors ",errors);quit(0 if errors.is_empty() else 1)
