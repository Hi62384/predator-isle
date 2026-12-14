extends Control

const DESIGN_PRIORITIES = {"blade_weapon":["length","width","curvature","point_shape","guard_profile"],"axe":["length","curvature","head_size","beard_depth","edge_sweep"],"pickaxe":["length","arm_span","arm_asymmetry","point_profile","head_angle"],"hammer_club":["length","head_size","crown_width","curvature","flange_count"],"spear_staff":["length","curvature","taper","head_length","head_width"],"digging_tool":["length","curvature","head_size","blade_width","head_angle"],"traditional_bow":["length","curvature","limb_width","recurve","asymmetry"],"arrow_bolt":["length","diameter","tip_shape","fletching_size","fletching_count"],"shield":["width","height","curvature","rim_width","boss_radius"],"armor_cloth_padded":["body_height","body_width","fit","garment_length","quilt_pattern"],"armor_leather":["body_height","body_width","fit","coverage","padding_thickness"],"armor_bone_chitin":["body_height","body_width","fit","coverage","plate_count"],"armor_rigid_plated":["body_height","body_width","fit","coverage","plate_count"],"armor_technical_protection":["body_height","body_width","fit","garment_length","quilt_pattern"],"rope_cordage":["length","diameter","strand_count","pattern","flexibility"],"backpack_bag":["height","width","depth","compartments","closure_type"],"building_module":["width","depth","height","roof_pitch","opening_width_ratio","rise","tread_count","slat_spacing","frame_spacing"],"fishing_rod":["length","base_diameter","taper","display_flex","section_count"]}
const ViewerScript = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/ui/ItemViewer.gd")
var registry
var generator
var io
var materials
var blueprints: Array = []
var filtered: Array = []
var selected: Dictionary = {}
var config: Dictionary = {}
var result: Dictionary = {}
var viewer
var browser: ItemList
var search: LineEdit
var categories: OptionButton
var methods: OptionButton
var availability: OptionButton
var custom_fields: VBoxContainer
var editor_tabs: TabContainer
var tab_fields: Dictionary = {}
var profile_select: OptionButton
var active_profile: Dictionary = {}
var generation_revision := 0
var stats_text: RichTextLabel
var status: Label
var heading: Label
var subtitle: Label
var view_stats: Label
var empty_message: Label
var seed_input: SpinBox
var generation_timer: Timer
var file_dialog: FileDialog
var notice: AcceptDialog
var export_button: Button
var save_button: Button
var generate_button: Button
var piece_select: OptionButton
var pose_select: OptionButton
var mannequin_toggle: CheckButton
var coverage_toggle: CheckButton
var armor_bar: HBoxContainer
var favorite_button: Button
var favorites: Array = []
var recent: Array = []
var rebuilding := false
var busy := false
var dialog_action := ""
var pending_keep_camera := false
var selected_id := ""
var pending_generation := false
var startup_preview := ""
var started := false

