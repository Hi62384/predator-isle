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
func _ready()->void:
	var bg=ColorRect.new();bg.color=Color("141c21");bg.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT);add_child(bg)
	var column=VBoxContainer.new();column.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT);column.add_theme_constant_override("separation",8);add_child(column)
	var top=HBoxContainer.new();column.add_child(top)
	var prev=Button.new();prev.text="◀ Prev";prev.pressed.connect(func():show_page(posmod(page-1,pages.size())));top.add_child(prev)
	var next=Button.new();next.text="Next ▶";next.pressed.connect(func():show_page(posmod(page+1,pages.size())));top.add_child(next)
	selector=OptionButton.new();selector.fit_to_longest_item=false;selector.clip_text=true;selector.size_flags_horizontal=Control.SIZE_EXPAND_FILL;top.add_child(selector)
	var grouped:Dictionary={}
	var missing=0
	for bp in Registry.all():
		if bp.availability!="available":missing+=1;continue
		var category=str(bp.category)
		if not grouped.has(category):grouped[category]=[]
		grouped[category].append(str(bp.id))
	for category in grouped:
		for offset in range(0,grouped[category].size(),4):
			var batch:Array=grouped[category].slice(offset,offset+4)
			pages.append({"title":category+" "+str(int(offset/4)+1),"ids":batch})
			selector.add_item(category+" • "+", ".join(batch))
	pages.append({"title":"Material-dependent construction","ids":["knife","knife","axe","axe"],"materials":[{"head":"steel"},{"head":"obsidian"},{"head":"steel"},{"head":"stone"}]})
	selector.add_item("Material-dependent construction • steel / obsidian knife • steel / stone axe")
	selector.item_selected.connect(show_page)
	for angle in ["front","back","side","perspective"]:
		var button=Button.new();button.text=angle.capitalize();button.pressed.connect(func():
			for viewer in viewers:viewer.set_angle(angle)
		);top.add_child(button)
	title=Label.new();column.add_child(title)
	grid=GridContainer.new();grid.columns=2;grid.size_flags_vertical=Control.SIZE_EXPAND_FILL;grid.size_flags_horizontal=Control.SIZE_EXPAND_FILL;column.add_child(grid)
	var help=Label.new();help.text="Actual production mesh/material snapshot • panel drag/orbit, wheel/zoom, middle-drag/pan • "+str(missing)+" unavailable definitions omitted, not substituted";column.add_child(help)
	if not pages.is_empty():show_page(0)
func show_page(index:int)->void:
	page=index;selector.select(index)
	for child in grid.get_children():grid.remove_child(child);child.queue_free()
	viewers.clear()
	title.text="PAGE "+str(page+1)+" / "+str(pages.size())+" — "+str(pages[page].title)
	var item_index:=0
	for id in pages[page].ids:
		var cell=VBoxContainer.new();cell.size_flags_horizontal=Control.SIZE_EXPAND_FILL;cell.size_flags_vertical=Control.SIZE_EXPAND_FILL;cell.size_flags_stretch_ratio=1.0;grid.add_child(cell)
		var cfg=Registry.default_config(id)
		var variant_label=""
		if pages[page].has("materials"):
			for key in pages[page].materials[item_index]:cfg.materials[key]=pages[page].materials[item_index][key];variant_label+=" / "+str(cfg.materials[key])
		item_index+=1
		var result=Generator.generate(cfg)
		var label=Label.new();label.text=id.replace("_"," ").capitalize()+variant_label+" • "+str(result.triangles)+" triangles • "+("generated / loaded" if str(result.status)=="ready" else str(result.status));label.text_overrun_behavior=TextServer.OVERRUN_TRIM_ELLIPSIS;label.clip_text=true;label.size_flags_horizontal=Control.SIZE_EXPAND_FILL;cell.add_child(label)
		var view=Viewer.new();view.size_flags_horizontal=Control.SIZE_EXPAND_FILL;view.size_flags_vertical=Control.SIZE_EXPAND_FILL;view.custom_minimum_size=Vector2(0,300);cell.add_child(view);viewers.append(view)
		if result.root!=null:view.display(result.root);view.set_angle("perspective")
		else:label.text+=" ERROR "+str(result.validation.errors)
