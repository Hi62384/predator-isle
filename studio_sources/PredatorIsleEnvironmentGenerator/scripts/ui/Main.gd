extends Control
const Registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Jobs = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/GenerationJobs.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const PresetMigration = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropPresetMigration.gd")
const TreeProfiles = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeSpeciesProfiles.gd")
const Viewer = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/ui/PropViewer.gd")
var registry = Registry.new()
var generator = Generator.new()
var jobs
var viewer
var category_select: OptionButton
var biome_select: OptionButton
var method_select: OptionButton
var quality_select: OptionButton
var variant_select: OptionButton
var advanced_catalog: CheckButton
var tree_profile_status: Label
var search: LineEdit
var prop_list: ItemList
var seed_input: SpinBox
var controls: Dictionary = {}
var control_rows: Dictionary = {}
var parameter_controls: Dictionary = {}
var advanced_controls: Dictionary = {}
var parameter_box: VBoxContainer
var title_label: Label
var source_label: Label
var stats_label: RichTextLabel
var status_label: Label
var count_label: Label
var selection_label: Label
var progress: ProgressBar
var save_button: Button
var export_button: Button
var debounce: Timer
var filtered: Array = []
var current_definition: Dictionary = {}
var current_result: Dictionary = {}
var current_dna: Dictionary = {}
var latest_preview_ticket = 0
var rebuilding = false
var batch_total = 0
var batch_done = 0
var batch_errors: Array = []
var batch_directory = ""
var file_dialog: FileDialog
var file_action = ""
var asset_dialog: AcceptDialog
var asset_list: ItemList
var asset_missing_only = false
var export_directory = "user://environment_prop_studio_exports"
var command_capture = ""
var command_self_test = ""
var self_test_finished = false
var command_capture_done = false
var startup_errors: Array = []
var retained_params: Dictionary = {}
var assigning_component_id = ""
var batch_button: Button
var effects_enabled = false
var configuration_notice = ""
var benchmark_pid = -1
var benchmark_report_path = ""
var benchmark_confirmation: ConfirmationDialog
func _ready() -> void:
	if get_parent() == get_tree().root:
		var studio_window := get_window()
		studio_window.content_scale_size = Vector2i(1440, 920)
		studio_window.content_scale_mode = Window.CONTENT_SCALE_MODE_CANVAS_ITEMS
		studio_window.content_scale_aspect = Window.CONTENT_SCALE_ASPECT_EXPAND
	var args = OS.get_cmdline_user_args()
	if "--benchmark-performance" in args:
		var index = args.find("--benchmark-performance")
		var path = args[index + 1] if index + 1 < args.size() and not args[index + 1].begins_with("--") else "user://environment_prop_studio_performance_benchmark.json"
		var benchmark = load("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PerformanceBenchmark.gd").new()
		var code = await benchmark.run(get_tree(), path, "--benchmark-all" in args)
		get_tree().quit(code)
		return
	_apply_theme()
	registry.load_catalog()
	generator.prepare()
	jobs = Jobs.new()
	jobs.generator = generator
	add_child(jobs)
	jobs.completed.connect(_on_completed)
	jobs.started.connect(_on_started)
	debounce = Timer.new()
	debounce.wait_time = 0.25
	debounce.one_shot = true
	debounce.timeout.connect(regenerate)
	add_child(debounce)
	DirAccess.make_dir_recursive_absolute(export_directory)
	_build_ui()
	_populate_filters()
	_filter_props()
	startup_errors = registry.errors.duplicate()
	startup_errors.append_array(generator.errors)
	if not startup_errors.is_empty(): _status("Catalog: " + "; ".join(startup_errors), true)
	_parse_command_line()
	if self_test_finished: return
	if current_definition.is_empty() and not filtered.is_empty():
		var preferred = "rock_medium_boulders"
		var index = 0
		for i in filtered.size():
			if filtered[i].prop_id == preferred: index = i
		prop_list.select(index)
		_select_prop(index)
func _apply_theme() -> void:
	var t = Theme.new()
	t.default_font_size = 14
	t.set_color("font_color", "Label", Color("d8e4e5"))
	t.set_color("font_color", "Button", Color("dce8e8"))
	t.set_color("font_hover_color", "Button", Color.WHITE)
	for type in ["Button", "OptionButton", "LineEdit", "SpinBox"]:
		for state in ["normal", "hover", "pressed", "focus", "disabled"]:
			var box = StyleBoxFlat.new()
			box.bg_color = Color("25373e") if state == "normal" else Color("365148")
			if state == "disabled": box.bg_color = Color("202a2e")
			box.border_color = Color("4c877b") if state == "focus" else Color("3a4d52")
			box.set_border_width_all(1)
			box.set_corner_radius_all(5)
			box.content_margin_left = 9
			box.content_margin_right = 9
			box.content_margin_top = 7
			box.content_margin_bottom = 7
			t.set_stylebox(state, type, box)
	var list_style = StyleBoxFlat.new()
	list_style.bg_color = Color("17282e")
	list_style.set_corner_radius_all(6)
	list_style.set_content_margin_all(8)
	t.set_stylebox("panel", "ItemList", list_style)
	var selected = StyleBoxFlat.new()
	selected.bg_color = Color("2b594f")
	selected.set_corner_radius_all(4)
	t.set_stylebox("selected", "ItemList", selected)
	t.set_stylebox("selected_focus", "ItemList", selected)
	t.set_color("font_color", "ItemList", Color("c4d7d9"))
	t.set_color("font_selected_color", "ItemList", Color.WHITE)
	t.set_color("font_color", "LineEdit", Color("e0eae8"))
	t.set_color("font_placeholder_color", "LineEdit", Color("80979b"))
	t.set_constant("separation", "VBoxContainer", 8)
	t.set_constant("separation", "HBoxContainer", 8)
	theme = t
