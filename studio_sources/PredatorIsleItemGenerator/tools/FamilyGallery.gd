extends Control
const Viewer=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/ui/ItemViewer.gd")
const Generator=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
var viewers:Array=[]
var grid:GridContainer
var selector:OptionButton
var title:Label
var page=0
var pages:Array=[]
var shared_scale:CheckButton
var detail_mode:CheckButton
var detail_index:=0
func _ready()->void:
	var bg=ColorRect.new();bg.color=Color("141c21");bg.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT);add_child(bg)
	var column=VBoxContainer.new();column.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT);column.add_theme_constant_override("separation",8);add_child(column)
	var top=HBoxContainer.new();column.add_child(top)
	var prev=Button.new();prev.text="◀ Prev";prev.pressed.connect(func():show_page(posmod(page-1,pages.size())));top.add_child(prev)
	var next=Button.new();next.text="Next ▶";next.pressed.connect(func():show_page(posmod(page+1,pages.size())));top.add_child(next)
	selector=OptionButton.new();selector.fit_to_longest_item=false;selector.clip_text=true;selector.size_flags_horizontal=Control.SIZE_EXPAND_FILL;top.add_child(selector)
	pages=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/review_cases.json"))
	for entry in pages:selector.add_item(str(entry.title))
	selector.item_selected.connect(show_page)
	shared_scale=CheckButton.new();shared_scale.text="Shared scale";shared_scale.toggled.connect(func(_value):_fit_views());top.add_child(shared_scale)
	detail_mode=CheckButton.new();detail_mode.text="Detail";detail_mode.toggled.connect(func(_value):_fit_views());top.add_child(detail_mode)
	var next_detail=Button.new();next_detail.text="Next detail";next_detail.pressed.connect(func():detail_index+=1;_fit_views());top.add_child(next_detail)
	for angle in ["front","back","side","top","perspective"]:
		var button=Button.new();button.text=angle.capitalize();button.pressed.connect(func():
			for viewer in viewers:viewer.set_angle(angle)
			_fit_views()
		);top.add_child(button)
	title=Label.new();column.add_child(title)
	grid=GridContainer.new();grid.columns=2;grid.size_flags_vertical=Control.SIZE_EXPAND_FILL;grid.size_flags_horizontal=Control.SIZE_EXPAND_FILL;column.add_child(grid)
	var help=Label.new();help.text="Actual family/profile snapshot; visual approval pending; culling enabled • panel drag/orbit, wheel/zoom, middle-drag/pan • Unavailable geometry is shown as an error, never substituted";help.clip_text=true;help.text_overrun_behavior=TextServer.OVERRUN_TRIM_ELLIPSIS;column.add_child(help)
	if not pages.is_empty():show_page(0)
