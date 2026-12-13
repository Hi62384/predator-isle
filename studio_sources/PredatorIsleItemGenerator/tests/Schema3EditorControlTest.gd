extends SceneTree
var failures=[]
var checks=0
func _init():call_deferred("run")
func check(ok:bool,message:String):
 checks+=1
 if not ok:failures.append(message)
func settle():
 for i in range(5):await process_frame
func run():
 var app=load("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/Schema3EditorHarness.gd").new();root.add_child(app)
 app._build_theme();app._build_ui()
 app.registry=load("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/Schema3EditorRegistry.gd");app.generator=load("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/Schema3EditorGenerator.gd");app.materials=load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
 app.blueprints=app.registry.all();app.started=true;app._refresh_browser();app._select_id("test_family");await settle()
 check(app.editor_tabs.get_tab_count()==5,"Five separate editor tabs")
 check(app.profile_select.item_count==2,"Profiles listed including unavailable definition")
 check(app.config.schema_version==3,"Canonical schema3 config")
 check(app.result.root is Node3D,"Fixture generation installed")
 var controls=app.tab_fields.Components.find_children("*","CheckButton",true,false)
 check(controls.size()==1,"Only optional component has toggle")
 controls[0].button_pressed=true;await settle()
 check(app.config.components.guard.enabled,"Optional construction state changed independently")
 var attachments=app.tab_fields.Attachments.find_children("*","CheckButton",true,false)
 check(attachments.size()==2,"Independent attachment controls")
 check(attachments[1].disabled,"Missing attachment disabled")
 attachments[0].button_pressed=true
 check(app.config.attachments.sling.enabled,"Attachment removable state saved")
 await settle()
 check(app.config.attachments.sling.parameters.length==.9,"Enabled attachment parameters initialized")
 var attachment_sliders=app.tab_fields.Attachments.find_children("*","HSlider",true,false)
 check(attachment_sliders.size()==1,"Only available enabled attachment exposes settings")
 attachment_sliders[0].value=1.1
 check(is_equal_approx(app.config.attachments.sling.parameters.length,1.1),"Attachment parameter updates canonical state")
 check(not app.config.attachments.has("guard"),"Construction guard not accessory")
 check(app._availability_text(app.selected).contains("visual review pending"),"Availability not visual approval")
 app.config.components["rear_face"]={"enabled":true,"material_id":"steel"}
 app.active_profile.components.append({"id":"rear_face","required":false,"enabled_default":false,"materials":["steel"],"default_material":"steel","incompatible_with":["guard"]})
 app._set_component_enabled("guard",true)
 check(not app.config.components.rear_face.enabled,"Conflicting optional construction switches off coherently")
 check(not app._parameter_enabled({"inactive_when":{"component":"guard","enabled":true}}),"Construction-dependent parameter disabled")
 check(app._parameter_enabled({"inactive_when":{"component":"guard","enabled":false}}),"Relevant parameter remains enabled")
 app.active_profile.components.append({"id":"integrated_face","required":true,"enabled_default":true,"material_source":"body","material_editable":false,"materials":["hardwood","steel"],"default_material":"steel"})
 app.config.components.integrated_face={"enabled":true,"material_id":"steel"}
 app._rebuild_customizer();await settle()
 check(app.config.components.integrated_face.material_id==app.config.components.body.material_id,"Integrated component inherits material")
 var material_choices=app.tab_fields.Components.find_children("*","OptionButton",true,false)
 check(material_choices[-1].disabled,"Integrated material selector is read-only")
 app._select_profile(1);await settle()
 check(app.viewer.current==null,"Unavailable profile clears prior preview")
 check(app.export_button.disabled,"Unavailable profile cannot export")
 app._select_id("test_family");app._select_id("missing_firearm");await settle()
 check(app.viewer.current==null,"Rapid item switch does not retain stale geometry")
 app.search.text="unmatchable";app._refresh_browser();check(app.browser.item_count==0,"Empty filter safe")
 app.search.text="";app._refresh_browser();check(app.browser.item_count==2,"Filter restores definitions")
 app.queue_free();await settle()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/schema3_editor_control_test.json",FileAccess.WRITE);f.store_string(JSON.stringify({"checks":checks,"failures":failures,"scope":"UI control/lifecycle fixtures only; no model quality or public-registry integration claim"},"\t"))
 print("SCHEMA3_EDITOR_CONTROLS ",checks," failures=",failures);quit(0 if failures.is_empty() else 1)