func _build_ui() -> void:
	var background = ColorRect.new()
	background.color = Color("101c22")
	background.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	background.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(background)
	var margin = MarginContainer.new()
	margin.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for side in ["left", "right", "top", "bottom"]: margin.add_theme_constant_override("margin_" + side, 14)
	add_child(margin)
	var outer = VBoxContainer.new()
	margin.add_child(outer)
	var header = HBoxContainer.new()
	outer.add_child(header)
	var brand = Label.new()
	brand.text = "PREDATOR ISLE  /  PROP STUDIO"
	brand.add_theme_font_size_override("font_size", 22)
	brand.add_theme_color_override("font_color", Color("b5e4ce"))
	brand.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(brand)
	var version = Label.new()
	version.text = "ENVIRONMENTAL ASSET WORKBENCH  •  Godot 4"
	version.add_theme_color_override("font_color", Color("819da2"))
	header.add_child(version)
	_button(header, "About", _about_dialog)
	var columns = HBoxContainer.new()
	columns.size_flags_vertical = Control.SIZE_EXPAND_FILL
	outer.add_child(columns)
	var left = VBoxContainer.new()
	left.custom_minimum_size.x = 280
	columns.add_child(left)
	_section(left, "01   PROP LIBRARY")
	search = LineEdit.new()
	search.placeholder_text = "Search curated props…"
	search.text_changed.connect(func(_value): _filter_props())
	left.add_child(search)
	advanced_catalog = CheckButton.new()
	advanced_catalog.text = "Advanced / legacy catalog"
	advanced_catalog.tooltip_text = "Original definitions and optional imports. Legacy IDs remain exact; enable before loading old configs to retain every old parameter instead of migrating auto-filled tree defaults. Missing models are not installed assets."
	advanced_catalog.toggled.connect(func(_enabled): _refresh_category_filter(); _filter_props())
	left.add_child(advanced_catalog)
	category_select = _dropdown(left, "Category")
	biome_select = _dropdown(left, "Surface / cave biome")
	method_select = _dropdown(left, "Generation method")
	for dropdown in [category_select, biome_select, method_select]: dropdown.item_selected.connect(func(_index): _filter_props())
	count_label = Label.new()
	count_label.add_theme_color_override("font_color", Color("839fa4"))
	left.add_child(count_label)
	prop_list = ItemList.new()
	prop_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	prop_list.custom_minimum_size = Vector2(280, 180)
	prop_list.item_selected.connect(_select_prop)
	left.add_child(prop_list)
	variant_select = _dropdown(left, "Form / material / condition")
	variant_select.tooltip_text = "Choose a related preset. Tree growth age and shape are varied separately by seed unless you pin parameters."
	variant_select.item_selected.connect(func(index): _select_definition(registry.get_definition(str(variant_select.get_item_metadata(index)))))
	_button(left, "Random prop from selection", _random_prop)
	var libraries = HBoxContainer.new()
	left.add_child(libraries)
	_button(libraries, "Advanced imports", func(): _open_assets(false))
	_button(libraries, "Not installed", func(): _open_assets(true))
	var center = VBoxContainer.new()
	center.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	columns.add_child(center)
	var preview_header = HBoxContainer.new()
	center.add_child(preview_header)
	title_label = Label.new()
	title_label.text = "Select an environmental prop"
	title_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	title_label.add_theme_font_size_override("font_size", 21)
	preview_header.add_child(title_label)
	var modes = OptionButton.new()
	for value in ["Textured", "Clay", "Wireframe"]: modes.add_item(value)
	modes.item_selected.connect(func(index): viewer.set_mode(["textured", "clay", "wireframe"][index]))
	preview_header.add_child(modes)
	_button(preview_header, "Frame", func(): viewer.reset_camera())
	var effect_toggle = CheckButton.new()
	effect_toggle.text = "Local effects"
	effect_toggle.toggled.connect(func(enabled):
		effects_enabled = enabled
		if not current_result.is_empty(): Generator.Effects.set_enabled(current_result.node, enabled)
	)
	preview_header.add_child(effect_toggle)
	source_label = Label.new()
	source_label.text = "Procedural • Hybrid • Imported premade"
	source_label.add_theme_color_override("font_color", Color("8da6ab"))
	center.add_child(source_label)
	viewer = Viewer.new()
	viewer.size_flags_vertical = Control.SIZE_EXPAND_FILL
	viewer.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	viewer.custom_minimum_size = Vector2(390, 360)
	center.add_child(viewer)
	var hint = Label.new()
	hint.text = "Drag to orbit   ·   Wheel to zoom   ·   Middle-drag / Shift-drag to pan"
	hint.add_theme_color_override("font_color", Color("839fa4"))
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	center.add_child(hint)
	stats_label = RichTextLabel.new()
	stats_label.bbcode_enabled = true
	stats_label.custom_minimum_size.y = 132
	stats_label.fit_content = false
	stats_label.scroll_active = true
	stats_label.text = "[color=#89a5aa]Generate an asset to inspect geometry, resources and provenance.[/color]"
	center.add_child(stats_label)
	var right_scroll = ScrollContainer.new()
	right_scroll.custom_minimum_size.x = 290
	right_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	columns.add_child(right_scroll)
	var right = VBoxContainer.new()
	right.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	right.custom_minimum_size.x = 274
	right_scroll.add_child(right)
	_section(right, "02   GENERATION")
	selection_label = Label.new()
	selection_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	selection_label.text = "Seeded, reusable and reconstructable"
	selection_label.add_theme_color_override("font_color", Color("8da6ab"))
	right.add_child(selection_label)
	var seed_row = HBoxContainer.new()
	right.add_child(seed_row)
	var seed_label = Label.new()
	seed_label.text = "Seed"
	seed_row.add_child(seed_label)
	seed_input = SpinBox.new()
	seed_input.min_value = 0
	seed_input.max_value = 2147483646
	seed_input.value = 785122
	seed_input.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	seed_input.value_changed.connect(func(_value): _refresh_tree_defaults(); _schedule())
	seed_row.add_child(seed_input)
	_button(seed_row, "↻", randomize_seed)
	quality_select = _dropdown(right, "Geometry quality / LOD")
	for name in ["Low · distant", "Medium · game default", "High · optional close-up"]: quality_select.add_item(name)
	quality_select.select(1)
	quality_select.item_selected.connect(func(_value): _schedule())
	_slider(right, "size", "Size multiplier", 0.1, 5.0, 0.05, 1.0)
	_slider(right, "variation", "Shape variation", 0, 1, 0.01, 0.55)
	_slider(right, "detail", "Surface detail", 0, 1, 0.01, 0.65)
	_slider(right, "material_variation", "Material variation", 0, 1, 0.01, 0.25)
	_slider(right, "weathering", "Weathering", 0, 1, 0.01, 0.15)
	_slider(right, "damage", "Damage", 0, 1, 0.01, 0.0)
	parameter_box = VBoxContainer.new()
	right.add_child(parameter_box)
	var generate_row = HBoxContainer.new()
	right.add_child(generate_row)
	var generate_button = _button(generate_row, "Regenerate", regenerate)
	generate_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_button(generate_row, "Cancel", cancel_generation)
	_section(right, "03   SAVE & EXPORT")
	var config_row = HBoxContainer.new()
	right.add_child(config_row)
	save_button = _button(config_row, "Save config", func(): _file_request("save_config"))
	_button(config_row, "Load config", func(): _file_request("load_config"))
	export_button = _button(right, "Export mesh / GLB / scene…", func(): _file_request("export"))
	export_button.disabled = true
	batch_button = _button(right, "Batch variants + 3 LODs…", _batch_dialog)
	_button(right, "Open exports folder", func(): OS.shell_open(ProjectSettings.globalize_path(export_directory)))
	_button(right, "Cache statistics / clear…", _cache_dialog)
	_button(right, "Benchmark this computer…", _benchmark_dialog)
	var foot = HBoxContainer.new()
	outer.add_child(foot)
	status_label = Label.new()
	status_label.text = "Ready. Models are generated locally; missing external assets remain explicitly missing."
	status_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	status_label.custom_minimum_size.y = 34
	foot.add_child(status_label)
	progress = ProgressBar.new()
	progress.custom_minimum_size = Vector2(170, 18)
	progress.show_percentage = false
	foot.add_child(progress)
	file_dialog = FileDialog.new()
	file_dialog.access = FileDialog.ACCESS_FILESYSTEM
	file_dialog.size = Vector2i(900, 600)
	file_dialog.file_selected.connect(_file_selected)
	add_child(file_dialog)
