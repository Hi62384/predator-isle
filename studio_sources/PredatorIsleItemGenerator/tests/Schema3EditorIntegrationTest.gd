extends SceneTree
var failures=[]
var checks=0
func _init():call_deferred("run")
func check(ok:bool,message:String):
 checks+=1
 if not ok:failures.append(message)
func settle(frames:int=8):
 for i in range(frames):await process_frame
func run():
 for path in ["user://schema3_editor_integration.item.json","user://schema3_editor_export.glb","user://schema3_editor_export.item.json"]:
  if FileAccess.file_exists(path):DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
 var app=load("res://studio_sources/PredatorIsleItemGenerator/scenes/Main.tscn").instantiate();root.add_child(app);await settle()
 check(app.started,"Real editor initialized")
 check(app.blueprints.size()==80,"Single public80-definition catalog")
 check(app.editor_tabs.get_tab_count()==5,"Five actual tabs")
 check(app.config.get("schema_version")==3,"Default config canonical")
 check(app.config.has("profile_id") and app.config.has("components"),"Profile and structural components exist")
 check(app.result.get("root") is Node3D,"Default actual geometry generated")
 var first_config:Dictionary=app.config.duplicate(true)
 var save_path="user://schema3_editor_integration.item.json"
 app.dialog_action="save";app._file_selected(save_path)
 check(FileAccess.file_exists(save_path),"UI save writes canonical config")
 var saved=JSON.parse_string(FileAccess.get_file_as_string(save_path))
 check(saved is Dictionary and saved.get("format")=="predator_isle_item_v3" and saved.get("config",{}).get("schema_version")==3,"Saved schema3 envelope identity")
 check(saved.get("generated_statistics") is Dictionary,"Read-only derived statistics snapshot saved")
 saved.generated_statistics["mass_kg"]=-999
 var edited=FileAccess.open(save_path,FileAccess.WRITE);edited.store_string(JSON.stringify(saved));edited.close()
 app.config.seed=int(app.config.seed)+123
 app.dialog_action="load";app._file_selected(save_path);await settle()
 print("LOAD_DEBUG expected=",first_config.seed,"/",first_config.profile_id," actual=",app.config.seed,"/",app.config.profile_id," notice=",app.notice.dialog_text)
 check(app.config.seed==first_config.seed and app.config.profile_id==first_config.profile_id,"UI load reconstructs saved seed/profile")
 check(app.config.components==first_config.components,"UI load preserves component materials/toggles")
 check(float(app.result.stats.get("mass_kg",0))>=0,"Loaded statistics recomputed, not trusted from edited snapshot")
 app.dialog_action="export";app._file_selected("user://schema3_editor_export.glb")
 check(FileAccess.file_exists("user://schema3_editor_export.glb"),"Actual GLB export from UI")
 check(FileAccess.file_exists("user://schema3_editor_export.item.json"),"Export metadata written")
 var missing_id=""
 for bp in app.blueprints:
  if not bp.get("geometry_available",false):missing_id=str(bp.id);break
 check(not missing_id.is_empty(),"Missing definitions represented honestly")
 if not missing_id.is_empty():
  app._select_id(missing_id);await settle()
  check(app.viewer.current==null,"Missing model clears actual old preview")
  check(app.export_button.disabled,"Missing model export disabled")
 app._select_id(str(first_config.blueprint_id));await settle()
 check(app.result.get("root") is Node3D,"Return from unavailable restores real geometry")
 var attachment_controls=app.tab_fields.Attachments.find_children("*","CheckButton",true,false)
 for control in attachment_controls:
  if not control.disabled:
   control.button_pressed=true;await settle()
   check(app.generator.validate(app.config).valid,"Actual available attachment toggle emits valid canonical state")
   check(app.result.get("root") is Node3D,"Actual attachment toggle preserves generation")
   break
 var valid_config=app.config.duplicate(true)
 app.config.quality=-1.0;app._generate();await settle()
 check(not app.config.is_empty() and app.config.quality==-1.0,"Rejected generation retains editable request")
 check(app.viewer.current==null and app.export_button.disabled,"Rejected generation clears stale export preview")
 app.config=valid_config;app._generate();await settle()
 check(app.result.get("root") is Node3D,"Corrected configuration recovers after rejection")
 var selection_count=app.profile_select.item_count
 check(selection_count>0,"Actual profiles exposed")
 app.search.text="__none__";app._refresh_browser();check(app.browser.item_count==0,"Search empty result")
 app.search.text="";app._refresh_browser();check(app.browser.item_count==80,"Search restores one catalog")
 app.queue_free();await settle()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/schema3_editor_integration.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checks":checks,"failures":failures},"\t"))
 print("SCHEMA3_EDITOR_INTEGRATION ",checks," failures=",failures);quit(0 if failures.is_empty() else 1)
