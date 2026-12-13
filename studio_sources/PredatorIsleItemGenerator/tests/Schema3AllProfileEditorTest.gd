extends SceneTree
var failures=[]
func _init():call_deferred("run")
func run():
 var app=load("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/Schema3EditorHarness.gd").new();root.add_child(app)
 app._build_theme();app._build_ui();app.registry=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd");app.materials=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd");app.generator=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
 var count=0
 for bp in app.registry.all():
  for profile in app.registry.profiles(str(bp.id)):
   app.selected=bp;app.selected_id=str(bp.id);app.config=app.registry.default_config(str(bp.id),str(profile.id));app._refresh_profiles();app._rebuild_customizer()
   count+=1
   if app.active_profile.id!=profile.id:failures.append(str(bp.id)+" profile selection mismatch")
   for attachment in profile.get("attachments",[]):
    if str(attachment.id) in ["grip_wrap","guard","pommel"]:failures.append(str(bp.id)+" structural option in attachment tab")
   for control in app.tab_fields.Attachments.find_children("*","CheckButton",true,false):
    if control.button_pressed and control.disabled:failures.append(str(bp.id)+" unavailable attachment enabled")
   await process_frame
 app.queue_free();await process_frame
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/schema3_all_profile_editor.json",FileAccess.WRITE);file.store_string(JSON.stringify({"profiles_built":count,"failures":failures,"scope":"Actual public definitions instantiated into editor controls; this is not geometry or native layout approval."},"\t"))
 print("ALL_PROFILE_EDITOR ",count," failures=",failures);quit(0 if failures.is_empty() else 1)