func _section(parent: Node, text: String) -> void:
	var label = Label.new()
	label.text = text
	label.add_theme_font_size_override("font_size", 12)
	label.add_theme_color_override("font_color", Color("7db9a9"))
	parent.add_child(label)
func _button(parent: Node, text: String, action: Callable) -> Button:
	var button = Button.new()
	button.text = text
	button.pressed.connect(action)
	parent.add_child(button)
	return button
func _dropdown(parent: Node, label: String) -> OptionButton:
	var text = Label.new()
	text.text = label
	text.add_theme_color_override("font_color", Color("a3b8bb"))
	text.add_theme_font_size_override("font_size", 12)
	parent.add_child(text)
	var choice = OptionButton.new()
	choice.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	parent.add_child(choice)
	return choice
func _slider(parent: Node, key: String, title: String, minimum: float, maximum: float, step: float, initial: float) -> void:
	var box = VBoxContainer.new()
	box.add_theme_constant_override("separation", 2)
	parent.add_child(box)
	var row = HBoxContainer.new()
	box.add_child(row)
	var label = Label.new()
	label.text = title
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	label.add_theme_font_size_override("font_size", 12)
	row.add_child(label)
	var value_label = Label.new()
	value_label.text = "%.2f" % initial
	value_label.add_theme_color_override("font_color", Color("8dbfab"))
	row.add_child(value_label)
	var slider = HSlider.new()
	slider.min_value = minimum
	slider.max_value = maximum
	slider.step = step
	slider.value = initial
	slider.value_changed.connect(func(value): value_label.text = "%.2f" % value; _refresh_tree_defaults(); _schedule())
	box.add_child(slider)
	controls[key] = slider
	control_rows[key] = box
func _populate_filters() -> void:
	_refresh_category_filter()
	biome_select.add_item("All 36 biomes")
	biome_select.set_item_metadata(0, "")
	for biome in registry.biomes:
		biome_select.add_item(("Cave · " if biome.get("underground", false) else "Surface · ") + str(biome.get("display_name", biome.get("name", "Biome"))))
		biome_select.set_item_metadata(biome_select.item_count - 1, biome.get("biome_id", biome.get("id", "")))
	for value in ["", "procedural", "hybrid", "premade"]:
		method_select.add_item("All methods" if value.is_empty() else value.capitalize())
		method_select.set_item_metadata(method_select.item_count - 1, value)
func _refresh_category_filter() -> void:
	var previous=_selected_value(category_select)
	category_select.clear()
	category_select.add_item("All categories")
	category_select.set_item_metadata(0, "")
	for category in registry.categories(not advanced_catalog.button_pressed):
		category_select.add_item(str(category).capitalize())
		category_select.set_item_metadata(category_select.item_count - 1, category)
		if category==previous:category_select.select(category_select.item_count-1)
	search.placeholder_text="Search legacy definitions…" if advanced_catalog.button_pressed else "Search curated props…"
func _selected_value(option: OptionButton) -> String:
	return str(option.get_item_metadata(option.selected)) if option.selected >= 0 else ""
func _filter_props() -> void:
	if not prop_list: return
	var old_id = current_definition.get("prop_id", "")
	filtered = registry.filter(search.text, _selected_value(category_select), _selected_value(biome_select), _selected_value(method_select), not advanced_catalog.button_pressed)
	if not advanced_catalog.button_pressed:
		filtered = filtered.filter(func(d): return generator.assets.missing_assets([d]).is_empty())
	prop_list.clear()
	var old_index = -1
	for d in filtered:
		var symbol = "○ " if d.generation_method == "premade" and not generator.assets.has_asset(generator.assets.asset_path(d)) else ""
		var display_text = str(registry.display_labels.get(d.prop_id,d.display_name) if not advanced_catalog.button_pressed else d.display_name)
		if advanced_catalog.button_pressed and registry.retirement_notes.has(str(d.prop_id)):display_text += " [advanced only]"
		prop_list.add_item(symbol + display_text)
		prop_list.set_item_tooltip(prop_list.item_count - 1, "%s · %s\n%s" % [d.generation_method, d.generator_family, str(d.prop_id) + "\n" + str(registry.retirement_notes.get(str(d.prop_id),""))])
		if not symbol.is_empty(): prop_list.set_item_custom_fg_color(prop_list.item_count - 1, Color("899da2"))
		if d.prop_id == old_id: old_index = prop_list.item_count - 1
	count_label.text = ("%d curated forms · variants below" % filtered.size()) if not advanced_catalog.button_pressed else ("%d legacy definitions · ○ not installed" % filtered.size())
	if old_index >= 0: prop_list.select(old_index)
func select_prop_id(prop_id: String) -> bool:
	# Explicit old IDs remain exact, never silently mapped to a different prop.
	if not registry.get_definition(prop_id).is_empty() and not registry.is_curated(prop_id):
		_select_definition(registry.get_definition(prop_id))
		configuration_notice = "Loaded exact legacy/variant preset: " + prop_id + ". It is not a separate default catalog entry. " + str(registry.retirement_notes.get(prop_id,""))
		return true
	for index in filtered.size():
		if filtered[index].prop_id == prop_id:
			prop_list.select(index)
			prop_list.ensure_current_is_visible()
			_select_prop(index)
			return true
	var exact = registry.get_definition(prop_id)
	if not exact.is_empty():
		_select_definition(exact)
		return true
	return false
func _select_prop(index: int) -> void:
	if index < 0 or index >= filtered.size(): return
	_select_definition(filtered[index])
func _select_definition(definition: Dictionary) -> void:
	if definition.is_empty(): return
	configuration_notice = str(registry.retirement_notes.get(str(definition.get("prop_id","")),""))
	current_definition = definition.duplicate(true)
	retained_params = {} if current_definition.get("generator_family") == "tree" else current_definition.get("generation_parameters", {}).duplicate(true)
	variant_select.clear()
	for variant in registry.variants_for(str(current_definition.prop_id)):
		if not generator.assets.missing_assets([variant]).is_empty(): continue
		variant_select.add_item(str(variant.display_name))
		variant_select.set_item_metadata(variant_select.item_count-1, str(variant.prop_id))
		if variant.prop_id == current_definition.prop_id: variant_select.select(variant_select.item_count-1)
	variant_select.disabled = variant_select.item_count < 2
	title_label.text = str(current_definition.display_name)
	selection_label.text = "%s  /  %s" % [str(current_definition.generation_method).capitalize(), str(current_definition.generator_family).replace("_", " ")]
	var premade = current_definition.generation_method == "premade"
	for key in ["variation", "detail", "damage"]: control_rows[key].visible = not premade
	if premade:
		rebuilding = true
		controls.material_variation.value = 0.0
		controls.weathering.value = 0.0
		rebuilding = false
	quality_select.disabled = premade
	batch_button.disabled = premade
	_build_parameters()
	regenerate()
