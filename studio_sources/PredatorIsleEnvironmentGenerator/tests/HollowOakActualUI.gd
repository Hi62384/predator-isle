extends SceneTree
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
var app
var rows:Array=[]
const FOLDER="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/oak_taper097/hollow_ui_actual"
func _initialize():call_deferred("run")
func idle():
 var deadline=Time.get_ticks_msec()+30000
 while Time.get_ticks_msec()<deadline:
  await create_timer(.01).timeout
  if not app.jobs.busy and app.jobs.queue.is_empty() and app.jobs.thread==null and app.debounce.is_stopped():return true
 return false
func run():
 DirAccess.make_dir_recursive_absolute(FOLDER)
 app=load("res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/Main.tscn").instantiate();root.add_child(app)
 await idle();app.jobs.cache.directory="/tmp/oak_taper_actual_ui_%d"%Time.get_ticks_usec();app.jobs.cache.clear()
 app.select_prop_id("tree_hollow_tree")
 for seed_value in [0,6,785122]:
  app.seed_input.value=seed_value;app.regenerate();var done=await idle()
  var result=app.current_result;var output={}
  if result.has("node"):output=Exporter.export_prop(result.node,FOLDER.path_join("hollow_ui_seed%d.glb"%seed_value))
  rows.append({"seed":seed_value,"dna":app.read_dna(),"triangles":result.get("triangles",0),"metadata":result.get("metadata",{}),"export":output,"passed":done and result.has("node") and not output.has("error") and int(result.get("triangles",0))<=16000})
 app.cancel_generation();await idle();app.queue_free();await process_frame
 var passed=rows.all(func(r):return r.passed)
 var f=FileAccess.open(FOLDER.path_join("report.json"),FileAccess.WRITE);f.store_string(JSON.stringify({"passed":passed,"rows":rows,"scope":"Actual Main widgets, job worker and exporter; headless Linux, not native Windows"},"\t"));f.close()
 print("HOLLOW_ACTUAL_UI ",passed);quit(0 if passed else 1)