func _ready() -> void:
	if get_parent() == get_tree().root:
		var studio_window := get_window()
		studio_window.content_scale_size = Vector2i(1440, 900)
		studio_window.content_scale_mode = Window.CONTENT_SCALE_MODE_CANVAS_ITEMS
		studio_window.content_scale_aspect = Window.CONTENT_SCALE_ASPECT_EXPAND
	_build_theme()
	_build_ui()
	registry = load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
	generator = load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
	io = load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
	materials = load("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
	if not registry or not generator or not io:
		status.text = "Core modules unavailable. Check the project import log."
		empty_message.text = "Project modules are not ready."
		return
	_load_preferences()
	blueprints = registry.all()
	var category_names: Array = []
	for bp in blueprints:
		var category := str(bp.get("category","Other"))
		if not category_names.has(category): category_names.append(category)
	category_names.sort()
	for category in category_names: categories.add_item(category)
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--preview="): startup_preview = arg.trim_prefix("--preview=")
	_refresh_browser()
	started = true
	var initial := startup_preview if startup_preview != "" else "axe"
	if not registry.get_blueprint(initial).is_empty(): _select_id(initial)
	elif not filtered.is_empty(): _select_id(str(filtered[0].id))

func _build_theme() -> void:
	var t := Theme.new()
	t.default_font_size = 14
	t.set_color("font_color","Label",Color("dce1e4"))
	t.set_color("font_color","Button",Color("e1e6e8"))
	t.set_color("font_disabled_color","Button",Color("66737c"))
	t.set_color("font_color","LineEdit",Color("e1e6e8"))
	t.set_color("font_color","SpinBox",Color("e1e6e8"))
	t.set_color("font_color","OptionButton",Color("e1e6e8"))
	t.set_color("font_color","ItemList",Color("d5dde2"))
	t.set_color("font_selected_color","ItemList",Color("fff1d8"))
	for control in ["Button","OptionButton"]:
		t.set_stylebox("normal",control,_style("29343d",6,8))
		t.set_stylebox("hover",control,_style("35444e",6,8))
		t.set_stylebox("pressed",control,_style("4a493c",6,8))
		t.set_stylebox("focus",control,_border("bd995b"))
		t.set_stylebox("disabled",control,_style("202a31",6,8))
	for control in ["LineEdit","SpinBox"]:
		t.set_stylebox("normal",control,_style("151e25",5,8))
		t.set_stylebox("focus",control,_border("bd995b"))
	t.set_stylebox("panel","ItemList",_style("19242c",5,5))
	t.set_stylebox("selected","ItemList",_style("414638",4,4))
	t.set_stylebox("selected_focus","ItemList",_style("494e3d",4,4))
	t.set_stylebox("panel","PanelContainer",_style("1b2730",8,12))
	t.set_stylebox("panel","PopupMenu",_style("202c35",4,8))
	t.set_color("font_color","PopupMenu",Color("e1e6e8"))
	t.set_constant("v_separation","VBoxContainer",8)
	t.set_constant("h_separation","HBoxContainer",8)
	theme = t

func _style(color: String, radius: int=0, margin: int=0) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = Color(color)
	box.set_corner_radius_all(radius)
	box.content_margin_left = margin
	box.content_margin_right = margin
	box.content_margin_top = margin
	box.content_margin_bottom = margin
	return box

func _border(color: String) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = Color.TRANSPARENT
	box.border_color = Color(color)
	box.set_border_width_all(1)
	box.set_corner_radius_all(5)
	return box

func _build_ui() -> void:
	var background := ColorRect.new()
	background.color = Color("111b23")
	background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	background.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(background)
	var margin := MarginContainer.new()
	margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for edge in ["left","top","right","bottom"]: margin.add_theme_constant_override("margin_"+edge,14)
	add_child(margin)
	var layout := VBoxContainer.new()
	margin.add_child(layout)
	var top := HBoxContainer.new()
	layout.add_child(top)
	var title := _label("PREDATOR ISLE",22,Color("e8d1a2"))
	top.add_child(title)
	top.add_child(_label("/  ITEM STUDIO",16,Color("8ea0ac")))
	var spacer := Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	top.add_child(spacer)
	top.add_child(_label("PROCEDURAL EQUIPMENT WORKBENCH",11,Color("758995")))
	var body := HBoxContainer.new()
	body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	layout.add_child(body)
	var left := _panel_column(body,244)
	left.add_child(_label("BLUEPRINT LIBRARY",12,Color("9cadb9")))
	search = LineEdit.new()
	search.placeholder_text = "Search items…"
	search.clear_button_enabled = true
	search.text_changed.connect(func(_value): _refresh_browser())
	left.add_child(search)
	categories = OptionButton.new()
	categories.add_item("All categories")
	categories.item_selected.connect(func(_index): _refresh_browser())
	left.add_child(categories)
	methods = OptionButton.new()
	for text in ["All profile methods","Has procedural profiles","Has hybrid profiles","Has premade profiles"]: methods.add_item(text)
	methods.item_selected.connect(func(_index): _refresh_browser())
	left.add_child(methods)
	availability = OptionButton.new()
	for text in ["All blueprints","Available only","Missing / unfinished","Favorites","Recent"]: availability.add_item(text)
	availability.item_selected.connect(func(_index): _refresh_browser())
	left.add_child(availability)
	browser = ItemList.new()
	browser.size_flags_vertical = Control.SIZE_EXPAND_FILL
	browser.auto_height = false
	browser.add_theme_constant_override("v_separation",9)
	browser.item_selected.connect(_on_browser_selected)
	left.add_child(browser)
	left.add_child(_label("DESIGN PROFILE",11,Color("c4ad7c")))
	profile_select = OptionButton.new()
	profile_select.fit_to_longest_item = false
	profile_select.clip_text = true
	profile_select.item_selected.connect(_select_profile)
	left.add_child(profile_select)
	var legend := _label("● Generator / model available   ◇ Requires work\nRegistered does not mean visually complete.",11,Color("82949f"))
	legend.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	left.add_child(legend)
	var center := VBoxContainer.new()
	center.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	body.add_child(center)
	var heading_row := HBoxContainer.new()
	center.add_child(heading_row)
	heading = _label("Equipment preview",22,Color("eef0ed"))
	heading.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	heading.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	heading_row.add_child(heading)
	favorite_button = _button("☆",func(): _toggle_favorite())
	favorite_button.tooltip_text = "Favorite this blueprint"
	heading_row.add_child(favorite_button)
	subtitle = _label("",12,Color("96a8b3"))
	subtitle.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	center.add_child(subtitle)
	var toolbar := HBoxContainer.new()
	center.add_child(toolbar)
	var view_mode := OptionButton.new()
	for text in ["Textured","Clay","Wireframe"]: view_mode.add_item(text)
	view_mode.item_selected.connect(func(index): viewer.set_mode(["textured","clay","wireframe"][index]))
	toolbar.add_child(view_mode)
	for angle in ["front","back","side"]:
		toolbar.add_child(_button(angle.capitalize(),func(): viewer.set_angle(angle)))
	toolbar.add_child(_button("Frame",func(): viewer.reset_camera()))
	var socket_toggle := CheckButton.new()
	socket_toggle.text = "Sockets"
	socket_toggle.toggled.connect(func(value): viewer.set_sockets_visible(value))
	toolbar.add_child(socket_toggle)
	var grid_toggle:=CheckButton.new()
	grid_toggle.text="Grid";grid_toggle.button_pressed=false
	grid_toggle.toggled.connect(func(value):viewer.set_grid_visible(value))
	toolbar.add_child(grid_toggle)
	var lighting := OptionButton.new()
	for name in ["Studio","Morning","Daylight","Evening","Night"]:lighting.add_item(name)
	lighting.select(0)
	lighting.tooltip_text="Neutral HDR material inspection, or the original in-game time-of-day lighting."
	lighting.item_selected.connect(func(index):
		if index==0:viewer.set_studio_lighting()
		else:viewer.set_preview_hour([8.0,14.0,18.0,0.0][index-1]))
	toolbar.add_child(lighting)
	var view_holder := Control.new()
	view_holder.size_flags_vertical = Control.SIZE_EXPAND_FILL
	view_holder.custom_minimum_size = Vector2(380,300)
	center.add_child(view_holder)
	viewer = ViewerScript.new()
	viewer.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	view_holder.add_child(viewer)
	empty_message = _label("Choose a blueprint to begin",18,Color("c3cbd0"))
	empty_message.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	empty_message.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	empty_message.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	empty_message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	empty_message.mouse_filter = Control.MOUSE_FILTER_IGNORE
	view_holder.add_child(empty_message)
	armor_bar = HBoxContainer.new()
	center.add_child(armor_bar)
	armor_bar.add_child(_label("Inspect",12))
	piece_select = OptionButton.new()
	piece_select.fit_to_longest_item = false
	piece_select.clip_text = true
	piece_select.custom_minimum_size.x = 115
	piece_select.add_item("Complete set")
	piece_select.item_selected.connect(func(index): viewer.set_isolated_piece("" if index == 0 else str(piece_select.get_item_metadata(index))))
	armor_bar.add_child(piece_select)
	pose_select = OptionButton.new()
	for text in ["Rest pose","Arms forward","Stride inspection"]: pose_select.add_item(text)
	pose_select.item_selected.connect(_set_pose)
	armor_bar.add_child(pose_select)
	mannequin_toggle = CheckButton.new()
	mannequin_toggle.text = "Mannequin"
	mannequin_toggle.button_pressed = true
	mannequin_toggle.toggled.connect(func(value): viewer.set_mannequin_visible(value))
	armor_bar.add_child(mannequin_toggle)
	coverage_toggle = CheckButton.new()
	coverage_toggle.text = "Coverage"
	coverage_toggle.tooltip_text = "Colors actual generated protective surfaces; not a certified hazard or injury protection map. Textured/clay views only."
	coverage_toggle.toggled.connect(func(value): viewer.set_coverage_visible(value))
	armor_bar.add_child(coverage_toggle)
	armor_bar.visible = false
	view_stats = _label("",12,Color("b5bfbf"))
	center.add_child(view_stats)
	center.add_child(_label("Drag: orbit  ·  Shift-drag / middle: pan  ·  Wheel: zoom",11,Color("798e9b")))
	var right := _panel_column(body,350)
	right.add_child(_label("ITEM EDITOR",12,Color("b8c4ca")))
	editor_tabs = TabContainer.new()
	editor_tabs.size_flags_vertical = Control.SIZE_EXPAND_FILL
	editor_tabs.add_theme_font_size_override("font_size",12)
	right.add_child(editor_tabs)
	for tab_name in ["Components","Design","Attachments","Materials","Stats"]:
		var scroll := ScrollContainer.new()
		scroll.name = tab_name
		scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
		editor_tabs.add_child(scroll)
		editor_tabs.set_tab_title(editor_tabs.get_tab_count()-1,{"Components":"Parts","Attachments":"Add-ons","Materials":"Finish"}.get(tab_name,tab_name))
		scroll.tooltip_text = tab_name
		var column := VBoxContainer.new()
		column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		scroll.add_child(column)
		tab_fields[tab_name] = column
	custom_fields = tab_fields.Design
	stats_text = RichTextLabel.new()
	stats_text.custom_minimum_size.y = 350
	stats_text.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	stats_text.bbcode_enabled = false
	stats_text.add_theme_font_size_override("normal_font_size",12)
	stats_text.scroll_active = true
	tab_fields.Stats.add_child(_label("Calculated from geometry and materials",12,Color("9cadb9")))
	tab_fields.Stats.add_child(stats_text)
	var actions := HBoxContainer.new()
	right.add_child(actions)
	save_button = _button("Save",func(): _open_file("save"))
	actions.add_child(save_button)
	actions.add_child(_button("Load",func(): _open_file("load")))
	export_button = _button("Export",func(): _open_file("export"))
	actions.add_child(export_button)
	status = _label("Loading project…",12,Color("b9c4c9"))
	status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	layout.add_child(status)
	generation_timer = Timer.new()
	generation_timer.one_shot = true
	generation_timer.wait_time = 0.28
	generation_timer.timeout.connect(_generate)
	add_child(generation_timer)
	file_dialog = FileDialog.new()
	file_dialog.access = FileDialog.ACCESS_FILESYSTEM
	file_dialog.size = Vector2i(850,550)
	file_dialog.file_selected.connect(_file_selected)
	file_dialog.canceled.connect(func(): status.text = "Canceled. Your current item is unchanged.")
	add_child(file_dialog)
	notice = AcceptDialog.new()
	notice.title = "Item Studio"
	add_child(notice)

func _panel_column(parent: Control, width: int) -> VBoxContainer:
	var panel := PanelContainer.new()
	panel.custom_minimum_size.x = width
	panel.size_flags_horizontal = Control.SIZE_FILL
	parent.add_child(panel)
	var column := VBoxContainer.new()
	panel.add_child(column)
	return column

func _label(text: String,size_value: int=14,color: Color=Color("dce1e4")) -> Label:
	var label := Label.new()
	label.text = text
	label.add_theme_font_size_override("font_size",size_value)
	label.add_theme_color_override("font_color",color)
	return label

func _button(text: String,callback: Callable) -> Button:
	var button := Button.new()
	button.text = text
	button.pressed.connect(callback)
	return button

func _refresh_browser() -> void:
	if not browser: return
	browser.clear()
	filtered.clear()
	var query := search.text.strip_edges().to_lower()
	var category := categories.get_item_text(categories.selected)
	var method: String = ["","procedural","hybrid","premade"][methods.selected]
	for bp in blueprints:
		var id := str(bp.get("id",""))
		if query != "" and not (str(bp.get("name",id))+" "+id).to_lower().contains(query): continue
		if categories.selected > 0 and bp.get("category","") != category: continue
		if method != "" and registry.profiles_for_method(id,method).is_empty(): continue
		var ready: bool = bool(bp.get("geometry_available",false))
		if availability.selected == 1 and not ready: continue
		if availability.selected == 2 and ready: continue
		if availability.selected == 3 and not favorites.has(id): continue
		if availability.selected == 4 and not recent.has(id): continue
		filtered.append(bp)
		var index := browser.add_item(("● " if ready else "◇ ")+str(bp.get("name",id)))
		browser.set_item_tooltip(index,str(bp.get("description",""))+"\n"+_availability_text(bp))
		if not ready: browser.set_item_custom_fg_color(index,Color("83929b"))
		if id == selected_id: browser.select(index)

func _on_browser_selected(index: int) -> void:
	if index < 0 or index >= filtered.size(): return
	_select_id(str(filtered[index].id))

func _select_id(id: String) -> void:
	generation_revision += 1
	generation_timer.stop()
	viewer.clear()
	result = {}
	export_button.disabled = true
	selected = registry.get_blueprint(id)
	if selected.is_empty(): return
	selected_id = id
	_sync_browser_selection()
	config = registry.default_config(id)
	if methods.selected > 0:
		var matching = registry.profiles_for_method(id,["","procedural","hybrid","premade"][methods.selected])
		if not matching.is_empty(): config = registry.default_config(id,str(matching[0].id))
	heading.text = str(selected.get("name",id))
	subtitle.text = _blueprint_subtitle(selected)
	favorite_button.text = "★" if favorites.has(id) else "☆"
	recent.erase(id)
	recent.push_front(id)
	if recent.size() > 20: recent.resize(20)
	_save_preferences()
	_refresh_profiles()
	_rebuild_customizer()
	pending_keep_camera = false
	_generate()

func _refresh_profiles() -> void:
	profile_select.clear()
	active_profile = {}
	for profile in registry.profiles(selected_id):
		var index := profile_select.item_count
		profile_select.add_item(str(profile.get("name",profile.id))+("  · unavailable" if not bool(profile.get("available",false)) else ""))
		profile_select.set_item_metadata(index,str(profile.id))
		if str(profile.id) == str(config.get("profile_id","")):
			profile_select.select(index)
			active_profile = profile
	if active_profile.is_empty() and profile_select.item_count > 0:
		active_profile = registry.profiles(selected_id)[0]
		profile_select.select(0)

func _select_profile(index: int) -> void:
	if rebuilding: return
	generation_revision += 1
	generation_timer.stop()
	config = registry.default_config(selected_id,str(profile_select.get_item_metadata(index)))
	viewer.clear()
	result = {}
	export_button.disabled = true
	_refresh_profiles()
	_rebuild_customizer()
	pending_keep_camera = false
	_generate()

func _note(parent: Control,text: String) -> void:
	var label := _label(text,12,Color("96a8b3"))
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	parent.add_child(label)

func _rebuild_customizer() -> void:
	rebuilding = true
	for tab in ["Components","Design","Attachments","Materials"]:
		for child in tab_fields[tab].get_children():
			tab_fields[tab].remove_child(child)
			child.queue_free()
	custom_fields = tab_fields.Design
	var seed_row := HBoxContainer.new()
	custom_fields.add_child(seed_row)
	seed_row.add_child(_label("Seed",12))
	seed_input = SpinBox.new()
	seed_input.min_value = 0
	seed_input.max_value = 2147483647
	seed_input.step = 1
	seed_input.value = int(config.get("seed",731))
	seed_input.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	seed_input.value_changed.connect(func(value): config.seed = int(value); _queue_generate())
	seed_row.add_child(seed_input)
	var randomize := _button("Randomize",func(): seed_input.value = randi_range(0,2147483646))
	randomize.tooltip_text = "Deterministic construction variation; 100% construction quality uses the canonical seed."
	seed_row.add_child(randomize)
	var regen_row := HBoxContainer.new()
	custom_fields.add_child(regen_row)
	generate_button = _button("Generate",func(): generation_timer.stop(); _generate())
	regen_row.add_child(generate_button)
	regen_row.add_child(_button("Variation",func(): seed_input.value = randi_range(0,2147483646)))
	regen_row.add_child(_button("Reset",func(): _select_profile(profile_select.selected)))
	_note(custom_fields,_availability_text(selected))
	if active_profile.has("generation_method"):
		_note(custom_fields,"Construction: "+str(active_profile.generation_method).capitalize()+". "+str(active_profile.get("provenance_note","")))
	if not bool(active_profile.get("available",false)):
		_note(custom_fields,str(active_profile.get("reason",active_profile.get("unavailable_reason","This profile is registered but its geometry is unavailable. No substitute is generated."))))
	var forms:Array=active_profile.get("decorative_forms",[])
	if forms.size()>1:
		custom_fields.add_child(_label("Decorative silhouette",12))
		var style_choice:=OptionButton.new()
		for form in forms:
			style_choice.add_item(str(form).capitalize())
			style_choice.set_item_metadata(style_choice.item_count-1,form)
			if config.get("appearance",{}).get("form","classic")==form:style_choice.select(style_choice.item_count-1)
		style_choice.tooltip_text="Changes the visual geometry independently of construction quality and the nominal gameplay statistics."
		style_choice.item_selected.connect(func(index):
			var form:String=str(style_choice.get_item_metadata(index))
			if form=="classic":config.appearance.erase("form")
			else:config.appearance["form"]=form
			_queue_generate()
		)
		custom_fields.add_child(style_choice)
	for parameter in _visible_design_parameters():
		var key := str(parameter.id)
		var label := str(parameter.get("label",key))
		var unit := str(parameter.get("unit",""))
		if not unit.is_empty(): label += " ("+unit+")"
		if parameter.has("options"):
			custom_fields.add_child(_label(label,12))
			var choices := OptionButton.new()
			for choice in parameter.options:
				var value = choice.get("value",choice.get("id","")) if choice is Dictionary else choice
				choices.add_item(str(choice.get("label",value)) if choice is Dictionary else str(choice))
				choices.set_item_metadata(choices.item_count-1,value)
				if config.get("parameters",{}).get(key,parameter.get("default")) == value: choices.select(choices.item_count-1)
			choices.disabled = not _parameter_enabled(parameter)
			choices.tooltip_text = str(parameter.get("inactive_reason","Unavailable for the current component configuration.")) if choices.disabled else ""
			choices.item_selected.connect(func(index): config.parameters[key] = choices.get_item_metadata(index); _queue_generate())
			custom_fields.add_child(choices)
		else:
			_add_slider(label,float(parameter.get("min",0)),float(parameter.get("max",1)),float(parameter.get("step",.01)),float(config.get("parameters",{}).get(key,parameter.get("default",0))),func(value): config.parameters[key] = value; _queue_generate(),_parameter_enabled(parameter))
		if not _parameter_enabled(parameter): _note(custom_fields,str(parameter.get("inactive_reason","This control is inactive for the selected components or authored variant.")))
	for body_parameter in active_profile.get("body_parameters",[]):
		var key := str(body_parameter.id)
		if not config.has("body"): config.body = {}
		_add_slider(str(body_parameter.get("label",key))+" "+str(body_parameter.get("unit","")),float(body_parameter.get("min",0)),float(body_parameter.get("max",1)),float(body_parameter.get("step",.01)),float(config.body.get(key,body_parameter.get("default",0))),func(value): config.body[key] = value; _queue_generate())
	_add_slider("Construction quality (%)",0,100,1,float(config.get("quality",.8))*100.0,func(value): config.quality = value/100.0; _queue_generate())
	_note(custom_fields,"100%: identical construction across seeds. Lower quality allows more manufacturing variation.")
	var lod := OptionButton.new()
	for text in ["Low detail","Medium detail","High detail"]: lod.add_item(text)
	lod.select(clampi(int(config.get("lod",1)),0,2))
	lod.disabled = str(selected.get("method","")) == "premade"
	lod.tooltip_text = "Fixed authored assets do not have generated LODs." if lod.disabled else "Procedural mesh detail budget."
	lod.item_selected.connect(func(index): config.lod = index; _queue_generate())
	custom_fields.add_child(lod)
	var component_fields: VBoxContainer = tab_fields.Components
	_note(component_fields,"Structural parts of this design. Optional construction is separate from removable equipment.")
	for component in active_profile.get("components",[]):
		if component.has("active_when") and not bool(config.get("components",{}).get(str(component.active_when),{}).get("enabled",false)): continue
		var key := str(component.id)
		# Preserve existing saved schema fields without exposing redundant adjusters.
		if str(selected.get("id",""))=="axe" and key=="blunt_rear_face": continue
		var state: Dictionary = config.get("components",{}).get(key,{"enabled":component.get("enabled_default",true),"material_id":component.get("default_material","")})
		if not bool(component.get("material_editable",true)):
			var source := str(component.get("material_source",""))
			if config.components.get(source) is Dictionary: state.material_id = config.components[source].get("material_id",state.get("material_id",""))
		config.components[key] = state
		var row := HBoxContainer.new()
		component_fields.add_child(row)
		var label := str(component.get("label",key.replace("_"," ").capitalize()))
		if bool(component.get("required",true)) or (component.has("required_when") and bool(config.components.get(str(component.required_when),{}).get("enabled",false))):
			row.add_child(_label(label+" · required",12))
		else:
			var enabled := CheckButton.new()
			enabled.text = label
			enabled.button_pressed = bool(state.get("enabled",false))
			enabled.disabled = not bool(component.get("available",true))
			enabled.tooltip_text = str(component.get("reason",""))
			enabled.toggled.connect(func(value):
				_set_component_enabled(key,value)
				_queue_generate()
				_rebuild_customizer.call_deferred()
			)
			row.add_child(enabled)
		var choice := OptionButton.new()
		choice.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		choice.fit_to_longest_item = false
		choice.clip_text = true
		for material_id in component.get("materials",[]):
			var definition: Dictionary = materials.get_definition(str(material_id)) if materials else {}
			choice.add_item(str(component.get("material_labels",{}).get(str(material_id),definition.get("name",str(material_id).replace("_"," ").capitalize()))))
			choice.set_item_metadata(choice.item_count-1,str(material_id))
			if str(state.get("material_id","")) == str(material_id): choice.select(choice.item_count-1)
		choice.disabled = not bool(state.get("enabled",true)) or choice.item_count < 2 or not bool(component.get("material_editable",true))
		if not bool(component.get("material_editable",true)):
			choice.tooltip_text = "Shares material with "+str(component.get("material_source","the connected component"))+"; this is one continuous construction."
		choice.item_selected.connect(func(index): config.components[key].material_id = choice.get_item_metadata(index); _queue_generate(); _rebuild_customizer.call_deferred())
		if bool(state.get("enabled",true)): component_fields.add_child(choice)
		else: choice.free()
		if component.has("help"): _note(component_fields,str(component.help))
	var attachment_fields: VBoxContainer = tab_fields.Attachments
	_note(attachment_fields,"Independent removable equipment. Only declared compatible sockets are offered.")
	for attachment in active_profile.get("attachments",[]):
		var key := str(attachment.id)
		var check := CheckButton.new()
		check.text = str(attachment.get("label",key.replace("_"," ").capitalize()))
		var value = config.get("attachments",{}).get(key,false)
		check.button_pressed = bool(value.get("enabled",false)) if value is Dictionary else bool(value)
		check.disabled = not bool(attachment.get("available",false))
		check.tooltip_text = str(attachment.get("reason","Socket: "+str(attachment.get("socket_id",""))))
		check.toggled.connect(func(enabled):
			var previous = config.attachments.get(key,{})
			var settings: Dictionary = previous.get("parameters",{}).duplicate(true) if previous is Dictionary else {}
			config.attachments[key] = {"enabled":enabled,"socket_id":attachment.get("socket_id","")}
			if not attachment.get("parameters",[]).is_empty(): config.attachments[key].parameters = settings
			_queue_generate()
			_rebuild_customizer.call_deferred()
		)
		attachment_fields.add_child(check)
		if check.disabled: _note(attachment_fields,str(attachment.get("reason","Required compatible visual module is unavailable.")))
		if check.button_pressed and not check.disabled:
			custom_fields = attachment_fields
			for parameter in attachment.get("parameters",[]):
				var parameter_id := str(parameter.id)
				var state_value = config.attachments[key]
				if not state_value is Dictionary:
					config.attachments[key] = {"enabled":true,"socket_id":attachment.get("socket_id",""),"parameters":{}}
				if not config.attachments[key].has("parameters"): config.attachments[key].parameters = {}
				var initial = config.attachments[key].parameters.get(parameter_id,parameter.get("default",0))
				config.attachments[key].parameters[parameter_id] = initial
				_add_slider(str(parameter.get("label",parameter_id))+" "+str(parameter.get("unit","")),float(parameter.get("min",0)),float(parameter.get("max",1)),float(parameter.get("step",1)),float(initial),func(new_value): config.attachments[key].parameters[parameter_id] = new_value; _queue_generate())
	if active_profile.get("attachments",[]).is_empty(): _note(attachment_fields,"No compatible accessories are defined for this profile.")
	custom_fields = tab_fields.Materials
	_note(custom_fields,"Component materials are selected in Components. Only implemented appearance controls are exposed here.")
	_add_slider("Condition",0,1,.05,float(config.get("condition",.92)),func(value): config.condition = value; _queue_generate())
	for appearance in active_profile.get("appearance_controls",[]):
		var key := str(appearance.id)
		_add_slider(str(appearance.get("label",key)),float(appearance.get("min",0)),float(appearance.get("max",1)),float(appearance.get("step",.05)),float(config.get("appearance",{}).get(key,appearance.get("default",0))),func(value): config.appearance[key] = value; _queue_generate())
	custom_fields = tab_fields.Design
	rebuilding = false

# Profiles are the main silhouette selector. Retain hidden values in saved
# configurations so older items do not lose their original geometry.
func _visible_design_parameters()->Array:
	var family:=str(selected.get("id",""))
	var specs:Array=active_profile.get("parameters",[])
	var priority:Array=DESIGN_PRIORITIES.get(family,[])
	var output:Array=[]
	if not priority.is_empty():
		for id in priority:
			for spec in specs:
				if str(spec.id)==id and _parameter_enabled(spec): output.append(spec); break
	else:
		for spec in specs:
			if _parameter_enabled(spec): output.append(spec)
	if output.is_empty():
		for spec in specs:
			if _parameter_enabled(spec):output.append(spec)
	return output.slice(0,4 if active_profile.get("decorative_forms",[]).size()>1 else 5)

func _parameter_enabled(spec: Dictionary) -> bool:
	if not bool(spec.get("enabled",true)): return false
	var condition: Dictionary = spec.get("inactive_when",{})
	if not condition.is_empty():
		var component_id := str(condition.get("component",""))
		var actual: bool = bool(config.get("components",{}).get(component_id,{}).get("enabled",false))
		if actual == bool(condition.get("enabled",true)): return false
	return true

func _set_component_enabled(key: String,value: bool) -> void:
	config.components[key].enabled = value
	if str(selected.get("id",""))=="axe" and key=="second_blade" and config.components.has("blunt_rear_face"):
		config.components.blunt_rear_face.enabled=not value
	if not value: return
	var conflicts: Array = []
	for component in active_profile.get("components",[]):
		if str(component.id) == key: conflicts.append_array(component.get("incompatible_with",[]))
		elif key in component.get("incompatible_with",[]): conflicts.append(str(component.id))
	for other in conflicts:
		if config.components.get(str(other)) is Dictionary: config.components[str(other)].enabled = false

func _availability_text(bp: Dictionary) -> String:
	return ("Registered" if bool(bp.get("registered",true)) else "Unregistered")+" · "+("geometry available" if bool(bp.get("geometry_available",false)) else "geometry unavailable")+" · "+("visually verified" if bool(bp.get("visually_verified",false)) else "visual review pending")

func _add_slider(title: String,minimum: float,maximum: float,step_value: float,value: float,callback: Callable, enabled: bool=true) -> void:
	var row := HBoxContainer.new()
	custom_fields.add_child(row)
	var label := _label(title,12)
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	label.tooltip_text = title
	row.add_child(label)
	var precision: int = clampi(int(ceil(-log(maxf(step_value,.00001))/log(10.0))),0,5)
	var number := _label(String.num(value,precision),12,Color("d7c393"))
	row.add_child(number)
	var slider := HSlider.new()
	slider.min_value = minimum
	slider.max_value = maximum
	slider.step = step_value
	slider.value = value
	slider.editable = enabled
	slider.value_changed.connect(func(new_value): number.text = String.num(new_value,precision); callback.call(new_value))
	custom_fields.add_child(slider)

func _queue_generate() -> void:
	if rebuilding or not started: return
	generation_revision += 1
	pending_keep_camera = true
	generation_timer.start()

func _generate() -> void:
	if busy:
		pending_generation = true
		return
	if config.is_empty() or not generator: return
	busy = true
	var revision := generation_revision
	var request: Dictionary = config.duplicate(true)
	generate_button.disabled = true
	export_button.disabled = true
	status.text = "Generating "+str(selected.get("name","item"))+"…"
	await get_tree().process_frame
	var generated: Dictionary = generator.generate(request)
	if revision != generation_revision:
		if generated.get("root") is Node: generated.root.free()
		busy = false
		pending_generation = false
		generation_timer.start()
		return
	result = generated
	if result.get("config") is Dictionary and not result.config.is_empty(): config = result.config
	var node = result.get("root")
	var validation: Dictionary = result.get("validation",{})
	var warnings: Array = validation.get("warnings",[])
	var errors: Array = validation.get("errors",[])
	if node is Node3D:
		viewer.display(node,pending_keep_camera)
		empty_message.visible = false
		export_button.disabled = not bool(validation.get("valid",true))
		view_stats.text = "%s triangles  ·  %.1f ms generation  ·  metres"%[str(result.get("triangles",0)),float(result.get("generation_ms",0))]
		status.text = "Generated / loaded. Visual fidelity is reviewed separately." if str(result.get("status","")) == "ready" else "Incomplete assembly preview."
		if not warnings.is_empty():
			status.text += "  "+str(warnings[0])
			if warnings.size()>1: status.text += "  (+"+str(warnings.size()-1)+" in Stats)"
	else:
		viewer.clear()
		empty_message.visible = true
		empty_message.text = "Required model unavailable" if str(selected.get("availability","")).contains("missing") else "This blueprint is not yet available"
		if not errors.is_empty(): empty_message.text += "\n"+str(errors[0])
		view_stats.text = "No substitute geometry is displayed."
		status.text = str(result.get("status","Unavailable"))
		if not errors.is_empty(): status.text += ": "+str(errors[0])
	_update_stats(result.get("stats",{}))
	_update_armor_controls(node)
	busy = false
	generate_button.disabled = false
	save_button.disabled = false
	pending_keep_camera = false
	if pending_generation:
		pending_generation = false
		generation_timer.start()

func _update_stats(stats: Dictionary) -> void:
	var lines := PackedStringArray()
	var notes := PackedStringArray()
	for key in stats:
		var value = stats[key]
		if str(key).ends_with("_note"):
			notes.append(str(value))
			continue
		if key in ["model","certified_protection","condition_percent","quality_percent"]: continue
		if value is Dictionary or value is Array: continue
		var formatted := "%.2f"%float(value) if value is float else str(value)
		var label := str(key).replace("_"," ").capitalize()
		if str(key).ends_with("_kg"):
			label = label.trim_suffix(" kg")
			formatted += " kg"
		elif str(key).ends_with("_m"):
			label = label.trim_suffix(" m")
			formatted += " m"
		elif str(key).ends_with("_percent"):
			label = label.trim_suffix(" percent")
			formatted += "%"
		lines.append(label+":  "+formatted)
	stats_text.tooltip_text = "\n".join(notes)
	for warning in result.get("validation",{}).get("warnings",[]): notes.append(str(warning))
	stats_text.text = "\n".join(lines) if not lines.is_empty() else "No calculated statistics available."
	if not notes.is_empty(): stats_text.text += "\n\nDesign notes / limitations\n"+"\n".join(notes)

func _update_armor_controls(node) -> void:
	armor_bar.visible = node is Node3D
	var armor: bool = node is Node3D and (str(selected_id).begins_with("armor_") or node.has_meta("piece_names"))
	pose_select.visible = armor
	mannequin_toggle.visible = armor
	coverage_toggle.visible = armor
	coverage_toggle.set_pressed_no_signal(false)
	coverage_toggle.disabled = true
	if node is Node3D:
		for child in node.find_children("*","Node3D",true,false):
			if bool(child.get_meta("coverage_preview",false)): coverage_toggle.disabled = false
	piece_select.clear()
	piece_select.add_item("Complete set" if armor else "All components")
	if node is Node3D:
		var pieces: Array = node.get_meta("piece_names",node.get_meta("component_ids",[]))
		if pieces.is_empty():
			for child in node.get_children():
				if child is Node3D and not child.get_meta("preview_only",false) and child.name != "PreviewMannequin": pieces.append(str(child.get_meta("component_id",child.name)))
		for piece in pieces:
			piece_select.add_item(str(piece).replace("_"," ").capitalize())
			piece_select.set_item_metadata(piece_select.item_count-1,str(piece))
	viewer.set_isolated_piece("")
	pose_select.select(0)

func _set_pose(index: int) -> void:
	if not is_instance_valid(viewer.current): return
	var armor = load("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
	if armor and armor.has_method("set_preview_pose"):
		armor.set_preview_pose(viewer.current,index)
		viewer.set_mode(viewer.mode)
		status.text = "Inspection pose only. Export uses the generated rest configuration."

func _open_file(action: String) -> void:
	if busy: return
	dialog_action = action
	file_dialog.clear_filters()
	if action == "export":
		if not result.get("root"):
			_show_notice("Generate an available item before exporting.")
			return
		file_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
		file_dialog.add_filter("*.glb","glTF binary model + item metadata")
		file_dialog.add_filter("*.tscn","Godot scene + item metadata")
		file_dialog.current_file = selected_id+"_"+str(config.get("seed",1))+".glb"
		file_dialog.title = "Export item"
	else:
		file_dialog.add_filter("*.json","Procedural item configuration")
		file_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE if action == "load" else FileDialog.FILE_MODE_SAVE_FILE
		file_dialog.current_file = "" if action == "load" else selected_id+".item.json"
		file_dialog.title = "Load item" if action == "load" else "Save item configuration"
	file_dialog.popup_centered_ratio(0.72)

func _file_selected(path: String) -> void:
	match dialog_action:
		"save":
			var error: int = io.save_config(config,path)
			status.text = "Saved configuration: "+path if error == OK else "Save failed: "+error_string(error)
			if error != OK: _show_notice(status.text)
		"load":
			var loaded: Dictionary = io.load_config(path)
			if loaded.has("error") or not loaded.has("blueprint_id"):
				_show_notice("Could not load item. "+str(loaded.get("error","The file is not an item configuration.")))
				return
			var loaded_bp: Dictionary = registry.get_blueprint(str(loaded.blueprint_id))
			if loaded_bp.is_empty():
				_show_notice(registry.retired_reason(str(loaded.blueprint_id)) if registry.retired_reason(str(loaded.blueprint_id))!="" else "Unknown blueprint: "+str(loaded.blueprint_id))
				return
			var check: Dictionary = generator.validate(loaded)
			if not bool(check.get("valid",false)):
				_show_notice("Invalid item configuration:\n"+"\n".join(PackedStringArray(check.get("errors",[]))))
				return
			selected = loaded_bp
			selected_id = str(loaded.blueprint_id)
			_sync_browser_selection()
			config = generator.normalize(loaded)
			heading.text = str(selected.get("name",selected_id))
			subtitle.text = _blueprint_subtitle(selected)
			generation_revision += 1
			_refresh_profiles()
			_rebuild_customizer()
			pending_keep_camera = false
			_generate()
		"export":
			status.text = "Exporting item…"
			# ItemIO regenerates pristine geometry from this immutable snapshot.
			# Keep the current preview alive across this operation.
			var snapshot: Dictionary = result.duplicate(false)
			snapshot.config = config.duplicate(true)
			var exported: Dictionary = io.export_item(snapshot,path)
			var success: bool = bool(exported.get("success",exported.get("ok",false)))
			status.text = "Exported model and item data: "+path if success else "Export failed: "+str(exported.get("error",exported))
			if not success: _show_notice(status.text)
			elif bool(exported.get("projection_fallback",false)):_show_notice(str(exported.get("note","GLB uses UV fallback for triplanar surfaces.")))

func _show_notice(message: String) -> void:
	notice.dialog_text = message
	notice.popup_centered(Vector2i(650,180))

func _toggle_favorite() -> void:
	if selected_id == "": return
	if favorites.has(selected_id): favorites.erase(selected_id)
	else: favorites.append(selected_id)
	favorite_button.text = "★" if favorites.has(selected_id) else "☆"
	_save_preferences()
	_refresh_browser()

func _load_preferences() -> void:
	if not FileAccess.file_exists("user://item_studio_preferences.json"): return
	var parsed = JSON.parse_string(FileAccess.get_file_as_string("user://item_studio_preferences.json"))
	if parsed is Dictionary:
		favorites = _migrate_preference_ids(parsed.get("favorites",[]))
		recent = _migrate_preference_ids(parsed.get("recent",[]))

func _migrate_preference_ids(values: Array) -> Array:
	var migrated: Array = []
	for old_id in values:
		var id := str(old_id)
		if registry.get_blueprint(id).is_empty() and registry.has_method("migration_for"):
			var mapping: Dictionary = registry.migration_for(id)
			id = str(mapping.get("blueprint_id",""))
		if not id.is_empty() and not registry.get_blueprint(id).is_empty() and not migrated.has(id): migrated.append(id)
	return migrated

func _save_preferences() -> void:
	var file := FileAccess.open("user://item_studio_preferences.json",FileAccess.WRITE)
	if file: file.store_string(JSON.stringify({"favorites":favorites,"recent":recent}))

func _unhandled_key_input(event: InputEvent) -> void:
	if not event is InputEventKey or not event.pressed or event.echo: return
	if event.ctrl_pressed or event.meta_pressed:
		match event.keycode:
			KEY_S: _open_file("save"); get_viewport().set_input_as_handled()
			KEY_O: _open_file("load"); get_viewport().set_input_as_handled()
			KEY_E: _open_file("export"); get_viewport().set_input_as_handled()
	elif event.keycode == KEY_F and not get_viewport().gui_get_focus_owner() is LineEdit:
		viewer.frame()
		get_viewport().set_input_as_handled()

func _sync_browser_selection() -> void:
	browser.deselect_all()
	for i in range(filtered.size()):
		if str(filtered[i].id) == selected_id:
			browser.select(i)
			browser.ensure_current_is_visible()
			return

func _blueprint_subtitle(bp: Dictionary) -> String:
	return str(bp.get("category","Equipment"))+" / "+str(bp.get("method","procedural")).capitalize()+" · "+_availability_text(bp)