func _build_parameters() -> void:
	var was_rebuilding = rebuilding
	rebuilding = true
	for child in parameter_box.get_children():
		parameter_box.remove_child(child)
		child.queue_free()
	parameter_controls.clear()
	advanced_controls.clear()
	var family = current_definition.get("generator_family", "")
	var defaults = _effective_parameter_defaults()
	tree_profile_status = null
	if family == "tree":
		tree_profile_status = Label.new()
		tree_profile_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		tree_profile_status.text = "Seed growth: " + str(defaults.get("seeded_growth_class","auto")).replace("_"," ") + " · " + str(retained_params.size()) + " pinned parameters"
		parameter_box.add_child(tree_profile_status)
		_button(parameter_box, "Reset to species / seed defaults", func(): retained_params.clear(); _build_parameters(); regenerate())
	var ranges = {}
	if family == "tree": ranges = {"height": [0.5, 40.0, 0.5, 7.0], "branch_count": [2, 22, 1, 14], "canopy_density": [0.0, 1.0, 0.05, 0.65], "leaf_size": [0.05, 2.0, 0.05, 0.45], "root_density": [0, 14, 1, 7]}
	elif family == "plant": ranges = {"height": [0.1, 10, 0.1, 1.0], "density": [0.1, 2.0, 0.05, 0.8], "leaf_size": [0.05, 2.0, 0.05, 0.4]}
	elif family == "ore": ranges = {"richness": [0.05, 1, 0.05, 0.55]}
	elif family == "crystal": ranges = {"cluster_density": [1, 30, 1, 8], "facets": [3, 10, 1, 6]}
	elif family == "fungus": ranges = {"count": [1, 24, 1, 7], "cap_width": [0.1, 3.0, 0.05, 0.9]}
	elif family == "premade": ranges = {"rotation_y_degrees": [-180, 180, 5, 0]}
	elif family == "root_vine": ranges = {"length": [0.2, 15, 0.1, float(defaults.get("height", 3.0))], "radius": [0.01, 1.5, 0.01, float(defaults.get("trunk_radius", 0.15))]}
	var form = str(defaults.get("growth_form", ""))
	if family == "tree" and form == "banana_clump":
		ranges = {"height": [0.2, 12.0, 0.1, 3.4], "leaf_size": [0.1, 2.5, 0.05, 1.0]}
	if family == "plant":
		if not form in ["grass", "reed", "moss", "shrub", "ground_cover"]: ranges.erase("density")
		if not form in ["flower", "herb", "fern", "broadleaf", "shrub", "kelp", "aquatic"]: ranges.erase("leaf_size")
	if family == "tree" and (not defaults.get("alive", true) ):
		ranges.erase("leaf_size"); ranges.erase("canopy_density")
	if family == "fungus" and not form in ["mushroom", "shelf", "puffball"]: ranges.erase("cap_width")
	if not ranges.is_empty(): _section(parameter_box, "FAMILY PARAMETERS")
	for key in ranges:
		var range_data = ranges[key]
		var row = HBoxContainer.new()
		parameter_box.add_child(row)
		var label = Label.new()
		label.text = key.replace("_", " ").capitalize()
		label.add_theme_font_size_override("font_size", 12)
		label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(label)
		var input = SpinBox.new()
		input.min_value = range_data[0]
		input.max_value = range_data[1]
		input.step = range_data[2]
		input.value = float(defaults.get(key, range_data[3]))
		input.custom_minimum_size.x = 96
		input.value_changed.connect(func(_value): _parameter_changed(key, input))
		row.add_child(input)
		parameter_controls[key] = input
	_build_advanced_parameters(defaults, family)
	rebuilding = was_rebuilding
func _effective_parameter_defaults() -> Dictionary:
	if current_definition.get("generator_family") == "tree" and is_instance_valid(seed_input) and controls.has("variation"):
		return TreeProfiles.apply(current_definition, {"seed":int(seed_input.value),"variation":controls.variation.value,"params":retained_params})
	var defaults = current_definition.get("generation_parameters", {}).duplicate(true)
	defaults.merge(retained_params, true)
	return defaults
func _parameter_changed(key: String, source: Control) -> void:
	if rebuilding: return
	if parameter_controls.get(key) != source and advanced_controls.get(key) != source: return
	if source is SpinBox: retained_params[key] = source.value
	elif source is CheckButton: retained_params[key] = source.button_pressed
	elif source is LineEdit:
		var value = JSON.parse_string(source.text) if source.get_meta("json_array",false) else source.text
		if value != null: retained_params[key] = value
	_refresh_tree_defaults()
	_schedule()
func _refresh_tree_defaults() -> void:
	if rebuilding or current_definition.get("generator_family") != "tree": return
	var values = _effective_parameter_defaults()
	if is_instance_valid(tree_profile_status): tree_profile_status.text = "Seed growth: " + str(values.get("seeded_growth_class","auto")).replace("_"," ") + " · " + str(retained_params.size()) + " pinned parameters"
	rebuilding = true
	for collection in [parameter_controls, advanced_controls]:
		for key in collection:
			if retained_params.has(key) or not values.has(key): continue
			var control = collection[key]
			if control is SpinBox:
				control.min_value = minf(control.min_value,float(values[key])); control.max_value = maxf(control.max_value,float(values[key])); control.value = values[key]
			elif control is CheckButton: control.button_pressed = bool(values[key])
			elif control is LineEdit: control.text = JSON.stringify(values[key]) if control.get_meta("json_array",false) else str(values[key])
	rebuilding = false
func read_dna() -> Dictionary:
	var dna = {"seed": int(seed_input.value), "quality": quality_select.selected, "params": retained_params.duplicate(true)}
	for key in controls: dna[key] = controls[key].value
	for key in parameter_controls:
		if current_definition.get("generator_family") != "tree" or retained_params.has(key): dna.params[key] = parameter_controls[key].value
	for key in advanced_controls:
		if current_definition.get("generator_family") == "tree" and not retained_params.has(key): continue
		var control = advanced_controls[key]
		if control is SpinBox: dna.params[key] = control.value
		elif control is CheckButton: dna.params[key] = control.button_pressed
		elif control is LineEdit:
			if control.get_meta("json_array", false):
				var parsed = JSON.parse_string(control.text)
				if parsed is Array: dna.params[key] = parsed
			else: dna.params[key] = control.text
	return DNA.normalize(dna)
func apply_dna(dna: Dictionary) -> void:
	rebuilding = true
	var data = DNA.normalize(dna)
	retained_params = data.params.duplicate(true)
	seed_input.value = data.seed
	quality_select.select(data.quality)
	for key in controls:
		controls[key].min_value = minf(controls[key].min_value, float(data[key]))
		controls[key].max_value = maxf(controls[key].max_value, float(data[key]))
		controls[key].value = data[key]
	# Rebuild missing controls from this preset, never retain an earlier config value.
	_build_parameters()
	for key in parameter_controls:
		if data.params.has(key):
			parameter_controls[key].min_value = minf(parameter_controls[key].min_value, float(data.params[key]))
			parameter_controls[key].max_value = maxf(parameter_controls[key].max_value, float(data.params[key]))
			parameter_controls[key].value = data.params[key]
	for key in advanced_controls:
		if not data.params.has(key): continue
		var control = advanced_controls[key]
		if control is SpinBox:
			control.min_value = minf(control.min_value, float(data.params[key]))
			control.max_value = maxf(control.max_value, float(data.params[key]))
			control.value = data.params[key]
		elif control is CheckButton: control.button_pressed = bool(data.params[key])
		elif control is LineEdit: control.text = JSON.stringify(data.params[key]) if control.get_meta("json_array", false) else str(data.params[key])
	rebuilding = false
	_refresh_tree_defaults()
