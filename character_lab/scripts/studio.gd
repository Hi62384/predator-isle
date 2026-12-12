extends Node3D

const Prosthesis=preload("res://character_lab/scripts/wearables/prosthesis.gd")
const Underwear = preload("res://character_lab/scripts/underwear/underwear.gd")
const HairMeshes=preload("res://character_lab/scripts/grooming/hair_mesh_layers.gd")
const GroomFeatures=preload("res://character_lab/scripts/grooming/groom_builder.gd")
var hair_mesh_dragging=false
var hair_mesh_previous=Vector3.ZERO
var hair_layer_profiles=[]
var hair_sculpt_pending=false
var groom_expression_thread:Thread
var groom_expression_body_rid:int=-1
var hair_shape_thread:Thread
var hair_shape_pending={}
var hair_shape_epoch=0
var hair_shape_job={}
var hair_shape_applied=0
var hair_shape_diagnostics=[]
var hair_mesh_settings={"brush":"Expand","radius":.04,"strength":.5}
const Config = preload("res://character_lab/scripts/character_config.gd")
var accessory_manager
var accessory_category="Eyes"
var accessory_tab="Design"
var accessory_material_part="Frame"
var accessory_design_component="Frame"
var clothing_manager
var clothing_editor
var clothing_slot="top"
var accessory_legacy=false
var accessory_count_label:Label
var preview_mesh_quality:int=4
var mesh_quality_label:Label
var mesh_quality_slider:HSlider
var dense_skin_enabled=true # Dense fine skin is the editor default; coarse cage remains authoritative for base shape.
var dense_skin_display
var dense_skin_thread:Thread
var dense_skin_generation=0
var dense_fine_dirty=false
var dense_skin_request_pending=false
var config: Dictionary = Config.fresh()
var controls: Array = []
var character: Node3D
var anatomy_api
var appearance_api
var wearables_api
var groom_api
var camera: Camera3D
var pivot := Vector3(0,0.95,0)
var yaw := 0.0
var pitch := 0.0
var distance := 3.65
var face_section="Head"
var face_advanced=false
var camera_frame_mode="body"
var camera_auto_fit=true
var camera_transition=false
var camera_target_pivot=Vector3.ZERO
var camera_target_distance=3.65
var camera_target_yaw=NAN
var category := "Presets"
var filter_text := ""
var parameter_box: VBoxContainer
var category_box: VBoxContainer
var status: Label
var title_label: Label
var metrics_label: Label
var file_dialog: FileDialog
var name_edit: LineEdit
var seed_spin: SpinBox
var mode_option: OptionButton
var pose_option: OptionButton
var history: Array = []
var future: Array = []
var applying := false
var dirty := false
var dirty_time := 0.0
var elapsed := 0.0
var expression_values := {}
var hair_sculpt_target:="Scalp"
var lash_thread:Thread
var lash_pending:Dictionary={}
var accessory_thread:Thread
var accessory_pending:Dictionary={}
var beard_thread:Thread
var beard_pending:Dictionary={}
var beard_revision:=0
var beard_job_revision:=0
var beard_edit_region:="mustache"
const BODY_HAIR_GROUPS={"chest":["chest"],"abdomen":["abdomen"],"back":["upper_back","lower_back"],"arms":["shoulders","upper_arms","forearms"],"legs":["thighs","lower_legs"]}
var body_hair_region:="chest"
var paint_brush={'radius':.015,'strength':1.,'hardness':.5,'pattern':'Circle','rotation':0.,'erase':false,'mirror':false}
var tool_interaction="Navigate"
var navigation_space=false
var paint_shaders_ready=false
var paint_gpu:Node
var paint_gpu_layer=-1
var paint_gpu_committing=false
var paint_gpu_feedback:Array=[]
var paint_pump_active=false
var paint_thread:Thread
var paint_jobs:Array=[]
var paint_commit_pending=false
var paint_worker_samples:Array=[]
var paint_pick_query
var paint_pick_revision:int=-1
var paint_pick_arrays:Array=[]
var paint_pick_signature:int=-1
var paint_pick_hit:Dictionary={}
var paint_dragging=false
var paint_last_screen=Vector2.ZERO
var paint_previous_point=null
var paint_previous_normal=Vector3.ZERO
var paint_pending_samples:Array=[]
var scar_stroke_distance=0.
var image_hotkey_mode=''
var image_confirm_right_held=false
var image_hotkey_screen=Vector2.ZERO
var image_hotkey_start=Vector2.ZERO
var image_hotkey_base={}
var paint_stamp_only=false
var paint_move_design=false
var paint_placement_dirty=false
var paint_text='Survivor'
var paint_image_cache_key=0
var paint_image_cache:Image
var paint_image_preview:ImageTexture
var paint_hover_screen=Vector2.ZERO
var image_transform_pending=false
var sculpt_reset_region='Head'
var viewport_gesture=""
var viewport_gesture_button:int=MOUSE_BUTTON_NONE
var viewport_tool_paused=false
var sculpt_settings={'brush':'Raise','radius':.04,'strength':.5,'falloff':1.,'hardness':.25,'symmetry':true,'shape':'Circle','surface_space':true}
var sculpt_refine_thread:Thread
var sculpt_changed_vertices={}
var sculpt_changed_normals={}
var sculpt_refine_samples:Array=[]
var sculpt_dragging=false
var sculpt_last_point=Vector3.ZERO
var sculpt_hit={}
var sculpt_screen=Vector2.ZERO
var sculpt_last_sample=0
var guide_target="scalp"
var guide_selected=-1
var guide_drag_point=-1
var guide_add_mode=false
var guide_drag_plane:Plane
var guide_dirty=false
var guide_tick=0.
var guide_overlay:Control
var pose_cache_enabled=true
var last_pose_signature=0
var pose_apply_count=0
var animation_enabled := false
var pose_name := "A-pose"
var displayed_expression:Dictionary={}
var previous_pose_name:=""
var pose_transition_from:Array=[]
var pose_transition_elapsed:=1.
var pending_action := ""
var selected_group := "All"
var error_label: Label
var export_log := ""
var curve_channel := "width"
var curve_point := 1
var groom_cache: Dictionary = {}
var groom_context: Dictionary = {}
var active_groom_tier := -1
var groom_build_count := 0
var groom_cache_hits := 0
var last_groom_signature:=0
var groom_geometry_revision:=0
var pending_groom_geometry_revision:=-1
var groom_head_indices=PackedInt32Array()
var lod_tick := 0.0
var latest_preview_result:Dictionary={}
var dimensions_ui_dirty=false
const LiveAttachments=preload("res://character_lab/scripts/grooming/live_attachments.gd")
var preview_attachment_snapshot:Dictionary={}
var shape_finalizer=preload("res://character_lab/scripts/anatomy/shape_finalizer.gd").new()
var dense_skin_job=preload("res://character_lab/scripts/sculpt/dense_refine_job.gd").new()
var shape_finalize_thread:Thread
var shape_finalize_epoch:int=0
var shape_finalize_revision:int=-1
var shape_finalize_worker_revision:int=-1
var shape_finalize_worker_epoch:int=-1
var shape_finalize_error_revision:int=-1
var shape_finalize_error:String=""
var preview_thread:Thread
var preview_revision:=0
var preview_applied_revision:=-1
var preview_worker_revision:=-1
var preview_active:=false
var preview_samples:Array=[]
var pending_shape_transition:Dictionary={}
var pending_clothing_rebind:Dictionary={}
var active_shape_transition:Dictionary={}
var shape_transition_serial:int=0
var shape_transition_context:int=0
var shape_transition_running:bool=false
var shape_transition_dispatches:int=0
var update_diagnostics:Dictionary={"full_updates":0,"material_updates":0,"last_update_ms":0.0,"last_path":"initial"}


func _ready() -> void:
	get_window().focus_exited.connect(_viewport_focus_lost)
	get_tree().auto_accept_quit=false
	get_window().close_requested.connect(_close_editor)
	call_deferred("_warm_paint_tools")
	load("res://character_lab/scripts/grooming/body_hair_masks.gd").interactive=true
	_build_stage()
	_load_modules()
	_build_ui()
	accessory_manager=load("res://character_lab/scripts/accessories/manager.gd").new();accessory_manager.studio=self;add_child(accessory_manager)
	var guide_layer=CanvasLayer.new();guide_layer.layer=8;add_child(guide_layer)
	guide_overlay=load("res://character_lab/scripts/grooming/groom_guide_overlay.gd").new();guide_overlay.studio=self;guide_layer.add_child(guide_overlay)
	config = Config.with_defaults(config,controls)
	_load_preview_quality()
	_apply_character()
	_show_category("Body")
	metrics_label.text="Ready • %s triangles" % str(_count_triangles(character))
	_status("Ready • Right-drag orbit · Shift+right or middle-drag pan · Wheel zoom")
	if "--capture" in OS.get_cmdline_user_args():
		await get_tree().create_timer(3).timeout
		get_viewport().get_texture().get_image().save_png("user://character_lab_studio_capture.png")
		get_tree().quit()

func _load_modules() -> void:
	controls.append_array(load("res://character_lab/scripts/facial_poses.gd").controls())
	load("res://character_lab/scripts/character_glb_import.gd").register_material_extension()
	var paths = {"anatomy":"res://character_lab/scripts/anatomy/character_anatomy.gd","appearance":"res://character_lab/scripts/appearance/appearance.gd","wearables":"res://character_lab/scripts/wearables/wearables.gd","groom":"res://character_lab/scripts/grooming/groom_builder.gd"}
	for key in paths:
		if not ResourceLoader.exists(paths[key]): continue
		var script = load(paths[key])
		if script == null: continue
		var module = script.new()
		match key:
			"anatomy": anatomy_api = module
			"appearance": appearance_api = module
			"wearables": wearables_api = module
			"groom": groom_api = module
		if key!="anatomy" and module.has_method("get_controls"):
			controls.append_array(module.get_controls())
	controls.append({"id":"underwear.coverage","label":"Underwear coverage","group":"Underwear","type":"enum","default":"Automatic","options":["Automatic","Underwear only","Underwear + bra"]})
	if anatomy_api != null:
		controls.append({"id":"body_template","label":"Starting body template","group":"Body","type":"enum","default":"Custom / Androgynous","options":["Male","Female","Custom / Androgynous"],"description":"Initialize a starting body and face. All proportions remain independently editable; this does not derive gender from a slider."})
		controls.append({"id":"dimensions.height_m","label":"Height (m)","group":"Body","type":"float","min":.80,"max":2.25,"default":1.68,"step":.01,"description":"Actual standing foot-to-skull height; hair excluded. Segment lengths and dependent proportions adjust together."})
		controls.append({"id":"dimensions.shoulder_cm","label":"Shoulder joint breadth (cm)","group":"Body","type":"float","min":13.6,"max":74.25,"default":34.4,"step":.1,"description":"Horizontal span between left and right shoulder joint centers, not outer deltoid width. Limits depend on height and upper-body fullness."})
		controls.append({"id":"dimensions.exaggerated","label":"Exaggerated proportions","group":"Body","type":"bool","default":false,"description":"Optional wider shoulder/profile ranges. Height remains 0.80–2.25 m."})
		controls.append({"id":"morphs.overall_scale","label":"Legacy overall size","group":"Body","type":"float","min":0.8,"max":1.2,"default":1.0,"step":0.01,"hidden":true})
		controls.append({"id":"morphs.height_scale","label":"Legacy height","hidden":true,"group":"Body","type":"float","min":0.55,"max":1.6,"default":1.0,"step":0.01})
		controls.append({"id":"morphs.frame_breadth","label":"Legacy breadth","hidden":true,"group":"Body","type":"float","min":-0.6,"max":1.5,"default":0.0,"step":0.025,"description":"Narrow to broad skeletal frame. Widens torso/pelvis and repositions limbs; head, hands and feet retain their shape."})
		controls.append({"id":"morphs.arm_length","label":"Arm length","group":"Arms","type":"float","min":0.55,"max":1.8,"default":1.0,"step":0.025,"description":"Short to long arm segments; hands retain their shape."})
		controls.append({"id":"morphs.neck_length","label":"Neck length","group":"Neck","type":"float","min":0.85,"max":1.2,"default":1.0,"step":0.025,"description":"Short to long neck segment; the head moves without stretching."})
		for item in anatomy_api.catalog:
			var c = item.duplicate(true)
			c.id = "morphs." + str(item.id)
			c["type"] = "float"
			c.label = str(item.label).replace("L ","Left ").replace("R ","Right ").replace(" Decr"," Reduce").replace(" Incr"," Expand").replace(" Horiz"," Width").replace(" Vert"," Height").replace(" Trans"," Move").replace("Nubian","Ridge")
			c["group"] = {"armslegs":"Arms / Legs","head":"Head","macrodetails":"Body","breast":"Torso","nose":"Nose","mouth":"Mouth","eyes":"Eyes","ears":"Ears","asym":"Asymmetry","bodyshapes":"Body silhouettes"}.get(item.get("category","Body"),str(item.get("category","Body")).capitalize())
			if item.get("category","")=="armslegs":
				var id: String = str(item.id)
				if "hand" in id or "finger" in id or "thumb" in id: c.group="Hands"
				elif "foot" in id or "toe" in id: c.group="Feet"
				elif "leg" in id or "knee" in id: c.group="Legs"
				else: c.group="Arms"
			if item.get("category","")=="bodyshapes" or str(item.id) in ["body_heavy","body_slim","body_muscular"]: c["hidden"]=true
			c["description"]=c.get("description",str(c.label)+" — 0: neutral, 1: full authored regional change.")
			c["hidden"]=true # Authored targets are internal implementation data, not a slider dump.
			controls.append(c)
	if anatomy_api and anatomy_api.has_method("get_region_controls"):controls.append_array(anatomy_api.get_region_controls())
	if anatomy_api and anatomy_api.has_method("get_face_controls"):controls.append_array(anatomy_api.get_face_controls())
	controls.append_array(Config.Shapes.get_controls())
	controls.append_array(Prosthesis.get_controls())
	_simplify_controls()

func _build_stage() -> void:
	var env = WorldEnvironment.new()
	var e = Environment.new()
	e.background_mode = Environment.BG_COLOR
	e.background_color = Color("171e29")
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	e.ambient_light_color = Color("c0cee0")
	e.ambient_light_energy = 0.27
	e.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	# Godot 4.6 Compatibility supports simplified screen-composited glow.
	e.glow_enabled=true;e.glow_intensity=.45;e.glow_hdr_threshold=.95;e.glow_bloom=0.
	env.environment = e
	add_child(env)
	for spec in [[Vector3(-3,4,4),0.62,Color("fff4e8")],[Vector3(3,2,2),0.36,Color("c6d7ec")],[Vector3(0,3,-3),0.32,Color("d6e5ff")]]:
		var light = DirectionalLight3D.new()
		add_child(light)
		light.position = spec[0]
		light.look_at(Vector3(0,1,0))
		light.light_energy = spec[1]
		light.light_color = spec[2]
		# Compatibility shadowed-light path brightens skin in this renderer; tested OFF/ON A/B.
		light.shadow_enabled = false
	var ground = MeshInstance3D.new();ground.name="StageGround"
	var plane = CylinderMesh.new()
	plane.top_radius = 1.2
	plane.bottom_radius = 1.25
	plane.height = 0.055
	plane.radial_segments = 96
	ground.mesh = plane
	ground.position.y = -0.03
	var mat = StandardMaterial3D.new()
	mat.albedo_color = Color("283545")
	mat.roughness = 0.85
	ground.material_override = mat
	add_child(ground)
	camera = Camera3D.new()
	camera.fov = 34
	camera.near = 0.02
	add_child(camera)
	camera.current = true
	_update_camera()

func _build_ui() -> void:
	var layer = CanvasLayer.new()
	add_child(layer)
	var root = Control.new()
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	layer.add_child(root)
	var theme = Theme.new()
	theme.default_font_size = 14
	for cls in ["PanelContainer","Button","LineEdit","OptionButton"]:
		var style = StyleBoxFlat.new()
		style.bg_color = Color(0.07,0.09,0.125,0.96)
		style.border_color = Color("344658")
		style.set_border_width_all(1)
		style.set_corner_radius_all(5)
		style.content_margin_left = 10
		style.content_margin_right = 10
		style.content_margin_top = 6
		style.content_margin_bottom = 6
		theme.set_stylebox("panel" if cls == "PanelContainer" else "normal",cls,style)
	root.theme = theme
	var top = PanelContainer.new()
	top.set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
	top.offset_bottom = 65
	root.add_child(top)
	var bar = HBoxContainer.new()
	bar.add_theme_constant_override("separation",14)
	top.add_child(bar)
	title_label = Label.new()
	title_label.text = "PREDATOR ISLE  /  CHARACTER LAB"
	title_label.add_theme_font_size_override("font_size",20)
	bar.add_child(title_label)
	var spacer = Control.new()
	spacer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	bar.add_child(spacer)
	var quality_box=VBoxContainer.new();quality_box.custom_minimum_size=Vector2(225,0);bar.add_child(quality_box)
	mesh_quality_label=Label.new();mesh_quality_label.text='Mesh Quality 5/5';quality_box.add_child(mesh_quality_label)
	mesh_quality_slider=HSlider.new();mesh_quality_slider.min_value=0;mesh_quality_slider.max_value=4;mesh_quality_slider.step=1;mesh_quality_slider.value=4
	mesh_quality_slider.tooltip_text='Preview geometry quality. Authoring data is retained. Export always uses full quality.'
	quality_box.add_child(mesh_quality_slider);mesh_quality_slider.value_changed.connect(_set_mesh_quality)
	_button(bar,"Undo",_undo)
	_button(bar,"Redo",_redo)
	_button(bar,"Save",func(): _choose_file("save"))
	_button(bar,"Load",func(): _choose_file("load"))
	_button(bar,"Export",func(): _request_shape_transition({'kind':'category','group':'Save / Export'}))
	var left = PanelContainer.new()
	left.set_anchors_and_offsets_preset(Control.PRESET_LEFT_WIDE)
	left.offset_top = 75
	left.offset_bottom = -40
	left.offset_right = 205
	root.add_child(left)
	var left_scroll = ScrollContainer.new()
	left_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	left.add_child(left_scroll)
	category_box = VBoxContainer.new()
	category_box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	left_scroll.add_child(category_box)
	var groups: Array = ["Presets","Body Hair","Sculpt","Paint / Scars","Clothing"]
	for c in controls:
		if c.get("hidden",false):continue
		var group = str(c.get("group","Body"))
		if not group in groups: groups.append(group)
	for g in ["Arms","Legs","Chest","Back","Torso","Hips","Neck"]:
		if not g in groups:groups.append(g)
	var ordered: Array = []
	for preferred in ["Presets","Body","Face","Neck","Chest","Back","Torso","Hips","Arms","Legs","Prosthetics","Hair","Facial Hair","Facial Hair regions","Body Hair","Skin","Paint / Scars","Sculpt","Clothing","Accessories"]:
		if preferred in groups:ordered.append(preferred)
	for g in groups:
		if not g in ordered and not g in ["Eyes","Eyebrows","Hands","Feet"]:ordered.append(g)
	groups=ordered.filter(func(group):return not GroomFeatures.removed_category(str(group)))
	for group in ["Animation","Diagnostics","Save / Export","About"]: groups.append(group)
	for group in groups:
		var b = _button(category_box,group,func(): _request_shape_transition({'kind':'category','group':group}))
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		b.custom_minimum_size.y = 34
	var right = PanelContainer.new()
	right.set_anchors_and_offsets_preset(Control.PRESET_RIGHT_WIDE)
	right.offset_left = -335
	right.offset_top = 75
	right.offset_bottom = -40
	root.add_child(right)
	var right_layout = VBoxContainer.new()
	right.add_child(right_layout)
	var search = LineEdit.new()
	search.placeholder_text = "Search every parameter…"
	search.text_changed.connect(func(t): filter_text=t; _show_category(category))
	right_layout.add_child(search)
	var scroll = ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	right_layout.add_child(scroll)
	parameter_box = VBoxContainer.new()
	parameter_box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	parameter_box.add_theme_constant_override("separation",8)
	scroll.add_child(parameter_box)
	var tools=HFlowContainer.new();tools.anchor_right=1.;tools.offset_left=220;tools.offset_right=-390;tools.offset_top=78;root.add_child(tools)
	var frame_menu=MenuButton.new();frame_menu.text='Frame';tools.add_child(frame_menu)
	for text_ in ['Body','Head','Face','Selected region']:frame_menu.get_popup().add_item(text_)
	frame_menu.get_popup().id_pressed.connect(func(id):
		if id==3:_frame_selected_region()
		else:_camera_button_frame(['body','head','face'][id]))
	var view_menu=MenuButton.new();view_menu.text='View';tools.add_child(view_menu)
	for text_ in ['Front','Side','Back']:view_menu.get_popup().add_item(text_)
	view_menu.get_popup().id_pressed.connect(func(id):camera_transition=false;yaw=[0.,PI/2.,PI][id];_update_camera())
	_button(tools,'Reset view',_reset_camera_view)
	var auto_fit=CheckButton.new();auto_fit.text='Auto frame';auto_fit.button_pressed=true;auto_fit.toggled.connect(func(v):camera_auto_fit=v);tools.add_child(auto_fit)
	var bottom = PanelContainer.new()
	bottom.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	bottom.offset_top = -32
	root.add_child(bottom)
	status = Label.new()
	status.text = "Loading…"
	bottom.add_child(status)
	metrics_label = Label.new()
	metrics_label.position = Vector2(220,122)
	metrics_label.add_theme_color_override("font_color",Color("9fb1c5"))
	root.add_child(metrics_label)
	file_dialog = FileDialog.new()
	file_dialog.access = FileDialog.ACCESS_FILESYSTEM
	var documents = OS.get_system_dir(OS.SYSTEM_DIR_DOCUMENTS)
	if DirAccess.dir_exists_absolute(documents): file_dialog.current_dir=documents
	file_dialog.size = Vector2i(900,600)
	file_dialog.file_selected.connect(_file_selected)
	root.add_child(file_dialog)

func _button(parent: Node, text_value: String, callback: Callable) -> Button:
	var b = Button.new()
	b.text = text_value
	b.pressed.connect(callback)
	parent.add_child(b)
	return b

func _label(text_value: String, size_value := 14) -> Label:
	var label = Label.new()
	label.text = text_value
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.add_theme_font_size_override("font_size",size_value)
	parameter_box.add_child(label)
	return label

func _show_category(group: String) -> void:
	if group==category:_apply_category(group);return
	_request_shape_transition({'kind':'category','group':group})

