extends SceneTree
# Run WITHOUT --headless, under parent-controlled native window coordination.
# This opens the real production UI, selects representative items, samples actual rendering counters, then exits.
var records:Array=[]
func _init()->void:call_deferred("run")
func run()->void:
 var ui=load("res://studio_sources/PredatorIsleItemGenerator/scenes/Main.tscn").instantiate();root.add_child(ui)
 for id in ["axe","glock_17","m1911","akm","armor_bone_chitin","forge"]:
  ui.call("_select_id",id)
  for frame in 45:await process_frame
  var row={"id":id,"driver":RenderingServer.get_current_rendering_method(),"adapter":RenderingServer.get_video_adapter_name(),"vendor":RenderingServer.get_video_adapter_vendor(),"server":{},"performance":{},"viewports":[]}
  for key in ClassDB.class_get_integer_constant_list("RenderingServer"):
   if key.begins_with("RENDERING_INFO_") and not key.ends_with("_MAX"):
    row.server[key]=RenderingServer.get_rendering_info(ClassDB.class_get_integer_constant("RenderingServer",key))
  for key in ClassDB.class_get_integer_constant_list("Performance"):
   if key.begins_with("RENDER_") or key in ["MEMORY_STATIC","OBJECT_COUNT","OBJECT_RESOURCE_COUNT","TIME_FPS"]:
    row.performance[key]=Performance.get_monitor(ClassDB.class_get_integer_constant("Performance",key))
  scan_viewports(root,row.viewports)
  records.append(row)
  print(JSON.stringify(row))
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/independent/actual_viewer_resource_probe.json",FileAccess.WRITE)
 f.store_string(JSON.stringify({"note":"Actual renderer counters on this cloud adapter, not dedicated VRAM measurement or average-Windows-PC FPS guarantee. Counters may include GUI and offscreen passes; sampling is after45frames, not benchmark workload. Fixed manufactured mesh LOD selector does not promise triangle reduction.","items":records},"\t"));f.close();quit()
func scan_viewports(n:Node,out:Array)->void:
 if n is Viewport:
  var d={"path":str(n.get_path()),"counters":{}}
  for key in ClassDB.class_get_integer_constant_list("Viewport"):
   if key.begins_with("RENDER_INFO_") and not key.begins_with("RENDER_INFO_TYPE_") and not key.ends_with("_MAX"):
    d.counters[key]=n.get_render_info(Viewport.RENDER_INFO_TYPE_VISIBLE,ClassDB.class_get_integer_constant("Viewport",key))
  d["passes"]={}
  for pass_name in ["RENDER_INFO_TYPE_VISIBLE","RENDER_INFO_TYPE_SHADOW","RENDER_INFO_TYPE_CANVAS"]:
   var pass_id=ClassDB.class_get_integer_constant("Viewport",pass_name)
   d.passes[pass_name]={"draw_calls":n.get_render_info(pass_id,Viewport.RENDER_INFO_DRAW_CALLS_IN_FRAME),"objects":n.get_render_info(pass_id,Viewport.RENDER_INFO_OBJECTS_IN_FRAME),"primitives":n.get_render_info(pass_id,Viewport.RENDER_INFO_PRIMITIVES_IN_FRAME)}
  out.append(d)
 for c in n.get_children():scan_viewports(c,out)