func _schedule() -> void:
	if not rebuilding and debounce and not current_definition.is_empty(): debounce.start()
func regenerate() -> void:
	if current_definition.is_empty(): return
	debounce.stop()
	var dna = read_dna()
	var input_error = DNA.validate_parameters(dna.params, current_definition.get("generation_parameters", {}))
	if not input_error.is_empty(): _status(input_error, true); return
	export_button.disabled = true
	latest_preview_ticket = jobs.submit(current_definition, dna, {"kind": "preview"})
	_status("Generating %s… previous preview stays visible until the new asset is ready." % current_definition.display_name)
func randomize_seed() -> void:
	seed_input.value = randi_range(0, 2147483646)
	regenerate()
func _random_prop() -> void:
	if filtered.is_empty(): _status("No props match these filters.", true); return
	var candidates = []
	for index in filtered.size():
		var d = filtered[index]
		if d.generation_method != "premade" or generator.assets.has_asset(generator.assets.asset_path(d)): candidates.append(index)
	if candidates.is_empty(): candidates = range(filtered.size())
	var index = candidates[randi() % candidates.size()]
	prop_list.select(index)
	prop_list.ensure_current_is_visible()
	_select_prop(index)
func cancel_generation() -> void:
	debounce.stop()
	jobs.cancel_all()
	latest_preview_ticket = -1
	export_button.disabled = current_result.is_empty()
	if not current_result.is_empty():
		title_label.text = current_result.definition.display_name + "  (retained preview)"
		source_label.text = "%s  ·  seed %d  ·  pending selection canceled" % [current_result.definition.generator_family, current_dna.seed]
	batch_total = 0
	progress.value = 0
	_status("Canceled pending generation. The current preview is unchanged.")
func _on_started(_ticket: int, context: Dictionary) -> void:
	if context.get("kind") == "preview": progress.indeterminate = true
func _on_completed(ticket: int, definition: Dictionary, dna: Dictionary, payload: Dictionary, context: Dictionary) -> void:
	if context.get("kind") == "batch":
		_finish_batch_item(definition, dna, payload, context)
		return
	if ticket != latest_preview_ticket: return
	progress.indeterminate = false
	progress.value = 100
	if payload.has("error"):
		_show_failure(definition, str(payload.error))
		return
	var result = generator.build_result(definition, dna, payload)
	if result.has("error"):
		_show_failure(definition, str(result.error))
		return
	current_result = result
	current_dna = dna.duplicate(true)
	current_result["definition"] = definition
	viewer.set_prop(result.node, result.bounds)
	Generator.Effects.set_enabled(result.node, effects_enabled)
	title_label.text = definition.display_name
	source_label.text = "%s  ·  %s  ·  seed %d" % [str(definition.generation_method).capitalize(), definition.generator_family, dna.seed]
	export_button.disabled = false
	_update_stats(result, payload)
	_status("%s ready  ·  %s  ·  %s" % [definition.display_name, "cache reused" if payload.get("cache_hit", false) else "generated", result.source])
	if not configuration_notice.is_empty(): _status(configuration_notice)
	if not command_self_test.is_empty() and not self_test_finished:
		_self_test_finish(result)
	if not command_capture.is_empty() and not command_capture_done:
		command_capture_done = true
		_capture_later()
func _show_failure(definition: Dictionary, message: String) -> void:
	if not command_self_test.is_empty(): _self_test_finish({"error": message})
	# Never allow an older successful prop to be exported under a missing selected name.
	viewer.clear_prop()
	current_result.clear()
	export_button.disabled = true
	source_label.text = "MISSING / UNAVAILABLE  ·  no substitute geometry"
	stats_label.text = "[b]%s[/b]\n[color=#e7bc89]%s[/color]\nUse Asset library → Assign imported model to resolve this definition." % [definition.display_name, message]
	_status(message, true)
func _update_stats(result: Dictionary, payload: Dictionary) -> void:
	var bounds: AABB = result.bounds
	var resource = result.metadata.get("resource", {})
	var text = "[b]%s triangles[/b]   ·   %s vertices   ·   %s surfaces  \n" % [result.triangles, result.vertices, result.surfaces]
	text += "%.1f ms CPU pipeline (%s) · %.1f ms assembly\n" % [result.get("full_pipeline_ms", 0.0), payload.get("cache_source", "fresh"), result.get("assembly_ms", 0.0)]
	text += "Bounds  %.2f × %.2f × %.2f m   ·   %s\n" % [bounds.size.x, bounds.size.y, bounds.size.z, ["Low LOD", "Medium LOD", "High LOD"][current_dna.quality]]
	text += "Resource: %s   ·   Interaction: %s   ·   Collision: inactive bounds proxy\n" % [resource.get("resource_type", resource.get("type", "none")), result.metadata.get("interaction_type", "none")]
	text += "[color=#89a5aa]%s\n%s[/color]" % [result.source, "Cached geometry reused" if payload.get("cache_hit", false) else "Generated once; reusable cached variant"]
	var budget = result.metadata.get("performance_budget", {})
	if not budget.is_empty(): text += "\nPlanning budget: %d triangles / %d material surfaces (not GPU FPS)." % [budget.triangle_target, budget.surface_target]
	if budget.get("triangles_over_target", false) or budget.get("surfaces_over_target", false):
		text += "\n[color=#e7bc89]Above planning budget (%d triangles / %d surfaces); consider lower LOD for dense scenes.[/color]" % [budget.triangle_target, budget.surface_target]
	if not configuration_notice.is_empty(): text += "\n[color=#e7bc89]" + configuration_notice + "[/color]"
	stats_label.text = text
func _status(message: String, error: bool = false) -> void:
	status_label.text = message
	status_label.add_theme_color_override("font_color", Color("e2b887") if error else Color("9fc0ba"))
func _file_request(action: String) -> void:
	file_action = action
	file_dialog.current_dir = ProjectSettings.globalize_path(export_directory)
	file_dialog.clear_filters()
	if action in ["save_config", "load_config"]:
		file_dialog.add_filter("*.json", "Prop configuration")
		file_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE if action == "save_config" else FileDialog.FILE_MODE_OPEN_FILE
		file_dialog.title = "Save reconstructable prop configuration" if action == "save_config" else "Load prop configuration"
		file_dialog.current_file = str(current_definition.get("prop_id", "prop")) + ".json" if action == "save_config" else ""
	elif action == "assign":
		file_dialog.add_filter("*.glb,*.gltf,*.tscn", "Imported Blender / Godot model")
		file_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
		file_dialog.title = "Assign existing asset — no model is synthesized"
	else:
		for filter in ["*.glb ; GLB — materials and geometry", "*.tscn ; Godot scene — metadata and collision", "*.obj ; OBJ — geometry only", "*.res ; Godot mesh resource"]: file_dialog.add_filter(filter)
		file_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
		file_dialog.title = "Export generated asset (studio ground and lights excluded)"
		file_dialog.current_file = str(current_result.get("definition", current_definition).get("prop_id", "prop")) + ".glb"
	file_dialog.popup_centered_ratio(0.75)