func show_page(index:int)->void:
	page=index;selector.select(index)
	detail_index=0;detail_mode.set_pressed_no_signal(pages[page].has("detail_targets"));detail_mode.disabled=not pages[page].has("detail_targets")
	shared_scale.set_pressed_no_signal(bool(pages[page].get("shared_scale",false)))
	for child in grid.get_children():grid.remove_child(child);child.queue_free()
	viewers.clear()
	title.text="PAGE "+str(page+1)+" / "+str(pages.size())+" — "+str(pages[page].title)
	var item_index:=0
	for id in pages[page].ids:
		var cell=VBoxContainer.new();cell.size_flags_horizontal=Control.SIZE_EXPAND_FILL;cell.size_flags_vertical=Control.SIZE_EXPAND_FILL;cell.size_flags_stretch_ratio=1.0;grid.add_child(cell)
		var profile_id:String=str(pages[page].get("profiles",[])[item_index]) if pages[page].has("profiles") else ""
		var cfg=Registry.default_config(id,profile_id)
		var variant_label=" / "+str(cfg.get("profile_id",""))
		if pages[page].has("overrides"):
			var overrides:Dictionary=pages[page].overrides[item_index]
			for key in overrides:
				if overrides[key] is Dictionary:
					for sub in overrides[key]:cfg[key][sub]=overrides[key][sub]
				else:cfg[key]=overrides[key]
		if pages[page].has("labels"):variant_label=" / "+str(pages[page].labels[item_index])
		item_index+=1
		var result=Generator.generate(cfg)
		var label=Label.new();label.text=str(Registry.get_blueprint(id).get("name",id.replace("_"," ").capitalize()))+variant_label+" • "+str(result.triangles)+" triangles • "+("generated / loaded" if str(result.status)=="ready" else str(result.status));label.text_overrun_behavior=TextServer.OVERRUN_TRIM_ELLIPSIS;label.clip_text=true;label.size_flags_horizontal=Control.SIZE_EXPAND_FILL;cell.add_child(label)
		var settings=Label.new();settings.text="Seed "+str(cfg.seed)+"  •  Condition "+str(cfg.condition)+"  •  Workmanship "+str(cfg.quality);settings.clip_text=true;settings.text_overrun_behavior=TextServer.OVERRUN_TRIM_ELLIPSIS;cell.add_child(settings)
		var extent=result.get("stats",{}).get("bounds_m",[])
		if extent.size()==3:settings.text+="  •  %.2f × %.2f × %.2f m"%[extent[0],extent[1],extent[2]]
		var material_names=PackedStringArray()
		for component in Registry.get_profile(id,str(cfg.profile_id)).get("components",[]):
			var state=cfg.components.get(component.id,{})
			if not state.get("enabled",false) or not Generator.component_active(component,cfg.components):continue
			material_names.append(str(component.id).replace("_"," ")+": "+str(state.get("material_id","")).replace("_"," "))
		var material_label=Label.new();material_label.text=" • ".join(material_names);material_label.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART;material_label.add_theme_font_size_override("font_size",11);material_label.size_flags_horizontal=Control.SIZE_EXPAND_FILL;cell.add_child(material_label)
		var view=Viewer.new();view.size_flags_horizontal=Control.SIZE_EXPAND_FILL;view.size_flags_vertical=Control.SIZE_EXPAND_FILL;view.custom_minimum_size=Vector2(0,300);cell.add_child(view);viewers.append(view)
		view.resized.connect(func():_fit_views.call_deferred())
		if result.root!=null:
			view.display(result.root);view.set_angle(str(pages[page].get("initial_angles",[])[item_index-1]) if pages[page].has("initial_angles") else str(pages[page].get("initial_angle","perspective")))
			if pages[page].has("isolated_piece"):
				view.set_isolated_piece(str(pages[page].isolated_piece));view.bounds=Viewer.compute_bounds(view.current);view.frame()
			var focus=pages[page].get("focus","")
			if focus!="":
				var height:float=view.bounds.size.y
				var fraction:float=.88 if focus=="head" else (.20 if focus=="grip" else .56)
				view.target=view.bounds.get_center();view.target.y=view.bounds.position.y+height*fraction
				view.distance=maxf(.14,height*(.48 if focus=="head" else .42));view._update_camera()
		else:
			label.text+=" ERROR "+str(result.validation.errors)
			var failure=Label.new();failure.text="No substitute displayed.\n"+str(result.validation.errors)+"\n"+str(result.validation.warnings);failure.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART;cell.add_child(failure)

	_fit_views.call_deferred()
func _fit_views()->void:
	if pages[page].has("detail_targets") and detail_mode.button_pressed:
		for i in range(viewers.size()):
			var targets:Array=pages[page].detail_targets[i]
			if targets.is_empty():continue
			var detail:Dictionary=targets[posmod(detail_index,targets.size())]
			var point:Array=detail.point
			viewers[i].target=Vector3(float(point[0]),float(point[1]),float(point[2]))
			viewers[i].distance=float(detail.distance);viewers[i].base_distance=viewers[i].distance;viewers[i]._update_camera()
		title.text="PAGE "+str(page+1)+" / "+str(pages.size())+" — "+str(pages[page].title)+" • detail "+str(detail_index+1)+" (Next detail cycles mounts; untick Detail for full item)"
		return
	if not pages[page].get("focus","").is_empty():return
	var maximum=0.0
	for view in viewers:
		if view.current==null:continue
		view.target=view.bounds.get_center();view._update_camera()
		var inverse=view.camera.global_transform.basis.inverse()
		var tangent=tan(deg_to_rad(view.camera.fov)*.5)
		var aspect=maxf(.25,float(view.viewport.size.x)/maxf(float(view.viewport.size.y),1.0))
		var needed=.05
		for corner in range(8):
			var local=inverse*(view.bounds.get_endpoint(corner)-view.target)
			needed=maxf(needed,local.z+maxf(absf(local.x)/(tangent*aspect),absf(local.y)/tangent))
		view.distance=needed*1.18;view.base_distance=view.distance;maximum=maxf(maximum,view.distance)
		view._update_camera()
	if shared_scale.button_pressed:
		for view in viewers:view.distance=maximum;view.base_distance=maximum;view._update_camera()
