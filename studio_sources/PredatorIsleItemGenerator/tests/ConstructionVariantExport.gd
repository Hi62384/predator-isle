extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var variants=[{"id":"workbench","family":"crafting_station","profile":"workbench","changes":{}},{"id":"woodworking","family":"crafting_station","profile":"woodworking","changes":{}},{"id":"wall_window","family":"building_module","profile":"wall","changes":{"window_section":{"enabled":true}}},{"id":"platform_bamboo","family":"building_module","profile":"platform","changes":{"frame":{"material_id":"bamboo"},"supports":{"material_id":"bamboo"}}},{"id":"roof_metal","family":"building_module","profile":"roof","changes":{"frame":{"material_id":"steel"},"panels":{"material_id":"steel"}}},{"id":"wall_stone","family":"building_module","profile":"wall","changes":{"panels":{"material_id":"granite"}}},{"id":"bench_metal_frame","family":"crafting_station","profile":"workbench","changes":{"frame":{"material_id":"steel"},"work_surface":{"material_id":"steel"},"lower_shelf":{"enabled":false}}}]
 var records=[]
 for v in variants:
  var cfg=R.default_config(v.family,v.profile)
  for key in v.changes:
   for field in v.changes[key]:cfg.components[key][field]=v.changes[key][field]
  var result=G.generate(cfg)
  if result.get("root")==null:errors.append([v.id,result.get("validation")]);continue
  var output=IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_exports/"+v.id+".glb")
  if not output.get("ok",false):errors.append([v.id,output])
  records.append({"variant":v.id,"configuration":cfg,"triangles":result.get("triangles"),"export":output});result.root.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_variants.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"errors":errors},"  "));f.close()
 print("CONSTRUCTION_VARIANTS ",records.size()," errors ",errors);quit(0 if errors.is_empty() else 1)