func _file_selected(path: String) -> void:
	if file_action == "save_config":
		var error = DNA.save_configuration(path, current_definition.get("prop_id", ""), read_dna(), {"biome": _selected_value(biome_select)})
		_status("Configuration saved: " + path if error == OK else "Configuration save failed: " + str(error), error != OK)
	elif file_action == "load_config": load_configuration(path)
	elif file_action == "assign":
		var result = generator.assets.assign_component(assigning_component_id, path) if not assigning_component_id.is_empty() else generator.assets.assign(current_definition.get("prop_id", ""), path)
		assigning_component_id = ""
		_status(str(result.get("error", "Asset assigned: " + path)), result.has("error"))
		if not result.has("error"): generator.component_meshes.clear(); _filter_props(); regenerate()
	else:
		if current_result.is_empty(): _status("No generated asset is available to export.", true); return
		var old_mode = viewer.mode
		viewer.set_mode("textured")
		var result = Exporter.export_prop(current_result.node, path)
		viewer.set_mode(old_mode)
		_status(str(result.get("error", "Export saved: " + path)), result.has("error"))
func load_configuration(path: String) -> bool:
	var result = DNA.load_configuration(path)
	if result.has("error"): _status(str(result.error), true); return false
	var definition = registry.get_definition(str(result.prop_id))
	if definition.is_empty(): _status("Configuration references an unknown prop: " + str(result.prop_id), true); return false
	result = PresetMigration.migrate(result, definition, advanced_catalog.button_pressed)
	var parameter_error = DNA.validate_parameters(result.dna.params, definition.get("generation_parameters", {}))
	if not parameter_error.is_empty(): _status(parameter_error, true); return false
	search.text = ""
	category_select.select(0)
	biome_select.select(0)
	method_select.select(0)
	_filter_props()
	select_prop_id(result.prop_id)
	apply_dna(result.dna)
	configuration_notice = (configuration_notice + " " + str(result.get("warning", ""))).strip_edges()
	regenerate()
	return true
func _open_assets(missing_only: bool) -> void:
	asset_missing_only = missing_only
	if is_instance_valid(asset_dialog): asset_dialog.queue_free()
	asset_dialog = AcceptDialog.new()
	asset_dialog.title = "Optional assets — not installed" if missing_only else "Advanced import registry — legacy definitions"
	asset_dialog.size = Vector2i(950, 620)
	add_child(asset_dialog)
	var box = VBoxContainer.new()
	asset_dialog.add_child(box)
	var label = Label.new()
	label.text = "Select a record, then assign an existing .glb, .gltf or .tscn. Missing assets are never replaced with primitives."
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	box.add_child(label)
	asset_list = ItemList.new()
	asset_list.custom_minimum_size = Vector2(900, 450)
	asset_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	box.add_child(asset_list)
	var entries = generator.assets.missing_assets(registry.definitions) if missing_only else registry.definitions
	for entry in entries:
		var path = str(entry.get("path", generator.assets.asset_path(entry)))
		asset_list.add_item(str(entry.display_name) + "   |   " + (path if not path.is_empty() else str(entry.get("generation_method", "procedural"))))
		asset_list.set_item_metadata(asset_list.item_count - 1, {"prop_id": entry.prop_id, "component_id": entry.get("component_id", "")})
		asset_list.set_item_tooltip(asset_list.item_count - 1, path)
	_button(box, "Select definition and assign imported model…", func():
		var selected = asset_list.get_selected_items()
		if selected.is_empty(): return
		var selected_entry = asset_list.get_item_metadata(selected[0])
		var id = selected_entry.prop_id
		assigning_component_id = str(selected_entry.component_id)
		search.text = ""
		category_select.select(0); biome_select.select(0); method_select.select(0); _filter_props()
		select_prop_id(str(id))
		asset_dialog.hide()
		_file_request("assign")
	)
	asset_dialog.popup_centered()
func _batch_dialog() -> void:
	if current_definition.is_empty(): return
	var dialog = ConfirmationDialog.new()
	dialog.title = "Generate reusable mesh variant pool"
	dialog.dialog_text = "Each seed generates three actual geometry LODs.\nConfigurations and GLB files are saved under the exports folder."
	var box = VBoxContainer.new()
	dialog.add_child(box)
	box.add_theme_constant_override("separation", 12)
	var count = SpinBox.new()
	count.min_value = 1; count.max_value = 64; count.value = 8
	var label = Label.new(); label.text = "Variant count (3 LODs each)"
	box.add_child(label); box.add_child(count)
	dialog.confirmed.connect(func(): start_batch(int(count.value)); dialog.queue_free())
	dialog.canceled.connect(func(): dialog.queue_free())
	add_child(dialog)
	dialog.popup_centered(Vector2i(520, 240))
func start_batch(count: int) -> void:
	if current_definition.is_empty(): return
	if current_definition.generation_method == "premade": _status("Premade LODs must be supplied with the imported asset; procedural LOD batching is unavailable.", true); return
	jobs.cancel_all()
	batch_total = count * 3
	batch_done = 0
	batch_errors.clear()
	batch_directory = ProjectSettings.globalize_path(export_directory).path_join("batch_%s_%d" % [current_definition.prop_id, Time.get_unix_time_from_system()])
	DirAccess.make_dir_recursive_absolute(batch_directory)
	var dna = read_dna()
	for variant in count:
		for lod in 3:
			var variant_dna = dna.duplicate(true)
			variant_dna.seed = int(dna.seed) + variant
			variant_dna.quality = lod
			jobs.submit(current_definition, variant_dna, {"kind": "batch", "variant": variant, "lod": lod, "directory": batch_directory})
	_status("Batch queued: %d variants × three LODs. Cancel stops pending work safely." % count)
func _finish_batch_item(definition: Dictionary, dna: Dictionary, payload: Dictionary, context: Dictionary) -> void:
	var result = generator.build_result(definition, dna, payload)
	var stem = str(definition.prop_id) + "_seed%d_lod%d" % [dna.seed, dna.quality]
	var directory = str(context.directory)
	if result.has("error"): batch_errors.append({"variant": context.variant, "lod": context.lod, "error": result.error})
	else:
		var exported = Exporter.export_prop(result.node, directory.path_join(stem + ".glb"))
		if exported.has("error"): batch_errors.append({"variant": context.variant, "lod": context.lod, "error": exported.error})
		DNA.save_configuration(directory.path_join(stem + ".json"), definition.prop_id, dna)
		result.node.free()
	batch_done += 1
	progress.indeterminate = false
	progress.value = 100.0 * batch_done / maxf(batch_total, 1)
	_status("Batch %d / %d finished  ·  %d errors" % [batch_done, batch_total, batch_errors.size()])
	if batch_done >= batch_total:
		var manifest = FileAccess.open(directory.path_join("batch_manifest.json"), FileAccess.WRITE)
		if manifest: manifest.store_string(JSON.stringify({"prop_id": definition.prop_id, "completed": batch_done, "errors": batch_errors, "generator_version": DNA.GENERATOR_VERSION}, "\t"))
		_status("Batch finished: %d LOD assets, %d errors. %s" % [batch_done - batch_errors.size(), batch_errors.size(), directory], not batch_errors.is_empty())
		batch_total = 0
