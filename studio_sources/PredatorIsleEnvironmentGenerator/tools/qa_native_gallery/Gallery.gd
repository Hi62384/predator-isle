extends Control
## QA-only actual-engine gallery. Not a feature of the delivered application.
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Registry=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const Viewer=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/ui/PropViewer.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const REVIEW_IDS=[]
const TILE_COUNT=6
const COLUMN_COUNT=3
const ADD_COMPARISON=true
const COMPARISON_ONLY=false
const CLOSEUP_LAST=false
const EXTRA_IDS=["tree_hollow_tree","tree_moss_covered_tree","tree_fungal_infested_tree","tree_spruce","tree_fir","plant_columnar_cactus","root_vine_broken_stumps","rock_pumice"]
var registry=Registry.new()
var generator=Generator.new()
var ids:Array=[]
var viewers:Array=[]
var labels:Array=[]
var infos:Array=[]
var panels:Array=[]
var page=0
var busy=false
var previous:Button
var next:Button
var page_select:OptionButton
var status:Label
var mode_select:OptionButton
var records:Array=[]
var errors:Array=[]
var selected_seed=785122
var comparison_start=0
var output="user://native_gallery_manifest.json"

func _ready():
	registry.load_catalog();generator.prepare()
	ids=[] if COMPARISON_ONLY else (registry.curated_ids.keys() if REVIEW_IDS.is_empty() else REVIEW_IDS.duplicate())
	if REVIEW_IDS.is_empty() and not COMPARISON_ONLY:
		for id in EXTRA_IDS:
			if not ids.has(id) and registry.variant_groups.has(id):ids.append(id)
	comparison_start=ids.size()
	if ADD_COMPARISON:
		while ids.size()%TILE_COUNT!=0:ids.append("")
		comparison_start=ids.size()
		ids.append_array(["tree_oak","tree_oak","tree_oak","tree_oak","tree_moss_covered_tree","tree_fungal_infested_tree"])
	var background=ColorRect.new();background.color=Color("101820");background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT);background.mouse_filter=Control.MOUSE_FILTER_IGNORE;add_child(background)
	var margin=MarginContainer.new();margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for side in ["left","right","top","bottom"]:margin.add_theme_constant_override("margin_"+side,10)
	add_child(margin)
	var outer=VBoxContainer.new();margin.add_child(outer)
	var header=HBoxContainer.new();outer.add_child(header)
	previous=button(header,"Previous",func():show_page(page-1))
	next=button(header,"Next",func():show_page(page+1))
	page_select=OptionButton.new()
	for index in ceili(ids.size()/float(TILE_COUNT)):page_select.add_item("Page %d / %d"%[index+1,ceili(ids.size()/float(TILE_COUNT))])
	page_select.item_selected.connect(func(index):show_page(index));header.add_child(page_select)
	button(header,"Rotate all 90°",func():
		for view in viewers:view.yaw+=PI/2;view._update_camera();view.viewport.render_target_update_mode=SubViewport.UPDATE_ONCE)
	button(header,"Reset views",func():
		for view in viewers:view.reset_camera();view.viewport.render_target_update_mode=SubViewport.UPDATE_ONCE)
	mode_select=OptionButton.new()
	for value in ["textured","clay","wireframe"]:mode_select.add_item(value.capitalize())
	mode_select.item_selected.connect(func(index):
		for view in viewers:view.set_mode(["textured","clay","wireframe"][index]);view.viewport.render_target_update_mode=SubViewport.UPDATE_ONCE)
	header.add_child(mode_select)
	status=Label.new();status.size_flags_horizontal=Control.SIZE_EXPAND_FILL;status.horizontal_alignment=HORIZONTAL_ALIGNMENT_RIGHT;header.add_child(status)
	var instructions=Label.new();instructions.text="QA ONLY · actual production assets/viewer · seed785122 · Medium · Drag each tile to orbit, wheel to zoom · PageUp/PageDown";instructions.add_theme_font_size_override("font_size",13);outer.add_child(instructions)
	var grid=GridContainer.new();grid.columns=COLUMN_COUNT;grid.size_flags_vertical=Control.SIZE_EXPAND_FILL;grid.size_flags_horizontal=Control.SIZE_EXPAND_FILL;outer.add_child(grid)
	for index in TILE_COUNT:
		var panel=PanelContainer.new();panel.size_flags_horizontal=Control.SIZE_EXPAND_FILL;panel.size_flags_vertical=Control.SIZE_EXPAND_FILL;grid.add_child(panel);panels.append(panel)
		var box=VBoxContainer.new();box.size_flags_horizontal=Control.SIZE_EXPAND_FILL;box.size_flags_vertical=Control.SIZE_EXPAND_FILL;panel.add_child(box)
		var label=Label.new();label.add_theme_font_size_override("font_size",17);label.horizontal_alignment=HORIZONTAL_ALIGNMENT_CENTER;box.add_child(label);labels.append(label)
		var info=Label.new();info.add_theme_font_size_override("font_size",12);info.horizontal_alignment=HORIZONTAL_ALIGNMENT_CENTER;box.add_child(info);infos.append(info)
		var view=Viewer.new();view.custom_minimum_size=Vector2(250,240);view.size_flags_horizontal=Control.SIZE_EXPAND_FILL;view.size_flags_vertical=Control.SIZE_EXPAND_FILL;box.add_child(view);viewers.append(view)
		# Exact production lighting/materials, but static QA tiles need not redraw
		# six shadowed worlds continuously. Camera interaction requests one new frame.
		view.viewport.render_target_update_mode=SubViewport.UPDATE_ONCE
		view.gui_input.connect(func(_event):view.viewport.render_target_update_mode=SubViewport.UPDATE_ONCE)
		view.resized.connect(func():view.viewport.render_target_update_mode=SubViewport.UPDATE_ONCE)
	if "--qa-auto-pages" in OS.get_cmdline_user_args():call_deferred("automatic_smoke")
	else:call_deferred("show_page",0)

