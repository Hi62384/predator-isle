extends SceneTree
var errors=[]
func _init():call_deferred("run")
func run():
 var app=load("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/Schema3MethodFilterHarness.gd").new();root.add_child(app)
 app._build_theme();app._build_ui()
 app.registry=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd");app.generator=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd");app.materials=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
 app.blueprints=app.registry.all();app.started=true
 for index in [1,2]:
  app.methods.select(index);app._refresh_browser()
  var found=false
  for row in app.filtered:
   if row.id=="crafting_station":found=true
  if not found:errors.append("Station family absent for method "+str(index))
  app._select_id("crafting_station")
  if index==1 and not app.config.profile_id in ["workbench","woodworking"]:errors.append("Procedural filter selected nonprocedural station")
  if index==2 and app.config.profile_id in ["workbench","woodworking"]:errors.append("Hybrid filter selected procedural station")
 app.free();await process_frame
 print("SCHEMA3_METHOD_FILTER ",errors)
 quit(0 if errors.is_empty() else 1)