func _cache_dialog() -> void:
	if jobs.busy or not jobs.queue.is_empty(): _status("Wait for generation to finish, or cancel before managing the cache.", true); return
	var stats = jobs.cache.statistics()
	var dialog = ConfirmationDialog.new()
	dialog.title = "Mesh cache"
	dialog.dialog_text = "Memory hits: %d\nDisk hits: %d\nMisses: %d\nMemory entries: %d\nDisk entries: %d\nDisk size: %.2f MiB\n\nClear cached meshes? Saved exports and configurations are not deleted." % [stats.hits, stats.disk_hits, stats.misses, stats.memory_entries, stats.disk_entries, stats.disk_bytes / 1048576.0]
	dialog.ok_button_text = "Clear mesh cache"
	dialog.confirmed.connect(func():
		if not jobs.busy and jobs.queue.is_empty(): jobs.cache.clear(); _status("Mesh cache cleared. Saved exports are unchanged.")
		dialog.queue_free()
	)
	dialog.canceled.connect(func(): dialog.queue_free())
	add_child(dialog)
	dialog.popup_centered(Vector2i(500, 360))
func _parse_command_line() -> void:
	var args = OS.get_cmdline_user_args()
	var requested_prop = ""
	var argument_error = ""
	rebuilding = true
	for i in args.size():
		if args[i] == "--prop" and i + 1 < args.size(): requested_prop = args[i + 1]
		if args[i] == "--seed" and i + 1 < args.size():
			if args[i + 1].is_valid_int(): seed_input.value = int(args[i + 1])
			else: argument_error = "--seed requires an integer"
		if args[i] == "--quality" and i + 1 < args.size():
			if args[i + 1] in ["0", "1", "2"]: quality_select.select(int(args[i + 1]))
			else: argument_error = "--quality requires 0, 1 or 2"
		if args[i] == "--capture" and i + 1 < args.size(): command_capture = args[i + 1]
		if args[i] == "--self-test" and i + 1 < args.size(): command_self_test = args[i + 1]
	rebuilding = false
	if argument_error.is_empty() and not requested_prop.is_empty() and not select_prop_id(requested_prop): argument_error = "Unknown prop ID: " + requested_prop
	if not argument_error.is_empty():
		_status(argument_error, true)
		if not command_self_test.is_empty(): _self_test_finish({"error": argument_error})
func _capture_later() -> void:
	await get_tree().create_timer(1.5).timeout
	await RenderingServer.frame_post_draw
	var img = get_viewport().get_texture().get_image()
	img.save_png(command_capture)
	print("CAPTURE_SAVED ", command_capture)
	if "--quit-after-capture" in OS.get_cmdline_user_args(): get_tree().quit()

func _build_advanced_parameters(defaults: Dictionary, family: String) -> void:
	# Herb clumps do not use woody branch/canopy/age controls.
	if family == "tree" and defaults.get("growth_form") == "banana_clump": return
	var supported = {
		"tree": ["species", "growth_form", "trunk_radius", "trunk_taper", "trunk_curvature", "branching_pattern", "branch_angle", "branch_length", "canopy_dimensions", "leaf_density", "leaf_shape", "buttress_intensity", "age", "alive", "environmental_adaptation"],
		"plant": ["growth_form", "age", "blade_count", "blade_width", "blade_curvature", "seed_head_probability", "branch_count", "wind_response", "flower_color"],
		"rock": ["rock_type", "shape", "count", "angularity", "strata", "fracture", "scale_hint"],
		"ore": ["resource_type", "host_rock", "node_shape", "hardness"],
		"crystal": ["habit", "color", "height", "roughness", "transparency", "luminescence", "prismatic", "fracture", "branching"],
		"cave": ["morphology", "mineral", "count", "height"],
		"fungus": ["growth_form", "height", "luminescence", "hollow"],
		"root_vine": ["growth_form"],
		"debris": ["count"],
		"insect": ["growth_form", "count", "height"],
		"alien": ["growth_form", "count", "height", "infection"]
	}.get(family, [])
	var keys = []
	var form = str(defaults.get("growth_form", ""))
	for key in supported:
		if family == "plant":
			if key in ["blade_count", "blade_width", "blade_curvature", "seed_head_probability", "wind_response"] and not form in ["grass", "reed", "ground_cover", "moss"]: continue
			if key == "branch_count" and form != "shrub": continue
			if key == "flower_color" and not form in ["flower", "herb"]: continue
		if defaults.has(key) and not parameter_controls.has(key): keys.append(key)
	if keys.is_empty(): return
	var toggle = Button.new()
	toggle.text = "Advanced family parameters ▸"
	parameter_box.add_child(toggle)
	var box = VBoxContainer.new()
	box.visible = false
	parameter_box.add_child(box)
	toggle.pressed.connect(func(): box.visible = not box.visible; toggle.text = "Advanced family parameters ▾" if box.visible else "Advanced family parameters ▸")
	for key in keys:
		var value = defaults[key]
		var label = Label.new()
		label.text = str(key).replace("_", " ").capitalize()
		label.add_theme_font_size_override("font_size", 11)
		label.add_theme_color_override("font_color", Color("8da6ab"))
		box.add_child(label)
		var control
		if value is int or value is float:
			control = SpinBox.new()
			control.min_value = 0
			control.max_value = 100
			control.step = 0.01
			if key in ["count", "cluster_density", "branch_count", "blade_count", "facets"]:
				control.min_value = 1; control.max_value = 64; control.step = 1
			if key == "branch_count": control.max_value = 28
			if key == "blade_count": control.max_value = 120
			if key == "facets": control.min_value = 3; control.max_value = 10
			if key in ["roughness", "transparency", "luminescence", "age", "trunk_curvature", "leaf_density", "buttress_intensity", "angularity", "strata", "fracture", "infection"]: control.max_value = 1
			if key == "wind_response": control.max_value = 2
			if key == "branch_angle": control.min_value = 0.15; control.max_value = 1.5
			if key in ["trunk_radius", "radius", "hardness"]: control.max_value = 10
			control.value = float(value)
			control.value_changed.connect(func(_value): _parameter_changed(key, control))
		elif value is bool:
			control = CheckButton.new()
			control.text = "Enabled"
			control.button_pressed = value
			control.toggled.connect(func(_value): _parameter_changed(key, control))
		elif value is String or value is Array:
			control = LineEdit.new()
			control.text = JSON.stringify(value) if value is Array else str(value)
			control.set_meta("json_array", value is Array)
			control.text_submitted.connect(func(_value): _parameter_changed(key, control))
			control.focus_exited.connect(func(): _parameter_changed(key, control))
		else: continue
		box.add_child(control)
		advanced_controls[key] = control