func button(parent:Node,text:String,callback:Callable)->Button:
	var control=Button.new();control.text=text;control.pressed.connect(callback);parent.add_child(control);return control

func show_page(requested:int):
	if busy or requested<0 or requested>=ceili(ids.size()/float(TILE_COUNT)):return
	busy=true;page=requested;previous.disabled=true;next.disabled=true;page_select.disabled=true;page_select.select(page)
	for index in TILE_COUNT:
		viewers[index].clear_prop();labels[index].text="";infos[index].text=""
		viewers[index].viewport.render_target_update_mode=SubViewport.UPDATE_ONCE
		panels[index].visible=page*TILE_COUNT+index<ids.size() and not str(ids[page*TILE_COUNT+index]).is_empty()
	await get_tree().process_frame
	for index in TILE_COUNT:
		var position=page*TILE_COUNT+index
		if position>=ids.size():continue
		var id=str(ids[position])
		if id.is_empty():continue
		var definition=registry.get_definition(id)
		labels[index].text="%02d · %s"%[position+1,str(definition.display_name)]
		infos[index].text=id+" · generating…";status.text="Generating %d / %d"%[index+1,mini(TILE_COUNT,ids.size()-page*TILE_COUNT)]
		await get_tree().process_frame
		var seed_value=([5,0,6,785122,785122,785122][index] if position>=comparison_start else selected_seed)
		var dna=DNA.normalize({"seed":seed_value,"quality":1,"params":{}})
		var payload=generator.generate(definition,dna)
		var checked=generator.validate_payload(payload)
		if checked.has("error"):
			infos[index].text="FAILED: "+str(checked.error);errors.append({"id":id,"error":checked.error});continue
		var result=generator.build_result(definition,dna,payload)
		if result.has("error"):
			infos[index].text="FAILED: "+str(result.error);errors.append({"id":id,"error":result.error});continue
		viewers[index].set_prop(result.node,result.bounds);viewers[index].reset_camera();viewers[index].set_mode(["textured","clay","wireframe"][mode_select.selected])
		if position>=comparison_start and index>=3:
			if index in [3,4]: # Baseline and moss: show the actual lower1–2m, not the upper fork.
				viewers[index].target=Vector3(0,minf(1.0,result.bounds.size.y*.15),0)
				viewers[index].distance=clampf(result.bounds.size.y*.32,1.2,3.0)
			else:
				viewers[index].target=Vector3(0,result.bounds.size.y*.26,0)
				viewers[index].distance=maxf(result.bounds.size.y*.32,1.2)
			viewers[index]._update_camera()
		if CLOSEUP_LAST and position==ids.size()-1:
			viewers[index].target=Vector3(0,result.bounds.size.y*.75,0) # Upper supporting arches, not just leaf tips.
			viewers[index].distance=maxf(1.0,result.bounds.size.y*.55)
			viewers[index]._update_camera()
			labels[index].text += " · support close-up"
		viewers[index].viewport.render_target_update_mode=SubViewport.UPDATE_ONCE
		infos[index].text="%s · %d tris · %d surfaces"%[id,int(result.triangles),int(result.get("surfaces",-1))]
		if TILE_COUNT==4 or position>=comparison_start:infos[index].text += " · seed%d · %.1fm tall"%[seed_value,result.bounds.size.y]
		records.append({"page":page+1,"tile":index+1,"prop_id":id,"dna":dna,"triangles":result.triangles,"metadata":result.get("metadata",{}),"renderer":RenderingServer.get_current_rendering_method()})
	busy=false;previous.disabled=page==0;next.disabled=page+1>=ceili(ids.size()/float(TILE_COUNT));page_select.disabled=false
	status.text="Page %d/%d · %s"%[page+1,ceili(ids.size()/float(TILE_COUNT)),RenderingServer.get_current_rendering_method()]
	var report=FileAccess.open(output,FileAccess.WRITE)
	if report:report.store_string(JSON.stringify({"generator_version":DNA.GENERATOR_VERSION,"records":records,"errors":errors,"ids":ids,"scope":"Actual native viewports when run visibly. Automated headless smoke is not visual acceptance."},"\t"))
	print("NATIVE_GALLERY_PAGE ",page+1," ready; errors=",errors.size())

func automatic_smoke():
	for index in ceili(ids.size()/float(TILE_COUNT)):await show_page(index)
	for view in viewers:view.clear_prop()
	await get_tree().process_frame
	get_tree().quit(0 if errors.is_empty() else 1)

func _unhandled_key_input(event):
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode==KEY_PAGEDOWN:show_page(page+1)
		if event.keycode==KEY_PAGEUP:show_page(page-1)