func _apply_category(group:String)->void:
	if GroomFeatures.removed_category(group):
		_status("Scalp hair and facial hair options have been removed.");return
	var legacy_hair=group=="Hair Edit"
	if legacy_hair:group="Hair"
	if (category!=group or legacy_hair) and not _commit_tool_edits():return
	if category=="Clothing Paint" and group!="Clothing Paint" and clothing_editor!=null:
		var closed:Dictionary=clothing_editor.close()
		if not closed.get("ok",false):_status(str(closed.get("error","Garment artwork could not be closed.")));return
	if legacy_hair:tool_interaction="Navigate"
	var focus_changed=category!=group
	category = group
	if dense_skin_display!=null and (group in ["Sculpt","Paint / Scars","Clothing Paint"] or dense_skin_thread==null):dense_skin_display.set_editing(group in ["Sculpt","Paint / Scars","Clothing Paint"])
	if is_instance_valid(status):status.text="Hair sculpt: left brush · Right orbit · Shift+right or middle-drag pan" if group=="Hair Edit" else "Right-drag orbit · Shift+right or middle-drag pan · Wheel zoom"
	for child in parameter_box.get_children():
		parameter_box.remove_child(child)
		child.queue_free()
	_label("HAIR SCULPT" if group=="Hair Edit" else group.to_upper(),20)
	if group=="Body":
		_label("Measurements exclude hair. Shoulder breadth is joint-center span, not outer shoulder skin. Height and upper-body fullness adjust compatible breadth/profile limits to preserve joint space.")
		if config.dimensions.get("legacy_geometry",false):_label("Legacy shape preserved. Editing a physical dimension converts it to the new anatomical proportion model.")
	if filter_text != "":
		var curve_terms={"Arms":"arms biceps triceps deltoids shoulder forearm wrist muscle fullness", "Legs":"legs quadriceps quads hamstrings calf calves shin knees muscle fullness", "Torso":"torso waist belly abs abdominals fat muscle fullness", "Chest":"chest pecs pectoral ribcage breasts muscle", "Back":"back lats scapula midback muscle", "Hips":"hips pelvis glutes butt muscle", "Neck":"neck shape muscle fullness"}
		for profile in curve_terms:
			if filter_text.to_lower() in curve_terms[profile]:
				_button(parameter_box,"Open "+profile+" controls",func():filter_text="";_show_category(profile))
		if GroomFeatures.SCALP_HAIR_ENABLED and config.hair_mesh_layers.get("enabled",false) and filter_text.to_lower() in "hair length volume sweep thinning roughness scalp crop long ponytail bun":
			_button(parameter_box,"Open hair preset layers",func():filter_text="";_show_category("Hair"))
		var matches={}
		for c in controls:
			if c.get('hidden',false) or not _control_applicable(str(c.id)):continue
			if config.hair_mesh_layers.get("enabled",false) and str(c.id).begins_with("hair."):continue
			if filter_text.to_lower() in (str(c.get("label",c.id))+" "+str(c.id)).to_lower():
				var section=str(c.get('group','Properties'))
				if not matches.has(section):matches[section]=[]
				matches[section].append(c)
		for section in matches:
			_label(section,16)
			for c in matches[section]:_control_row(c)
		load("res://character_lab/scripts/ui/option_diagrams.gd").decorate(parameter_box,group)
		return
	match group:
		"Arms","Legs","Neck": _limb_panel(group.to_lower())
		"Chest","Back","Torso","Hips": _limb_panel("torso",group)
		"Clothing": load("res://character_lab/scripts/clothing/panel.gd").build(self)
		"Clothing Paint":
			if clothing_editor!=null:clothing_editor.build_panel()
		"Accessories": load("res://character_lab/scripts/accessories/panel.gd").build(self)
		"Face": _face_panel()
		"Presets": _preset_panel()
		"Animation": _animation_panel()
		"Body Hair": _body_hair_panel()
		"Facial Hair regions": _beard_region_panel()
		"Facial Hair": _facial_hair_panel()
		"Hair","Hair regions": _hair_mesh_panel()
		"Sculpt": _sculpt_panel()
		"Paint / Scars": _paint_panel()
		"Diagnostics": _diagnostics_panel()
		"Save / Export": _save_panel()
		"About":
			_label("Character Lab • Rebuild edition\nContinuous human anatomy with independent anatomical targets.\n\nEvery saved character records a versioned, validated appearance configuration. Appearance does not change gameplay collision.\n\nSee docs/FEATURE_STATUS.md for production limits and licenses.")
		_:
			var regional=false
			for c in controls:
				if c.get("group","")==group and c.has("region"):regional=true
			if regional:
				_label("Fullness: slim to soft/full. Muscle: smooth to developed.
Normal shape is 0; larger values exaggerate only this region.")
			var row = HBoxContainer.new()
			parameter_box.add_child(row)
			_button(row,"Randomize region",func(): _randomize(group))
			_button(row,"Reset region",func(): _reset_group(group))
			_grouped_property_controls(group)
	load("res://character_lab/scripts/ui/option_diagrams.gd").decorate(parameter_box,group)
	if focus_changed and camera_auto_fit:
		if group=='Face':_focus_face_section()
		elif group in ['Body','Sculpt','Paint / Scars']:camera_frame_mode='body';_request_camera_fit()
		elif group=='Hair Edit':camera_frame_mode='head';_request_camera_fit()
		elif group=='Body Hair':_frame_body_hair_region()
		elif group in ['Arms','Legs','Torso','Neck','Hands','Feet','Eyes','Hair','Facial Hair','Eyebrows']:_smooth_frame_region()

func _grouped_property_controls(group:String)->void:
	var layouts:Dictionary=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/ui/property_order.json'))
	var available={}
	for c in controls:
		if c.get('group','')==group and not c.get('hidden',false) and _control_applicable(str(c.id)):available[str(c.id)]=c
	for entry in layouts.Panels.get(group,[]):
		var rows=[]
		for id in entry[1]:
			if available.has(id):rows.append(available[id]);available.erase(id)
		if rows.is_empty():continue
		_label(str(entry[0]),16)
		for c in rows:_control_row(c)
	# New control definitions stay visible until explicitly placed in the schema;
	# never silently drop an authoring parameter or regroup existing pairs.
	if not available.is_empty():
		_label('Additional settings',16)
		for id in available:_control_row(available[id])
func any_accessory_key(id:String,words:Array)->bool:
	for word in words:
		if str(word) in id:return true
	return false

func _control_row(c: Dictionary) -> void:
	if c.get("hidden",false):return
	if c.has("region"):
		var side=str(c.get("side","center"))
		if side=="right":return
	if not _control_applicable(str(c.id)): return
	var disabled = false
	for k in c.get("disable_when",{}):
		if Config.get_value(config,k)==c.disable_when[k]: disabled=true
	if disabled: return
	var row = HBoxContainer.new()
	parameter_box.add_child(row)
	var label = Label.new()
	label.text = str(c.get("label",str(c.id).capitalize())).trim_prefix("Left ").trim_prefix("Right ").capitalize().replace("Soft Volume","Fullness")
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	label.clip_text = true
	label.tooltip_text = c.get("description",c.id)
	row.add_child(label)
	_button(row,"Reset",func():_push_history();_set_parameter(c.id,config.get("reset_values",{}).get(c.id,c.get("default",0.0)));_show_category(category))
	if c.id=="dimensions.shoulder_cm":
		c=c.duplicate();var limits=Config.shoulder_limits(config);c.min=limits.x;c.max=limits.y
	if c.id in ['dimensions.height_m','dimensions.shoulder_cm'] and config.dimensions.get('legacy_geometry',false):
		c=c.duplicate();var legacy_value=float(Config.get_value(config,c.id,c.get('default',0.)))
		c.min=minf(float(c.min),legacy_value);c.max=maxf(float(c.max),legacy_value)
	if preload("res://character_lab/scripts/head_controls.gd").RANGES.has(c.id):
		c=c.duplicate();var practical=preload("res://character_lab/scripts/head_controls.gd").limits(config,c.id);c.min=practical.x;c.max=practical.y
	var value = Config.get_value(config,c.id,c.get("default",0.0))
	match c.get("type","float"):
		"float":
			var h = HBoxContainer.new()
			parameter_box.add_child(h)
			var slider = HSlider.new()
			slider.set_meta("parameter_id",c.id)
			slider.min_value = -1.0 if _centered_slider(c) else c.get("min",0.0)
			slider.max_value = 1.0 if _centered_slider(c) else c.get("max",1.0)
			slider.step = 0.01 if _centered_slider(c) else c.get("step",0.01)
			slider.value = _to_slider(c,float(value))
			slider.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			h.add_child(slider)
			var spin = SpinBox.new()
			spin.min_value = c.get("min",0.0)
			spin.max_value = c.get("max",1.0)
			spin.step = c.get("step",0.01)
			spin.value = float(value)
			spin.custom_minimum_size.x = 78
			h.add_child(spin)
			spin.get_line_edit().focus_entered.connect(_push_history)
			slider.drag_started.connect(_push_history)
			slider.value_changed.connect(func(v): var actual=_from_slider(c,v); spin.set_value_no_signal(actual); _set_parameter(c.id,actual))
			spin.value_changed.connect(func(v): slider.set_value_no_signal(_to_slider(c,v)); _set_parameter(c.id,v))
		"bool":
			var check = CheckButton.new()
			check.text = ("Expanded limits" if value else "Normal limits") if c.id=="dimensions.exaggerated" else ("On" if value else "Off")
			check.button_pressed = bool(value)
			check.toggled.connect(func(v): _push_history(); check.text=("Expanded limits" if v else "Normal limits") if c.id=="dimensions.exaggerated" else ("On" if v else "Off"); _set_parameter(c.id,v))
			parameter_box.add_child(check)
		"enum":
			var option = OptionButton.new();option.set_meta("diagram_context",c.id)
			var options: Array = c.get("options",[])
			for item in options: option.add_item(str(item).capitalize())
			option.select(maxi(0,options.find(value)))
			option.item_selected.connect(func(i): _push_history(); _set_parameter(c.id,options[i]); _show_category(category))
			parameter_box.add_child(option)
		"color":
			var picker = ColorPickerButton.new()
			picker.set_meta("parameter_id",c.id)
			picker.edit_alpha = false
			picker.color = Color(str(value))
			picker.custom_minimum_size.y = 28
			picker.pressed.connect(_push_history)
			picker.color_changed.connect(func(v): _set_parameter(c.id,v.to_html(false)))
			parameter_box.add_child(picker)

func _preset_panel() -> void:
	_label("Editable starting points. Choose one, then sculpt any feature independently.")
	name_edit = LineEdit.new()
	name_edit.text = config.name
	name_edit.placeholder_text = "Character name"
	name_edit.text_changed.connect(func(t): config.name=t)
	parameter_box.add_child(name_edit)
	_label("Reference studies — editable control recipes")
	var reference_option=OptionButton.new()
	var studies: Array=JSON.parse_string(FileAccess.get_file_as_string("res://character_lab/assets/presets/reference_studies.json"))
	studies.append_array(JSON.parse_string(FileAccess.get_file_as_string("res://character_lab/assets/presets/face_reference_studies.json")))
	for study in studies:
		reference_option.add_icon_item(load("res://character_lab/scripts/ui/option_diagrams.gd").recipe_icon(study),str(study.id)+" · "+str(study.name))
	reference_option.tooltip_text="Parameter-based proportion diagram, not a rendered character preview."
	reference_option.fit_to_longest_item=false
	reference_option.custom_minimum_size.x=280
	parameter_box.add_child(reference_option)
	_button(parameter_box,"Load reference study",func():_apply_reference(studies[reference_option.selected]))
	_label("Basic starting points")
	for preset in ["Balanced","Tall and thin","Short and broad","Muscular","Heavy build","Narrow face","Square jaw","Round face","Older adult","Athletic feminine","Soft feminine","Androgynous","Dark skin / cropped","Light skin / auburn","Fictional humanoid"]:
		_button(parameter_box,preset,func(): _apply_preset(preset))
	_label("Seed")
	seed_spin = SpinBox.new()
	seed_spin.max_value = 2147483647
	seed_spin.value = config.seed
	parameter_box.add_child(seed_spin)
	mode_option = OptionButton.new()
	for mode in ["Realistic","Subtle","Broad","Extreme","Fictional"]: mode_option.add_item(mode)
	parameter_box.add_child(mode_option)
	_button(parameter_box,"Generate from seed",func(): _randomize("All",true))
	_button(parameter_box,"New random survivor",func(): _randomize("All",false))
	_button(parameter_box,"Reset character",func():
		if not _commit_tool_edits():return
		_push_history();config=Config.with_defaults(Config.fresh(),controls);_reset_edit_lifecycle();_apply_character();_show_category(category))

func _animation_panel() -> void:
	var check = CheckButton.new()
	check.text = "Live idle / blink preview"
	check.button_pressed = animation_enabled
	check.toggled.connect(func(v): animation_enabled=v)
	parameter_box.add_child(check)
	pose_option = OptionButton.new()
	for pose in ["Idle","A-pose","Reach","Walk","Seated"]: pose_option.add_item(pose)
	pose_option.item_selected.connect(func(i): pose_name=pose_option.get_item_text(i))
	parameter_box.add_child(pose_option)
	for control in load('res://character_lab/scripts/facial_poses.gd').controls():
		var row=control.duplicate();row.hidden=false;_control_row(row)
	_label('Coordinated facial actions: cheeks, lids, brows and lips. Intensity blends continuously; saved with the character.')
	_button(parameter_box,'Reset expressions',func():_push_history();Config.set_value(config,'face_pose.preset','Neutral');Config.set_value(config,'face_pose.intensity',1.);_sync_expression_pose();_show_category(category))

func _sync_expression_pose()->void:
	expression_values=load('res://character_lab/scripts/facial_poses.gd').weights(str(config.get('face_pose',{}).get('preset','Neutral')),float(config.get('face_pose',{}).get('intensity',1.)))
	if not is_instance_valid(character):return
	anatomy_api.animate(character,elapsed if animation_enabled else 0.,pose_name,expression_values)
	if accessory_manager!=null:accessory_manager.apply_expressions(expression_values)
	if groom_api!=null:
		for groom in groom_cache.values():
			groom_api.set_expressions(groom,expression_values,anatomy_api.metadata.expressions)

func _save_panel() -> void:
	_label("Save a compact JSON appearance file to reproduce this character. Export a Godot scene or GLB for your game.")
	_button(parameter_box,"Save character JSON",func(): _choose_file("save"))
	_button(parameter_box,"Load / import JSON",func(): _choose_file("load"))
	_button(parameter_box,"Duplicate character",func(): _push_history(); config.name += " copy"; _choose_file("save"))
	_button(parameter_box,"Export Godot scene (.tscn)",func(): _choose_file("scene"))
	_button(parameter_box,"Export GLB",func(): _choose_file("glb"))
	_button(parameter_box,"Save render PNG",func(): _choose_file("render"))
	_label("Exports preserve the current customized body, shared rig, materials and attached geometry. See FEATURE_STATUS.md for exact animation, hair and morph export limitations.\n\nNetwork payloads are appearance-only. Use a standard authoritative gameplay collider independent of cosmetic size.")

func _set_parameter(key: String, value) -> void:
	if GroomFeatures.removed_control(key):return # Retain old saved values; no obsolete edits or jobs.
	if key.begins_with("expression."):
		expression_values[key.trim_prefix("expression.")] = value
		return
	if key=='facial_hair.style':
		Config.set_value(config,'facial_hair.length',{'Stubble':.0025,'Short beard':.012,'Full beard':.035,'Long beard':.10,'Goatee':.035,'Van Dyke':.03,'Mustache':.018,'Handlebar':.055,'Chinstrap':.012,'Mutton chops':.035,'Soul patch':.012}.get(str(value),.025))
		var design=load('res://character_lab/scripts/grooming/beard_designs.gd')
		if design.RECIPES.has(str(value)):
			var recipe:Dictionary=design.RECIPES[str(value)]
			Config.set_value(config,'facial_hair.length',recipe.get('length',.025));Config.set_value(config,'facial_hair.density',recipe.get('density',.75))
			for field in design.FIELDS:Config.set_value(config,'facial_hair.'+field,recipe.get(field,design.FIELDS[field][2]))

	if key in ['accessories.frame_color','accessories.metal_color','accessories.gem_color','accessories.lens_tint'] and is_instance_valid(character):
		Config.set_value(config,key,value);wearables_api.update_materials(character.get_node_or_null('GeneratedWearables'),config);return
	if key.begins_with('morphs.detail_'):
		Config.set_value(config,key,value)
		if is_instance_valid(character):appearance_api.update_face_details(character,config)
		if load('res://character_lab/scripts/anatomy/face_details.gd').material_only(key):return
		_queue_shape_update();return
	if key=="body_template":
		Config.initialize_template(config,str(value));dimensions_ui_dirty=true;_capture_reset_values();_clear_groom_cache();_apply_character();_show_category(category);return
	value=preload("res://character_lab/scripts/head_controls.gd").constrain(config,key,value)
	Config.set_value(config,key,value)
	if _defer_groom_geometry(key):return
	if key.begins_with('prosthesis.') and is_instance_valid(character):
		if key in ['prosthesis.shell_color','prosthesis.metal_color','prosthesis.wood_color','prosthesis.roughness']:Prosthesis.update_materials(character,config);return
		# Visibility is topology state: an older expression/dense result must not
		# reinstall pre-toggle indices after Left/Right/Both/None changes.
		if key=='prosthesis.side':
			shape_finalizer.cancel();shape_finalize_epoch+=1;shape_finalize_revision=-1;preview_revision+=1
		_finish_shape_preview(false)
		if key=='prosthesis.side':_invalidate_dense_skin()
		Prosthesis.refresh(character,config)
		if key=='prosthesis.side':
			for groom in groom_cache.values():Prosthesis.filter_body_hair(character,groom)
			_request_dense_skin()
		return
	if key=='eyebrows.density' and is_instance_valid(character):
		_request_lash_mesh('brows');return
	if key.begins_with("face_pose."):
		_sync_expression_pose();return
	if key.begins_with("dimensions."):
		config.dimensions.legacy_geometry=false;Config.constrain_dimensions(config);dimensions_ui_dirty=true
	if key.begins_with("morphs."):
		if key.begins_with("morphs.l-"): Config.set_value(config,key.replace("morphs.l-","morphs.r-"),value)
		elif key.begins_with("morphs.r-"): Config.set_value(config,key.replace("morphs.r-","morphs.l-"),value)
	if key.begins_with("morphs.") and float(value)>0.0:
		if "-incr" in key: Config.set_value(config,key.replace("-incr","-decr"),0.0)
		elif "-decr" in key: Config.set_value(config,key.replace("-decr","-incr"),0.0)
	if key.begins_with("body_hair.regions.") and is_instance_valid(character):
		_update_body_hair_region(key);return
	if _is_material_parameter(key) and is_instance_valid(character):
		var update_start=Time.get_ticks_usec()
		if key.begins_with("hair.") or key.begins_with("facial_hair."):
			for groom in groom_cache.values():groom_api.update_materials(groom,config)
			if not groom_context.is_empty():groom_context.hair=config.hair.duplicate(true);groom_context.facial_hair=config.facial_hair.duplicate(true)
		else:appearance_api.update_materials(character,config,key)
		update_diagnostics.material_updates+=1;update_diagnostics.last_update_ms=(Time.get_ticks_usec()-update_start)/1000.;update_diagnostics.last_path="material uniforms"
		metrics_label.text="Material-only • %.2f ms • no geometry rebuild" % update_diagnostics.last_update_ms
		return
	if is_instance_valid(character) and not dirty and key in ['hair.quality','hair.lod_mode']:
		groom_context.hair=config.hair.duplicate(true);_switch_groom_tier(_desired_groom_tier());return
	if is_instance_valid(character) and not dirty and (key.begins_with('eyelashes.') or key.begins_with('eyebrows.')):
		_request_lash_mesh('brows' if key.begins_with('eyebrows.') else 'lashes');return
	if is_instance_valid(character) and not dirty and key.begins_with('facial_hair.'):
		_request_beard_mesh();return
	if is_instance_valid(character) and not dirty and (key.begins_with('hair.') or key.begins_with('facial_hair.') or key.begins_with('eyebrows.') or key.begins_with('body_hair.')):
		_apply_groom_only();return
	if is_instance_valid(character) and not dirty and key.begins_with('accessories.'):
		_apply_accessories_only();return
	if is_instance_valid(character) and not dirty and key=='underwear.coverage':
		# Legacy coverage still changes body visibility. Do not retain a dense
		# bra mask after removing the bra, or let an old shape job reinstall it.
		shape_finalizer.cancel();shape_finalize_epoch+=1;shape_finalize_revision=-1;preview_revision+=1
		_finish_shape_preview(false);_invalidate_dense_skin()
		Underwear.refresh(character,config);Prosthesis.refresh(character,config)
		_request_dense_skin();return
	if key=="skin.age" and is_instance_valid(character):appearance_api.update_materials(character,config,key)
	_queue_shape_update()

func _defer_groom_geometry(key:String)->bool:
	if not is_instance_valid(character) or not (dirty or preview_active or preview_thread!=null or shape_finalize_thread!=null):return false
	if key in ['hair.quality','hair.lod_mode'] or _is_material_parameter(key):return false
	if key.begins_with('body_hair.') and key.ends_with('.color'):return false
	var relevant=false
	for prefix in ['hair.','facial_hair.','eyebrows.','eyelashes.','body_hair.']:
		if key.begins_with(prefix):relevant=true;break
	if not relevant:return false
	# Persisted settings already contain the latest edit. Keep the displayed
	# groom alive during the body worker; rebuild once from the final context.
	groom_geometry_revision+=1;pending_groom_geometry_revision=groom_geometry_revision
	_queue_shape_update()
	return true

func _anatomy_values()->Dictionary:
	var values=config.morphs.duplicate(true);values['_face_sides']={'left':{},'right':{}}
	for name_ in Config.PAIRED_FACE_FIELDS+load('res://character_lab/scripts/anatomy/face_details.gd').names()+load('res://character_lab/scripts/anatomy/head_shapes.gd').names():
		var sides:Dictionary=config.get('side_overrides',{}).get('morphs.'+name_,{})
		for side in sides:values['_face_sides'][side][name_]=sides[side]
	load('res://character_lab/scripts/anatomy/lip_shapes.gd').collect_sides(config,values)
	values['_sculpt_layers']=config.sculpt_layers.duplicate(true);values['_curves']=Config.Limbs.effective(config);values['face_age']=float(config.skin.get('age',0.))
	var torso=config.get('limb_controls',{}).get('torso',{})
	values['_breast_size']=float(torso.get('breast_size',0.));values['_breast_firmness']=float(torso.get('breast_firmness',0.))
	for key in ['breast_height','breast_separation','breast_side_size']:values['_'+key]=float(torso.get(key,0.))
	for pair in [['breast_shape','breast-volume-vert-up','breast-volume-vert-down']]:
		var v=float(torso.get(pair[0],0.))
		if not is_zero_approx(v):values[pair[1] if v>0. else pair[2]]=float(values.get(pair[1] if v>0. else pair[2],0.))+absf(v)
	if not config.dimensions.get('legacy_geometry',false):
		values['_height_m']=float(config.dimensions.height_m);values['_shoulder_cm']=float(config.dimensions.shoulder_cm)
	return values

func _queue_shape_update()->void:
	shape_finalize_error_revision=-1;shape_finalize_error=""
	shape_finalizer.cancel()
	dense_skin_job.cancel()
	if is_instance_valid(character):appearance_api.update_muscle_material(character,config)
	lash_pending={}
	accessory_pending={} # A queued fit belongs to the old body snapshot.
	_cancel_hair_shape()
	var previous_breadth=float(config.dimensions.shoulder_cm)
	Config.constrain_dimensions(config)
	if not is_equal_approx(previous_breadth,float(config.dimensions.shoulder_cm)):dimensions_ui_dirty=true
	dirty=true;dirty_time=0.;preview_revision+=1

func _start_shape_preview()->void:
	Config.Curves.migrate_legacy(config);Config.enforce_bilateral(config)
	var values=_anatomy_values()
	_discard_detached_groom_tiers()
	if preview_attachment_snapshot.is_empty():
		var coarse:PackedVector3Array=character.get_meta('anatomy').arrays[Mesh.ARRAY_VERTEX]
		var dense:PackedVector3Array=dense_skin_display.arrays[Mesh.ARRAY_VERTEX] if dense_skin_display!=null else load('res://character_lab/scripts/sculpt/dense_surface.gd').evaluate(coarse)
		preview_attachment_snapshot=LiveAttachments.capture([character.get_node_or_null("GeneratedGroom"),character.get_node_or_null("GeneratedWearables"),character.get_node_or_null("ProceduralAccessories")],coarse,dense,dense_skin_display.visible_indices if dense_skin_display!=null else PackedInt32Array())
	if Prosthesis.enabled(config):
		var support:Dictionary=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/prosthesis_support.json'))
		var coarse_dependencies:Dictionary=preview_attachment_snapshot.get('coarse_dependencies',{})
		for side in Prosthesis.sides(config):
			for index in support.get(side,[]):coarse_dependencies[int(index)]=true
		preview_attachment_snapshot.coarse_dependencies=coarse_dependencies

	preview_worker_revision=preview_revision;preview_thread=Thread.new()
	var visible=_body_visible_indices() if dense_skin_enabled else PackedInt32Array()
	var error=preview_thread.start(_compute_shape_preview.bind(values,dense_skin_enabled,_dense_detail_layers() if dense_skin_enabled else {},visible,preview_attachment_snapshot,dense_skin_display.shape_snapshot() if dense_skin_display!=null else {},latest_preview_result,preview_mesh_quality,false,_body_strict_visibility()))
	if error!=OK:preview_thread=null;_apply_character()

func _finish_shape_preview(apply_result:bool,prepared_result:Dictionary={})->void:
	if preview_thread==null and prepared_result.is_empty():return
	var result:Dictionary=prepared_result
	if result.is_empty():result=preview_thread.wait_to_finish();preview_thread=null
	if not apply_result:return
	if result.has("dense") and int(result.dense.get("quality",4))!=preview_mesh_quality:return
	_cancel_hair_shape()
	if dense_skin_display!=null and not preview_attachment_snapshot.is_empty():dense_skin_display.attachments=[]
	var retained_dense=bool(result.get('dense',{}).get('incremental',false)) and dense_skin_display!=null
	if not retained_dense:_invalidate_dense_skin()
	else:dense_skin_generation+=1;dense_skin_request_pending=false
	var started=Time.get_ticks_usec();var previous:Dictionary=character.get_meta('anatomy')
	var info:Dictionary=anatomy_api.apply_preview(character,result);character.set_meta('anatomy',info)
	if dimensions_ui_dirty and camera_auto_fit:_request_camera_fit()
	var geometry_ms=(Time.get_ticks_usec()-started)/1000.
	if not result.has('dense'):Underwear.refresh(character,config)
	Prosthesis.refresh(character,config)
	var clothing_ms=(Time.get_ticks_usec()-started)/1000.-geometry_ms
	var eye_changed=not result.get('retained_eye_preview',false) and (not result.get('surface_changes',{}).has('Eyes') or not result.surface_changes.Eyes.positions.is_empty())
	appearance_api.apply_shape_materials(character,config,eye_changed)
	if result.has('dense'):
		if retained_dense:dense_skin_display.commit_shape(result.dense)
		else:
			dense_skin_display=load('res://character_lab/scripts/sculpt/dense_display.gd').new();dense_skin_display.install(info.body,result.dense);dense_skin_display.set_editing(true)
	_refresh_clothing()
	_update_mesh_quality_label()
	LiveAttachments.apply(result.get('live_attachments',[]))
	latest_preview_result=result
	preview_active=true;preview_applied_revision=preview_worker_revision
	var commit_ms=(Time.get_ticks_usec()-started)/1000.
	preview_samples.append({'revision':preview_applied_revision,'compute_ms':result.compute_ms,'commit_ms':commit_ms,'during_input':dirty_time<.22,'geometry_commit_ms':geometry_ms,'clothing_commit_ms':clothing_ms})
	if preview_samples.size()>120:preview_samples.pop_front()
	metrics_label.text='Live shape + hair / brows • %.1f ms worker / %.1f ms commit' % [result.compute_ms,commit_ms]

func _is_material_parameter(key:String)->bool:
	if key.begins_with("skin."):return key!="skin.age"
	if key.begins_with("markings.") or key.begins_with("eyes."):return true
	if key.begins_with("facial_hair.zones.") and (key.ends_with(".color") or key.ends_with(".texture")):return true
	return key in ["hair.color","hair.roughness","facial_hair.color","facial_hair.roughness","underwear.color"]

func _push_history() -> void:
	if applying: return
	shape_finalizer.cancel();shape_finalize_epoch+=1
	_finish_paint_work()
	history.append(config.duplicate(true))
	if history.size()>40: history.pop_front()
	future.clear()

func _reset_edit_lifecycle()->void:
	_invalidate_shape_transitions('Character context changed; pending action cancelled.')
	pending_groom_geometry_revision=-1
	if clothing_editor!=null:clothing_editor.reset_character()
	# Discard transient capture state, never persisted paint/sculpt content.
	viewport_gesture='';viewport_gesture_button=MOUSE_BUTTON_NONE;viewport_tool_paused=false;image_hotkey_mode='';sculpt_dragging=false;paint_dragging=false;hair_mesh_dragging=false;sculpt_hit={};paint_previous_point=null;paint_move_design=false;paint_placement_dirty=false;image_transform_pending=false
	paint_gpu_committing=false;paint_commit_pending=false;paint_pending_samples.clear();image_confirm_right_held=false
	if is_instance_valid(paint_gpu):
		if is_instance_valid(character):paint_gpu.clear_binding(character.get_meta('anatomy').body.material_override)
		paint_gpu.queue_free();paint_gpu=null
	paint_gpu_layer=-1
	if config.sculpt_layers.layers.is_empty():config.sculpt_layers=Config.SculptLayers.defaults()
	config.sculpt_layers.active=clampi(int(config.sculpt_layers.active),0,config.sculpt_layers.layers.size()-1)
	if category=='Paint / Scars' and config.paint_layers.layers.is_empty():config.paint_layers.layers.append(Config.PaintLayers.new_layer('Drawing','Drawing 1'))
	config.paint_layers.active=clampi(int(config.paint_layers.active),0,maxi(0,config.paint_layers.layers.size()-1))
	paint_brush.erase=false
	if sculpt_settings.brush=='Erase':sculpt_settings.brush='Raise'
	if category=='Sculpt':tool_interaction='Sculpt'
	elif category=='Paint / Scars':tool_interaction='Paint'
	Config.PaintLayers.signature='';Config.PaintLayers.sync(config.paint_layers)
	call_deferred('_refresh_brush_hover')

func _undo() -> void:
	_cancel_shape_transition('Pending action cancelled by history navigation.')
	if not _commit_tool_edits():return
	if history.is_empty(): return
	future.append(config.duplicate(true))
	config=history.pop_back()
	_reset_edit_lifecycle()
	_apply_character()
	_show_category(category)

func _redo() -> void:
	_cancel_shape_transition('Pending action cancelled by history navigation.')
	if not _commit_tool_edits():return
	if future.is_empty(): return
	history.append(config.duplicate(true))
	config=future.pop_back()
	_reset_edit_lifecycle()
	_apply_character()
	_show_category(category)

func _mirror_side(from_side: String,to_side: String) -> void:
	_push_history()
	for key in config.morphs.keys():
		if str(key).begins_with(from_side): config.morphs[to_side+str(key).trim_prefix(from_side)]=config.morphs[key]
	_apply_character()
	_show_category(category)

func _reset_group(group: String) -> void:
	if not _commit_tool_edits():return
	_push_history()
	var profile=group.to_lower()
	if profile in Config.Curves.SPECS:config.curves[profile]=config.get("reset_curves",Config.Curves.defaults())[profile].duplicate(true)
	for c in controls:
		if c.get("group","")==group: Config.set_value(config,c.id,config.get("reset_values",{}).get(c.id,c.get("default",0)))
	_apply_character()
	_show_category(group)

func _randomize(group: String, same_seed := false) -> void:
	if not _commit_tool_edits():return
	_push_history()
	var seed_value = int(seed_spin.value) if same_seed and is_instance_valid(seed_spin) else randi_range(0,2147483647)
	var mode = mode_option.get_item_text(mode_option.selected) if is_instance_valid(mode_option) else "Realistic"
	config = Config.randomize(config,controls,group,mode,seed_value)
	_apply_character()
	_show_category(category)

func _apply_preset(preset: String) -> void:
	if not _commit_tool_edits():return
	_push_history()
	config = Config.with_defaults(Config.fresh(),controls)
	config.name = preset
	var presets = {
		"Balanced": {},
		"Tall and thin":{"body_slim":0.65,"torso-scale-vert-incr":0.35,"upperlegs-height-incr":0.45,"lowerlegs-height-incr":0.35,"head-oval":0.2},
		"Short and broad":{"torso-scale-vert-decr":0.3,"upperlegs-height-decr":0.4,"lowerlegs-height-decr":0.35,"body_heavy":0.25,"torso-scale-horiz-incr":0.3,"head-square":0.3},
		"Muscular":{"body_masculine":0.65,"body_muscular":0.75,"torso-vshape-incr":0.35,"chin-width-incr":0.25},
		"Heavy build":{"body_heavy":0.7,"head-fat-incr":0.35,"head-round":0.25},
		"Narrow face":{"head-scale-horiz-decr":0.45,"head-oval":0.5,"chin-width-decr":0.3},
		"Square jaw":{"head-square":0.65,"chin-width-incr":0.45,"chin-bones-incr":0.3},
		"Round face":{"head-round":0.7,"head-fat-incr":0.35},
		"Older adult":{"head-age-incr":0.55,"head-rectangular":0.25},
		"Athletic feminine":{"body_feminine":0.8,"body_muscular":0.35,"head-oval":0.35,"chin-width-decr":0.25,"l-cheek-bones-incr":0.25,"r-cheek-bones-incr":0.25,"nose-scale-horiz-decr":0.15},
		"Soft feminine":{"body_feminine":0.85,"body_heavy":0.2,"head-round":0.4,"chin-width-decr":0.35,"l-cheek-volume-incr":0.25,"r-cheek-volume-incr":0.25,"mouth-scale-horiz-incr":0.15},
		"Androgynous":{"body_slim":0.25,"head-diamond":0.35},
		"Dark skin / cropped":{"body_masculine":0.4,"head-rectangular":0.25},
		"Light skin / auburn":{"body_feminine":0.4,"head-oval":0.3},
		"Fictional humanoid":{"head-scale-vert-incr":0.45,"head-triangular":0.5,"l-ear-scale-incr":0.5,"r-ear-scale-incr":0.5}}
	if "feminine" in preset.to_lower() or preset=="Light skin / auburn":Config.initialize_template(config,"Female")
	elif preset in ["Muscular","Dark skin / cropped"]:Config.initialize_template(config,"Male")
	config.morphs = presets.get(preset,{}).duplicate(true)
	if preset=="Tall and thin":config.dimensions.height_m=1.95;config.dimensions.shoulder_cm=34.0
	if preset=="Short and broad":config.dimensions.height_m=1.35;config.dimensions.shoulder_cm=35.1
	if preset=="Older adult": config.skin.age=0.75; config.hair.gray=0.7; config.hair.style="Receding"
	if preset=="Dark skin / cropped": config.skin.tone=0.9
	if preset=="Light skin / auburn": config.skin.tone=0.1; config.hair.color="703b26"
	if preset=="Athletic feminine": config.skin.tone=0.65
	if preset=="Soft feminine": config.skin.tone=0.4

	config.hair_mesh_layers.layers[0].color=config.hair.get("color","#513524")
	if preset=="Older adult":config.hair_mesh_layers.enabled=false # Preserve authored legacy receding preset until mesh balding migration.
	_capture_reset_values()
	_apply_character()
	_show_category(category)

func _apply_character(use_preview:bool=false) -> void:
	# Same-config fallback solves retain a queued latest-state action. Only
	# replacement of its document/character identity invalidates that intent.
	var transition=pending_shape_transition if not pending_shape_transition.is_empty() else active_shape_transition
	if not transition.is_empty() and not _transition_identity_current(transition):
		_invalidate_shape_transitions('' if transition.get('file_action','')=='load' else 'Character context changed; pending action cancelled.')
	# Preview quality is an editor preference, not an undoable character trait.
	config.editor={'mesh_quality':preview_mesh_quality}
	shape_finalizer.cancel();shape_finalize_epoch+=1 # Invalidate pending results without blocking the UI.
	_cancel_lash_mesh()
	_cancel_accessory_mesh()
	_cancel_beard_mesh()
	_cancel_hair_shape()
	_invalidate_dense_skin(use_preview and preview_active and dense_skin_display!=null)
	_finish_sculpt_refinement(false)
	sculpt_changed_vertices={};sculpt_changed_normals={}
	var prepared:Dictionary=latest_preview_result if use_preview and preview_active and preview_applied_revision==preview_revision else {}
	_finish_shape_preview(false)
	LiveAttachments.restore(preview_attachment_snapshot);preview_attachment_snapshot={}
	preview_active=false;latest_preview_result={}
	update_diagnostics.full_updates+=1
	applying = true
	config.equipment={} # Legacy outer clothing is intentionally ignored.
	Config.Curves.migrate_legacy(config)
	Config.enforce_bilateral(config)
	var start = Time.get_ticks_msec()
	if anatomy_api == null:
		_status("Anatomy assets are not present in this development checkpoint.")
		applying=false
		return
	if not is_instance_valid(character):
		character = anatomy_api.load_character()
		if character == null:
			_status("Could not load anatomy asset.")
			applying=false
			return
		add_child(character)
	Config.constrain_dimensions(config)
	var morph_values=_anatomy_values()
	var info: Dictionary = anatomy_api.apply_morphs(character,morph_values,prepared)
	character.set_meta("anatomy",info)
	if config.dimensions.get('legacy_geometry',false):
		config.dimensions.height_m=info.bounds.size.y
		config.dimensions.shoulder_cm=absf(info.landmarks['upperarm01.L'].x-info.landmarks['upperarm01.R'].x)*100.
	Underwear.refresh(character,config)
	Prosthesis.refresh(character,config)
	if appearance_api != null: appearance_api.apply(character,config)
	var signature=_groom_dependency_signature(info)
	if signature!=last_groom_signature:_clear_groom_cache()
	last_groom_signature=signature
	var old_wearables=character.get_node_or_null("GeneratedWearables")
	if old_wearables: character.remove_child(old_wearables);old_wearables.queue_free()
	_update_groom_context(info)
	if wearables_api != null:
		var wearables = wearables_api.build(character,config)
		if wearables:
			wearables.name="GeneratedWearables"
			if wearables.get_parent()==null: character.add_child(wearables)
	_refresh_clothing()
	if accessory_manager!=null:accessory_manager.rebuild_all()
	var elapsed_ms = Time.get_ticks_msec()-start
	update_diagnostics.last_update_ms=elapsed_ms;update_diagnostics.last_path="full geometry"
	var triangle_count = _count_triangles(character)
	metrics_label.text = "%s triangles  •  %d ms" % [str(triangle_count),elapsed_ms]
	_sync_expression_pose()
	_status("Updated "+config.name)
	applying = false
	dirty=false
	shape_finalize_error_revision=-1;shape_finalize_error=""
	_request_dense_skin()
	if dimensions_ui_dirty:
		if camera_auto_fit:_request_camera_fit()
		dimensions_ui_dirty=false;_show_category(category)
	if category=='Clothing Paint':
		pending_clothing_rebind=_clothing_art_intent(clothing_slot)
		if not pending_clothing_rebind.is_empty():
			pending_clothing_rebind.context=shape_transition_context;pending_clothing_rebind.character=character.get_instance_id();pending_clothing_rebind.config_ref=config

func _update_groom_context(info:Dictionary,refresh_tier:bool=true)->void:
	if groom_api==null or not info.get('body') is MeshInstance3D:return
	groom_context = config.duplicate(true)
	var groom_info = info.duplicate()
	groom_info.brow_source_positions=anatomy_api.brow_source_positions(info.source_positions,_anatomy_values(),info.get('physical_factors',{}))
	if dense_skin_display!=null:groom_info.brow_display_arrays=dense_skin_display.paint_arrays()
	if info.has("arrays"):
		groom_info["surface_vertices"] = info.arrays[Mesh.ARRAY_VERTEX]
		groom_info["surface_normals"] = info.arrays[Mesh.ARRAY_NORMAL]
		groom_info["surface_indices"] = info.arrays[Mesh.ARRAY_INDEX]
		groom_info["surface_bones"] = info.arrays[Mesh.ARRAY_BONES]
		groom_info["surface_weights"] = info.arrays[Mesh.ARRAY_WEIGHTS]
	groom_info.merge(info.get("landmarks",{}))
	groom_info["head_bounds"]=_groom_head_bounds(info)
	groom_info["helmet"] = config.get("equipment",{}).get("headwear","none") in ["helmet","beanie"]
	groom_context["_anatomy"] = groom_info
	if refresh_tier:_switch_groom_tier(_desired_groom_tier())

func _apply_groom_only()->void:
	var started=Time.get_ticks_usec();var info:Dictionary=character.get_meta('anatomy')
	_clear_groom_cache();last_groom_signature=_groom_dependency_signature(info);_update_groom_context(info)
	update_diagnostics.last_path='groom only';update_diagnostics.last_update_ms=(Time.get_ticks_usec()-started)/1000.
	metrics_label.text='Groom only • %.1f ms • body unchanged' % update_diagnostics.last_update_ms

func _apply_accessories_only()->void:
	if wearables_api==null or not is_instance_valid(character):return
	if not wearables_api.has_accessories(config):
		accessory_pending={}
		var old=character.get_node_or_null('GeneratedWearables')
		if old!=null:old.free()
		return
	var info:Dictionary=character.get_meta('anatomy');var bones=[];var sk:Skeleton3D=info.skeleton
	for i in sk.get_bone_count():bones.append({'name':sk.get_bone_name(i),'parent':sk.get_bone_parent(i),'rest':sk.get_bone_rest(i)})
	var eyes=character.find_child('Eyes',true,false)
	accessory_pending={'arrays':info.arrays.duplicate(true),'bones':bones,'skin':info.body.skin.duplicate(),'transform':info.body.transform,'eyes':eyes.mesh.surface_get_arrays(0) if eyes!=null else [],'config':config.duplicate(true)}
	_finish_accessory_mesh(false)
func _finish_accessory_mesh(wait:bool)->void:
	if accessory_thread!=null:
		if accessory_thread.is_alive() and not wait:return
		var result:Node3D=accessory_thread.wait_to_finish();accessory_thread=null
		if is_instance_valid(character) and not dirty and preview_thread==null and wearables_api.has_accessories(config):
			var old=character.get_node_or_null('GeneratedWearables')
			if old!=null:old.free()
			preview_attachment_snapshot={}
			result.name='GeneratedWearables';character.add_child(result);var info:Dictionary=character.get_meta('anatomy')
			for node in result.find_children('*','MeshInstance3D',true,false):node.skin=info.body.skin;node.skeleton=node.get_path_to(info.skeleton)
			wearables_api.update_materials(result,config)
		else:result.free()
	if not accessory_pending.is_empty():
		var job=accessory_pending;accessory_pending={};accessory_thread=Thread.new()
		if accessory_thread.start(load('res://character_lab/scripts/wearables/accessory_worker.gd').prepare.bind(job))!=OK:accessory_thread=null;_status('Accessory refit could not start.')
		elif wait:_finish_accessory_mesh(true)
func _cancel_accessory_mesh()->void:
	accessory_pending={}
	if accessory_thread!=null:
		var result:Node3D=accessory_thread.wait_to_finish();accessory_thread=null;result.free()

func _groom_head_bounds(info:Dictionary)->AABB:
	var vertices:PackedVector3Array=info.arrays[Mesh.ARRAY_VERTEX]
	if groom_head_indices.is_empty():
		var base:PackedVector3Array=info.body.get_meta('anatomy_base_mesh').surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
		var b: AABB=info.body.get_meta('anatomy_base_mesh').get_aabb();var threshold=b.end.y-b.size.y*.149
		for i in base.size():
			if base[i].y>=threshold:groom_head_indices.append(i)
	var box=AABB(vertices[groom_head_indices[0]],Vector3.ZERO)
	for i in groom_head_indices:box=box.expand(vertices[i])
	return box

func _groom_dependency_signature(info:Dictionary)->int:
	_groom_head_bounds(info)
	var points=PackedVector3Array();var vertices:PackedVector3Array=info.arrays[Mesh.ARRAY_VERTEX]
	for i in groom_head_indices:points.append(vertices[i])
	var groups=[]
	for key in ['hair','facial_hair','eyebrows','eyelashes','body_hair','groom_edit','hair_mesh_layers','beard_sculpt']:
		var group:Dictionary=config.get(key,{}).duplicate(true)
		group.erase('color');group.erase('roughness');group.erase('quality');group.erase('lod_mode')
		groups.append(group)
	var side_groom={}
	for key in config.get('side_overrides',{}):
		if str(key).begins_with('facial_hair.') or str(key).begins_with('body_hair.regions.') or str(key).begins_with('eyebrows.') or str(key).begins_with('eyelashes.'):side_groom[key]=config.side_overrides[key]
	groups.append(side_groom)
	return hash([JSON.stringify(groups),hash(points),hash(vertices) if load('res://character_lab/scripts/grooming/body_hair_regions.gd').any_enabled(config.get('body_hair',{})) else 0])

func _count_triangles(node: Node) -> int:
	var count = 0
	if node is MeshInstance3D and node.mesh and node.is_visible_in_tree():
		for i in node.mesh.get_surface_count():
			var indexed=node.mesh.surface_get_array_index_len(i)
			count += indexed/3 if indexed>0 else node.mesh.surface_get_array_len(i)/3
	for child in node.get_children(): count += _count_triangles(child)
	return count

func _choose_file(action: String) -> void:
	_cancel_shape_transition('Pending action cancelled by opening a new file dialog.')
	pending_action=action
	file_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE if action=="load" else FileDialog.FILE_MODE_SAVE_FILE
	var ext = {"save":"json","load":"json","scene":"tscn","glb":"glb","render":"png"}[action]
	file_dialog.filters=PackedStringArray(["*."+ext+" ; "+ext.to_upper()+" files"])
	file_dialog.current_file = config.name.validate_filename()+"."+ext if action!="load" else ""
	file_dialog.popup_centered(Vector2i(900,600))

func _file_selected(path: String) -> void:
	if pending_action in ['scene','glb']:_request_shape_transition({'kind':'export','path':path,'format':pending_action});return
	var action={'kind':'file','path':path,'file_action':pending_action}
	if pending_action=='paint_image' and not config.paint_layers.layers.is_empty():action.layer=config.paint_layers.layers[config.paint_layers.active]
	_request_shape_transition(action)

func _apply_file_action(action:Dictionary)->void:
	if not _commit_tool_edits():return
	var path:String=action.path
	if is_instance_valid(file_dialog):file_dialog.current_dir=path.get_base_dir()
	if str(action.file_action)=='paint_image':
		var target=-1
		for i in config.paint_layers.layers.size():
			if is_same(config.paint_layers.layers[i],action.get('layer',{})):target=i;break
		if target<0:_status('Image import cancelled: its target layer was replaced.');return
		config.paint_layers.active=target
	match str(action.file_action):
		"paint_image":
			if config.paint_layers.layers.is_empty():return
			var bytes=FileAccess.get_file_as_bytes(path)
			if bytes.size()>8388608:_status('Choose an image under 8 MiB.');return
			var image=Image.new();var extension=path.get_extension().to_lower();var error=image.load_png_from_buffer(bytes) if extension=='png' else image.load_jpg_from_buffer(bytes) if extension in ['jpg','jpeg'] else image.load_webp_from_buffer(bytes)
			if error!=OK:_status('Could not read image.');return
			if image.get_width()>2048 or image.get_height()>2048:image.resize(maxi(1,roundi(image.get_width()*minf(2048./image.get_width(),2048./image.get_height()))),maxi(1,roundi(image.get_height()*minf(2048./image.get_width(),2048./image.get_height()))),Image.INTERPOLATE_LANCZOS)
			image.convert(Image.FORMAT_RGBA8);_push_history();var layer=config.paint_layers.layers[config.paint_layers.active];layer.kind='Image';layer.color='#ffffff';layer.erase('text_source');layer.erase('text_color');layer.image=Marshalls.raw_to_base64(image.save_png_to_buffer());paint_stamp_only=true;tool_interaction='Paint';_image_transform_changed();_show_category('Paint / Scars');_status('Image ready: hover to preview, click skin to attach.')
		"save":
			var result = Config.save_file(path,config)
			_status("Saved "+path if result==OK else "Project exceeds the 128 MiB save limit; the existing file was not changed." if result==ERR_OUT_OF_MEMORY else "Save failed: "+error_string(result))
		"load":
			var result = Config.load_file(path,controls)
			if not result.ok: _status(result.error); return
			_push_history()
			config=result.config
			_apply_character()
			_show_category(category)
		"render":
			var result = get_viewport().get_texture().get_image().save_png(path)
			_status("Saved render "+path if result==OK else "Render save failed.")

func _export_character(path: String, kind: String) -> void:
	_request_shape_transition({'kind':'export','path':path,'format':kind})

func _apply_export_action(action:Dictionary)->void:
	if not _commit_tool_edits():return
	var path:String=action.path;var kind:String=action.format
	if not is_instance_valid(character): _status("No character to export."); return
	if dirty or character.get_meta('anatomy').get('sculpt_export_dirty',false):_apply_character()

	if dense_skin_enabled and (dense_skin_thread!=null or dense_skin_request_pending):
		_requeue_export_action(action);return
	if dense_skin_enabled:_finish_dense_skin_export()
	if Prosthesis.enabled(config):Prosthesis.refresh(character,config,dense_skin_display.arrays[Mesh.ARRAY_VERTEX] if dense_skin_display!=null else PackedVector3Array())
	var ticket=_export_transition_ticket(action)
	var export_config=config.duplicate(true)
	var previous_tier=active_groom_tier
	var previous_quality=hash([config.hair.get('quality'),config.hair.get('lod_mode')])
	_switch_groom_tier(_manual_groom_tier())
	if accessory_manager!=null and active_groom_tier!=previous_tier:accessory_manager.hair_changed()
	await _await_export_accessories(ticket)
	if not _export_transition_current(ticket):
		_restore_export_tier(ticket,previous_tier,previous_quality);_retry_changed_export(action,ticket);return
	_poll_groom_expression_refresh()
	while groom_expression_thread!=null and _export_transition_current(ticket):
		await get_tree().process_frame
		if _export_transition_current(ticket):_poll_groom_expression_refresh()
	if not _export_transition_current(ticket):
		_restore_export_tier(ticket,previous_tier,previous_quality);_retry_changed_export(action,ticket);return
	_refresh_clothing()
	var clone = character.duplicate(0)
	if dense_skin_enabled and dense_skin_display!=null:
		var clone_body=clone.get_node(character.get_path_to(character.get_meta('anatomy').body));clone_body.mesh=_full_quality_export_mesh();clone_body.visible=true
		var duplicate_preview=clone.get_node_or_null(character.get_path_to(dense_skin_display.node))
		if duplicate_preview:duplicate_preview.get_parent().remove_child(duplicate_preview);duplicate_preview.free()
	load("res://character_lab/scripts/accessories/manager.gd").prepare_export(clone)
	if clothing_manager!=null:
		var garment_geometry=clothing_manager.prepare_export(clone)
		if not garment_geometry.get('ok',false):clone.free();_restore_export_tier(ticket,previous_tier,previous_quality);_status(str(garment_geometry.get('error','Garment authoring completion failed.')));return
	var garment_export=load("res://character_lab/scripts/clothing/paint_bake.gd").portable(clone,export_config)
	if not garment_export.get("ok",false):clone.free();_restore_export_tier(ticket,previous_tier,previous_quality);_status(str(garment_export.get("error","Garment export failed.")));return
	if kind=="glb":
		load("res://character_lab/scripts/accessories/materials.gd").portable_lenses(clone)
		_status("Baking portable hair materials…")
		await _bake_export_hair(clone)
		if not _export_transition_current(ticket):
			clone.free();_restore_export_tier(ticket,previous_tier,previous_quality);_retry_changed_export(action,ticket);return
		load("res://character_lab/scripts/grooming/beard_surface.gd").portable(clone)
	_prepare_export_animations(clone)
	if appearance_api!=null:appearance_api.apply_baked(clone,export_config)
	_restore_export_tier(ticket,previous_tier,previous_quality)
	clone.name="Survivor"
	_strip_runtime_metadata(clone)
	_set_owner_recursive(clone,clone)
	var result = ERR_CANT_CREATE
	if kind=="scene":
		var packed = PackedScene.new()
		result = packed.pack(clone)
		if result==OK: result=ResourceSaver.save(packed,path,ResourceSaver.FLAG_BUNDLE_RESOURCES)
	else:
		var document = GLTFDocument.new()
		var state = GLTFState.new()
		result=document.append_from_scene(clone,state)
		if result==OK:
			# Godot append_from_scene initializes GLTFMesh defaults to zero even
			# when a MeshInstance currently displays an expression. Preserve it.
			for gltf_node in state.get_nodes():
				if gltf_node.mesh<0:continue
				var source_node=clone.find_child(str(gltf_node.resource_name),true,false)
				if source_node is MeshInstance3D and source_node.mesh.get_blend_shape_count()>0:
					var weights=PackedFloat32Array()
					for i in source_node.mesh.get_blend_shape_count():weights.append(source_node.get_blend_shape_value(i))
					state.get_meshes()[gltf_node.mesh].blend_weights=weights
			result=document.write_to_filesystem(state,path)
	clone.free()
	if result==OK:
		Config.save_file(path.get_basename()+".character.json",export_config)
		_status("Exported "+path)
	else: _status("Export failed: "+error_string(result))

func _await_export_accessories(ticket:Dictionary)->void:
	# A tier/display observer can enqueue work on the following frame. Let it
	# observe the temporary export cohort before considering it quiescent.
	await get_tree().process_frame
	if not _export_transition_current(ticket):return
	if accessory_manager!=null:accessory_manager._process(0.)
	while accessory_manager!=null and (accessory_manager.thread!=null or not accessory_manager.pending.is_empty()):
		if not _export_transition_current(ticket):return
		await get_tree().process_frame

func _bake_export_hair(clone:Node3D)->void:
	await load("res://character_lab/scripts/grooming/hair_surface.gd").portable_baked(clone,get_tree())

func _strip_runtime_metadata(node: Node) -> void:
	for key in node.get_meta_list(): node.remove_meta(key)
	for child in node.get_children(): _strip_runtime_metadata(child)

func _set_owner_recursive(node: Node, owner_node: Node) -> void:
	for child in node.get_children():
		child.owner=owner_node
		_set_owner_recursive(child,owner_node)

func _warm_paint_tools()->void:
	if DisplayServer.get_name()=="headless":paint_shaders_ready=true;return
	var warm=load('res://character_lab/scripts/markings/gpu_paint_tiles.gd').new();add_child(warm);await warm.warm();warm.queue_free();paint_shaders_ready=true

func _process(delta: float) -> void:
	_poll_hair_shape()
	_poll_dense_skin()
	if sculpt_refine_thread!=null and not sculpt_refine_thread.is_alive():_finish_sculpt_refinement(true)
	_poll_paint_worker()
	if paint_placement_dirty:
		paint_placement_dirty=false;_redraw_paint_placement()
	guide_tick+=delta
	if guide_dirty and guide_tick>.12:
		guide_tick=0.;guide_dirty=false;_apply_guide_target()
	load("res://character_lab/scripts/grooming/body_hair_masks.gd").poll()
	if camera_transition:
		var blend=1.-exp(-delta*10.);pivot=pivot.lerp(camera_target_pivot,blend);distance=lerpf(distance,camera_target_distance,blend)
		if not is_nan(camera_target_yaw):yaw=lerp_angle(yaw,camera_target_yaw,blend)
		_update_camera()
		if pivot.distance_to(camera_target_pivot)<.001 and absf(distance-camera_target_distance)<.001 and (is_nan(camera_target_yaw) or absf(angle_difference(yaw,camera_target_yaw))<.01):camera_transition=false
	_poll_shape_finalize()
	_finish_lash_mesh(false)
	_finish_accessory_mesh(false)
	_finish_beard_mesh(false)
	_poll_groom_expression_refresh()
	elapsed += delta
	lod_tick += delta
	if lod_tick>0.15 and not (shape_transition_running and active_shape_transition.get('kind','')=='export') and not applying and not dirty and not preview_active and not hair_mesh_dragging and not hair_sculpt_pending and not groom_context.is_empty():
		lod_tick=0.0
		_switch_groom_tier(_desired_groom_tier())
	if dirty:
		dirty_time+=delta
		if preview_thread!=null and not preview_thread.is_alive():_finish_shape_preview(true)
		if preview_thread==null:
			if preview_applied_revision!=preview_revision:_start_shape_preview()
			elif dirty_time>.22:_start_shape_finalize()
	if character and anatomy_api != null and anatomy_api.has_method("animate"):
		for name in anatomy_api.metadata.expressions:displayed_expression[name]=lerpf(float(displayed_expression.get(name,0.)),float(expression_values.get(name,0.)),1.-exp(-delta*14.))
		var editing_surface=category in ["Sculpt","Paint / Scars","Hair Edit","Clothing Paint"]
		var expression = {} if preview_active or editing_surface or sculpt_refine_thread!=null else displayed_expression.duplicate()
		var active_pose="A-pose" if editing_surface else pose_name
		var skeleton:Skeleton3D=character.get_meta('anatomy').skeleton
		if previous_pose_name!=active_pose:
			pose_transition_from.clear()
			for i in skeleton.get_bone_count():pose_transition_from.append(skeleton.get_bone_pose(i))
			previous_pose_name=active_pose;pose_transition_elapsed=0.
		pose_transition_elapsed=.25 if editing_surface else pose_transition_elapsed+delta
		if animation_enabled and not preview_active and not editing_surface:
			var blink = pow(maxf(0,cos(elapsed*1.2)),40.0)
			expression["eyeBlinkLeft"]=maxf(expression.get("eyeBlinkLeft",0),blink)
			expression["eyeBlinkRight"]=maxf(expression.get("eyeBlinkRight",0),blink)
		var groom = character.get_node_or_null("GeneratedGroom")
		var signature=hash([character.get_instance_id(),groom.get_instance_id() if groom!=null else 0,active_pose,expression,animation_enabled and not editing_surface])
		if (animation_enabled and not editing_surface) or pose_transition_elapsed<.25 or not pose_cache_enabled or signature!=last_pose_signature:
			anatomy_api.animate(character,elapsed if animation_enabled and not editing_surface else 0.0,active_pose,expression)
			if accessory_manager!=null:accessory_manager.apply_expressions(expression)
			last_pose_signature=signature;pose_apply_count+=1
			if pose_transition_elapsed<.25 and pose_transition_from.size()==skeleton.get_bone_count():
				var blend=smoothstep(0.,.25,pose_transition_elapsed)
				for i in skeleton.get_bone_count():
					var pose:Transform3D=pose_transition_from[i].interpolate_with(skeleton.get_bone_pose(i),blend)
					skeleton.set_bone_pose_position(i,pose.origin);skeleton.set_bone_pose_rotation(i,pose.basis.get_rotation_quaternion())
			if groom and groom_api != null and groom_api.has_method("set_expression"):
				groom_api.set_expressions(groom,expression,anatomy_api.metadata.expressions)
		if dense_skin_display!=null:
			dense_skin_display.node.lod_bias=100. if editing_surface or preview_active or dense_skin_thread!=null or dense_fine_dirty or sculpt_refine_thread!=null else 1.
			dense_skin_display.sync_pose()
	_poll_shape_transition()

func _release_viewport_gesture()->void:
	var was_tool=viewport_gesture=='tool'
	viewport_gesture='';viewport_gesture_button=MOUSE_BUTTON_NONE;viewport_tool_paused=false
	if was_tool and is_instance_valid(character):
		var release=InputEventMouseButton.new();release.button_index=MOUSE_BUTTON_LEFT;release.pressed=false;release.position=get_viewport().get_mouse_position()
		_dispatch_viewport_tool(release)
	paint_previous_point=null
	call_deferred('_refresh_brush_hover')

func _reconcile_navigation_buttons(mask:int,shift:bool)->void:
	if not viewport_gesture in ['orbit','pan']:return
	var held=mask & (MOUSE_BUTTON_MASK_RIGHT|MOUSE_BUTTON_MASK_MIDDLE)
	if held==0:_release_viewport_gesture();return
	# Keep the initiating button while held, then hand ownership to the other
	# held navigation button. Releasing either cannot strand mixed drags.
	if not held & (1 << (viewport_gesture_button-1)):
		viewport_gesture_button=MOUSE_BUTTON_MIDDLE if held & MOUSE_BUTTON_MASK_MIDDLE else MOUSE_BUTTON_RIGHT
	viewport_gesture='pan' if shift or held & MOUSE_BUTTON_MASK_MIDDLE else 'orbit'

func _viewport_focus_lost()->void:
	if clothing_editor!=null:
		var commit=clothing_editor.focus_lost()
		if not commit.get("ok",false):_status(str(commit.get("error","Garment artwork commit failed.")))
	# Alt-tab/file dialogs may swallow button-up. Commit through the ordinary
	# release path, without blocking to join every unrelated geometry worker.
	_release_viewport_gesture()
	navigation_space=false;sculpt_hit={}
	# Keep the latest numeric transform; only end its modal mouse capture.
	image_hotkey_mode=''
	if is_instance_valid(character):
		var material=character.get_meta('anatomy').body.material_override
		if material is ShaderMaterial:material.set_shader_parameter('image_preview_enabled',false)

func _input(event:InputEvent)->void:
	if event is InputEventKey and event.pressed and not event.echo and event.keycode==KEY_ESCAPE and (not pending_shape_transition.is_empty() or shape_transition_running):
		_cancel_shape_transition('Pending action cancelled.')
		# Forward the same cancellation through the dialog's real Cancel button
		# before consuming Escape, so an exclusive modal cannot be left open.
		if is_instance_valid(file_dialog) and file_dialog.visible:file_dialog.get_cancel_button().pressed.emit()
		get_viewport().set_input_as_handled();return
	if category=="Clothing Paint" and clothing_editor!=null:clothing_editor.global_input(event)
	if event is InputEventMouseMotion:
		sculpt_hit={} # UI-consumed movement must hide the last surface ring.
		if viewport_gesture=="tool" and get_viewport().gui_get_hovered_control()!=null:viewport_tool_paused=true;paint_previous_point=null
		if viewport_gesture in ['orbit','pan']:_reconcile_navigation_buttons(event.button_mask,event.shift_pressed)
		elif viewport_gesture_button!=MOUSE_BUTTON_NONE and not event.button_mask & (1 << (viewport_gesture_button-1)):
			_release_viewport_gesture()
		if is_instance_valid(character):
			var material=character.get_meta("anatomy").body.material_override
			if material is ShaderMaterial and not image_transform_pending:material.set_shader_parameter("image_preview_enabled",false)
	if event is InputEventMouseButton and not event.pressed and viewport_gesture in ['orbit','pan'] and event.button_index in [MOUSE_BUTTON_RIGHT,MOUSE_BUTTON_MIDDLE]:
		_reconcile_navigation_buttons(event.button_mask & ~(1 << (event.button_index-1)),event.shift_pressed);get_viewport().set_input_as_handled();return
	# Only the initiating button owns release, including releases over UI.
	# Releasing another held button must not strand a stroke or camera gesture.
	if event is InputEventMouseButton and not event.pressed and viewport_gesture!='' and event.button_index==viewport_gesture_button:
		_release_viewport_gesture();get_viewport().set_input_as_handled()

func _unhandled_input(event: InputEvent) -> void:
	if category=="Clothing Paint" and clothing_editor!=null and clothing_editor.handle_input(event):get_viewport().set_input_as_handled();return
	if _image_hotkey_input(event):get_viewport().set_input_as_handled();return
	if event is InputEventKey and event.keycode==KEY_SPACE:navigation_space=event.pressed;return
	if event is InputEventMouseMotion and viewport_gesture=="" and category=="Paint / Scars" and tool_interaction=="Paint":_update_image_hover(event.position)
	if event is InputEventMouseMotion and viewport_gesture=="" and event.button_mask==0:_refresh_brush_hover(event.position)
	# Own the gesture until its button is released; UI consumes its events first.
	if event is InputEventMouseButton and event.button_index in [MOUSE_BUTTON_RIGHT,MOUSE_BUTTON_MIDDLE]:
		if event.pressed:
			if viewport_gesture=='tool':_release_viewport_gesture()
			if viewport_gesture=='':
				viewport_gesture_button=event.button_index;viewport_gesture='orbit'
			sculpt_hit={}
			_reconcile_navigation_buttons(event.button_mask | (1 << (event.button_index-1)),event.shift_pressed)
		return
	if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT:
		if event.pressed:
			if viewport_gesture!='':return # Never paint while a navigation drag owns input.
			if category=='Accessories' and accessory_manager!=null and accessory_manager.select_at(event.position):return
			if tool_interaction!='Navigate' and is_instance_valid(character):
				var hit=_hair_mesh_pick(event.position) if category=='Hair Edit' else _sculpt_pick(event.position)
				if not hit.is_empty() and category in ['Sculpt','Paint / Scars','Hair Edit']:
					viewport_gesture='tool';viewport_gesture_button=MOUSE_BUTTON_LEFT;viewport_tool_paused=false
		else:return # Owned release was already handled globally, even over UI.
	if viewport_gesture=='tool':_dispatch_viewport_tool(event);return
	if event is InputEventMouseMotion and viewport_gesture in ['orbit','pan'] and event.button_mask & (MOUSE_BUTTON_MASK_RIGHT|MOUSE_BUTTON_MASK_MIDDLE):
		camera_transition=false
		# Evaluate modifiers on EVERY motion: Shift/middle can be pressed or
		# released mid-drag without recapturing input or moving the orbit focus.
		viewport_gesture='pan' if event.shift_pressed or event.button_mask & MOUSE_BUTTON_MASK_MIDDLE else 'orbit'
		if viewport_gesture=='orbit':
			yaw-=event.relative.x*.008;pitch=clampf(pitch+event.relative.y*.006,-1.3,1.3);_update_camera()
		else:
			pivot+=camera.global_basis.x*(-event.relative.x*distance*.001)+camera.global_basis.y*(event.relative.y*distance*.001);_update_camera()
	if event is InputEventMouseButton and event.pressed:
		camera_transition=false
		if event.button_index==MOUSE_BUTTON_WHEEL_UP: distance=maxf(0.25,distance*0.9); _update_camera()
		if event.button_index==MOUSE_BUTTON_WHEEL_DOWN: distance=minf(8,distance*1.1); _update_camera()
	if event is InputEventKey and event.pressed:
		if event.keycode==KEY_F9:
			get_viewport().get_texture().get_image().save_png("user://character_lab_screenshot_"+str(Time.get_ticks_msec())+".png")
		if event.keycode==KEY_F: _frame("body")
		if event.keycode==KEY_H: _frame("head")
		if event.ctrl_pressed and event.keycode==KEY_Z: _undo()
		if event.ctrl_pressed and event.keycode==KEY_Y: _redo()

func _image_hotkey_input(event:InputEvent)->bool:
	if image_confirm_right_held:
		if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_RIGHT and not event.pressed:image_confirm_right_held=false
		return true
	if image_hotkey_mode!='' and event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_RIGHT and event.pressed:
		image_hotkey_mode='';image_confirm_right_held=true;viewport_gesture='';viewport_gesture_button=MOUSE_BUTTON_NONE;_commit_image_transform();_show_category(category);return true
	if viewport_gesture in ['orbit','pan']:return false
	if category!='Paint / Scars' or tool_interaction!='Paint' or config.paint_layers.layers.is_empty():return false
	var layer=config.paint_layers.layers[clampi(int(config.paint_layers.active),0,config.paint_layers.layers.size()-1)]
	if layer.kind!='Image' or str(layer.get('image',''))=='':return false
	if event is InputEventKey and event.pressed and not event.echo and not event.ctrl_pressed:
		if event.keycode in [KEY_R,KEY_S]:
			if image_hotkey_mode=='':
				_push_history();image_hotkey_screen=get_viewport().get_mouse_position();image_hotkey_start=image_hotkey_screen;image_hotkey_base={}
				for key in ['rotation','image_size','scale_x','scale_y']:image_hotkey_base[key]=layer.get(key,0. if key=='rotation' else .05 if key=='image_size' else 1.)
			image_hotkey_mode='Rotate' if event.keycode==KEY_R else 'Scale';return true
		if image_hotkey_mode!='':
			if event.keycode in [KEY_X,KEY_Y] and image_hotkey_mode.begins_with('Scale'):image_hotkey_mode='Scale X' if event.keycode==KEY_X else 'Scale Y';return true
			if event.keycode==KEY_ESCAPE:
				for key in image_hotkey_base:layer[key]=image_hotkey_base[key]
				image_hotkey_mode='';_show_category(category);return true
			if event.keycode in [KEY_ENTER,KEY_KP_ENTER]:image_hotkey_mode='';_show_category(category);return true
	if image_hotkey_mode=='':
		if event is InputEventKey and event.pressed and event.keycode==KEY_ESCAPE:tool_interaction='Navigate';_show_category(category);return true
		return false
	if event is InputEventMouseMotion and not event.button_mask & (MOUSE_BUTTON_MASK_RIGHT|MOUSE_BUTTON_MASK_MIDDLE):
		var movement=event.position-image_hotkey_start;var factor=exp((movement.x-movement.y)*.008)
		if image_hotkey_mode=='Rotate':layer.rotation=wrapf(float(image_hotkey_base.rotation)+movement.x*.7-movement.y*.25,-180.,180.)
		elif image_hotkey_mode=='Scale':layer.image_size=clampf(float(image_hotkey_base.image_size)*factor,.001,.25)
		elif image_hotkey_mode=='Scale X':layer.scale_x=clampf(float(image_hotkey_base.scale_x)*factor,.1,4.)
		else:layer.scale_y=clampf(float(image_hotkey_base.scale_y)*factor,.1,4.)
		for child in parameter_box.get_children():
			if child is HSlider and child.has_meta("image_property"):child.set_value_no_signal(float(layer.get(child.get_meta("image_property"),0.))*float(child.get_meta("image_multiplier",1.)))
		_update_image_hover(image_hotkey_screen);return true
	if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT and event.pressed:
		var stamp=event.duplicate();stamp.position=image_hotkey_screen;image_hotkey_mode='';_paint_input(stamp,true);_show_category(category);return true
	return false
func image_placement_hint()->String:
	if category!='Paint / Scars' or tool_interaction!='Paint' or config.paint_layers.layers.is_empty():return ''
	var layer=config.paint_layers.layers[clampi(int(config.paint_layers.active),0,config.paint_layers.layers.size()-1)]
	if layer.kind!='Image':return ''
	return 'R rotate · S scale · then X / Y axis · Click stamp · Right-click confirm transform · Esc cancel\n%s  Size %.1f mm  X %.2f  Y %.2f  Rotation %.1f°' % [image_hotkey_mode if image_hotkey_mode!='' else 'Place image',float(layer.get('image_size',.05))*2000.,float(layer.get('scale_x',1.)),float(layer.get('scale_y',1.)),float(layer.get('rotation',0.))]

func _refresh_brush_hover(screen:Vector2=Vector2(-1,-1))->void:
	sculpt_hit={}
	if not get_window().has_focus() or viewport_gesture!='' or tool_interaction=='Navigate' or not is_instance_valid(character):return
	if not category in ['Sculpt','Paint / Scars','Hair Edit']:return
	if get_viewport().gui_get_hovered_control()!=null:return
	if screen.x<0.:screen=get_viewport().get_mouse_position()
	sculpt_screen=screen;sculpt_hit=_hair_mesh_pick(screen) if category=='Hair Edit' else _sculpt_pick(screen)
	if category=='Paint / Scars':_update_image_hover(screen)

func _dispatch_viewport_tool(event:InputEvent)->void:
	if event is InputEventMouseMotion and viewport_tool_paused:
		# Resume a held stroke without drawing a chord across the intervening UI.
		viewport_tool_paused=false;paint_previous_point=null;paint_last_screen=event.position
		var resumed_hit=_hair_mesh_pick(event.position) if category=='Hair Edit' else _sculpt_pick(event.position)
		if resumed_hit.is_empty():viewport_tool_paused=true;return
		sculpt_last_point=resumed_hit.position;hair_mesh_previous=resumed_hit.position
	if category=='Sculpt':_sculpt_input(event)
	elif category=='Paint / Scars':_paint_input(event)

func _frame(mode: String) -> void:
	camera_frame_mode=mode;camera_transition=false;yaw=0;pitch=0
	_request_camera_fit();pivot=camera_target_pivot;distance=camera_target_distance;camera_transition=false
	_update_camera()

func _request_camera_fit()->void:
	camera_target_yaw=NAN
	if not character or not character.has_meta('anatomy'):return
	var info:Dictionary=character.get_meta('anatomy');var h=info.bounds.size.y
	if camera_frame_mode=='body':
		var view_bounds:AABB=info.bounds;var clothes=_clothing_bounds()
		if clothes.size.length_squared()>0.:view_bounds=view_bounds.merge(clothes)
		camera_target_pivot=view_bounds.get_center();camera_target_distance=maxf(view_bounds.size.y*2.15,view_bounds.size.x*1.5)
	else:
		var head:Vector3=info.landmarks.head_center
		var neck:Vector3=info.landmarks.get('neck01',head-Vector3(0,.16,0))
		camera_target_pivot=Vector3(0,(neck.y+info.bounds.end.y)*.5,head.z)
		camera_target_distance=maxf(.35,(info.bounds.end.y-neck.y)*(4.0 if camera_frame_mode=='head' else 2.5))
	camera_transition=true

func _character_top() -> float:
	if character and character.has_meta("anatomy"): return character.get_meta("anatomy").bounds.end.y
	return 1.7

func _update_camera() -> void:
	camera.position = pivot+Vector3(sin(yaw)*cos(pitch),sin(pitch),cos(yaw)*cos(pitch))*distance
	camera.look_at(pivot)
	# Off-axis projection leaves room for asymmetric side panels.
	camera.h_offset = 0.04*distance

func _status(text_value: String) -> void:
	if is_instance_valid(status): status.text=text_value
	print(text_value)

func _control_applicable(id: String) -> bool:
	if GroomFeatures.removed_control(id):return false
	if id.begins_with('prosthesis.') and id!='prosthesis.side':
		if not Prosthesis.enabled(config):return false
		var style=str(config.get('prosthesis',{}).get('style','Pylon'))
		if id=='prosthesis.wood_color':return style=='Wooden peg'
		if id=='prosthesis.blade_curve':return style=='Running blade'
		if id=='prosthesis.foot_length':return style not in ['Wooden peg','Running blade']
		if id=='prosthesis.metal_color':return style in ['Pylon','Articulated mechanical','Anatomical shell']
	if groom_api and not groom_api.control_applicable(id,config):return false
	var a: Dictionary=config.get("accessories",{})
	var e: Dictionary=config.get("equipment",{})
	if id in ["accessories.frame_color","accessories.glasses_scale","accessories.glasses_height","accessories.glasses_depth","accessories.frame_thickness","accessories.lens_tint"]:return a.get("glasses","none")!="none"
	if id=="accessories.earring_side":return a.get("earrings","none")!="none"
	if id=='accessories.necklace_style':return a.get('necklace',false)
	if id=='accessories.jewelry_side':return a.get('bracelet','none')!='none' or a.get('ring','none')!='none'
	if id=="accessories.metal_color" or id=='accessories.gem_color':return a.get("earrings","none")!="none" or a.get("necklace",false) or a.get('bracelet','none')!='none' or a.get('ring','none')!='none' or a.get('piercing','none')!='none' or a.get('hair_accessory','none')!='none' 
	if id in ["equipment.armor_color","equipment.clearance"]:return e.get("armor","none")!="none" or e.get("headwear","none")=="helmet"
	return true

func _manual_groom_tier() -> int:
	return maxi(0,["Gameplay","Balanced","Creator"].find(str(config.get("hair",{}).get("quality","Balanced"))))

func _desired_groom_tier() -> int:
	if config.get("hair",{}).get("lod_mode","Manual")!="Automatic distance":return _manual_groom_tier()
	var d=camera.global_position.distance_to(character.global_position+Vector3(0,_character_top()-0.12,0))
	# 15% hysteresis prevents repeated swaps at either distance boundary.
	if active_groom_tier==2 and d<1.61:return 2
	if active_groom_tier==0 and d>3.23:return 0
	if d<1.19:return 2
	if d>4.37:return 0
	return 1

func _discard_detached_groom_tiers()->void:
	# A cached tier is reconstructible from persisted settings, not independent
	# authoring data. Do not deform invisible copies on every body slider event.
	var active=character.get_node_or_null("GeneratedGroom")
	var removed=false
	for tier in groom_cache.keys():
		var cached=groom_cache[tier]
		if is_instance_valid(cached) and cached==active:continue
		if is_instance_valid(cached):
			if cached.get_parent()!=null:cached.get_parent().remove_child(cached)
			cached.free()
		groom_cache.erase(tier);removed=true
	# A previous finalized snapshot can still contain those retired node IDs.
	# Capture the current active geometry again before starting a new worker.
	if removed:preview_attachment_snapshot={}

func _switch_groom_tier(tier: int) -> void:
	if hair_shape_thread!=null or not hair_shape_pending.is_empty() or hair_sculpt_pending:return
	if preview_thread!=null or preview_active or shape_finalize_thread!=null:
		# The saved/manual or automatic desired tier remains the source of truth.
		# Never rebuild against a partial/stale context or revive an old snapshot.
		if preview_active and preview_thread==null and shape_finalize_thread==null and not dirty:
			dirty=true;dirty_time=.3;shape_finalize_revision=-1
		return
	if tier<0 or tier==active_groom_tier or groom_context.is_empty():return
	preview_attachment_snapshot={} # Activated nodes need a fresh current anchor snapshot.
	var old=character.get_node_or_null("GeneratedGroom")
	if old:character.remove_child(old)
	var groom: Node3D
	if groom_cache.has(tier):
		groom=groom_cache[tier];groom_cache_hits+=1
	else:
		var temp=groom_context.duplicate()
		temp.hair=groom_context.hair.duplicate()
		temp.hair.quality=["Gameplay","Balanced","Creator"][tier]
		groom=groom_api.build(groom_context._anatomy.body,temp)
		groom_cache[tier]=groom;groom_build_count+=1
		groom.name="GeneratedGroom"
		character.add_child(groom)
		groom_api.bind_to_skeleton(groom,groom_context._anatomy.body,groom_context._anatomy.skeleton)
	if groom.get_parent()==null:character.add_child(groom)
	Prosthesis.filter_body_hair(character,groom)
	active_groom_tier=tier
	if dense_skin_display!=null:dense_skin_display._fit_head_initial()
	if is_instance_valid(metrics_label):metrics_label.text="%d triangles • Groom %s • %d/3 cached" %[_count_triangles(character),["Gameplay","Balanced","Creator"][tier],groom_cache.size()]

func _clear_groom_cache() -> void:
	pending_groom_geometry_revision=-1 # Undo/load/full rebuild uses current persisted settings.
	preview_attachment_snapshot={}
	_cancel_hair_shape()
	for groom in groom_cache.values():
		if is_instance_valid(groom):
			if groom.get_parent():groom.get_parent().remove_child(groom)
			groom.free()
	groom_cache.clear();groom_context.clear();active_groom_tier=-1

func _exit_tree() -> void:
	shape_finalizer.cancel()
	dense_skin_job.cancel()
	if groom_expression_thread!=null:groom_expression_thread.wait_to_finish();groom_expression_thread=null
	if shape_finalize_thread!=null:shape_finalize_thread.wait_to_finish();shape_finalize_thread=null
	shape_finalizer.close()
	_cancel_lash_mesh()
	_cancel_accessory_mesh()
	_cancel_beard_mesh()
	_cancel_hair_shape()
	_finish_hair_shape(false)
	if dense_skin_thread!=null:dense_skin_thread.wait_to_finish();dense_skin_thread=null
	if dense_skin_display!=null:dense_skin_display.clear();dense_skin_display=null
	_finish_sculpt_refinement(false)
	_finish_paint_work()
	load("res://character_lab/scripts/grooming/body_hair_masks.gd").shutdown()
	_finish_shape_preview(false)
	# Detached cached LODs are not automatically freed with the scene tree.
	for groom in groom_cache.values():
		if is_instance_valid(groom) and groom.get_parent()==null:groom.free()

func _frame_selected_region() -> void:
	if not character or not character.has_meta("anatomy"):return
	var info: Dictionary=character.get_meta("anatomy")
	var arr: Array=info.arrays
	var vertices: PackedVector3Array=arr[Mesh.ARRAY_VERTEX]
	var bounds: AABB=info.bounds
	var reference: PackedVector3Array=info.body.get_meta("anatomy_base_mesh").surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	var reference_bounds: AABB=info.body.get_meta("anatomy_base_mesh").get_aabb()
	var h: float=reference_bounds.size.y
	var box: AABB
	var found=false
	var ranges={"Face":[0.85,1.0],"Head":[0.85,1.0],"Hair":[0.9,1.02],"Hair regions":[0.9,1.02],"Torso":[0.55,0.85],"Pelvis":[0.43,0.59],"Hip":[0.43,0.59],"Hips":[0.43,0.59],"Legs":[0.06,0.52],"Feet":[0.0,0.08],"Hands":[0.20,0.9],"Arms":[0.30,0.87]}
	var face_ranges={"Forehead":[0.94,0.985],"Eyes":[0.915,0.955],"Nose":[0.90,0.95],"Mouth":[0.875,0.92],"Chin":[0.85,0.90],"Cheek":[0.88,0.95],"Ears":[0.89,0.97],"Neck":[0.81,0.88],"Facial Hair":[0.84,0.93],"Facial Hair regions":[0.84,0.93],"Eyebrows":[0.935,0.96]}
	var r: Array=face_ranges.get(category,ranges.get(category,[]))
	if r.is_empty():_frame("body");return
	for vi in vertices.size():
		var v: Vector3=vertices[vi]
		var rest: Vector3=reference[vi]
		var y: float=(rest.y-reference_bounds.position.y)/h
		if y<float(r[0]) or y>float(r[1]):continue
		if category=="Hands" and rest.x<h*0.245:continue # Frame the character's left hand.
		if category=="Arms" and rest.x<h*0.13:continue
		if category in ["Legs","Feet"] and rest.x<0:continue
		if category in ["Torso","Pelvis","Hip"] and absf(rest.x)>h*0.16:continue
		if category in face_ranges and category not in ["Neck","Ears"]:
			if rest.z<reference_bounds.get_center().z:continue
			if category in ["Nose","Mouth","Chin"] and absf(rest.x)>h*0.032:continue
		if not found:box=AABB(v,Vector3.ZERO);found=true
		else:box=box.expand(v)
	if not found:_frame("head");return
	pivot=box.get_center();yaw=0;pitch=0
	distance=clampf(maxf(box.size.y,box.size.x)*2.5,0.30,3.65)
	_update_camera()
	_status("Framed "+category+" on customized geometry")

func _available_control_count() -> int:
	var count=0
	for c in controls:
		if not c.get("hidden",false) and c.get("side","")!="right" and _control_applicable(c.id):count+=1
	return count

func _simplify_controls() -> void:
	var backing_maxima=Config.Shapes.backing_target_maxima()
	for c in controls:
		if backing_maxima.has(str(c.id)):c.max=maxf(float(c.get("max",1.)),float(backing_maxima[str(c.id)]))
	var omitted=["sculpt.forehead_height","skin.saturation","skin.roughness","skin.redness","skin.pigmentation","skin.moles","skin.dryness","eyes.sclera","hair.thickness","hair.wave","hair.frizz","hair.part","hair.roughness","sculpt.upperarm_length","sculpt.forearm_length","sculpt.thigh_length","sculpt.shin_length","morphs.face_length","morphs.nose_size","morphs.eye_scale","sculpt.jaw_width","sculpt.eye_size","sculpt.ear_size","morphs.face_age"]
	for c in controls:
		var id=str(c.id)
		if c.has("region") or c.get("group","")=="Proportions":c["hidden"]=true
		if id.begins_with("markings.") or id.begins_with("underwear."):c["hidden"]=true
		if id in omitted or id.begins_with("hair.zones.") or id.begins_with("facial_hair.zones.") or id.begins_with("body_hair.zones."):c["hidden"]=true
		if str(c.id).begins_with("eyebrows.") or str(c.id).begins_with("eyes."):c.group="Face"
		if id=="hair.volume":c.label="Hair volume"
		if id=="hair.curl":c.label="Straight to curly"
		if id=="skin.oiliness":c.label="Skin shine"

func _centered_slider(c: Dictionary) -> bool:
	var neutral: float=float(c.get("default",0.0))
	return (str(c.id).begins_with("morphs.") or str(c.id).begins_with("sculpt.")) and neutral>float(c.get("min",0.0)) and neutral<float(c.get("max",1.0))

func _to_slider(c: Dictionary,value: float) -> float:
	if not _centered_slider(c):return value
	var neutral: float=float(c.get("default",0.0))
	return (value-neutral)/(float(c.max)-neutral if value>=neutral else neutral-float(c.min))

func _from_slider(c: Dictionary,value: float) -> float:
	if not _centered_slider(c):return value
	var neutral: float=float(c.get("default",0.0))
	return neutral+value*(float(c.max)-neutral if value>=0 else neutral-float(c.min))

func _limb_panel(group:String,section:String="")->void:
	if not config.has('limb_controls'):config.limb_controls=Config.Limbs.defaults()
	_label('Local anatomy, not whole-character scaling. Soft is smooth tissue; muscular adds separate muscle bellies and definition. Existing saved curve shapes remain underneath these adjustments.')
	if group in ['arms','legs']:
		var paired=config.limb_controls[group].target=='Both'
		_symmetry_row(paired,str(config.limb_controls[group].target),func(v):config.limb_controls[group].target='Both' if v else str(config.get('tool_sides',{}).get(group,'Left'));_show_category(category),func(side):config.limb_controls[group].target=side;config.tool_sides[group]=side;_show_category(category))
	elif group=='neck':
		for control in controls:
			if control.id=='morphs.neck_length':_control_row(control)
		_label('Skin folds',16)
		_symmetry_row(bool(config.get('face_symmetry',true)),str(config.get('face_edit_side','Left')),func(v):config.face_symmetry=v;_show_category('Neck'),func(side):config.face_edit_side=side;_show_category('Neck'))
		for control in controls:
			if control.id=='morphs.detail_neck_lines':_control_row(control)
	if group in ['arms','legs']:
		var spacing_keys=['shoulder_separation'] if group=='arms' else ['leg_separation','leg_length']
		for spacing_spec in Config.Limbs.SPECS.torso:
			if not spacing_spec[0] in spacing_keys:continue
			var spacing_key=str(spacing_spec[0])
			var spacing_row=HBoxContainer.new();parameter_box.add_child(spacing_row)
			var spacing_label=Label.new();spacing_label.text=spacing_spec[1];spacing_label.size_flags_horizontal=Control.SIZE_EXPAND_FILL;spacing_row.add_child(spacing_label)
			_button(spacing_row,'Reset',func():_push_history();Config.Limbs.set_value(config,'torso',spacing_key,0.);_queue_shape_update();_show_category(category))
			var spacing_slider=HSlider.new();spacing_slider.min_value=spacing_spec[2];spacing_slider.max_value=spacing_spec[3];spacing_slider.step=.025;spacing_slider.value=Config.Limbs.get_value(config,'torso',spacing_key);parameter_box.add_child(spacing_slider)
			spacing_slider.drag_started.connect(_push_history);spacing_slider.value_changed.connect(func(v):Config.Limbs.set_value(config,'torso',spacing_key,v);_queue_shape_update())
	var core_keys=Config.Limbs.SECTION_KEYS
	for spec in Config.Limbs.SPECS[group]:
		if spec[0]=='tissue' or (group=='torso' and not spec[0] in core_keys.get(section,[])):continue
		var row=HBoxContainer.new();parameter_box.add_child(row);var label=Label.new();label.text=spec[1];label.size_flags_horizontal=Control.SIZE_EXPAND_FILL;row.add_child(label)
		_button(row,'Reset',func():_push_history();Config.Limbs.set_value(config,group,spec[0],-1. if spec[0]=='tissue' or 'definition' in spec[0] else 0.);_queue_shape_update();_show_category(category))
		var slider=HSlider.new();slider.min_value=spec[2];slider.max_value=spec[3];slider.step=.025;slider.value=Config.Limbs.get_value(config,group,spec[0]);slider.drag_started.connect(_push_history);slider.value_changed.connect(func(v):Config.Limbs.set_value(config,group,spec[0],v);_queue_shape_update());parameter_box.add_child(slider)
	if group in Config.Limbs.TISSUE_REGIONS:
		_label('Muscle definition changes local forms; size and fat remain separate.')
		var regions:Array=({'Chest':['Chest'],'Back':['Back'],'Torso':['Abdomen'],'Hips':['Glutes']}.get(section,Config.Limbs.TISSUE_REGIONS[group]));var picker=OptionButton.new()
		for region in regions:picker.add_item(region)
		if regions.size()>1:parameter_box.add_child(picker)
		else:picker.visible=false;parameter_box.add_child(picker);_label(str(regions[0])+' muscle definition')
		var tissue=HSlider.new();tissue.min_value=0.;tissue.max_value=1.;tissue.step=.02;tissue.value=Config.Limbs.local_value(config,group,regions[0]);parameter_box.add_child(tissue)
		_label('Soft                                      Muscular')
		picker.item_selected.connect(func(i):tissue.set_value_no_signal(Config.Limbs.local_value(config,group,regions[i])))
		tissue.drag_started.connect(_push_history);tissue.value_changed.connect(func(v):Config.Limbs.set_local(config,group,regions[maxi(0,picker.selected)],v);_queue_shape_update())
		_button(parameter_box,'Reset selected tissue',func():_push_history();Config.Limbs.set_local(config,group,regions[maxi(0,picker.selected)],0.,true);tissue.set_value_no_signal(Config.Limbs.local_value(config,group,regions[maxi(0,picker.selected)]));_queue_shape_update())
	if group in ['arms','legs']:
		_label('Hands' if group=='arms' else 'Feet',16)
		_grouped_property_controls('Hands' if group=='arms' else 'Feet')
	if group=='arms':
		for control in controls:
			if control.id=='morphs.arm_length':_control_row(control)
	if group=='torso' and Config.Limbs.SECTION_KEYS.has(section):
		_button(parameter_box,'Reset '+section.to_lower()+' settings',func():_push_history();Config.Limbs.reset_section(config,section);_queue_shape_update();_show_category(category))
	_button(parameter_box,('Reset entire torso including legacy profile' if group=='torso' else 'Reset '+group+' shape including legacy profile'),func():_push_history();config.curves[group]=Config.Curves.defaults()[group];config.limb_controls[group]=Config.Limbs.defaults()[group];_queue_shape_update();_show_category(category))

func _curve_panel(profile: String) -> void:
	_label("Drag landmark points to shape both sides. Select a point to set its tissue; muscle and soft tissue can vary along the limb.")
	var channel_row=HBoxContainer.new();parameter_box.add_child(channel_row)
	for ch in ["width","front","back"]:
		var button=_button(channel_row,ch.capitalize(),func():curve_channel=ch;_show_category(category))
		button.disabled=curve_channel==ch
	var graph=load("res://character_lab/scripts/profile_curve_editor.gd").new()
	parameter_box.add_child(graph)
	curve_point=clampi(curve_point,0,config.curves[profile][curve_channel].size()-1)
	if not config.dimensions.get("legacy_geometry",false):
		graph.positive_limit=1.35 if config.dimensions.exaggerated else .65
		graph.negative_limit=.55 if config.dimensions.exaggerated else .35
	graph.configure(profile,curve_channel,config.curves[profile][curve_channel],curve_point)
	graph.edit_started.connect(_push_history)
	graph.points_changed.connect(func(values):config.curves[profile][curve_channel]=values;_queue_shape_update())
	var name_label=_label("")
	var tissue=HSlider.new();tissue.min_value=0;tissue.max_value=1;tissue.step=0.02;parameter_box.add_child(tissue)
	var update_selected=func(index):
		curve_point=index
		var landmark=str(Config.Curves.SPECS[profile].labels[index])
		if profile=="arms" and index==1:landmark="Biceps" if curve_channel=="front" else ("Triceps" if curve_channel=="back" else "Upper arm")
		if profile=="legs" and index==1:landmark="Quadriceps" if curve_channel=="front" else ("Hamstrings" if curve_channel=="back" else "Thigh")
		name_label.text=landmark+" tissue: soft  to  muscular"
		tissue.set_value_no_signal(float(config.curves[profile].tissue[index]))
	update_selected.call(curve_point)
	graph.point_selected.connect(update_selected)
	tissue.drag_started.connect(_push_history)
	tissue.value_changed.connect(func(v):config.curves[profile].tissue[curve_point]=v;_queue_shape_update())
	var row=HBoxContainer.new();parameter_box.add_child(row)
	_button(row,"Reset curve",func():_push_history();config.curves[profile][curve_channel]=config.get("reset_curves",Config.Curves.defaults())[profile][curve_channel].duplicate();_apply_character();_show_category(category))
	_button(row,"Reset profile",func():_push_history();config.curves[profile]=config.get("reset_curves",Config.Curves.defaults())[profile].duplicate(true);_apply_character();_show_category(category))
	for c in controls:
		if c.get("group","")==category and not c.get("hidden",false):_control_row(c)

func _apply_reference(recipe: Dictionary) -> void:
	_push_history()
	config=Config.with_defaults(Config.fresh(),controls)
	for key in ["name","morphs","curves"]:
		if recipe.has(key):config[key]=recipe[key].duplicate(true) if recipe[key] is Dictionary else recipe[key]
	for group in ["skin","hair","facial_hair","underwear","eyes","eyebrows","body_hair","prosthesis"]:
		if recipe.has(group):config[group].merge(recipe[group],true)
	config.hair_mesh_layers=HairMeshes.for_reference(recipe)
	Config.migrate_template(config,recipe)
	if not recipe.has("dimensions"):config.dimensions.legacy_geometry=true
	else:config.dimensions=recipe.dimensions.duplicate(true)
	config.name=str(recipe.id)+" — "+str(recipe.name)
	var checked=Config.validate(config,controls)
	if not checked.ok:
		_status("Reference configuration rejected: "+str(checked.get("error","invalid values")));return
	config=checked.config
	_apply_character();_capture_reset_values();_show_category(category)

func _diagnostics_panel()->void:
	_button(parameter_box,'Refresh measurements',func():_show_category('Diagnostics'))
	if not character:return
	var counts={'Body + head':0,'Scalp hair / brows':0,'Facial hair':0,'Body hair':0,'Underwear':0,'Accessories':0,'Prosthesis':0,'Eyes / mouth':0};var materials={}
	_label('Visible mesh inventory at base detail; actual distant draws may use LOD.')
	for node in character.find_children('*','MeshInstance3D',true,false):
		if node.mesh==null or not node.is_visible_in_tree():continue
		var category_='Eyes / mouth';var name_=str(node.name)
		if name_ in ['Body','DenseSkinPreview']:category_='Body + head'
		elif 'GeneratedProstheses' in str(node.get_path()):category_='Prosthesis'
		elif 'FacialHair' in name_:category_='Facial hair'
		elif name_=='BodyHair':category_='Body hair'
		elif node.get_parent().name=='FittedUnderwear':category_='Underwear'
		elif node.get_parent().name=='GeneratedWearables':category_='Accessories'
		elif 'Groom' in str(node.get_path()):category_='Scalp hair / brows'
		for surface in node.mesh.get_surface_count():
			var arrays=node.mesh.surface_get_arrays(surface);counts[category_]+=int(arrays[Mesh.ARRAY_INDEX].size()/3) if arrays[Mesh.ARRAY_INDEX]!=null and not arrays[Mesh.ARRAY_INDEX].is_empty() else int(arrays[Mesh.ARRAY_VERTEX].size()/3)
			var material=node.get_active_material(surface)
			if material:materials[material.get_instance_id()]=true
	for key in counts:_label('%s: %d triangles' % [key,counts[key]])
	if dense_skin_display!=null:
		for level in dense_skin_display.lods:_label('Body distance LOD %.1f: %d triangles' % [float(level),int(dense_skin_display.lods[level].size()/3)])
		_label('Body LOD retains face/hands/feet, boundaries and locally displaced edges. Editing/refinement forces full detail; LOD reduces index work, not stored sculpt data.')
	_label('Materials: %d
Displayed FPS: %.1f
Reported video memory: %.1f MiB' % [materials.size(),Performance.get_monitor(Performance.TIME_FPS),Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED)/1048576.])
	_label('Last update: %s
CPU dispatch / completion: %.2f ms
Full updates: %d
Material-only updates: %d' % [update_diagnostics.last_path,update_diagnostics.last_update_ms,update_diagnostics.full_updates,update_diagnostics.material_updates])
	if not preview_samples.is_empty():
		var sample=preview_samples[-1];_label('Last shape preview: %.1f ms worker, %.1f ms main-thread commit' % [sample.compute_ms,sample.commit_ms])
	_label('Skin CPU bakes: %d (explicit export only)
Eye CPU bakes: %d
Groom builds: %d / cache hits: %d' % [appearance_api.cpu_bake_count,appearance_api.eye_bake_count,groom_build_count,groom_cache_hits])
	_label('GPU duration is not measured by this panel. Memory/FPS are renderer-reported, not hardware certification. Live preview temporarily uses neutral facial expression and refines exact grooming after input.')

func _capture_reset_values()->void:
	var defaults={}
	for c in controls:
		var value=Config.get_value(config,c.id,c.get('default',0.))
		if value!=c.get('default',0.):defaults[c.id]=value
	config.reset_values=defaults;config.reset_curves=config.curves.duplicate(true)

func _prepare_export_animations(clone:Node3D)->void:
	# Export clips are regenerated against THIS edited skeleton, not the neutral import.
	var meshes={};anatomy_api._collect_meshes(clone,meshes);clone.set_meta('anatomy_mesh_map',meshes)
	var skeleton=anatomy_api._find_skeleton(clone);var poses=[];var expressions={}
	for i in skeleton.get_bone_count():poses.append([skeleton.get_bone_pose_position(i),skeleton.get_bone_pose_rotation(i),skeleton.get_bone_pose_scale(i)])
	for key in meshes:
		var mi=meshes[key];var weights=[]
		for i in mi.mesh.get_blend_shape_count():weights.append(mi.get_blend_shape_value(i))
		expressions[key]=weights
	var old=clone.get_node_or_null('AnimationPlayer')
	if old:old.free()
	anatomy_api._create_animations(clone)
	for i in poses.size():
		skeleton.set_bone_pose_position(i,poses[i][0]);skeleton.set_bone_pose_rotation(i,poses[i][1]);skeleton.set_bone_pose_scale(i,poses[i][2])
	for key in expressions:
		for i in expressions[key].size():meshes[key].set_blend_shape_value(i,expressions[key][i])

func _face_panel()->void:
	if not config.get('face_symmetry',true) and config.get('face_edit_side','Both')=='Both':config.face_edit_side='Left'
	var section=OptionButton.new()
	for title in ['Head','Eyes','Eye Texture','Eyelashes','Eyebrows','Nose','Mouth','Ears']:section.add_item(title)
	section.select(['Head','Eyes','Eye Texture','Eyelashes','Eyebrows','Nose','Mouth','Ears'].find(face_section))
	section.item_selected.connect(func(i):face_section=section.get_item_text(i);_show_category('Face');_focus_face_section())
	parameter_box.add_child(section)
	if face_section=='Head':
		var starts=OptionButton.new();starts.add_item('Face starting shapes…')
		for title in ['Soft oval','Heart-shaped','Rounded','Angular']:starts.add_item(title)
		starts.item_selected.connect(func(i):
			if i==0:return
			_push_history();_apply_face_start(i);_queue_shape_update();_show_category('Face'))
		parameter_box.add_child(starts)
	if face_section=='Eyes':
		var starts=OptionButton.new();starts.set_meta('diagram_context','Eye starting shapes');starts.add_item('Eye starting shapes…')
		for title in ['Almond','Round','Low crease','Hooded','Deep-set','Projecting','Upturned','Downturned']:starts.add_item(title)
		starts.item_selected.connect(func(i):
			if i==0:return
			_push_history();_apply_eye_start(starts.get_item_text(i));_queue_shape_update();_show_category('Face'))
		parameter_box.add_child(starts)
		_label('Starting shapes are editable control recipes, not fixed eye types. Combine contour, crease and depth independently.')
	_symmetry_row(bool(config.get('face_symmetry',true)),str(config.get('face_edit_side','Left')),_set_face_symmetry,func(side):config.face_edit_side=side;_show_category('Face'))
	# Explicit ordered schemas are authoritative: no label/substring regrouping.
	var layouts:Dictionary=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/ui/property_order.json'))
	var levels=load('res://character_lab/scripts/ui/face_edit_levels.gd')
	var precision_count=levels.advanced_count(face_section,layouts.Face.get(face_section,[]))
	if precision_count>0:
		var level=OptionButton.new();level.set_meta('face_edit_level',true);level.add_item('Basic controls');level.add_item('Advanced controls');level.select(1 if face_advanced else 0);parameter_box.add_child(level)
		level.item_selected.connect(func(index):face_advanced=index==1;_show_category('Face'))
		_label('All precision controls are expanded.' if face_advanced else str(precision_count)+' precision controls are available in Advanced. Existing values are preserved; Advanced exposes every precision control.')
	var shown={}
	for entry in layouts.Face.get(face_section,[]):
		var rows=[]
		for id in entry[1]:
			if not face_advanced and not levels.basic(face_section,str(id)):continue
			for c in controls:
				if c.id==id:rows.append(c);shown[id]=true;break
		if rows.is_empty():continue
		_label(str(entry[0]),16)
		for c in rows:
			var row=c.duplicate();row.hidden=false;_control_row(row)
	_button(parameter_box,'Reset face',func():_reset_group('Face'))

func any_profile_id(id:String)->bool:
	return 'profile' in id or 'projection' in id or 'angle' in id or 'tip' in id or 'bow' in id or 'alignment' in id

func _apply_face_start(index:int)->void:
	# Anatomy-only recipes, not gender restrictions or skin-color shortcuts.
	var recipes=[{},
		{'sculpt.head_width':-.12,'sculpt.head_height':.12,'sculpt.chin_height':-.16,'sculpt.chin_projection':-.08,'sculpt.cheekbones':.15,'sculpt.cheek_fullness':.18,'sculpt.face_fullness':.08,'morphs.jaw_width':.90,'morphs.nose_size':-.15,'sculpt.upper_lip':.14,'sculpt.lower_lip':.20},
		{'sculpt.head_width':.10,'sculpt.head_height':.02,'sculpt.chin_height':-.06,'sculpt.chin_projection':.05,'sculpt.cheekbones':.38,'sculpt.cheek_fullness':.08,'sculpt.face_fullness':-.08,'morphs.jaw_width':.85,'morphs.nose_size':-.06,'sculpt.upper_lip':.08,'sculpt.lower_lip':.12},
		{'sculpt.head_width':.22,'sculpt.head_height':-.18,'sculpt.chin_height':-.20,'sculpt.chin_projection':-.12,'sculpt.cheekbones':-.12,'sculpt.cheek_fullness':.35,'sculpt.face_fullness':.28,'morphs.jaw_width':.98,'morphs.nose_size':-.10,'sculpt.upper_lip':.18,'sculpt.lower_lip':.22},
		{'sculpt.head_width':-.08,'sculpt.head_height':.17,'sculpt.chin_height':.18,'sculpt.chin_projection':.22,'sculpt.cheekbones':.42,'sculpt.cheek_fullness':-.22,'sculpt.face_fullness':-.20,'morphs.jaw_width':1.13,'morphs.nose_size':.12,'sculpt.upper_lip':-.08,'sculpt.lower_lip':.02}]
	config.morphs.face_length=1.;Config.Shapes.set_value(config,'sculpt.jaw_width',0.)
	for key in recipes[index]:Config.set_value(config,key,recipes[index][key])

func if_face_symmetry_changed()->void:
	if config.get('face_edit_side','Both')=='Both':config.face_edit_side='Left'
	_show_category('Face')

func _mirror_face(from_side:String,to_side:String)->void:
	_push_history()
	for key in config.morphs.keys():
		if str(key).begins_with(from_side) and Config.is_face_pair(str(key)):config.morphs[to_side+str(key).trim_prefix(from_side)]=config.morphs[key]
	_queue_shape_update();_show_category('Face')

func _focus_face_section()->void:
	camera_target_yaw=NAN
	if not camera_auto_fit:return
	var old_category=category
	category={'Eye Texture':'Eyes','Eyelashes':'Eyes','Head':'Face','Eyes':'Eyes','Nose':'Nose','Mouth':'Mouth','Ears':'Ears','Eyebrows':'Eyebrows'}[face_section]
	var previous_pivot=pivot;var previous_distance=distance;var previous_yaw=yaw;var previous_pitch=pitch
	_frame_selected_region();camera_target_pivot=pivot;camera_target_distance=distance;camera_transition=true
	pivot=previous_pivot;distance=previous_distance;yaw=previous_yaw;pitch=previous_pitch;category=old_category

func _smooth_frame_region()->void:
	camera_target_yaw=NAN
	var previous_pivot=pivot;var previous_distance=distance;var previous_yaw=yaw;var previous_pitch=pitch
	_frame_selected_region();camera_target_pivot=pivot;camera_target_distance=distance;camera_transition=true
	pivot=previous_pivot;distance=previous_distance;yaw=previous_yaw;pitch=previous_pitch

func _camera_button_frame(mode:String)->void:
	camera_frame_mode=mode;_request_camera_fit()

func _reset_camera_view()->void:
	yaw=0.;pitch=0.
	if category=='Face':_focus_face_section()
	elif category=='Body Hair':_frame_body_hair_region()
	elif category in ['Arms','Legs','Torso','Neck','Hands','Feet','Eyes','Hair','Facial Hair','Eyebrows']:_smooth_frame_region()
	else:_camera_button_frame('body')

func _beard_region_panel()->void:
	_label('Choose one facial region. Length is a multiplier of the selected beard structure; density removes follicles here without filling another area. Color tint multiplies the global beard color. Preset clumps follow facial growth flow; continuous fine coverage blends their roots.',15)
	var module=load('res://character_lab/scripts/grooming/groom_builder.gd');var picker=OptionButton.new()
	for region in module.BEARD_REGIONS:picker.add_item(region.replace('_',' ').capitalize())
	picker.select(module.BEARD_REGIONS.find(beard_edit_region));picker.item_selected.connect(func(i):beard_edit_region=module.BEARD_REGIONS[i];_show_category('Facial Hair regions'));parameter_box.add_child(picker)
	_symmetry_row(bool(config.get('face_symmetry',true)),str(config.get('face_edit_side','Left')),func(v):_push_history();config.face_symmetry=v;_show_category(category),func(side):config.face_edit_side=side;_show_category(category))
	var shape_keys={'mustache':['mustache_width','mustache_band','mustache_shape','tail_length','tail_curl'],'chin':['chin_width','outline','connection'],'jawline':['jaw_band','outline'],'sideburns':['side_height','side_flare'],'cheeks':['cheek_line'],'neck':['outline'],'soul_patch':['chin_width']}.get(beard_edit_region,[])+['edge_fade']
	for key in shape_keys:
		for c in controls:
			if c.id=='facial_hair.'+key:var visible_control:Dictionary=c.duplicate();visible_control.hidden=false;_control_row(visible_control)
	for c in controls:
		if str(c.id).begins_with('facial_hair.zones.'+beard_edit_region+'.'):
			var visible_control:Dictionary=c.duplicate();visible_control.hidden=false;_control_row(visible_control)
	_button(parameter_box,'Reset selected facial hair region',func():
		_push_history()
		for c in controls:
			if str(c.id).begins_with('facial_hair.zones.'+beard_edit_region+'.'):Config.set_value(config,c.id,c.default)
		_set_parameter('facial_hair.zones.'+beard_edit_region+'.length',Config.get_value(config,'facial_hair.zones.'+beard_edit_region+'.length',1.));_show_category('Facial Hair regions'))

func _body_hair_panel()->void:
	var groups=BODY_HAIR_GROUPS.keys();var members:Array=BODY_HAIR_GROUPS[body_hair_region]
	var picker=OptionButton.new()
	for group in groups:picker.add_item(str(group).capitalize())
	picker.select(groups.find(body_hair_region));picker.item_selected.connect(func(i):body_hair_region=groups[i];_show_category('Body Hair');_frame_body_hair_region() if camera_auto_fit else null);parameter_box.add_child(picker)
	_symmetry_row(bool(config.get('face_symmetry',true)),str(config.get('face_edit_side','Left')),func(v):_push_history();config.face_symmetry=v;_show_category('Body Hair'),func(side):config.face_edit_side=side;_show_category('Body Hair'))
	var region_controls=[];var order=['density','distribution','fade','length_mm','thickness','curl','direction','color']
	for c in controls:
		if str(c.id).begins_with('body_hair.regions.'+str(members[0])+'.'):region_controls.append(c)
	region_controls.sort_custom(func(a,b):return order.find(str(a.id).get_slice('.',3))<order.find(str(b.id).get_slice('.',3)))
	for c in region_controls:
		var property=str(c.id).get_slice('.',3);var values=[]
		if property=='density':_label('Coverage and fade',16)
		elif property=='length_mm':_label('Fiber shape and growth',16)
		elif property=='color':_label('Color',16)
		for member in members:values.append(Config.get_value(config,'body_hair.regions.'+str(member)+'.'+property,c.default))
		var mixed=false
		for value in values:if value!=values[0]:mixed=true
		var row=HBoxContainer.new();parameter_box.add_child(row)
		var title=Label.new();title.text=str(c.label)+(' (mixed)' if mixed else '');title.size_flags_horizontal=Control.SIZE_EXPAND_FILL;row.add_child(title)
		_button(row,'Reset',func():_push_history();_set_body_hair_group(property,c.default);_show_category('Body Hair'))
		if c.type=='color':
			var color=ColorPickerButton.new();color.edit_alpha=false;color.color=Color(str(values[0]));color.pressed.connect(_push_history);color.color_changed.connect(func(v):title.text=str(c.label);_set_body_hair_group(property,v.to_html(false)));parameter_box.add_child(color)
		else:
			var mean=0.
			for value in values:mean+=float(value)/values.size()
			var h=HBoxContainer.new();parameter_box.add_child(h);var slider=HSlider.new();slider.min_value=c.min;slider.max_value=c.max;slider.step=c.step;slider.value=mean;slider.size_flags_horizontal=Control.SIZE_EXPAND_FILL;h.add_child(slider)
			var spin=SpinBox.new();spin.min_value=c.min;spin.max_value=c.max;spin.step=c.step;spin.value=mean;h.add_child(spin)
			slider.drag_started.connect(_push_history);spin.get_line_edit().focus_entered.connect(_push_history)
			slider.value_changed.connect(func(v):spin.set_value_no_signal(v);title.text=str(c.label);_set_body_hair_group(property,v))
			spin.value_changed.connect(func(v):slider.set_value_no_signal(v);title.text=str(c.label);_set_body_hair_group(property,v))
	_button(parameter_box,'Reset selected hair region',_reset_body_hair_region)
	_button(parameter_box,'Reset all body hair',func():_reset_group('Body Hair'))

func _set_body_hair_group(property:String,value)->void:
	for member in BODY_HAIR_GROUPS[body_hair_region]:Config.set_value(config,'body_hair.regions.'+str(member)+'.'+property,value)
	if is_instance_valid(character):
		for member in BODY_HAIR_GROUPS[body_hair_region]:_update_body_hair_region('body_hair.regions.'+str(member)+'.'+property)

func _update_body_hair_region(key:String)->void:
	if _defer_groom_geometry(key):return
	var module=load('res://character_lab/scripts/grooming/body_hair_regions.gd');var region=key.split('.')[2]
	var start=Time.get_ticks_usec();var info=character.get_meta('anatomy')
	appearance_api.update_materials(character,config,key)
	for tier in groom_cache:
		var groom=groom_cache[tier]
		module.replace_region(groom,info.body,info.skeleton,module.normalized_settings(config),region,int(tier),int(config.seed))
		Prosthesis.filter_body_hair(character,groom)
	if not groom_context.is_empty():groom_context.body_hair=config.body_hair.duplicate(true);groom_context.side_overrides=config.get('side_overrides',{}).duplicate(true)
	last_groom_signature=_groom_dependency_signature(info)
	update_diagnostics.last_update_ms=(Time.get_ticks_usec()-start)/1000.;update_diagnostics.last_path='body hair color' if key.ends_with('.color') else 'body hair region only'
	metrics_label.text='%s • %.2f ms • body/head groom unchanged' % [update_diagnostics.last_path,update_diagnostics.last_update_ms]

func _frame_body_hair_region()->void:
	if not is_instance_valid(character):return
	var module=load('res://character_lab/scripts/grooming/body_hair_regions.gd');var members:Array=BODY_HAIR_GROUPS[body_hair_region]
	var bounds:AABB=module.region_bounds(character.get_meta('anatomy').body,members[0])
	for member in members.slice(1):bounds=bounds.merge(module.region_bounds(character.get_meta('anatomy').body,member))
	camera_target_pivot=bounds.get_center();camera_target_distance=maxf(.35,maxf(bounds.size.x,bounds.size.y)*2.4)
	camera_target_yaw=PI if body_hair_region=='back' else 0.;camera_transition=true

func _reset_body_hair_region()->void:
	_push_history()
	for member in BODY_HAIR_GROUPS[body_hair_region]:
		for c in controls:
			if str(c.id).begins_with('body_hair.regions.'+str(member)+'.'):Config.set_value(config,c.id,config.get('reset_values',{}).get(c.id,c.default))
		_update_body_hair_region('body_hair.regions.'+str(member)+'.density')
	_show_category('Body Hair')

func _guide_panel()->void:
	return # Removed hair sculpt interface; saved legacy data remains compatible.

func _guide_length(points:Array)->float:
	var length_=0.;var previous=Config.GroomGuides.curve(points,0.)
	for i in range(1,33):
		var next=Config.GroomGuides.curve(points,i/32.);length_+=next.distance_to(previous);previous=next
	return length_

func _scale_guide(factor:float,push_history:bool=true)->void:
	if push_history:_push_history()
	var points=config.groom_edit.guides[guide_selected].points
	for i in range(1,points.size()):
		var p=Vector3(points[i][0],points[i][1],points[i][2])*factor;p=p.limit_length(.4);points[i]=[p.x,p.y,p.z]
	guide_dirty=true

func _guide_display()->Array:
	var result=[]
	if not is_instance_valid(character):return result
	var info=character.get_meta('anatomy');var vertices:PackedVector3Array=info.arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=info.arrays[Mesh.ARRAY_NORMAL]
	var scale_=_groom_head_bounds(info).size.y/.25
	for i in config.get('groom_edit',{}).get('guides',[]).size():
		var guide=config.groom_edit.guides[i]
		if guide.target!=guide_target or guide.vertex>=vertices.size():continue
		var root_point=vertices[guide.vertex];var basis=Config.GroomGuides.frame(normals[guide.vertex]);var screen=PackedVector2Array();var world=PackedVector3Array()
		for point in guide.points:
			var p=root_point+basis*(Vector3(point[0],point[1],point[2])*scale_);world.append(p);screen.append(camera.unproject_position(p))
		result.append({'index':i,'screen':screen,'world':world,'basis':basis,'root':root_point,'scale':scale_})
	return result

func _guide_input(event:InputEvent)->bool:
	return false # Removed hair sculpt interface; saved legacy data remains compatible.

func _apply_guide_target(beard_region:String="")->void:
	if not GroomFeatures.SCALP_HAIR_ENABLED and not GroomFeatures.FACIAL_HAIR_ENABLED:return
	if groom_context.is_empty():return
	var started=Time.get_ticks_usec();var info=character.get_meta('anatomy');var tier=active_groom_tier
	for other in groom_cache.keys():
		if other!=tier:groom_cache[other].free();groom_cache.erase(other)
	groom_context.groom_edit=config.groom_edit.duplicate(true)
	var temp=groom_context.duplicate(true);temp._guide_target=guide_target;temp._beard_region=beard_region;temp.hair.quality=['Gameplay','Balanced','Creator'][tier]
	var replacement=groom_api.build(info.body,temp);replacement.name='GuideRebuild';character.add_child(replacement);groom_api.bind_to_skeleton(replacement,info.body,info.skeleton)
	var target=groom_cache[tier].get_node('HeadGroom');var source=replacement.get_node('HeadGroom')
	if beard_region!="":
		var old=target.find_child('FacialHair_'+beard_region,true,false)
		if old!=null:old.free()
		var added=source.find_child('FacialHair_'+beard_region,true,false)
		if added!=null:
			var parent=target
			if beard_region in ['chin','jawline','soul_patch','neck']:
				parent=target.get_node_or_null('JawGroom')
				if parent==null:parent=Node3D.new();parent.name='JawGroom';parent.set_meta('attachment_bone',groom_context.get('jaw_bone','jaw'));target.add_child(parent)
			added.get_parent().remove_child(added);parent.add_child(added)
	else:
		for child in target.get_children():
			var beard=child.name in ['UpperFacialHair','JawGroom'] or str(child.name).begins_with('FacialHair_')
			if beard==(guide_target=='beard') and not 'brow' in str(child.name).to_lower():child.free()
		for child in source.get_children():source.remove_child(child);target.add_child(child)

	replacement.free();last_groom_signature=_groom_dependency_signature(info);_sync_expression_pose()
	metrics_label.text='Guide '+guide_target+' only • %.1f ms • body / other groom unchanged' % ((Time.get_ticks_usec()-started)/1000.)

func _tool_mode_panel()->void:
	var row=HBoxContainer.new();parameter_box.add_child(row)
	for mode in ['Navigate','Sculpt','Paint']:
		var button=_button(row,mode,func():
			_request_shape_transition({'kind':'tool','mode':mode})
			for child in row.get_children():
				if child is Button:child.button_pressed=tool_interaction==child.text)
		button.toggle_mode=true;button.button_pressed=tool_interaction==mode
	_label('Left-drag uses the active tool. Right-drag orbits the focus; Shift+right-drag or middle-drag pans. Wheel zooms.',14)
	status.text=tool_interaction+' • Right: orbit · Shift+right or middle-drag: pan · Wheel: zoom'

func _sculpt_panel()->void:
	_tool_mode_panel()
	sculpt_settings.symmetry=bool(config.get('sculpt_mirror',true))
	animation_enabled=false;pose_name='A-pose'
	if is_instance_valid(character):anatomy_api.animate(character,0.,'A-pose',{})

	_label('Non-destructive layers over body and face settings. Surface-connected brush selection protects nearby fingers and back-facing skin. Smooth connected falloff supports cumulative silhouette changes; local triangle guards reduce folding. Ctrl temporarily reverses inward/outward.')
	var brushes=OptionButton.new()
	for name_ in ['Raise','Lower','Smooth','Flatten','Pinch','Crease','Relax','Move','Erase']:brushes.add_item('Outward (Raise)' if name_=='Raise' else 'Inward (Lower)' if name_=='Lower' else name_)
	for i in brushes.item_count:
		if ['Raise','Lower','Smooth','Flatten','Pinch','Crease','Relax','Move','Erase'][i]==sculpt_settings.brush:brushes.select(i)
	brushes.item_selected.connect(func(i):sculpt_settings.brush=['Raise','Lower','Smooth','Flatten','Pinch','Crease','Relax','Move','Erase'][i]);parameter_box.add_child(brushes)
	for setting in [['radius','Radius (mm)',2.,120.,1.,1000.],['strength','Strength',.05,2.,.05,1.],['hardness','Hardness',0.,.9,.05,1.],['falloff','Falloff',.5,3.,.1,1.]]:
		_label(setting[1]);var slider=HSlider.new();slider.min_value=setting[2];slider.max_value=setting[3];slider.step=setting[4];slider.value=float(sculpt_settings[setting[0]])*setting[5];slider.value_changed.connect(func(v):sculpt_settings[setting[0]]=v/setting[5]);parameter_box.add_child(slider)
	for key in ['symmetry','surface_space']:
		var check=CheckButton.new();check.text='Symmetrical' if key=='symmetry' else 'Connected surface only';check.button_pressed=sculpt_settings[key];check.toggled.connect(func(v):sculpt_settings[key]=v;config.sculpt_mirror=bool(sculpt_settings.symmetry);_show_category(category));parameter_box.add_child(check)
	var shape=OptionButton.new();shape.add_item('Circle');shape.add_item('Square');shape.select(0 if sculpt_settings.shape=='Circle' else 1);shape.item_selected.connect(func(i):sculpt_settings.shape=shape.get_item_text(i));parameter_box.add_child(shape)
	_label('Sculpt layers',17);var picker=OptionButton.new()
	for layer in config.sculpt_layers.layers:picker.add_item(layer.name)
	picker.select(config.sculpt_layers.active);picker.item_selected.connect(func(i):config.sculpt_layers.active=i;_show_category('Sculpt'));parameter_box.add_child(picker)
	var layer=config.sculpt_layers.layers[config.sculpt_layers.active]
	var layer_name=LineEdit.new();layer_name.text=layer.name;layer_name.placeholder_text='Layer name';layer_name.text_submitted.connect(func(value):_push_history();layer.name=value.substr(0,40);_show_category('Sculpt'));parameter_box.add_child(layer_name)
	var enabled=CheckButton.new();enabled.text='Layer visible';enabled.button_pressed=layer.enabled;enabled.toggled.connect(func(v):_push_history();layer.enabled=v;_queue_shape_update());parameter_box.add_child(enabled)
	_label('Layer opacity');var opacity=HSlider.new();opacity.min_value=0.;opacity.max_value=1.;opacity.step=.01;opacity.value=layer.opacity;opacity.drag_started.connect(_push_history);opacity.value_changed.connect(func(v):layer.opacity=v;_queue_shape_update());parameter_box.add_child(opacity)
	_button(parameter_box,'Add sculpt layer',func():
		if config.sculpt_layers.layers.size()>=8:return
		_push_history();config.sculpt_layers.layers.append({'name':'Sculpt '+str(config.sculpt_layers.layers.size()+1),'enabled':true,'opacity':1.,'deltas':{}});config.sculpt_layers.active=config.sculpt_layers.layers.size()-1;_show_category('Sculpt'))
	_button(parameter_box,'Delete active layer',func():
		_push_history()
		if config.sculpt_layers.layers.size()>1:config.sculpt_layers.layers.remove_at(config.sculpt_layers.active);config.sculpt_layers.active=0
		else:layer.deltas={};layer.fine_deltas={}
		_reset_edit_lifecycle();_apply_character();_show_category('Sculpt'))
	var region_picker=OptionButton.new()
	for name_ in ['Head','Neck','Torso','Arms','Hands','Pelvis','Legs','Feet']:region_picker.add_item(name_)
	for i in region_picker.item_count:
		if region_picker.get_item_text(i)==sculpt_reset_region:region_picker.select(i)
	region_picker.item_selected.connect(func(i):sculpt_reset_region=region_picker.get_item_text(i));parameter_box.add_child(region_picker)
	_button(parameter_box,'Clear selected region in this layer',func():
		_push_history()
		for key in layer.deltas.keys():
			if Config.SculptLayers.region(int(key))==sculpt_reset_region:layer.deltas.erase(key)
		var kernel=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd')
		for key in layer.get('fine_deltas',{}).keys():
			if kernel.region(int(key))==sculpt_reset_region:layer.fine_deltas.erase(key)
		_apply_character();_show_category('Sculpt'))

	_button(parameter_box,'Clear active sculpt layer',func():_push_history();config.sculpt_layers.layers[config.sculpt_layers.active].deltas={};config.sculpt_layers.layers[config.sculpt_layers.active].fine_deltas={};_reset_edit_lifecycle();_apply_character();_show_category('Sculpt'))
	_button(parameter_box,'Reset all sculpt only',func():_push_history();config.sculpt_layers=Config.SculptLayers.defaults();_reset_edit_lifecycle();_apply_character();_show_category('Sculpt'))
	_label('Repeated strokes build shape. Larger radius gives broader, smoother changes; small brushes add detail. Mirror applies each centerline vertex only once.')

func _sculpt_pick(screen:Vector2)->Dictionary:
	# Paint does not deform the neutral surface. Retain its native BVH rather
	# than ray-marching the dynamic sculpt bins for every interpolated dab.
	if category=='Paint / Scars':return _paint_pick(screen)
	var hit:Dictionary={}
	if dense_skin_enabled and dense_skin_display!=null:
		hit=dense_skin_display.spatial.pick(camera.project_ray_origin(screen),camera.project_ray_normal(screen),dense_skin_display.arrays)
	else:
		var info=character.get_meta('anatomy');var bvh=load('res://character_lab/scripts/surface_query.gd').for_arrays(info.arrays,hash([info.body.mesh.get_rid().get_id(),info.get('sculpt_revision',0),dense_skin_generation]))
		hit=bvh.intersect_ray(camera.project_ray_origin(screen),camera.project_ray_normal(screen))
	if not hit.is_empty() and Prosthesis.hidden_point(character,hit.position):return {}
	if category=='Sculpt' and not _tool_hit_allowed(hit,'Sculpt',bool(config.get('sculpt_mirror',true))):return {}
	return hit

func _sculpt_input(event:InputEvent)->bool:
	if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT:
		if event.pressed:
			if config.sculpt_layers.layers.is_empty():config.sculpt_layers=Config.SculptLayers.defaults()
			config.sculpt_layers.active=clampi(int(config.sculpt_layers.active),0,config.sculpt_layers.layers.size()-1)
			var layer=config.sculpt_layers.layers[config.sculpt_layers.active]
			if not layer.enabled or layer.opacity<.001:_status('Enable the active sculpt layer before brushing.');return true
			_finish_shape_preview(false);_push_history();dense_skin_job.cancel();sculpt_dragging=true;sculpt_hit=_sculpt_pick(event.position)
			if not sculpt_hit.is_empty():sculpt_last_point=sculpt_hit.position;_sculpt_sample(sculpt_hit,Vector3.ZERO)
		else:
			if sculpt_dragging:sculpt_dragging=false;_finish_sculpt_stroke()
		return true
	if event is InputEventMouseMotion:
		sculpt_screen=event.position
		if sculpt_dragging and not event.button_mask & MOUSE_BUTTON_MASK_LEFT:_commit_tool_edits()
		if event.button_mask & (MOUSE_BUTTON_MASK_RIGHT|MOUSE_BUTTON_MASK_MIDDLE):return false
		sculpt_hit=_sculpt_pick(event.position)
		if sculpt_hit.is_empty():viewport_tool_paused=true;return true
		if sculpt_dragging and not sculpt_hit.is_empty() and Time.get_ticks_msec()-sculpt_last_sample>16:
			var movement:Vector3=sculpt_hit.position-sculpt_last_point;sculpt_last_point=sculpt_hit.position;_sculpt_sample(sculpt_hit,movement)
		return true
	return false

func _start_sculpt_refinement()->void:
	if sculpt_refine_thread!=null or sculpt_changed_vertices.is_empty():return
	var info=character.get_meta('anatomy');var body=info.body;var names=[]
	for i in body.mesh.get_blend_shape_count():names.append(body.mesh.get_blend_shape_name(i))
	var snapshot={'normal_map':anatomy_api.metadata.meshes.Body.normal_vertex_map,'arrays':info.arrays,'shapes':body.get_meta('expression_arrays'),'reference_vertices':body.get_meta('expression_reference_vertices'),'reference_normals':body.get_meta('expression_reference_normals',info.arrays[Mesh.ARRAY_NORMAL]),'changed':sculpt_changed_vertices.duplicate(),'normal_changed':sculpt_changed_normals.duplicate(),'visible_indices':_body_visible_indices(),'strict_visibility':_body_strict_visibility(),'names':names,'material':body.mesh.surface_get_material(0),'revision':info.get('sculpt_revision',0)}
	sculpt_refine_thread=Thread.new();sculpt_refine_thread.start(load('res://character_lab/scripts/sculpt/sculpt_refiner.gd').rebuild.bind(snapshot))

func _finish_sculpt_refinement(apply_result:bool)->void:
	if sculpt_refine_thread==null:return
	var result:Dictionary=sculpt_refine_thread.wait_to_finish();sculpt_refine_thread=null
	if not apply_result or not is_instance_valid(character):return
	var info=character.get_meta('anatomy')
	if int(info.get('sculpt_revision',0))!=int(result.revision):
		if not sculpt_dragging:_start_sculpt_refinement()
		return
	var start=Time.get_ticks_usec();info.body.mesh=result.mesh;info.body.set_meta('expression_arrays',result.shapes);info.body.set_meta('expression_reference_vertices',result.arrays[Mesh.ARRAY_VERTEX]);info.body.set_meta('expression_reference_normals',result.arrays[Mesh.ARRAY_NORMAL]);info.arrays=result.arrays;info.surfaces.Body=result.arrays;character.set_meta('anatomy',info);sculpt_changed_vertices={};sculpt_changed_normals={}
	sculpt_refine_samples.append({'worker_ms':result.worker_ms,'commit_ms':(Time.get_ticks_usec()-start)/1000.})
	if category!='Sculpt':_sync_expression_pose()
	if dense_skin_enabled:dense_skin_generation+=1;_request_dense_skin()

func _finish_sculpt_stroke()->void:
	# Positions/normals and fitted underwear are already visible. Absolute facial
	# targets rebase off-thread; full attachment portability work is export-only.
	var info=character.get_meta('anatomy');var points:PackedVector3Array=info.arrays[Mesh.ARRAY_VERTEX];var bounds=AABB(points[0],Vector3.ZERO)
	for p in points:bounds=bounds.expand(p)
	info.bounds=bounds;character.set_meta('anatomy',info)
	metrics_label.text='Sculpt stroke committed • refining expression targets in background'
	if Prosthesis.enabled(config):Prosthesis.refresh(character,config,dense_skin_display.arrays[Mesh.ARRAY_VERTEX] if dense_skin_display!=null else PackedVector3Array())
	_start_sculpt_refinement()
	if dense_fine_dirty:dense_fine_dirty=false;_request_dense_skin()

func _active_sculpt_settings()->Dictionary:
	var settings=sculpt_settings.duplicate()
	settings.symmetry=bool(config.get('sculpt_mirror',true))
	if Input.is_key_pressed(KEY_CTRL):
		if settings.brush=='Raise':settings.brush='Lower'
		elif settings.brush=='Lower':settings.brush='Raise'
	return settings

func _sculpt_sample(hit:Dictionary,movement:Vector3)->void:
	if dense_skin_enabled and dense_skin_display!=null:_sculpt_dense_sample(hit,movement);return
	var start=Time.get_ticks_usec();var info=character.get_meta('anatomy');var body=info.body
	var result=Config.SculptLayers.stroke(config.sculpt_layers,body.get_meta('sculpt_base_vertices'),body.get_meta('sculpt_base_normals'),info.arrays[Mesh.ARRAY_VERTEX],info.arrays[Mesh.ARRAY_NORMAL],hit.position,hit.normal,_active_sculpt_settings(),movement)
	if not result.ok:_status(result.error);return
	dense_skin_generation+=1
	config.sculpt_layers=result.data
	var arrays:Array=info.arrays.duplicate();arrays[Mesh.ARRAY_VERTEX]=result.vertices;arrays[Mesh.ARRAY_NORMAL]=Config.SculptLayers.update_normals(result.vertices,info.arrays[Mesh.ARRAY_NORMAL],result.changed_welds)
	# Live skin uses derivative tangent frames; portable tangents refine on stroke release.
	var changed_vertices={};var normal_vertices={}
	for w in result.changed_welds:
		for index in Config.SculptLayers.duplicates[int(w)]:changed_vertices[index]=true
	for face in Config.SculptLayers.local_faces(result.changed_welds):
		for corner in 3:
			var w=int(Config.SculptLayers.data.normal_vertex_map[int(Config.SculptLayers.data.indices[face+corner])])
			for index in Config.SculptLayers.duplicates[w]:normal_vertices[index]=true
	sculpt_changed_vertices.merge(changed_vertices);sculpt_changed_normals.merge(normal_vertices)
	var update=load('res://character_lab/scripts/sculpt/dense_surface.gd');update.upload_positions(body.mesh,arrays[Mesh.ARRAY_VERTEX],changed_vertices);update.upload_normals(body.mesh,arrays[Mesh.ARRAY_NORMAL],normal_vertices)
	if dense_skin_display!=null:
		var normal_welds={}
		for index in normal_vertices:normal_welds[int(Config.SculptLayers.data.normal_vertex_map[index])]=true
		dense_skin_display.update_local(arrays,result.changed_welds,normal_welds)
	info.sculpt_export_dirty=true;info.sculpt_revision=int(info.get('sculpt_revision',0))+1;info.arrays=arrays;info.surfaces.Body=arrays;character.set_meta('anatomy',info)
	# Actual changed body anchors drive garment refresh, even after a sculpt
	# has moved a covered region outside its original world-space box.
	Underwear.refresh_changed(character,config,changed_vertices,normal_vertices)
	if clothing_manager!=null:clothing_manager.refresh_changed(character,config.clothing,changed_vertices,normal_vertices,dense_skin_display,_dense_detail_layers(false))
	sculpt_last_sample=Time.get_ticks_msec();metrics_label.text='Sculpt • %d welded vertices • %.1f ms • safety factor %.2f' % [result.affected,(Time.get_ticks_usec()-start)/1000.,result.attenuation]

func _paint_panel()->void:
	_tool_mode_panel()
	if is_instance_valid(character):
		paint_pick_revision=-1;_prepare_paint_picking()
		var info=character.get_meta('anatomy');Config.PaintLayers.prepare_surface(_paint_surface_arrays(),hash([info.body.mesh.get_rid().get_id(),info.get('sculpt_revision',0),dense_skin_generation]))
	animation_enabled=false;pose_name='A-pose'
	if is_instance_valid(character):anatomy_api.animate(character,0.,'A-pose',{})
	_label('Face held neutral while editing for accurate skin picking; your saved expression returns afterward. Skin layers: Scar, Drawing or Image. Left-drag strokes; right-drag orbits; Shift+right or middle-drag pans. Images retain their original colors.')
	var add_row=HBoxContainer.new();parameter_box.add_child(add_row)
	for kind in ['Scar','Drawing','Image']:
		_button(add_row,'+ '+kind,func():
			if config.paint_layers.layers.size()>=8:return
			if not _commit_tool_edits():return
			_push_history();config.paint_layers.layers.append(Config.PaintLayers.new_layer(kind,kind+' '+str(config.paint_layers.layers.size()+1)));config.paint_layers.active=config.paint_layers.layers.size()-1;paint_brush.radius=.004 if kind=='Scar' else .015;paint_brush.hardness=.15 if kind=='Scar' else .6;paint_brush.pattern='Circle';paint_brush.erase('image');paint_stamp_only=kind=='Image';tool_interaction='Paint';_show_category('Paint / Scars'))
	var mirror=CheckButton.new();mirror.text='Symmetrical';mirror.button_pressed=config.paint_layers.get('mirror',true)
	mirror.toggled.connect(func(v):_push_history();config.paint_layers.mirror=v;paint_brush.mirror=v;_image_transform_changed();_commit_image_transform();_show_category(category));parameter_box.add_child(mirror)
	if config.paint_layers.layers.is_empty():_label('Choose a layer type to start.');return
	var picker=OptionButton.new()
	for item in config.paint_layers.layers:picker.add_icon_item(load("res://character_lab/scripts/ui/option_diagrams.gd").paint_layer_icon(item),item.name)
	picker.tooltip_text='Attached image or representative painted tile; empty layers show a tool diagram.'
	picker.select(config.paint_layers.active);picker.item_selected.connect(func(i):
		if not _commit_tool_edits():picker.select(config.paint_layers.active);return
		config.paint_layers.active=i;_show_category('Paint / Scars'));parameter_box.add_child(picker)
	var layer=config.paint_layers.layers[config.paint_layers.active];paint_stamp_only=layer.kind=='Image';paint_brush.mirror=config.paint_layers.get('mirror',true)
	var name_field=LineEdit.new();name_field.text=layer.name;name_field.text_submitted.connect(func(value):_push_history();layer.name=value.substr(0,40));parameter_box.add_child(name_field)
	var visible_=CheckButton.new();visible_.text='Show layer';visible_.button_pressed=layer.enabled;visible_.toggled.connect(func(v):_push_history();layer.enabled=v;_refresh_paint_material());parameter_box.add_child(visible_)
	_label('Layer tint')
	var tint=ColorPickerButton.new();tint.custom_minimum_size.y=30;tint.color=Color(str(layer.get('color','#ffffff')));tint.pressed.connect(_push_history);tint.color_changed.connect(func(c):layer.color='#'+(c).to_html(false);_refresh_paint_material());parameter_box.add_child(tint)
	if layer.kind=='Image':
		_button(parameter_box,'Choose image (PNG / JPG / WebP)',func():pending_action='paint_image';file_dialog.file_mode=FileDialog.FILE_MODE_OPEN_FILE;file_dialog.filters=PackedStringArray(['*.png,*.jpg,*.jpeg,*.webp ; Image']);file_dialog.current_file='';file_dialog.popup_centered(Vector2i(900,600)))
		var text_toggle=CheckButton.new();text_toggle.text='Create a text image';text_toggle.button_pressed=layer.has('text_source');parameter_box.add_child(text_toggle)
		var text_box=VBoxContainer.new();text_box.visible=text_toggle.button_pressed;parameter_box.add_child(text_box);text_toggle.toggled.connect(func(v):text_box.visible=v)
		var text_field=LineEdit.new();text_field.placeholder_text='Text to place on skin';text_field.max_length=128;text_field.text=str(layer.get('text_source','Survivor'));text_box.add_child(text_field)
		var text_color=ColorPickerButton.new();text_color.color=Color(str(layer.get('text_color','#182029')));text_color.custom_minimum_size.y=28;text_color.tooltip_text='Baked text ink color; the Image layer retains this RGBA color.';text_box.add_child(text_color)
		_button(text_box,'Generate text image',func():_make_text_stamp(layer,text_field.text,text_color.color))
		var text_help=Label.new();text_help.text='Generates a transparent image using the built-in font. Place, mirror, rotate and scale it with the same image tools.';text_help.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART;text_box.add_child(text_help)
		var brush=_image_brush(layer)
		if brush.has('image'):
			var thumbnail=TextureRect.new();thumbnail.texture=paint_image_preview;thumbnail.custom_minimum_size=Vector2(160,120);thumbnail.expand_mode=TextureRect.EXPAND_IGNORE_SIZE;thumbnail.stretch_mode=TextureRect.STRETCH_KEEP_ASPECT_CENTERED;parameter_box.add_child(thumbnail)
			_label('Hover over skin to preview; click to attach or reposition. Each Image layer holds one editable image (plus its mirrored copy).')
		for row in [['image_size','Overall size (mm)',2.,500.,1.,2000.],['scale_x','Horizontal scale',.1,4.,.05,1.],['scale_y','Vertical scale',.1,4.,.05,1.],['rotation','Rotation (degrees)',-180.,180.,1.,1.]]:
			_label(row[1]);var slider=HSlider.new();slider.min_value=row[2];slider.max_value=row[3];slider.step=row[4];slider.value=float(layer.get(row[0],.05 if row[0]=='image_size' else 0. if row[0]=='rotation' else 1.))*row[5];slider.set_meta('image_property',row[0]);slider.set_meta('image_multiplier',row[5]);slider.drag_started.connect(_push_history);slider.value_changed.connect(func(v):layer[row[0]]=v/row[5];_image_transform_changed());slider.drag_ended.connect(func(_changed):_commit_image_transform());parameter_box.add_child(slider)
	else:
		paint_brush.erase('image')
		if layer.kind=='Scar':
			_label('Scar cross-section',16)
			var styles=OptionButton.new();var scar_styles=Config.PaintLayers.SCAR_STYLES
			for title in scar_styles:styles.add_item(title)
			styles.select(maxi(0,scar_styles.find(str(layer.get('scar_style','Fibrous')))));styles.item_selected.connect(func(i):_push_history();layer.scar_style=scar_styles[i];_refresh_paint_material());parameter_box.add_child(styles)
		else:
			_label('Brush color — new strokes only')
			var color=ColorPickerButton.new();color.custom_minimum_size.y=32;color.color=Color(str(layer.get('brush_color','#24303b')));color.pressed.connect(_push_history);color.color_changed.connect(func(c):layer.brush_color='#'+c.to_html(false));parameter_box.add_child(color)
		for row in [['radius','Scar half-width (mm)' if layer.kind=='Scar' else 'Brush radius (mm)',1.,120.,.5,1000.],['strength','Flow / strength',.05,1.,.05,1.],['hardness','Edge hardness',0.,.95,.05,1.]]:
			_label(row[1]);var slider=HSlider.new();slider.min_value=row[2];slider.max_value=row[3];slider.step=row[4];slider.value=float(paint_brush[row[0]])*row[5];slider.value_changed.connect(func(v):paint_brush[row[0]]=v/row[5]);parameter_box.add_child(slider)
		var pattern=OptionButton.new();pattern.add_item('Round brush');pattern.add_item('Square brush');pattern.select(1 if paint_brush.pattern=='Square' else 0);pattern.item_selected.connect(func(i):paint_brush.pattern='Square' if i==1 else 'Circle');parameter_box.add_child(pattern)
		var erase=CheckButton.new();erase.text='Erase selected layer';erase.button_pressed=paint_brush.erase;erase.toggled.connect(func(v):paint_brush.erase=v);parameter_box.add_child(erase)
	_label('Layer material',16)
	var emission=ColorPickerButton.new();emission.color=Color(str(layer.get('emission_color','#ffffff')));emission.custom_minimum_size.y=28;emission.pressed.connect(_push_history);emission.color_changed.connect(func(c):layer.emission_color='#'+c.to_html(false);layer.material_version=1;_refresh_paint_material());_label('Emission color');parameter_box.add_child(emission)
	var properties=[['opacity','Layer opacity',0.,1.,.01],['metallic','Metallic',0.,1.,.01],['roughness','Roughness',0.,1.,.01],['emission_strength','Emission strength',0.,8.,.05],['depth','Indent ↔ raised relief',-1.,1.,.025]]
	if layer.kind=='Scar':properties.append_array([['healing','Fresh ↔ healed',0.,1.,.05],['texture','Scar tissue detail',0.,1.,.05],['edge','Soft ↔ defined cross-section',0.,1.,.05]])
	for row in properties:
		_label(row[1]);var slider=HSlider.new();slider.min_value=row[2];slider.max_value=row[3];slider.step=row[4];slider.value=float(layer.get(row[0],.5));slider.drag_started.connect(_push_history);slider.value_changed.connect(func(v):layer[row[0]]=v;layer.material_version=1;_refresh_paint_material());parameter_box.add_child(slider)
	_button(parameter_box,'Clear active layer',func():
		if not _commit_tool_edits():return
		_push_history();layer.tiles={};layer.erase('placement');_reset_edit_lifecycle();_refresh_paint_material();_show_category('Paint / Scars'))
	_button(parameter_box,'Delete active layer',func():
		if not _commit_tool_edits():return
		_push_history();config.paint_layers.layers.remove_at(config.paint_layers.active);config.paint_layers.active=maxi(0,config.paint_layers.active-1);_reset_edit_lifecycle();_refresh_paint_material();_show_category('Paint / Scars'))

func _image_brush(layer:Dictionary)->Dictionary:
	var encoded=str(layer.get('image',''));var key=hash(encoded)
	if encoded=='':return {}
	if key!=paint_image_cache_key or paint_image_cache==null:
		var image=Image.new()
		if image.load_png_from_buffer(Marshalls.base64_to_raw(encoded))!=OK:return {}
		image.convert(Image.FORMAT_RGBA8);paint_image_cache=image;paint_image_preview=ImageTexture.create_from_image(image);paint_image_cache_key=key
	return {'image':paint_image_cache,'radius':float(layer.get('image_size',.05)),'scale_x':float(layer.get('scale_x',1.)),'scale_y':float(layer.get('scale_y',1.)),'rotation':float(layer.get('rotation',0.)),'strength':1.,'hardness':.5,'pattern':'Circle','erase':false,'mirror':bool(config.paint_layers.get('mirror',true)),'side_clip':_paint_side_clip()}

func _image_transform_changed()->void:
	if config.paint_layers.layers.is_empty():return
	var layer=config.paint_layers.layers[config.paint_layers.active]
	if layer.kind!='Image':return
	if layer.has('placement'):
		image_transform_pending=true;var hit=Config.PaintLayers.placement_hit(_paint_surface_arrays(),layer.placement);_set_image_projection(hit,_image_brush(layer),float(layer.opacity));character.get_meta('anatomy').body.material_override.set_shader_parameter('paint_hidden_layer',config.paint_layers.active)
	else:_update_image_hover(paint_hover_screen)

func _commit_image_transform()->void:
	if not image_transform_pending:return
	_redraw_image_gpu();_commit_gpu_after_frame()

func _set_image_projection(hit:Dictionary,brush:Dictionary,opacity:float=.8)->void:
	if brush.is_empty() or not is_instance_valid(character):return
	var mat=character.get_meta('anatomy').body.material_override
	if not mat is ShaderMaterial:return
	var frame=Config.PaintLayers.Frames.frame(hit.normal)
	for pair in [['image_preview_enabled',true],['image_preview_texture',paint_image_preview],['image_preview_point',hit.position],['image_preview_normal',hit.normal],['image_preview_x',frame.x],['image_preview_y',frame.y],['image_preview_radius',brush.radius],['image_preview_scale',Vector2(brush.scale_x,brush.scale_y)],['image_preview_rotation',deg_to_rad(float(brush.rotation))],['image_preview_aspect',float(brush.image.get_width())/brush.image.get_height()],['image_preview_mirror',brush.mirror],['image_preview_side_clip',float(brush.get('side_clip',0.))],['image_preview_opacity',opacity]]:mat.set_shader_parameter(pair[0],pair[1])

func _update_image_hover(screen:Vector2)->void:
	paint_hover_screen=screen
	if image_transform_pending or config.paint_layers.layers.is_empty() or not is_instance_valid(character):return
	var layer=config.paint_layers.layers[config.paint_layers.active]
	if layer.kind!='Image' or not layer.enabled:return
	var brush=_image_brush(layer)
	if brush.is_empty():return
	var hit=_sculpt_pick(screen)
	if hit.is_empty():return
	_set_image_projection(hit,brush,.8*float(layer.opacity))

func _redraw_image_gpu()->void:
	var layer=config.paint_layers.layers[config.paint_layers.active];var brush=_image_brush(layer)
	if brush.is_empty() or not layer.has('placement'):return
	image_transform_pending=false;var material=character.get_meta('anatomy').body.material_override;material.set_shader_parameter('image_preview_enabled',false);material.set_shader_parameter('paint_hidden_layer',-1)
	# A replacement is transactional: keep saved pixels until the new stamp has
	# rendered, and never discard a different layer's pending image.
	if is_instance_valid(paint_gpu):
		if paint_gpu_layer!=int(config.paint_layers.active):_commit_gpu_paint()
		else:paint_gpu.clear_binding(material);paint_gpu.queue_free();paint_gpu=null
	Config.PaintLayers.begin(config.paint_layers);brush.replace_layer=true
	var arrays=_paint_surface_arrays();var hit=Config.PaintLayers.placement_hit(arrays,layer.placement)
	for key in ['radius','scale_x','scale_y','rotation','mirror','side_clip']:layer.placement[key]=brush[key]
	layer.placement.image=layer.image
	var info=character.get_meta('anatomy');brush.geometry_revision=hash([info.body.mesh.get_rid().get_id(),info.get('sculpt_revision',0),dense_skin_generation])
	_paint_on_gpu(info,hit,brush)
	if is_instance_valid(paint_gpu):paint_gpu.replace_layer=true;paint_gpu.bind(info.body.material_override,paint_gpu_layer)

func _refresh_paint_material()->void:
	var start=Time.get_ticks_usec();appearance_api.update_materials(character,config,'paint_layers.changed');metrics_label.text='Paint textures only • %.1f ms • geometry unchanged' % ((Time.get_ticks_usec()-start)/1000.)

func _paint_input(event:InputEvent,suppress_history:bool=false)->bool:
	if not paint_shaders_ready:
		_status("Preparing paint shaders; navigation remains available.");return false
	if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT:
		if event.pressed:
			if config.paint_layers.layers.is_empty():
				config.paint_layers.layers.append(Config.PaintLayers.new_layer('Drawing','Drawing 1'));config.paint_layers.active=0;paint_stamp_only=false;paint_brush.erase=false
			config.paint_layers.active=clampi(int(config.paint_layers.active),0,config.paint_layers.layers.size()-1)
			var layer=config.paint_layers.layers[config.paint_layers.active]
			if not layer.enabled:_status('Enable the active layer before painting.');return true
			if layer.kind=='Image':
				var brush=_image_brush(layer);var hit=_sculpt_pick(event.position)
				if brush.is_empty() or hit.is_empty():return true
				if not suppress_history:_push_history()
				layer.placement=Config.PaintLayers.placement(_paint_surface_arrays(),hit,brush);layer.placement.surface='dense' if dense_skin_display!=null else 'coarse';_redraw_image_gpu();_commit_gpu_after_frame();return true
			if paint_move_design and layer.has('placement'):
				if layer.placement.get('surface','coarse')=='dense' and dense_skin_display==null:_status('Preparing detailed skin; try placement when it is ready.');return true
				var hit=_paint_placement_pick(event.position,layer)
				if not hit.is_empty():_push_history();var anchor=Config.PaintLayers.anchor(_paint_surface_arrays() if layer.placement.get('surface','coarse')=='dense' else character.get_meta('anatomy').arrays,hit);layer.placement.refs=anchor.refs;layer.placement.weights=anchor.weights;paint_move_design=false;_redraw_paint_placement();_show_category('Paint / Scars')
				return true
			_push_history()
			if layer.has('placement'):layer.erase('placement') # Freehand additions flatten this design; undo restores it.
			Config.PaintLayers.begin(config.paint_layers);paint_dragging=true;paint_previous_point=null;scar_stroke_distance=0.;paint_last_screen=event.position;_paint_sample(event.position)
		else:
			if paint_dragging:
				paint_dragging=false
				if is_instance_valid(paint_gpu):_commit_gpu_after_frame()
				else:paint_commit_pending=true;_poll_paint_worker()
				if paint_stamp_only:_show_category('Paint / Scars')
		return true
	if event is InputEventMouseMotion:
		if event.button_mask & (MOUSE_BUTTON_MASK_RIGHT|MOUSE_BUTTON_MASK_MIDDLE):return false
		sculpt_screen=event.position
		if paint_dragging and not event.button_mask & MOUSE_BUTTON_MASK_LEFT:_commit_tool_edits()
		if paint_dragging and not paint_stamp_only and event.position.distance_to(paint_last_screen)>1.:
			# Re-pick along the screen path rather than projecting a long chord through curved skin.
			var spacing=clampf(float(paint_brush.radius)/maxf(distance,.1)*get_viewport().get_visible_rect().size.y*.25,2.,8.)
			var count=clampi(ceili(event.position.distance_to(paint_last_screen)/spacing),1,32)
			for step in count:_paint_sample(paint_last_screen.lerp(event.position,float(step+1)/count))
			paint_last_screen=event.position
		else:sculpt_hit=_paint_pick(event.position)
		return true
	return false

func _paint_worker(settings:Dictionary,arrays:Array,jobs:Array)->Dictionary:
	# A batch can contain disjoint stroke spans (background/UI crossings). Do
	# not turn them into a single polyline that paints unvisited skin between.
	var started=Time.get_ticks_usec();var runs=[];var run=[]
	for job in jobs:
		if not run.is_empty() and not job.brush.has('previous_point'):
			runs.append(run);run=[]
		run.append(job)
	if not run.is_empty():runs.append(run)
	var result={'active':int(settings.active),'touched':[],'pixels':0}
	for span in runs:
		var part=_paint_worker_run(settings,arrays,span)
		result.pixels+=int(part.get('pixels',0))
		for tile in part.get('touched',[]):
			if not tile in result.touched:result.touched.append(tile)
	result.tiles=result.touched.size();result.compute_ms=(Time.get_ticks_usec()-started)/1000.;result.first_input_us=jobs[0].submitted_us;result.last_input_us=jobs[-1].submitted_us;result.events=jobs.size()
	return result

func _paint_worker_run(settings:Dictionary,arrays:Array,jobs:Array)->Dictionary:
	var started=Time.get_ticks_usec();var brush:Dictionary=jobs[-1].brush.duplicate();var last:Dictionary=jobs[-1].hit;var path=[]
	path.append(jobs[0].brush.get('previous_point',jobs[0].hit.position))
	for job in jobs:path.append(job.hit.position)
	brush.path=path;brush.previous_point=path[0];brush.stroke_distance=float(jobs[0].brush.get('stroke_distance',0.));brush.defer_upload=true
	var result=Config.PaintLayers.paint(settings,arrays,last.position,last.normal,brush)
	if brush.get('mirror',false):
		brush.mirrored=true;brush.rotation=-float(brush.get('rotation',0.))
		var mirrored=[]
		for p in path:mirrored.append(Vector3(-p.x,p.y,p.z))
		brush.path=mirrored;brush.previous_point=mirrored[0];var normal:Vector3=last.normal;normal.x=-normal.x
		var other=Config.PaintLayers.paint(settings,arrays,mirrored[-1],normal,brush)
		if not result.has('touched'):result.touched=[]
		for tile in other.get('touched',[]):
			if not tile in result.touched:result.touched.append(tile)
	result.compute_ms=(Time.get_ticks_usec()-started)/1000.;result.first_input_us=jobs[0].submitted_us;result.last_input_us=jobs[-1].submitted_us;result.events=jobs.size();return result

func _poll_paint_worker(wait:bool=false)->void:
	if paint_thread!=null and (wait or not paint_thread.is_alive()):
		var result:Dictionary=paint_thread.wait_to_finish();paint_thread=null
		var start=Time.get_ticks_usec();Config.PaintLayers.upload_touched(result.active,result.touched)
		if is_instance_valid(character):Config.PaintLayers.bind_material(character.get_meta('anatomy').body.material_override,config.paint_layers)
		_record_paint_frame(result,(Time.get_ticks_usec()-start)/1000.)
		if paint_worker_samples.size()>120:paint_worker_samples.pop_front()
	if paint_thread==null and not paint_jobs.is_empty():
		var jobs=paint_jobs;paint_jobs=[];paint_thread=Thread.new()
		paint_thread.start(_paint_worker.bind(config.paint_layers.duplicate(true),_paint_surface_arrays(),jobs))
		if not paint_pump_active:_pump_paint_worker()
	if paint_commit_pending and paint_thread==null and paint_jobs.is_empty():
		paint_commit_pending=false;Config.PaintLayers.commit(config.paint_layers)
		if is_instance_valid(character):_refresh_paint_material()

func _pump_paint_worker()->void:
	paint_pump_active=true
	while paint_thread!=null or not paint_jobs.is_empty():
		await get_tree().process_frame
		_poll_paint_worker()
	paint_pump_active=false

func _record_paint_frame(result:Dictionary,commit_ms:float)->void:
	await RenderingServer.frame_post_draw
	paint_worker_samples.append({'worker_ms':result.compute_ms,'commit_ms':commit_ms,'events':result.events,'oldest_event_to_draw_ms':(Time.get_ticks_usec()-result.first_input_us)/1000.,'newest_event_to_draw_ms':(Time.get_ticks_usec()-result.last_input_us)/1000.})

func _finish_paint_work()->void:
	_flush_paint_samples()
	_commit_gpu_paint()
	while paint_thread!=null or not paint_jobs.is_empty():_poll_paint_worker(true)
	if paint_commit_pending:_poll_paint_worker()

func _commit_gpu_after_frame()->void:
	_flush_paint_samples()
	var expected_gpu=paint_gpu
	await RenderingServer.frame_post_draw
	if not paint_dragging and is_instance_valid(expected_gpu) and paint_gpu==expected_gpu:_commit_gpu_paint()

func _commit_gpu_paint()->void:
	if not is_instance_valid(paint_gpu) or paint_gpu_committing:return
	if paint_gpu_layer<0 or paint_gpu_layer>=config.paint_layers.layers.size() or paint_gpu_layer>=Config.PaintLayers.layer_images.size():
		paint_gpu.queue_free();paint_gpu=null;paint_gpu_layer=-1;paint_gpu_committing=false;Config.PaintLayers.signature='';Config.PaintLayers.sync(config.paint_layers);return
	paint_gpu_committing=true
	if paint_gpu.cleanup_queued:RenderingServer.force_draw(false)
	var images=paint_gpu.read_images()
	if paint_gpu.replace_layer:Config.PaintLayers.layer_images[paint_gpu_layer]={}
	for tile in images:Config.PaintLayers.layer_images[paint_gpu_layer][tile]=images[tile]
	Config.PaintLayers.mark_dirty(paint_gpu_layer,images.keys())
	if paint_gpu.replace_layer:Config.PaintLayers.rebuild_pool()
	else:Config.PaintLayers.upload_touched(paint_gpu_layer,images.keys())
	Config.PaintLayers.commit(config.paint_layers)
	if is_instance_valid(character):
		var material=character.get_meta('anatomy').body.material_override;paint_gpu.clear_binding(material);Config.PaintLayers.bind_material(material,config.paint_layers)
	paint_gpu.queue_free();paint_gpu=null;paint_gpu_layer=-1;paint_gpu_committing=false

func _gpu_paint_frame(submitted:int,dispatch_ms:float)->void:
	await RenderingServer.frame_post_draw
	paint_gpu_feedback.append({'dispatch_ms':dispatch_ms,'event_to_draw_ms':(Time.get_ticks_usec()-submitted)/1000.})
	if paint_gpu_feedback.size()>240:paint_gpu_feedback.pop_front()

func _paint_on_gpu(info:Dictionary,hit:Dictionary,brush:Dictionary)->bool:
	# Do not fork a GPU snapshot while a CPU fallback still owns pending layer updates.
	if paint_thread!=null or not paint_jobs.is_empty():return false
	if not brush.get('pattern','Circle') in ['Circle','Square']:return false
	if not is_instance_valid(paint_gpu):
		paint_gpu=load('res://character_lab/scripts/markings/gpu_paint_tiles.gd').new();paint_gpu_layer=config.paint_layers.active;paint_gpu.initial_images={} if brush.get('replace_layer',false) else Config.PaintLayers.layer_images[paint_gpu_layer].duplicate();paint_gpu.replace_layer=bool(brush.get('replace_layer',false));add_child(paint_gpu)
		Config.PaintLayers.bind_material(info.body.material_override,config.paint_layers)
	var submitted=Time.get_ticks_usec();var result=paint_gpu.stamp(_paint_surface_arrays(),hit.position,hit.normal,brush)
	if result.get('needs_commit',false):
		_commit_gpu_paint();return false # Very broad/multi-chart strokes retain the CPU path.
	if brush.get('mirror',false):
		var point:Vector3=hit.position;point.x=-point.x;var normal:Vector3=hit.normal;normal.x=-normal.x;var other=brush.duplicate();other.mirrored=true;other.rotation=-float(other.get('rotation',0.))
		if other.has('previous_point'):other.previous_point.x=-other.previous_point.x
		if other.has('path'):
			other.path=other.path.duplicate()
			for i in other.path.size():other.path[i].x=-other.path[i].x
		var mirrored=paint_gpu.stamp(_paint_surface_arrays(),point,normal,other)
		if mirrored.get('needs_commit',false):_commit_gpu_paint();return false
	paint_gpu.bind(info.body.material_override,paint_gpu_layer)
	_gpu_paint_frame(submitted,result.dispatch_ms);metrics_label.text='GPU paint • %.1f ms dispatch • no pixel readback during stroke' % result.dispatch_ms
	return true

func _paint_sample(screen:Vector2)->void:
	var hit=_paint_pick(screen);sculpt_hit=hit
	if hit.is_empty():paint_previous_point=null;return
	var info=character.get_meta('anatomy');var brush=paint_brush.duplicate();brush.mirror=config.paint_layers.get('mirror',true);brush.side_clip=_paint_side_clip();brush.geometry_revision=hash([info.body.mesh.get_rid().get_id(),info.get('sculpt_revision',0),dense_skin_generation])
	var layer=config.paint_layers.layers[config.paint_layers.active]
	if paint_stamp_only and not paint_brush.erase and not paint_brush.mirror and layer.tiles.is_empty():layer.placement=Config.PaintLayers.placement(_paint_surface_arrays(),hit,paint_brush);layer.placement.surface='dense' if dense_skin_display!=null else 'coarse'
	if paint_previous_point!=null and not paint_stamp_only and hit.position.distance_to(paint_previous_point)<maxf(.003,float(brush.radius)*1.5) and hit.normal.dot(paint_previous_normal)>.45:brush.previous_point=paint_previous_point
	brush.scar=layer.kind=='Scar';brush.stroke_distance=scar_stroke_distance
	if brush.has('previous_point'):scar_stroke_distance+=hit.position.distance_to(brush.previous_point)
	paint_previous_point=hit.position;paint_previous_normal=hit.normal
	brush.color=Color(str(layer.get('brush_color','#24303b')));brush.scar_palette=bool(layer.get('scar_palette',false))
	paint_pending_samples.append({'hit':hit,'brush':brush,'submitted_us':Time.get_ticks_usec()})
	if paint_pending_samples.size()==1:call_deferred('_flush_paint_samples')
	if paint_pending_samples.size()>=24:_flush_paint_samples()

func _flush_paint_samples()->void:
	if paint_pending_samples.is_empty():return
	var samples=paint_pending_samples;paint_pending_samples=[]
	if not is_instance_valid(character) or config.paint_layers.layers.is_empty():return
	var groups:Array=[];var group:Array=[]
	for sample in samples:
		if not group.is_empty() and (not sample.brush.has('previous_point') or sample.hit.normal.dot(group[0].hit.normal)<.85):groups.append(group);group=[]
		group.append(sample)
	if not group.is_empty():groups.append(group)
	for span in groups:
		var brush:Dictionary=span[0].brush.duplicate();var path:Array=[brush.get('previous_point',span[0].hit.position)]
		for sample in span:path.append(sample.hit.position)
		brush.path=path;brush.previous_point=path[0]
		if _paint_on_gpu(character.get_meta('anatomy'),span[-1].hit,brush):continue
		for sample in span:paint_jobs.append(sample)
	_poll_paint_worker()

func _make_text_stamp(layer:Dictionary,text_:String,ink:Color)->void:
	text_=text_.strip_edges().substr(0,128)
	if text_.is_empty():_status('Enter text before generating an image.');return
	if not _commit_tool_edits():return
	var target_config=config
	var viewport=SubViewport.new();viewport.size=Vector2i(2048,512);viewport.transparent_bg=true;viewport.render_target_update_mode=SubViewport.UPDATE_ONCE;add_child(viewport)
	var font=ThemeDB.fallback_font;var measured=font.get_string_size(text_,HORIZONTAL_ALIGNMENT_LEFT,-1,256)
	var font_size=clampi(floori(256.*minf(1.,1984./maxf(measured.x,1.))),12,256)
	var label=Label.new();label.text=text_;label.position=Vector2(32,16);label.size=Vector2(1984,480);label.horizontal_alignment=HORIZONTAL_ALIGNMENT_CENTER;label.vertical_alignment=VERTICAL_ALIGNMENT_CENTER;label.add_theme_font_override('font',font);label.add_theme_font_size_override('font_size',font_size);label.add_theme_color_override('font_color',ink);viewport.add_child(label)
	await RenderingServer.frame_post_draw
	var image=viewport.get_texture().get_image();viewport.queue_free()
	if not is_same(config,target_config):return
	var active=int(config.paint_layers.active)
	if active<0 or active>=config.paint_layers.layers.size() or not is_same(config.paint_layers.layers[active],layer):return
	image.convert(Image.FORMAT_RGBA8);_push_history();layer.kind='Image';layer.color='#ffffff';layer.image=Marshalls.raw_to_base64(image.save_png_to_buffer());layer.text_source=text_;layer.text_color='#'+ink.to_html(true)
	paint_stamp_only=true;tool_interaction='Paint';_image_transform_changed();_show_category('Paint / Scars');_status('Text image ready: hover to preview, click skin to place.')

func _commit_tool_edits(finish_hair:bool=true)->bool:
	if clothing_editor!=null:
		var commit=clothing_editor.finish_now()
		if not commit.get("ok",false):_status(str(commit.get("error","Garment artwork commit failed.")));return false
	if not _complete_preview_authoring():return false
	if _transition_resources_pending(finish_hair):_status('Editor resources are still updating; this action has not run. Retry when ready.');return false
	hair_mesh_dragging=false
	viewport_gesture="";viewport_gesture_button=MOUSE_BUTTON_NONE;viewport_tool_paused=false
	if finish_hair:_finish_lash_mesh(true)
	call_deferred("_refresh_brush_hover")
	_finish_accessory_mesh(true)
	_finish_groom_sculpt_state()
	if _transition_resources_pending(finish_hair):_status('Editor resources are still updating; this action has not run. Retry when ready.');return false
	if finish_hair:_finish_beard_mesh(true)
	_commit_image_transform()
	if finish_hair:_finish_hair_shape(true)
	hair_mesh_dragging=false
	_finish_paint_work()
	if paint_placement_dirty:paint_placement_dirty=false;_redraw_paint_placement()
	if paint_dragging:
		paint_dragging=false;Config.PaintLayers.commit(config.paint_layers);_refresh_paint_material()
	if sculpt_dragging:
		sculpt_dragging=false;_finish_sculpt_stroke()
	if guide_drag_point>=0:
		guide_drag_point=-1;guide_dirty=false;_apply_guide_target()

	return true

func _transition_resources_pending(finish_hair:bool=true)->bool:
	if accessory_thread!=null or not accessory_pending.is_empty():return true
	if paint_thread!=null or not paint_jobs.is_empty() or paint_gpu_committing:return true
	if finish_hair and (lash_thread!=null or beard_thread!=null or hair_shape_thread!=null or not lash_pending.is_empty() or not beard_pending.is_empty() or not hair_shape_pending.is_empty()):return true
	return false

func _transition_work_pending()->bool:
	if applying or dirty or preview_active or preview_thread!=null or shape_finalize_thread!=null:return true
	if dense_skin_thread!=null or dense_skin_request_pending or sculpt_refine_thread!=null or groom_expression_thread!=null:return true
	if hair_mesh_dragging or sculpt_dragging or paint_dragging:return true
	if accessory_manager!=null and (accessory_manager.thread!=null or not accessory_manager.pending.is_empty()):return true
	return _transition_resources_pending()

func _cancel_shape_transition(message:String='')->void:
	var had_action=not pending_shape_transition.is_empty() or shape_transition_running
	pending_shape_transition={};shape_transition_serial+=1
	if had_action and not message.is_empty():_status(message)

func _invalidate_shape_transitions(message:String)->void:
	shape_transition_context+=1;pending_clothing_rebind={};_cancel_shape_transition(message)

func _transition_identity_current(action:Dictionary)->bool:
	return int(action.get('context',-1))==shape_transition_context and int(action.get('character',0))==(character.get_instance_id() if is_instance_valid(character) else 0) and is_same(action.get('config_ref',{}),config)

func _request_shape_transition(action:Dictionary)->void:
	if str(action.get("kind",""))=="category" and GroomFeatures.removed_category(str(action.get("group",""))):
		_status("Scalp hair and facial hair options have been removed.");return
	# A fresh explicit request is the only same-revision retry after failure.
	if shape_finalize_error_revision==preview_revision:
		shape_finalize_error_revision=-1;shape_finalize_error='';shape_finalize_revision=-1
		if preview_active:dirty=true;dirty_time=.3
	var replaced=not pending_shape_transition.is_empty() or shape_transition_running
	shape_transition_serial+=1
	# Shallow outer copy deliberately retains an image target's Dictionary identity.
	var captured=action.duplicate();captured.serial=shape_transition_serial;captured.context=shape_transition_context;captured.character=character.get_instance_id() if is_instance_valid(character) else 0;captured.config_ref=config
	pending_shape_transition=captured
	if shape_transition_running or _transition_work_pending():_status(('Previous pending action replaced. ' if replaced else '')+'Action queued until updates finish; Esc cancels.')
	_poll_shape_transition()

func _poll_shape_transition()->void:
	if shape_transition_running:return
	if pending_shape_transition.is_empty():
		# Internal full-rebuild rebind never replaces an explicit queued action.
		if pending_clothing_rebind.is_empty():return
		if category!='Clothing Paint' or not _transition_identity_current(pending_clothing_rebind):pending_clothing_rebind={};return
		if _transition_work_pending():return
		var rebind=pending_clothing_rebind;pending_clothing_rebind={};_apply_clothing_art_action(rebind);return
	if not _transition_identity_current(pending_shape_transition):_cancel_shape_transition('Pending action cancelled: character context changed.');return
	# This may enqueue a beard refresh; the ordinary frame poll drains it.
	if not hair_mesh_dragging:_finish_groom_sculpt_state()
	if _transition_work_pending():return
	var action=pending_shape_transition;pending_shape_transition={};active_shape_transition=action;shape_transition_running=true
	shape_transition_dispatches+=1
	match str(action.kind):
		'file':_apply_file_action(action)
		'export':await _apply_export_action(action)
		'category':_apply_category(str(action.group))
		'clothing_art':_apply_clothing_art_action(action)
		'tool':
			if _commit_tool_edits():
				var previous=tool_interaction;var requested=str(action.mode);var group='Sculpt' if requested=='Sculpt' else 'Paint / Scars' if requested=='Paint' else category
				tool_interaction=requested;_apply_category(group)
				if category!=group:tool_interaction=previous
	active_shape_transition={};shape_transition_running=false

func _export_transition_ticket(action:Dictionary)->Dictionary:
	# Full sculpt preparation may have replaced the same context synchronously.
	# Capture only after that preflight, before any asynchronous export stage.
	return {'serial':shape_transition_serial,'context':shape_transition_context,'character':character.get_instance_id(),'revision':preview_revision,'config_hash':hash(config),'config_ref':config}

func _export_transition_current(ticket:Dictionary)->bool:
	return _transition_identity_current(ticket) and int(ticket.serial)==shape_transition_serial and int(ticket.revision)==preview_revision and int(ticket.config_hash)==hash(config) and not dirty and not preview_active and preview_thread==null and shape_finalize_thread==null

func _restore_export_tier(ticket:Dictionary,previous:int,quality_key:int)->void:
	if not _transition_identity_current(ticket):return
	var same_preference=quality_key==hash([config.hair.get('quality'),config.hair.get('lod_mode')])
	var before=active_groom_tier
	_switch_groom_tier(previous if same_preference and _export_transition_current(ticket) else _desired_groom_tier())
	if accessory_manager!=null and active_groom_tier!=before:accessory_manager.hair_changed()

func _requeue_export_action(action:Dictionary)->void:
	_request_shape_transition({'kind':'export','path':action.path,'format':action.format})

func _retry_changed_export(action:Dictionary,ticket:Dictionary)->void:
	# A newer explicit action/Escape/context replacement wins. Only same-intent
	# scalar/material edits requeue export against the latest coherent character.
	if _transition_identity_current(ticket) and int(ticket.serial)==shape_transition_serial:
		_requeue_export_action(action);_status('Character changed during export preparation; export queued for the latest state.')

func _complete_preview_authoring()->bool:
	if not is_instance_valid(character):return true
	# A completed full rebuild clears preview state, but its drag revision
	# counters are deliberately retained. Do not solve it again on tool entry.
	# Queued edits or any pending preview/finalizer cannot use this no-op path.
	if latest_preview_result.is_empty() and not dirty and not preview_active and not applying and preview_thread==null and shape_finalize_thread==null:return true
	# A live worker may need main/render-thread resource service. Never block
	# that service with wait_to_finish during a synchronous tool transition.
	if (preview_thread!=null and preview_thread.is_alive()) or (shape_finalize_thread!=null and shape_finalize_thread.is_alive()):
		_status('Shape is still updating; this action has not run. Retry when ready.');return false
	if shape_finalize_thread!=null:_poll_shape_finalize()
	if preview_thread!=null:_finish_shape_preview(true)
	if not latest_preview_result.get('partial_body_authoring',false) and preview_applied_revision==preview_revision:return true
	shape_finalizer.cancel();shape_finalize_epoch+=1
	var info:Dictionary=character.get_meta('anatomy');var visible:PackedInt32Array=_body_visible_indices()
	# This is an explicit transition barrier, not a drag update. Creating a new
	# worker and immediately joining it can deadlock resource work which needs
	# the main/render loop; prepare synchronously, then use the same commit path.
	preview_worker_revision=preview_revision
	var completed=_compute_shape_preview(_anatomy_values(),dense_skin_enabled,_dense_detail_layers(),visible,preview_attachment_snapshot,dense_skin_display.shape_snapshot() if dense_skin_display!=null else {},latest_preview_result,preview_mesh_quality,true,_body_strict_visibility())
	if completed.is_empty():return false
	_finish_shape_preview(true,completed)
	return not latest_preview_result.get('partial_body_authoring',false) and preview_applied_revision==preview_revision

func _redraw_paint_placement()->void:
	if config.paint_layers.layers.is_empty():return
	var layer=config.paint_layers.layers[config.paint_layers.active]
	if not layer.has('placement'):return
	if layer.kind=='Image':_redraw_image_gpu();return
	if layer.placement.get('surface','coarse')=='dense' and dense_skin_display==null:_status('Preparing detailed skin; placement unchanged.');return
	var start=Time.get_ticks_usec();var info=character.get_meta('anatomy');var result=Config.PaintLayers.redraw_placement(config.paint_layers,_paint_surface_arrays() if layer.placement.get('surface','coarse')=='dense' else info.arrays);Config.PaintLayers.bind_material(info.body.material_override,config.paint_layers)
	metrics_label.text='Design placement • %d pixels • %.1f ms • mesh unchanged' % [result.pixels,(Time.get_ticks_usec()-start)/1000.]

func _capture_paint_design()->void:
	if config.paint_layers.layers.is_empty():return
	var active=int(config.paint_layers.active);var layer=config.paint_layers.layers[active]
	if layer.tiles.is_empty():return
	if not _commit_tool_edits():return
	var info=character.get_meta('anatomy');var capture_arrays=_paint_surface_arrays();var capture_signature=hash(JSON.stringify(config.paint_layers));var capture_mesh=info.body.mesh.get_rid();var capture_dense_generation=dense_skin_generation;Config.PaintLayers.sync(config.paint_layers)
	var viewport=SubViewport.new();viewport.size=Vector2i(1024,1024);viewport.transparent_bg=true;viewport.own_world_3d=true;viewport.render_target_update_mode=SubViewport.UPDATE_ALWAYS;add_child(viewport)
	var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,capture_arrays);var node=MeshInstance3D.new();node.mesh=mesh;viewport.add_child(node)
	var material=ShaderMaterial.new();material.shader=load('res://character_lab/scripts/markings/paint_capture.gdshader');material.set_shader_parameter('paint_pool',Config.PaintLayers.color_texture);material.set_shader_parameter('paint_lookup',Config.PaintLayers.pool_lookup);material.set_shader_parameter('selected_layer',active);node.material_override=material
	var view_camera=Camera3D.new();view_camera.projection=Camera3D.PROJECTION_ORTHOGONAL;view_camera.size=maxf(.12,2.*distance*tan(deg_to_rad(camera.fov*.5)));view_camera.transform=camera.global_transform;viewport.add_child(view_camera)
	await get_tree().process_frame;await RenderingServer.frame_post_draw
	var image=viewport.get_texture().get_image();var used=image.get_used_rect()
	if used.size.x<2 or used.size.y<2:viewport.queue_free();_status('Rotate the view until the selected design is visible.');return
	var center=Vector2(used.get_center());var bvh=load('res://character_lab/scripts/surface_query.gd').for_arrays(capture_arrays,hash([info.body.mesh.get_rid().get_id(),dense_skin_generation]));var hit=bvh.intersect_ray(view_camera.project_ray_origin(center),view_camera.project_ray_normal(center))
	var radius=maxf(used.size.x,used.size.y)/1024.*view_camera.size*.55
	if hit.is_empty() or radius>.12:viewport.queue_free();_status('Use a separate layer for a local design up to 24 cm; distant/wrapping paint stays freehand.');return
	var basis=Config.GroomGuides.frame(hit.normal);view_camera.transform=Transform3D(basis,hit.position+hit.normal*.5);view_camera.size=maxf(.002,radius*2.)
	await get_tree().process_frame;await RenderingServer.frame_post_draw
	image=viewport.get_texture().get_image();image.convert(Image.FORMAT_RGBA8);viewport.queue_free()
	if image.is_invisible():_status('Could not capture this surface projection. Original paint is unchanged.');return
	if hash(JSON.stringify(config.paint_layers))!=capture_signature or character.get_meta('anatomy').body.mesh.get_rid()!=capture_mesh or dense_skin_generation!=capture_dense_generation:
		_status('Design or body changed during capture; try again. Original paint is unchanged.');return
	_push_history();var brush={'radius':radius,'rotation':0.,'hardness':.5,'strength':1.,'pattern':'Square','image':image};layer.placement=Config.PaintLayers.placement(capture_arrays,hit,brush);layer.placement.surface='dense' if dense_skin_display!=null else 'coarse';_show_category('Paint / Scars');_status('Movable design captured. Original pixels stay unchanged until you transform it; Undo restores the freehand layer.')

func _invalidate_dense_skin(keep_display:bool=false)->void:
	dense_skin_job.cancel()
	dense_skin_generation+=1;dense_skin_request_pending=false
	if not keep_display and dense_skin_display!=null:dense_skin_display.clear();dense_skin_display=null

func _request_dense_skin()->void:
	if not dense_skin_enabled or not is_instance_valid(character):return
	if dense_skin_thread!=null:dense_skin_job.cancel();dense_skin_request_pending=true;return
	var info=character.get_meta('anatomy');var body=info.body;var names=[]
	for i in body.mesh.get_blend_shape_count():names.append(body.mesh.get_blend_shape_name(i))
	if names.size()!=52:return
	dense_skin_request_pending=false
	var snapshot={'cancel_ticket':dense_skin_job.ticket(),'arrays':info.arrays,'shapes':body.get_meta('expression_arrays'),'normal_map':anatomy_api.metadata.meshes.Body.normal_vertex_map,'visible_indices':_body_visible_indices(),'strict_visibility':_body_strict_visibility(),'names':names,'material':body.mesh.surface_get_material(0),'generation':dense_skin_generation,'detail':_dense_detail_layers(),'quality':preview_mesh_quality}
	dense_skin_thread=Thread.new();dense_skin_thread.start(_build_dense_skin.bind(snapshot))

func _build_dense_skin(snapshot:Dictionary)->Dictionary:
	return dense_skin_job.prepare(snapshot)

func _poll_dense_skin()->void:
	if dense_skin_thread!=null and not dense_skin_thread.is_alive():
		var result=dense_skin_thread.wait_to_finish();dense_skin_thread=null
		if not result.get('cancelled',false) and result.generation==dense_skin_generation and int(result.get('quality',4))==preview_mesh_quality and not sculpt_dragging and is_instance_valid(character):
			if dense_skin_display!=null:dense_skin_display.clear()
			dense_skin_display=load('res://character_lab/scripts/sculpt/dense_display.gd').new();dense_skin_display.install(character.get_meta('anatomy').body,result);dense_skin_display.set_editing(category in ['Sculpt','Paint / Scars','Clothing Paint']);_refresh_clothing()
			if Prosthesis.enabled(config):Prosthesis.refresh(character,config,dense_skin_display.arrays[Mesh.ARRAY_VERTEX])
			_update_mesh_quality_label()
			call_deferred("_refresh_brush_hover")
			metrics_label.text="%d visible triangles • Dense skin" % _count_triangles(character)
		elif dense_skin_enabled and not dirty:dense_skin_request_pending=true
	# A canceled worker can finish during the next stroke. Keep its replacement
	# pending until release, even when there is no longer a thread to poll.
	if dense_skin_request_pending and dense_skin_thread==null and not sculpt_dragging and not dirty and not preview_active:
		dense_skin_request_pending=false;_request_dense_skin()

func _finish_dense_skin_export()->void:
	var refresh=dense_skin_request_pending
	if dense_skin_thread!=null:
		var result=dense_skin_thread.wait_to_finish();dense_skin_thread=null
		if not result.get('cancelled',false) and result.generation==dense_skin_generation and int(result.get('quality',4))==preview_mesh_quality:
			if dense_skin_display!=null:dense_skin_display.clear()
			dense_skin_display=load('res://character_lab/scripts/sculpt/dense_display.gd').new();dense_skin_display.install(character.get_meta('anatomy').body,result);dense_skin_display.set_editing(category in ['Sculpt','Paint / Scars','Clothing Paint']);_refresh_clothing();dense_skin_request_pending=false;refresh=false
		else:refresh=true
	if dense_skin_display==null or refresh:
		_request_dense_skin()
		if dense_skin_thread!=null:_finish_dense_skin_export()

func _dense_detail_layers(copy_values:bool=true)->Dictionary:
	var detail={'version':1,'active':config.sculpt_layers.active,'layers':[]}
	for layer in config.sculpt_layers.layers:detail.layers.append({'name':layer.name,'enabled':layer.enabled,'opacity':layer.opacity,'deltas':layer.get('fine_deltas',{}).duplicate(true) if copy_values else layer.get('fine_deltas',{})})
	return detail

func _sculpt_dense_sample(hit:Dictionary,movement:Vector3)->void:
	var started=Time.get_ticks_usec();var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');var display=dense_skin_display
	var settings=_active_sculpt_settings();settings._covered_welds=display.covered_welds
	var detail=_dense_detail_layers(false);display.ensure_authoring_field(detail)
	var start:Vector3=hit.position-movement if movement.length()<float(settings.radius)*2. else hit.position
	settings._stroke_from=start;settings._candidates=display.spatial.nearby((start+hit.position)*.5,float(settings.radius)+start.distance_to(hit.position)*.5).keys()
	var result=K.stroke(detail,display.fine_base_vertices,display.fine_base_normals,display.arrays[Mesh.ARRAY_VERTEX],display.arrays[Mesh.ARRAY_NORMAL],hit.position,hit.normal,settings,movement)
	if not result.ok:_status(result.error);return
	for i in config.sculpt_layers.layers.size():config.sculpt_layers.layers[i].fine_deltas=result.data.layers[i].deltas
	var normals=K.update_normals(result.vertices,display.arrays[Mesh.ARRAY_NORMAL],result.changed_welds);display.update_fine(result.vertices,normals,result.changed_welds)
	dense_skin_generation+=1;dense_fine_dirty=true
	var info=character.get_meta('anatomy');info.sculpt_export_dirty=true;info.sculpt_revision=int(info.get('sculpt_revision',0))+1;character.set_meta('anatomy',info)
	sculpt_last_sample=Time.get_ticks_msec();metrics_label.text='Dense sculpt • %d surface vertices • %.1f ms' % [result.affected,(Time.get_ticks_usec()-started)/1000.]

func _mirror_dense_layer(layer:Dictionary,left:bool)->void:
	if dense_skin_display==null or layer.get('fine_deltas',{}).is_empty():return
	var fine={'deltas':layer.fine_deltas};load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd').mirror_layer(fine,dense_skin_display.fine_base_normals,left);layer.fine_deltas=fine.deltas

func _paint_surface_arrays()->Array:
	return dense_skin_display.paint_arrays() if dense_skin_display!=null else character.get_meta('anatomy').arrays

func _prepare_paint_picking()->void:
	if not is_instance_valid(character):return
	var info=character.get_meta('anatomy')
	var revision=hash([info.body.mesh.get_rid().get_id(),info.get('sculpt_revision',0),dense_skin_generation,preview_mesh_quality])
	if paint_pick_query!=null and paint_pick_revision==revision:return
	paint_pick_arrays=_paint_surface_arrays();paint_pick_revision=revision;paint_pick_signature=-1
	# Keep a direct reference so unrelated accessory BVH cache eviction cannot
	# rebuild a 106K-triangle paint surface in the middle of the same stroke.
	paint_pick_query=load('res://character_lab/scripts/surface_query.gd').for_arrays(paint_pick_arrays,revision)

func _paint_pick(screen:Vector2)->Dictionary:
	_prepare_paint_picking()
	if paint_pick_query==null:return {}
	var signature_=hash([paint_pick_revision,screen,camera.global_transform,camera.projection,camera.fov,camera.size])
	if signature_==paint_pick_signature:return paint_pick_hit
	paint_pick_signature=signature_
	var hit:Dictionary=paint_pick_query.intersect_ray(camera.project_ray_origin(screen),camera.project_ray_normal(screen))
	if not hit.is_empty():
		if Prosthesis.hidden_point(character,hit.position):hit={}
		else:
			# TriangleMesh supplies the same face ordinal as the selected topology;
			# retain interpolated skin normals for brush orientation at UV seams.
			var indices:PackedInt32Array=paint_pick_arrays[Mesh.ARRAY_INDEX];var at=int(hit.face_index)*3
			if at>=0 and at+2<indices.size():
				var vertices:PackedVector3Array=paint_pick_arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=paint_pick_arrays[Mesh.ARRAY_NORMAL]
				var a=int(indices[at]);var b=int(indices[at+1]);var c=int(indices[at+2]);var e0=vertices[b]-vertices[a];var e1=vertices[c]-vertices[a];var q:Vector3=hit.position-vertices[a]
				var d00=e0.dot(e0);var d01=e0.dot(e1);var d11=e1.dot(e1);var denominator=d00*d11-d01*d01
				if absf(denominator)>1.e-20:
					var u=(d11*q.dot(e0)-d01*q.dot(e1))/denominator;var v=(d00*q.dot(e1)-d01*q.dot(e0))/denominator
					hit.normal=(normals[a]*(1.-u-v)+normals[b]*u+normals[c]*v).normalized()
	paint_pick_hit=hit;return hit

func _paint_placement_pick(screen:Vector2,layer:Dictionary)->Dictionary:
	if layer.placement.get('surface','coarse')=='dense':return _sculpt_pick(screen)
	var info=character.get_meta('anatomy');var hit=load('res://character_lab/scripts/surface_query.gd').for_arrays(info.arrays,info.body.mesh.get_rid().get_id()).intersect_ray(camera.project_ray_origin(screen),camera.project_ray_normal(screen))
	if not hit.is_empty() and Prosthesis.hidden_point(character,hit.position):return {}
	return hit

func _compute_shape_preview(values:Dictionary,dense:bool,detail:Dictionary,visible:PackedInt32Array,attachments:Dictionary={},previous_dense:Dictionary={},previous_shape:Dictionary={},quality:int=4,force_full:bool=false,strict_visibility:bool=false)->Dictionary:
	var attachment_indices:Dictionary=attachments.get('dense_dependencies',{})
	if not attachments.has('dense_dependencies'):
		for record in attachments.get('records',[]):
			if record.field=='dense':
				for index in record.get('dependencies',{}):attachment_indices[int(index)]=true
				for index in record.get('projection_dependencies',{}):attachment_indices[int(index)]=true
	var coarse_attachments:Dictionary=attachments.get('coarse_dependencies',{}).duplicate()
	for record in attachments.get('records',[]):
		if record.field=='coarse':
			for index in record.get('dependencies',{}):coarse_attachments[int(index)]=true
		for index in record.get('stable_dependencies',{}):coarse_attachments[int(index)]=true
	var evaluation={} if force_full or not dense or quality>=2 else load('res://character_lab/scripts/anatomy/preview_evaluation.gd').support_plan(anatomy_api,previous_dense,attachment_indices,detail,values,coarse_attachments)
	var result=anatomy_api.compute_preview(values,previous_shape,quality,evaluation)
	if dense:
		var started=Time.get_ticks_usec();var refiner=load('res://character_lab/scripts/sculpt/dense_refiner.gd')
		var snapshot={'coarse_changes':result.get('surface_changes',{}).get('Body',{}),'preview_evaluation':evaluation,'attachment_indices':attachment_indices,'arrays':result.surfaces.Body,'shapes':[],'normal_map':anatomy_api.metadata.meshes.Body.normal_vertex_map,'visible_indices':visible,'strict_visibility':strict_visibility,'names':[],'material':null,'detail':detail,'quality':quality}
		if not previous_dense.is_empty() and previous_dense.coarse_normals.size()==result.surfaces.Body[Mesh.ARRAY_NORMAL].size() and previous_dense.detail_hash==hash(detail) and int(previous_dense.get('quality',4))==quality:result.dense=refiner.update(snapshot,previous_dense)
		else:result.dense=refiner.build(snapshot)
		result.dense_compute_ms=(Time.get_ticks_usec()-started)/1000.;result.coarse_compute_ms=result.compute_ms;result.compute_ms+=result.dense_compute_ms
	if not attachments.get('records',[]).is_empty():
		var started=Time.get_ticks_usec();var dense_points:PackedVector3Array=result.dense.arrays[Mesh.ARRAY_VERTEX] if result.has('dense') else load('res://character_lab/scripts/sculpt/dense_surface.gd').evaluate(result.surfaces.Body[Mesh.ARRAY_VERTEX])
		result.live_attachments=LiveAttachments.prepare(attachments,result.surfaces.Body[Mesh.ARRAY_VERTEX],dense_points)
		result.compute_ms+=(Time.get_ticks_usec()-started)/1000.
	if result.has('dense'):result.dense.skip_attachment_fit=true
	return result

func _hair_mesh_panel()->void:
	animation_enabled=false;pose_name='A-pose'
	if is_instance_valid(character):anatomy_api.animate(character,0.,'A-pose',{})
	if not config.get('hair_mesh_layers',{}).get('enabled',false):
		_label('Choose an editable hairstyle preset with shape, length, coverage and material properties.')
		_button(parameter_box,'Use preset-mesh hair',func():
			_push_history();config.hair_mesh_layers=HairMeshes.defaults();config.hair_mesh_layers.enabled=true
			var preset='Long' if config.hair.style=='Long' else 'Cropped';config.hair_mesh_layers.layers=[HairMeshes.layer(preset)];config.hair_mesh_layers.layers[0].color=config.hair.get('color','#513524');_apply_groom_only();_show_category(category))
		_label('Existing styles remain unchanged until you switch. Old guide edits are retained in the save but are not converted into mesh strokes.',14);return
	var settings=config.hair_mesh_layers
	if settings.layers.is_empty():
		_label('No hairstyle selected.')
		_button(parameter_box,'Choose hairstyle',func():_push_history();settings.layers=[HairMeshes.layer('Cropped')];settings.active=0;_replace_hair_mesh_layer(0);_show_category(category));return
	if settings.layers.size()>1:
		_label('Saved hairstyle components',14)
		var picker=OptionButton.new();parameter_box.add_child(picker)
		for item in settings.layers:picker.add_icon_item(load('res://character_lab/scripts/ui/option_diagrams.gd').icon(str(item.preset),'Hair'),item.name)
		picker.select(settings.active);picker.item_selected.connect(func(i):settings.active=i;_show_category(category))
	var layer=settings.layers[settings.active];var index=int(settings.active)
	for field in ['curl','part','hairline']+HairMeshes.Designs.fields():
		if not layer.has(field):layer[field]=0.
	var visible=CheckButton.new();visible.text='Hairstyle visible';visible.button_pressed=layer.enabled;parameter_box.add_child(visible);visible.toggled.connect(func(value):_push_history();layer.enabled=value;_replace_hair_mesh_layer(index))
	var preset=OptionButton.new();parameter_box.add_child(preset)
	var preset_names=HairMeshes.PRESETS.filter(func(name_):return not name_ in ['Ponytail','Bun'])
	if not layer.preset in preset_names:preset_names.append(layer.preset) # Retain legacy sculpt topology without advertising folded-sheet constructions.
	for name_ in preset_names:preset.add_icon_item(load('res://character_lab/scripts/ui/option_diagrams.gd').icon(str(name_),'Hair'),name_)
	preset.select(preset_names.find(layer.preset));preset.item_selected.connect(func(i):_push_history();var replacement=HairMeshes.layer(preset_names[i]);replacement.color=layer.color;settings.layers[index]=replacement;_replace_hair_mesh_layer(index);_show_category(category))
	if layer.preset=='Bald':return # No invisible geometry/material properties for an empty hairstyle.
	if category!='Hair Edit':
		_label('Shape and coverage',16)
		var design=HairMeshes.Designs.recipe(layer.preset)
		if design.get('type','')!='rows' and layer.preset!='Bald':
			_hair_mesh_slider('Knot size' if design.get('type','')=='knot' else 'Length',layer,'length',.02,.21 if HairMeshes.asset_for(layer.preset)=='coily' else .65,.001,100.,' cm',true)
		if not str(design.get('cut','')).is_empty():
			_hair_mesh_slider('Side crop',layer,'side_crop',0.,1.,.01,100.,'%',true)
			_hair_mesh_slider('Back crop',layer,'back_crop',0.,1.,.01,100.,'%',true)
			_hair_mesh_slider('Fringe',layer,'fringe',0.,1.,.01,100.,'%',true)
		if design.get('type','')=='cut' and layer.preset in ['Blunt bob','Bowl cut','Mullet','Wolf cut','Shag']:_hair_mesh_slider('Fringe length',layer,'fringe',0.,1.,.01,100.,'%',true)
		if design.get('type','') in ['free','mixed']:_hair_mesh_slider('Tail spread',layer,'tail_spread',-1.,1.,.01,100.,'%',true)
		if HairMeshes.asset_for(layer.preset)=='long' or design.get('type','')=='cut':
			_hair_mesh_slider('Layered ends',layer,'layering',0.,1.,.01,100.,'%',true)
			_hair_mesh_slider('Asymmetric hem',layer,'asymmetry',-1.,1.,.01,100.,'%',true)
		_hair_mesh_slider('Volume',layer,'volume',-1.,1.,.01,100.,'%',true)
		_hair_mesh_slider('Sweep',layer,'sweep',-1.,1.,.01,100.,'%',true)
		_hair_mesh_slider('Curl',layer,'curl',0.,1.,.01,100.,'%',true)
		_hair_mesh_slider('Part position',layer,'part',-1.,1.,.01,100.,'%',true)
		_hair_mesh_slider('Hairline recession',layer,'hairline',0.,1.,.01,100.,'%',true)
		_hair_mesh_slider('Thinning',layer,'thinning',0.,1.,.01,100.,'%',true)
		_label('Surface and color',16)
		_hair_mesh_slider('Roughness',layer,'roughness',.25,1.,.01,100.,'%',true)
		_label('Hair color',14);var color=ColorPickerButton.new();color.custom_minimum_size.y=32;color.color=Color(layer.color);parameter_box.add_child(color);color.pressed.connect(_push_history);color.color_changed.connect(func(value):layer.color='#'+value.to_html(false);_update_hair_mesh_material(index))
		_label('Texture: '+('native-resolution scalp atlas with original fine-fiber clumps' if HairMeshes.asset_for(layer.preset).begins_with('design_') else 'licensed authored strand atlas')+'. Thinning changes coverage; saved brush edits are retained only for compatibility and no longer applied.',14)
	_button(parameter_box,'Remove hairstyle component',func():_push_history();settings.layers.remove_at(index);settings.active=clampi(index,0,maxi(0,settings.layers.size()-1));_apply_groom_only();_show_category(category))

func _hair_mesh_slider(title:String,data:Dictionary,key:String,low:float,high:float,step:float,scale:float,suffix:String,rebuild:bool)->void:
	var label=_label(title+' • '+str(snappedf(float(data[key])*scale,.1))+suffix,14);var slider=HSlider.new();slider.min_value=low;slider.max_value=high;slider.step=step;slider.value=data[key];parameter_box.add_child(slider);slider.size_flags_horizontal=Control.SIZE_EXPAND_FILL
	var state={'dragging':false}
	slider.drag_started.connect(func():state.dragging=true;if rebuild:_push_history())
	slider.drag_ended.connect(func(_changed):state.dragging=false)
	slider.value_changed.connect(func(value):
		if rebuild and not state.dragging:_push_history()
		data[key]=value;label.text=title+' • '+str(snappedf(value*scale,.1))+suffix
		if rebuild:
			if key in ['roughness','thinning']:_update_hair_mesh_material(config.hair_mesh_layers.active)
			else:_request_hair_mesh_layer(config.hair_mesh_layers.active))

func _update_hair_mesh_material(index:int)->void:
	if not is_instance_valid(character):return
	var row=config.hair_mesh_layers.layers[index]
	HairMeshes.update_material(HairMeshes.find(character.get_node_or_null('GeneratedGroom'),index),row)
	for tier in groom_cache:
		if is_instance_valid(groom_cache[tier]):HairMeshes.update_material(HairMeshes.find(groom_cache[tier],index),row)
	groom_context.hair_mesh_layers=config.hair_mesh_layers.duplicate(true)
	last_groom_signature=_groom_dependency_signature(character.get_meta('anatomy'))
	metrics_label.text='Hair material updated • geometry unchanged'

func _request_hair_mesh_layer(index:int)->void:
	if not GroomFeatures.SCALP_HAIR_ENABLED:return
	if dirty or not is_instance_valid(character) or groom_context.is_empty():return
	var row=config.hair_mesh_layers.layers[index].duplicate(true)
	var cfg={'head_bounds':groom_context._anatomy.get('head_bounds',AABB()),'_authored_proxy':groom_api.authored_proxy(HairMeshes.asset_for(row.preset))}
	var source:PackedVector3Array=groom_context._anatomy.get('source_positions',PackedVector3Array())
	hair_shape_pending[index]={'index':index,'row':row,'cfg':cfg,'source':source,'epoch':hair_shape_epoch,'requested':Time.get_ticks_usec()}
	_start_hair_shape()

func _start_hair_shape()->void:
	if not GroomFeatures.SCALP_HAIR_ENABLED:return
	if hair_shape_thread!=null or hair_shape_pending.is_empty() or hair_mesh_dragging:return
	var index=hair_shape_pending.keys()[0];hair_shape_job=hair_shape_pending[index];hair_shape_pending.erase(index)
	hair_shape_thread=Thread.new()
	var error=hair_shape_thread.start(_compute_hair_shape.bind(hair_shape_job))
	if error!=OK:
		hair_shape_thread=null;var data=_compute_hair_shape(hair_shape_job);_install_hair_shape(data,hair_shape_job)

func _compute_hair_shape(job:Dictionary)->Dictionary:
	return HairMeshes.prepare_layer(job.source,job.cfg,job.row)

func _poll_hair_shape()->void:
	if hair_shape_thread!=null and not hair_shape_thread.is_alive():
		var data=hair_shape_thread.wait_to_finish();hair_shape_thread=null
		_install_hair_shape(data,hair_shape_job);hair_shape_job={}
	_start_hair_shape()

func _cancel_hair_shape()->void:
	hair_shape_epoch+=1;hair_shape_pending.clear()

func _finish_hair_shape(apply_result:bool)->void:
	while hair_shape_thread!=null or not hair_shape_pending.is_empty():
		if hair_shape_thread!=null:
			var data=hair_shape_thread.wait_to_finish();hair_shape_thread=null
			if apply_result:_install_hair_shape(data,hair_shape_job)
			hair_shape_job={}
		if not apply_result:hair_shape_pending.clear();return
		_start_hair_shape()

func _install_hair_shape(data:Dictionary,job:Dictionary)->void:
	if data.is_empty() or job.epoch!=hair_shape_epoch or not is_instance_valid(character):return
	var index=int(job.index)
	if index>=config.hair_mesh_layers.layers.size():return
	var row=config.hair_mesh_layers.layers[index]
	if not row.enabled or row.preset!=job.row.preset:return
	# A worker snapshot predating a stroke must not replace its live mesh/deltas.
	if hash(row.deltas)!=hash(job.row.deltas) or hash(row.coverage)!=hash(job.row.coverage):
		_request_hair_mesh_layer(index);return
	var groom=character.get_node_or_null('GeneratedGroom')
	if groom==null:return
	var head=groom.get_node_or_null('HeadGroom')
	if head==null:return
	var start=Time.get_ticks_usec();var old=HairMeshes.find(groom,index)
	preview_attachment_snapshot={}
	var node=HairMeshes.install_prepared(head,index,row,data)
	if old!=null:old.get_parent().remove_child(old);old.free();node.name='HairMeshLayer'+str(index)
	groom_api._bind_recursive(node,groom_context._anatomy.body,groom_context._anatomy.skeleton,'head')
	if dense_skin_display!=null:
		load('res://character_lab/scripts/sculpt/dense_attachments.gd').fit(node,dense_skin_display,true);dense_skin_display.attachments=dense_skin_display.attachments.filter(func(item):return is_instance_valid(item) and item!=node);dense_skin_display.attachments.append(node)
	for tier in groom_cache.keys():
		if int(tier)!=active_groom_tier:
			if is_instance_valid(groom_cache[tier]):groom_cache[tier].free()
			groom_cache.erase(tier)
	groom_context.hair_mesh_layers=config.hair_mesh_layers.duplicate(true);last_groom_signature=_groom_dependency_signature(character.get_meta('anatomy'));hair_shape_applied+=1
	var sample={'index':index,'request_to_install_ms':(Time.get_ticks_usec()-int(job.requested))/1000.,'install_ms':(Time.get_ticks_usec()-start)/1000.,'epoch':hair_shape_epoch};hair_shape_diagnostics.append(sample)
	if hair_shape_diagnostics.size()>120:hair_shape_diagnostics.pop_front()
	RenderingServer.frame_post_draw.connect(func():sample.geometry_to_draw_ms=(Time.get_ticks_usec()-int(job.requested))/1000.,CONNECT_ONE_SHOT)
	metrics_label.text='Hair shape preview • other layers unchanged'
	if accessory_manager!=null:accessory_manager.hair_changed()

func _replace_hair_mesh_layer(index:int)->void:
	if not GroomFeatures.SCALP_HAIR_ENABLED:return
	_finish_hair_shape(true)
	var started=Time.get_ticks_usec();var marks={}
	if not is_instance_valid(character):return
	var groom=character.get_node_or_null('GeneratedGroom')
	if groom==null:_apply_groom_only();return
	var head=groom.get_node_or_null('HeadGroom')
	if head==null:_apply_groom_only();return
	var old=HairMeshes.find(groom,index)
	if old!=null:old.get_parent().remove_child(old);old.free()
	groom_context.hair_mesh_layers=config.hair_mesh_layers.duplicate(true)
	var cfg=groom_api._normalize(groom_context);cfg.only_mesh_layer=index;HairMeshes.build(head,cfg.get('source_positions',PackedVector3Array()),cfg)
	marks.build_ms=(Time.get_ticks_usec()-started)/1000.;var bind_start=Time.get_ticks_usec()
	var node=HairMeshes.find(groom,index)
	if node!=null:
		groom_api._bind_recursive(node,groom_context._anatomy.body,groom_context._anatomy.skeleton,'head')
		marks.bind_ms=(Time.get_ticks_usec()-bind_start)/1000.;var fit_start=Time.get_ticks_usec()
		if dense_skin_display!=null:
			load('res://character_lab/scripts/sculpt/dense_attachments.gd').fit(node,dense_skin_display,true);dense_skin_display.attachments=dense_skin_display.attachments.filter(func(item):return is_instance_valid(item) and item!=node);dense_skin_display.attachments.append(node)
		marks.fit_ms=(Time.get_ticks_usec()-fit_start)/1000.
	var finish_start=Time.get_ticks_usec()
	for tier in groom_cache.keys():
		if int(tier)!=active_groom_tier:
			var cached=groom_cache[tier]
			if is_instance_valid(cached):cached.free()
			groom_cache.erase(tier)
	last_groom_signature=_groom_dependency_signature(character.get_meta('anatomy'));metrics_label.text='Preset-mesh layer updated • body and other layers unchanged'

	marks.finish_ms=(Time.get_ticks_usec()-finish_start)/1000.;marks.total_ms=(Time.get_ticks_usec()-started)/1000.;hair_layer_profiles.append(marks)
	if hair_layer_profiles.size()>120:hair_layer_profiles.pop_front()
	if accessory_manager!=null:accessory_manager.hair_changed()

func _hair_mesh_pick(screen:Vector2)->Dictionary:
	if hair_sculpt_target=="Facial":return _beard_mesh_pick(screen)
	if not config.get('hair_mesh_layers',{}).get('enabled',false) or config.hair_mesh_layers.layers.is_empty():return {}
	var node=HairMeshes.find(character.get_node_or_null('GeneratedGroom'),config.hair_mesh_layers.active)
	if node==null:return {}
	var arrays=node.get_meta('hair_layer_arrays');var rid=node.mesh.get_rid().get_id()
	if not node.has_meta('hair_pick_grid') or node.get_meta('hair_pick_mesh_rid',-1)!=rid:
		var query=load('res://character_lab/scripts/grooming/hair_pick_grid.gd').new();query.initialize(arrays);node.set_meta('hair_pick_grid',query);node.set_meta('hair_pick_mesh_rid',rid)
	var hit:Dictionary=node.get_meta('hair_pick_grid').pick(camera.project_ray_origin(screen),camera.project_ray_normal(screen),arrays);hit.node=node;return hit if hit.has('position') and _tool_hit_allowed(hit,'Hair',bool(config.get('tool_sides',{}).get('Hair symmetrical',true))) else {}

func _hair_mesh_input(event:InputEvent)->bool:
	return false # Removed hair sculpt interface; saved legacy data remains compatible.

func _hair_mesh_sample(hit:Dictionary,movement:Vector3)->void:
	return # Removed hair sculpt interface; saved legacy data remains compatible.

func _mark_groom_sculpt_pending()->void:
	if hair_sculpt_pending:return
	hair_sculpt_pending=true
	for tier in groom_cache.keys():
		if int(tier)!=active_groom_tier:
			if is_instance_valid(groom_cache[tier]):groom_cache[tier].free()
			groom_cache.erase(tier)

func _finish_groom_sculpt_state()->void:
	if not hair_sculpt_pending:return
	hair_sculpt_pending=false
	if not is_instance_valid(character) or groom_context.is_empty():return
	if hair_sculpt_target=='Facial':_request_beard_mesh()
	else:
		groom_context.hair_mesh_layers=config.hair_mesh_layers.duplicate(true)
		last_groom_signature=_groom_dependency_signature(character.get_meta('anatomy'))

func _request_lash_mesh(component:String='lashes')->void:
	if groom_context.is_empty():return
	_update_groom_context(character.get_meta('anatomy'),false)
	var components:Array=lash_pending.get('_eye_components',[]).duplicate()
	if not component in components:components.append(component)
	groom_context.eyelashes=config.get('eyelashes',{}).duplicate(true);groom_context.eyebrows=config.get('eyebrows',{}).duplicate(true)
	lash_pending=groom_context.duplicate(true);lash_pending['_eye_components']=components;_finish_lash_mesh(false)
func _finish_lash_mesh(wait:bool)->void:
	if lash_thread!=null:
		if lash_thread.is_alive() and not wait:return
		var replacement:Node3D=lash_thread.wait_to_finish();lash_thread=null
		if is_instance_valid(character) and groom_cache.has(active_groom_tier) and not dirty:
			var info=character.get_meta('anatomy');character.add_child(replacement);groom_api.bind_to_skeleton(replacement,info.body,info.skeleton)
			preview_attachment_snapshot={}
			var target=groom_cache[active_groom_tier].get_node('HeadGroom')
			var components:Array=replacement.get_meta('eye_components',['lashes']);var names=[]
			if 'lashes' in components:names.append_array(['Eyelashes','EyelidTearFilm'])
			if 'brows' in components:names.append('AuthoredBrows')
			for old_name in names:
				var old=target.find_child(old_name,true,false)
				if old!=null:old.free()
			var source=replacement.get_node('HeadGroom')
			for node in source.get_children():source.remove_child(node);target.add_child(node)
			if dense_skin_display!=null:
				var surviving=[]
				for item in dense_skin_display.attachments:
					if is_instance_valid(item):surviving.append(item)
				for name_ in names:
					var attached=target.get_node_or_null(name_)
					if attached!=null:load('res://character_lab/scripts/sculpt/dense_attachments.gd').fit(attached,dense_skin_display,true);surviving.append(attached)
				dense_skin_display.attachments=surviving
			for tier in groom_cache.keys():
				if tier!=active_groom_tier:groom_cache[tier].free();groom_cache.erase(tier)
			last_groom_signature=_groom_dependency_signature(info);_sync_expression_pose()
		replacement.free()
	if not lash_pending.is_empty():
		var job=lash_pending;lash_pending={};lash_thread=Thread.new()
		if lash_thread.start(load('res://character_lab/scripts/grooming/eyelash_worker.gd').prepare.bind(job))!=OK:lash_thread=null;_status('Eyelash update could not start.')
		elif wait:_finish_lash_mesh(true)
func _cancel_lash_mesh()->void:
	lash_pending={}
	if lash_thread!=null:
		var replacement:Node3D=lash_thread.wait_to_finish();lash_thread=null;replacement.free()

func _request_beard_mesh()->void:
	if not GroomFeatures.FACIAL_HAIR_ENABLED:return
	if groom_context.is_empty():return
	beard_revision+=1;groom_context.side_overrides=config.get('side_overrides',{}).duplicate(true);groom_context.facial_hair=config.facial_hair.duplicate(true);groom_context.beard_sculpt=config.beard_sculpt.duplicate(true);beard_pending=groom_context.duplicate(true)
	beard_pending.hair.quality=['Gameplay','Balanced','Creator'][active_groom_tier]
	_finish_beard_mesh(false)
func _finish_beard_mesh(wait:bool)->void:
	if beard_thread!=null:
		if beard_thread.is_alive() and not wait:return
		var replacement:Node3D=beard_thread.wait_to_finish();beard_thread=null
		if is_instance_valid(character) and groom_cache.has(active_groom_tier):
			var info=character.get_meta('anatomy');character.add_child(replacement);groom_api.bind_to_skeleton(replacement,info.body,info.skeleton)
			preview_attachment_snapshot={}
			var head=groom_cache[active_groom_tier].get_node('HeadGroom');var source=replacement.get_node('HeadGroom')
			for node in head.find_children('*','MeshInstance3D',true,false):
				if str(node.name).begins_with('FacialHair_'):node.free()
			var jaw=head.get_node_or_null('JawGroom')
			if jaw!=null:jaw.free()
			for node in source.get_children():source.remove_child(node);head.add_child(node)
			for tier in groom_cache.keys():
				if tier!=active_groom_tier:groom_cache[tier].free();groom_cache.erase(tier)
			groom_api.update_materials(groom_cache[active_groom_tier],config)
			last_groom_signature=_groom_dependency_signature(info);_sync_expression_pose()
		replacement.free()
	if not beard_pending.is_empty():
		var job=beard_pending;beard_pending={};beard_job_revision=beard_revision;beard_thread=Thread.new();var error=beard_thread.start(load('res://character_lab/scripts/grooming/beard_mesh_worker.gd').prepare.bind(job))
		if error!=OK:beard_thread=null;_status('Facial groom update could not start.')
		elif wait:_finish_beard_mesh(true)
func _cancel_beard_mesh()->void:
	beard_revision+=1;beard_pending={}
	if beard_thread!=null:
		var old:Node3D=beard_thread.wait_to_finish();beard_thread=null;old.free()

func _beard_sculpt_panel()->void:
	return # Removed hair sculpt interface; saved legacy data remains compatible.

func _beard_mesh_pick(screen:Vector2)->Dictionary:
	if not is_instance_valid(character):return {}
	var node=character.get_node('GeneratedGroom').find_child('FacialHair_'+beard_edit_region,true,false)
	if node==null:return {}
	var arrays:Array=node.get_meta('beard_sculpt_arrays') if node.has_meta('beard_sculpt_arrays') else node.mesh.surface_get_arrays(0);var rid=node.mesh.get_rid().get_id()
	if not node.has_meta('hair_pick_grid') or node.get_meta('hair_pick_mesh_rid',-1)!=rid:
		var query=load('res://character_lab/scripts/grooming/hair_pick_grid.gd').new();query.initialize(arrays);node.set_meta('hair_pick_grid',query);node.set_meta('hair_pick_mesh_rid',rid)
	var hit:Dictionary=node.get_meta('hair_pick_grid').pick(camera.project_ray_origin(screen),camera.project_ray_normal(screen),arrays)
	if hit.has('position') and _tool_hit_allowed(hit,'Hair',bool(config.get('tool_sides',{}).get('Hair symmetrical',true))):hit.node=node;return hit
	return {}

func _beard_mesh_sample(hit:Dictionary,movement:Vector3)->void:
	return # Removed hair sculpt interface; saved legacy data remains compatible.

func _facial_hair_panel()->void:
	_label('Preset coverage with continuous rooted fine hair and editable textured clumps. Choose a starting style, then change length, density or individual regions.')
	_symmetry_row(bool(config.get('face_symmetry',true)),str(config.get('face_edit_side','Left')),func(v):_push_history();config.face_symmetry=v;_show_category(category),func(side):config.face_edit_side=side;_show_category(category))
	_grouped_property_controls('Facial Hair')
	_button(parameter_box,'Edit beard / mustache regions',func():_show_category('Facial Hair regions'))

func _start_shape_finalize()->void:
	if shape_finalize_error_revision==preview_revision:return
	if shape_finalize_thread!=null or not preview_active or latest_preview_result.is_empty():return
	if shape_finalize_revision==preview_revision:return
	shape_finalize_revision=preview_revision
	var info:Dictionary=character.get_meta('anatomy')
	var visible:PackedInt32Array=_body_visible_indices()
	var job={'cancel_ticket':shape_finalizer.ticket(),'revision':preview_revision,'epoch':shape_finalize_epoch,'attachments':preview_attachment_snapshot.duplicate(true),'values':_anatomy_values(),'prepared':latest_preview_result,'dense':dense_skin_enabled,'visible':visible,'strict_visibility':_body_strict_visibility(),'detail':_dense_detail_layers(),'quality':preview_mesh_quality}
	if dense_skin_display!=null:job.preview_indices=dense_skin_display.visible_indices;job.dense_preview=dense_skin_display.shape_snapshot()
	shape_finalize_worker_revision=preview_revision;shape_finalize_worker_epoch=shape_finalize_epoch
	shape_finalize_thread=Thread.new()
	if _launch_shape_finalize(job)!=OK:
		shape_finalize_thread=null;_fail_shape_finalize('Expression finalization could not start.')
	else:
		dirty=false
		metrics_label.text='Shape retained • preparing expressions in background'

func _launch_shape_finalize(job:Dictionary)->Error:
	return shape_finalize_thread.start(shape_finalizer.prepare.bind(job))

func _fail_shape_finalize(message:String)->void:
	shape_finalize_error_revision=preview_revision;shape_finalize_error=message;shape_finalize_revision=preview_revision;dirty=false
	_cancel_shape_transition('')
	_status(message+' Pending action was not executed or written. Current edits are retained; request the action again to retry, or make a new edit.')

func _poll_shape_finalize()->void:
	if shape_finalize_thread==null or shape_finalize_thread.is_alive():return
	var job_revision=shape_finalize_worker_revision;var job_epoch=shape_finalize_worker_epoch
	var raw_result=shape_finalize_thread.wait_to_finish();shape_finalize_thread=null
	if job_revision!=preview_revision or job_epoch!=shape_finalize_epoch:
		shape_finalize_revision=-1
		if preview_active:dirty=true;dirty_time=.3
		return
	if not raw_result is Dictionary or not raw_result.has('revision') or not raw_result.has('epoch') or int(raw_result.revision)!=job_revision or int(raw_result.epoch)!=job_epoch:
		_fail_shape_finalize('Expression finalization returned an invalid result.');return
	var result:Dictionary=raw_result
	if result.get('cancelled',false):
		shape_finalize_revision=-1
		if is_instance_valid(character) and preview_active and not dirty:dirty=true;dirty_time=.3
		return
	if not is_instance_valid(character):return
	if result.epoch!=shape_finalize_epoch or result.revision!=preview_revision:
		if preview_active and not dirty:dirty=true;dirty_time=.3;shape_finalize_revision=-1
		return
	if result.has('error') or not result.has_all(['meshes','shapes','reference_vertices','reference_normals']) or (dense_skin_enabled and not result.has('dense')):
		_fail_shape_finalize(str(result.get('error','Expression finalization returned incomplete authoring data.')));return
	shape_finalize_error_revision=-1;shape_finalize_error=''
	var info:Dictionary=character.get_meta('anatomy')
	var completed:Dictionary=result.get('completed_preview',{})
	if not completed.is_empty():
		for key in completed:info[key]=completed[key]
		info.arrays=completed.surfaces.Body
		if completed.has('sculpt_base'):
			info.body.set_meta('sculpt_base_vertices',completed.sculpt_base.vertices);info.body.set_meta('sculpt_base_normals',completed.sculpt_base.normals)
		latest_preview_result=completed
		if result.has('dense') and dense_skin_display!=null:dense_skin_display.adopt_authoring(result.dense)

	# Only expression resources change. Current positions, fitted garments,
	# attachments, material uniforms and spatial picking remain authoritative.
	for key in result.meshes:
		if not info.meshes.has(key):continue
		if key=='Eyes':
			# The worker owns raw anatomy, not the live iris/cornea partition.
			# Install a fully materialized pair atomically with current color settings.
			appearance_api._apply_eyes(info.meshes[key],appearance_api.effective_eyes(config),true,result.meshes[key])
		else:info.meshes[key].mesh=result.meshes[key]
	info.body.set_meta('expression_arrays',result.shapes)
	info.body.set_meta('expression_reference_vertices',result.reference_vertices)
	info.body.set_meta('expression_reference_normals',result.reference_normals)
	info.preview=false;character.set_meta('anatomy',info)
	LiveAttachments.commit_final(result.get('attachments',[]))
	if result.has('dense') and dense_skin_display!=null:
		dense_skin_display.expression_mesh=result.dense.mesh
		dense_skin_display.lods=result.dense.lods
		if int(result.dense.get('quality',4))!=dense_skin_display.quality:
			dense_skin_request_pending=true
		# Keep the existing full-resolution editing mesh, spatial bins and
		# garments. The expression mesh has identical neutral positions.
		dense_skin_display.set_editing(category in ['Sculpt','Paint / Scars','Clothing Paint']);_refresh_clothing()
	preview_active=false;dirty=false
	if pending_groom_geometry_revision>=0:
		# This is the latest accepted shape result. Retire any older component
		# worker before rebuilding; canceled/stale finalizers never reach here.
		_cancel_lash_mesh();_cancel_beard_mesh();_clear_groom_cache()
	_update_groom_context(info,false)
	_switch_groom_tier(_desired_groom_tier()) # Honor the latest request only after current authoring is installed.
	last_groom_signature=_groom_dependency_signature(info)
	_sync_expression_pose()
	_update_mesh_quality_label()
	if dimensions_ui_dirty:
		if camera_auto_fit:_request_camera_fit()
		dimensions_ui_dirty=false;_show_category(category)
	metrics_label.text='Shape ready • retained geometry / background expressions'
	if accessory_manager!=null:accessory_manager.expression_surface_changed()

func _apply_eye_start(title:String)->void:
	var common={'morphs.eye_width':1.,'morphs.eye_height_scale':1.,'morphs.eye_opening':0.,'morphs.eye_depth':0.,'morphs.upper_lid_arch':0.,'morphs.lower_lid_arch':0.,'sculpt.eye_tilt':0.,'sculpt.eye_inner_angle':0.,'sculpt.lid_crease':0.,'sculpt.lid_hood':0.,'sculpt.inner_fold':0.}
	var recipes={
		'Almond':{'morphs.eye_width':1.12,'morphs.eye_opening':-.16,'morphs.upper_lid_arch':-.16,'morphs.lower_lid_arch':-.22},
		'Round':{'morphs.eye_width':.94,'morphs.eye_opening':.12,'morphs.upper_lid_arch':.36,'morphs.lower_lid_arch':.32},
		'Low crease':{'sculpt.lid_crease':-.72,'sculpt.lid_hood':.75,'sculpt.inner_fold':.38,'morphs.eye_opening':-.12},
		'Hooded':{'sculpt.lid_crease':-.45,'sculpt.lid_hood':.85,'morphs.upper_lid_arch':-.2},
		'Deep-set':{'morphs.eye_depth':-.65,'sculpt.lid_hood':-.25},
		'Projecting':{'morphs.eye_depth':.55,'morphs.upper_lid_arch':.12,'morphs.lower_lid_arch':.12},
		'Upturned':{'sculpt.eye_tilt':.48,'sculpt.eye_inner_angle':-.10},
		'Downturned':{'sculpt.eye_tilt':-.45,'sculpt.eye_inner_angle':.08}}
	common.merge(recipes.get(title,{}),true)
	for key in common:Config.set_value(config,key,common[key])

func _symmetry_row(enabled:bool,side:String,on_toggle:Callable,on_side:Callable)->void:
	var toggle=CheckButton.new();toggle.text='Symmetrical';toggle.button_pressed=enabled;toggle.toggled.connect(on_toggle);parameter_box.add_child(toggle)
	if not enabled:
		var picker=OptionButton.new();picker.add_item('Left');picker.add_item('Right');picker.select(1 if side=='Right' else 0);picker.item_selected.connect(func(i):on_side.call('Right' if i==1 else 'Left'));parameter_box.add_child(picker)
func _tool_side_row(tool:String)->void:
	if not config.has('tool_sides'):config.tool_sides={}
	var picker=OptionButton.new();picker.add_item('Left');picker.add_item('Right');picker.select(1 if config.tool_sides.get(tool,'Left')=='Right' else 0);picker.item_selected.connect(func(i):config.tool_sides[tool]='Right' if i==1 else 'Left');parameter_box.add_child(picker)
func _tool_hit_allowed(hit:Dictionary,tool:String,symmetrical:bool)->bool:
	if hit.is_empty() or symmetrical:return not hit.is_empty()
	var x:float=hit.position.x
	return x<=.0005 if config.get('tool_sides',{}).get(tool,'Left')=='Right' else x>=-.0005

func _set_face_symmetry(enabled:bool)->void:
	_push_history();config.face_symmetry=enabled
	if config.get('face_edit_side','Both')=='Both':config.face_edit_side='Left'
	_show_category('Face')

func _hair_symmetry_row()->void:
	if not config.has('tool_sides'):config.tool_sides={}
	_symmetry_row(bool(config.tool_sides.get('Hair symmetrical',true)),str(config.tool_sides.get('Hair','Left')),func(v):config.tool_sides['Hair symmetrical']=v;_show_category(category),func(side):config.tool_sides['Hair']=side)

func _load_preview_quality()->void:
	var settings=ConfigFile.new()
	if settings.load('user://character_lab_editor_preferences.cfg')==OK:preview_mesh_quality=clampi(int(settings.get_value('preview','mesh_quality',4)),0,4)
	else:preview_mesh_quality=clampi(int(config.get('editor',{}).get('mesh_quality',4)),0,4)
	config.editor={'mesh_quality':preview_mesh_quality}
	mesh_quality_slider.set_value_no_signal(preview_mesh_quality)

func _set_mesh_quality(value:float)->void:
	if config.is_empty():return
	if not config.has('editor'):config.editor={}
	preview_mesh_quality=clampi(int(value),0,4);config.editor.mesh_quality=preview_mesh_quality
	var settings=ConfigFile.new();settings.set_value('preview','mesh_quality',preview_mesh_quality);settings.save('user://character_lab_editor_preferences.cfg')
	dense_skin_job.cancel();dense_skin_generation+=1;shape_finalizer.cancel();shape_finalize_epoch+=1
	if preview_active or preview_thread!=null:
		preview_revision+=1;dirty=true;dirty_time=0.
	else:
		dense_skin_request_pending=true
		if dense_skin_thread==null:_request_dense_skin()
	_update_mesh_quality_label()
func _update_mesh_quality_label()->void:
	if mesh_quality_label==null:return
	var requested=preview_mesh_quality
	mesh_quality_slider.set_value_no_signal(requested)
	if dense_skin_display==null:mesh_quality_label.text='Mesh Quality %d/5 · preparing' % (requested+1);return
	var count=int(dense_skin_display.visible_indices.size()/3)
	mesh_quality_label.text='Mesh Quality %d/5 · %s body tris%s' % [requested+1,str(count),' · updating' if dense_skin_display.quality!=requested else '']

func _paint_side_clip()->float:
	return 0. # Paint OFF means anywhere under the brush; only ON adds the mirrored stroke.

func _accessory_counts_changed()->void:
	if not is_instance_valid(accessory_count_label) or accessory_manager==null:return
	var id=str(config.get('accessory_collection',{}).get('active',''));var node=accessory_manager.find(id)
	accessory_count_label.text='%d full-detail accessory triangles' % _count_triangles(node) if node!=null else 'Preparing accessory…'

func _close_editor()->void:
	if accessory_manager!=null:await accessory_manager.shutdown()
	get_tree().quit()

func _full_quality_export_mesh()->ArrayMesh:
	if dense_skin_display.quality==4:return dense_skin_display.export_mesh()
	var info=character.get_meta('anatomy');var names=[]
	for i in info.body.mesh.get_blend_shape_count():names.append(info.body.mesh.get_blend_shape_name(i))
	var snapshot={'arrays':info.arrays,'shapes':info.body.get_meta('expression_arrays'),'normal_map':anatomy_api.metadata.meshes.Body.normal_vertex_map,'visible_indices':_body_visible_indices(),'strict_visibility':_body_strict_visibility(),'names':names,'material':info.body.mesh.surface_get_material(0),'detail':_dense_detail_layers(),'quality':4}
	# Explicit export prepares the full mesh without changing the user's preview.
	return load('res://character_lab/scripts/sculpt/dense_refiner.gd').build(snapshot).mesh

func _poll_groom_expression_refresh()->void:
	if groom_expression_thread!=null:
		if groom_expression_thread.is_alive():return
		var results:Array=groom_expression_thread.wait_to_finish();groom_expression_thread=null
		if is_instance_valid(character) and not preview_active and not dirty and character.get_meta('anatomy').body.mesh.get_rid().get_id()==groom_expression_body_rid:
			for result in results:
				var node=instance_from_id(int(result.id))
				if not is_instance_valid(node) or node.mesh.get_rid().get_id()!=int(result.rid):continue
				node.mesh=result.mesh;node.set_meta('skin_attachment_base_shapes',result.base_shapes);node.set_meta('expression_source_pending',false)
			_sync_expression_pose()
	if not is_instance_valid(character) or preview_active or dirty or shape_finalize_thread!=null or hair_mesh_dragging:return
	var body:MeshInstance3D=character.get_meta('anatomy').body
	if body.mesh.get_blend_shape_count()==0:return
	var groom=character.get_node_or_null('GeneratedGroom')
	if groom==null:return
	var records=[]
	for node in groom.find_children('*','MeshInstance3D',true,false):
		if not node.get_meta('expression_source_pending',false) or not node.has_meta('root_vertex_indices'):continue
		var base:Array=node.get_meta('skin_attachment_base_arrays',node.get_meta('groom_base_arrays',[]))
		if base.is_empty():continue
		var arrays=base.duplicate();arrays[Mesh.ARRAY_VERTEX]=node.get_meta('live_attachment_vertices',base[Mesh.ARRAY_VERTEX]);arrays[Mesh.ARRAY_NORMAL]=node.get_meta('live_attachment_normals',base[Mesh.ARRAY_NORMAL])
		records.append({'id':node.get_instance_id(),'rid':node.mesh.get_rid().get_id(),'base':base,'arrays':arrays,'refs':node.get_meta('root_vertex_indices'),'weights':node.get_meta('root_vertex_weights'),'follow_all':node.get_meta('follow_all_expressions',false),'lods':node.get_meta('groom_lods',{}),'material':node.mesh.surface_get_material(0)})
	if records.is_empty():return
	groom_expression_body_rid=body.mesh.get_rid().get_id();groom_expression_thread=Thread.new()
	if groom_expression_thread.start(load('res://character_lab/scripts/grooming/expression_refresh.gd').prepare.bind(records,body.mesh))!=OK:groom_expression_thread=null

func _refresh_clothing()->void:
	if not is_instance_valid(character):return
	if clothing_manager==null:
		var active=false
		for slot in config.clothing.slots:active=active or config.clothing.slots[slot].active_style!='none'
		if not active:return
		clothing_manager=load('res://character_lab/scripts/clothing/manager.gd').new()
	clothing_manager.refresh(character,config.clothing,dense_skin_display,_dense_detail_layers(false))
	var ground=get_node_or_null('StageGround');var fitted=_clothing_bounds()
	if ground!=null:ground.position.y=minf(-.03,fitted.position.y-.03) if fitted.size.length_squared()>0. else -.03
func _body_strict_visibility()->bool:
	return is_instance_valid(character) and bool(character.get_meta('anatomy').body.get_meta('clothing_strict_visibility',false))
func _body_visible_indices()->PackedInt32Array:
	if not is_instance_valid(character):return PackedInt32Array()
	var coverage=load('res://character_lab/scripts/clothing/body_coverage.gd');var result=coverage.visible(character,config,clothing_manager.descriptors() if clothing_manager!=null else []);var body:MeshInstance3D=character.get_meta('anatomy').body
	if body.visible:coverage.install_coarse(body,result.indices)
	return result.indices
func _clothing_changed()->void:
	var body:MeshInstance3D=character.get_meta('anatomy').body if is_instance_valid(character) else null
	var previous=body.get_meta('clothing_visibility_key',hash([body.get_meta('underwear_visible_indices',PackedInt32Array()),false])) if body!=null else 0
	_refresh_clothing()
	var visible=_body_visible_indices()
	if body!=null and previous!=body.get_meta('clothing_visibility_key',previous):
		shape_finalizer.cancel();shape_finalize_epoch+=1;shape_finalize_revision=-1;preview_revision+=1;_finish_shape_preview(false);_invalidate_dense_skin()
		load('res://character_lab/scripts/clothing/body_coverage.gd').install_coarse(body,visible);_request_dense_skin()
	if camera_auto_fit:_request_camera_fit()
func _clothing_notice(slot:String)->String:
	if clothing_manager==null:return ''
	return str(clothing_manager.descriptor_for(slot).get('compatibility_notice',''))
func _clothing_art_intent(slot:String)->Dictionary:
	var group:Dictionary=config.get('clothing',{}).get('slots',{}).get(slot,{})
	var style=str(group.get('active_style','none'));var item:Dictionary=group.get('items',{}).get(style,{})
	if style=='none' or item.is_empty():return {}
	return {'kind':'clothing_art','slot':slot,'style':style,'uuid':str(item.get('item_uuid','')),'uv':int(item.get('uv_layout_version',1))}

func _begin_clothing_paint(slot:String)->void:
	var action=_clothing_art_intent(slot)
	if action.is_empty():return
	_request_shape_transition(action)

func _apply_clothing_art_action(action:Dictionary)->void:
	var slot:String=action.slot;var current=_clothing_art_intent(slot)
	if current.is_empty() or current.uuid!=action.uuid or current.style!=action.style or current.uv!=action.uv:
		_status('Garment artwork cancelled: the selected item was removed or replaced.');return
	if not _commit_tool_edits():return
	_refresh_clothing()
	var group:Dictionary=config.clothing.slots[slot]
	var descriptor:Dictionary=clothing_manager.descriptor_for(slot)
	if descriptor.get('components',[]).is_empty():_status('No visible compatible garment surface is available.');return
	anatomy_api.animate(character,0.,'A-pose',{})
	if clothing_editor==null:
		clothing_editor=load('res://character_lab/scripts/clothing/garment_paint_panel.gd').new();add_child(clothing_editor)
	var bound:Dictionary=clothing_editor.setup(self,descriptor,group.items[group.active_style])
	if not bound.get('ok',false):_status(str(bound.get('error','Garment artwork target could not be opened.')));return
	clothing_slot=slot;_apply_category('Clothing Paint')

func _clothing_bounds()->AABB:
	if not is_instance_valid(character):return AABB()
	var clothing=character.get_node_or_null('FittedClothing')
	if clothing==null:return AABB()
	var bounds=AABB();var found=false;var pending:Array=[clothing]
	while not pending.is_empty():
		var node=pending.pop_back()
		if node is Node3D and not node.visible:continue
		if node is MeshInstance3D and node.mesh!=null:
			var transform=Transform3D.IDENTITY;var current=node
			while current!=character and current is Node3D:transform=current.transform*transform;current=current.get_parent()
			var local_bounds:AABB=node.custom_aabb if node.custom_aabb.size!=Vector3.ZERO else node.mesh.get_aabb()
			var item_bounds:AABB=transform*local_bounds
			bounds=bounds.merge(item_bounds) if found else item_bounds;found=true
		pending.append_array(node.get_children())
	return bounds