func _self_test_finish(result: Dictionary) -> void:
	if self_test_finished: return
	self_test_finished = true
	var report = {"definitions": registry.definitions.size(), "biomes": registry.biomes.size(), "generator_families": generator.generators.size(), "startup_errors": startup_errors, "error": result.get("error", ""), "prop_id": current_definition.get("prop_id", ""), "dna": current_dna.duplicate(true), "triangles": result.get("triangles", 0), "headless": DisplayServer.get_name() == "headless", "native_windows": OS.get_name() == "Windows", "generator_version": DNA.GENERATOR_VERSION}
	if not result.has("error"):
		report["materials"] = _self_test_materials(result.node)
		report["export_glb"] = Exporter.export_prop(result.node, command_self_test.get_basename() + ".glb")
	var success = report.error.is_empty() and startup_errors.is_empty() and int(report.triangles) > 0 and not report.get("export_glb", {}).has("error") and report.get("materials", {}).get("unreadable_textures", []).is_empty()
	report["passed"] = success
	var file = FileAccess.open(command_self_test, FileAccess.WRITE)
	if file: file.store_string(JSON.stringify(report, "\t")); file.close()
	print("APP_SELF_TEST ", JSON.stringify(report))
	get_tree().quit(0 if success else 1)

func _self_test_materials(root: Node3D) -> Dictionary:
	var audit = {"unique_materials": 0, "unique_textures": 0, "alpha_mask_materials": 0, "texture_dimensions": [], "unreadable_textures": []}
	var materials = {}
	var textures = {}
	for mesh in generator._mesh_nodes(root):
		for surface in mesh.mesh.get_surface_count():
			var material: Material = mesh.get_active_material(surface)
			if material == null or materials.has(material.get_instance_id()): continue
			materials[material.get_instance_id()] = true
			if material is BaseMaterial3D and material.transparency == BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR: audit.alpha_mask_materials += 1
			for property in material.get_property_list():
				var value = material.get(property.name)
				if not value is Texture2D or textures.has(value.get_instance_id()): continue
				textures[value.get_instance_id()] = true
				var pixels: Image = value.get_image()
				if pixels == null or pixels.is_empty(): audit.unreadable_textures.append(str(value.resource_path))
				else: audit.texture_dimensions.append({"slot": str(property.name), "path": value.resource_path, "width": pixels.get_width(), "height": pixels.get_height()})
	audit.unique_materials = materials.size()
	audit.unique_textures = textures.size()
	return audit

func _about_dialog() -> void:
	var dialog = AcceptDialog.new()
	dialog.title = "Predator Isle Environmental Prop Studio"
	var text = RichTextLabel.new()
	text.custom_minimum_size = Vector2(700, 440)
	text.bbcode_enabled = true
	text.text = "[b]Predator Isle Environmental Prop Studio " + DNA.GENERATOR_VERSION + "[/b]\nStandalone environmental modelling and export. No terrain or creature-generation changes.\n\n" + str(registry.definitions.size()) + " registered definitions across " + str(registry.biomes.size()) + " biomes. Registered definitions are not a claim of supplied premade art. Missing models remain explicitly unavailable.\n\nOriginal botanical templates and procedural code are supplied with source. Godot Engine is distributed under the MIT license.\n\n" + Engine.get_license_text()
	var notices = Engine.get_license_info()
	text.text += "\n\n[b]BUNDLED THIRD-PARTY LICENSES[/b]\n"
	for component in Engine.get_copyright_info(): text.text += str(component) + "\n\n"
	for name in notices: text.text += "\n[b]" + str(name) + "[/b]\n" + str(notices[name]) + "\n"
	dialog.add_child(text)
	add_child(dialog)
	dialog.confirmed.connect(func(): dialog.queue_free())
	dialog.popup_centered(Vector2i(740, 510))

func _benchmark_dialog() -> void:
	if is_instance_valid(benchmark_confirmation):
		benchmark_confirmation.grab_focus()
		return
	if benchmark_pid > 0 and OS.is_process_running(benchmark_pid):
		_status("Benchmark is already running. Results will appear when it finishes.")
		return
	var dialog = ConfirmationDialog.new()
	benchmark_confirmation = dialog
	dialog.title = "Benchmark this computer"
	dialog.dialog_text = "Run representative medium-quality props at three seeds in a separate headless process?\nMeasures fresh generation + assembly and memory/disk cache reuse separately.\nThis measures CPU time, not GPU frame rate. Close other heavy programs first.\nThe JSON report is saved in your exports folder."
	dialog.ok_button_text = "Run benchmark"
	dialog.confirmed.connect(func():
		dialog.hide()
		benchmark_confirmation = null
		dialog.queue_free()
		if benchmark_pid > 0 and OS.is_process_running(benchmark_pid): return
		benchmark_report_path = ProjectSettings.globalize_path(export_directory.path_join("performance_%d.json" % Time.get_unix_time_from_system()))
		var arguments = PackedStringArray(["--headless"])
		if OS.has_feature("editor"):
			arguments.append_array(["--path", ProjectSettings.globalize_path("res://")])
		arguments.append_array(["res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/Main.tscn", "--", "--benchmark-performance", benchmark_report_path])
		benchmark_pid = OS.create_process(OS.get_executable_path(), arguments)
		if benchmark_pid <= 0:
			_status("Could not start benchmark process. Use the documented command-line benchmark instead.", true)
			return
		_status("CPU benchmark running separately; report: " + benchmark_report_path)
		_watch_benchmark()
	)
	dialog.canceled.connect(func(): dialog.hide(); benchmark_confirmation = null; dialog.queue_free())
	add_child(dialog)
	dialog.popup_centered(Vector2i(620, 280))
func _watch_benchmark() -> void:
	while benchmark_pid > 0 and OS.is_process_running(benchmark_pid):
		await get_tree().create_timer(0.5).timeout
	benchmark_pid = -1
	if not FileAccess.file_exists(benchmark_report_path):
		_status("Benchmark ended without a report. No speed claim was recorded.", true)
		return
	var report = JSON.parse_string(FileAccess.get_file_as_string(benchmark_report_path))
	if not report is Dictionary or not report.has("summary"):
		_status("Benchmark report is invalid: " + benchmark_report_path, true)
		return
	var dialog = AcceptDialog.new()
	dialog.title = "CPU benchmark results"
	var summary = report.summary
	dialog.dialog_text = "%s\n%d cases · %.1f ms worst fresh pipeline · %.1f ms p95\n%d cases over one second · %d errors\nMain-thread assembly worst %.1f ms\n\nSubsecond is not hitch-free 60 FPS or a guarantee for other hardware.\nReport: %s" % [report.get("cpu", ""), summary.cases, summary.max_fresh_ms, summary.p95_fresh_ms, summary.over_one_second, summary.errors, summary.get("max_assembly_ms", 0.0), benchmark_report_path]
	dialog.confirmed.connect(func(): dialog.queue_free())
	dialog.canceled.connect(func(): dialog.queue_free())
	add_child(dialog)
	dialog.popup_centered(Vector2i(680, 320))
