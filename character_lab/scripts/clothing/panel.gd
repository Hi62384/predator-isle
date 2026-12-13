extends RefCounted
const Catalog=preload('res://character_lab/scripts/clothing/catalog.gd')
const State=preload('res://character_lab/scripts/clothing/state.gd')
static func build(st)->void:
 var box:VBoxContainer=st.parameter_box
 var tabs=HBoxContainer.new();box.add_child(tabs)
 for slot in Catalog.slots():
  var button=Button.new();button.text={'top':'Tops','pants':'Pants','shoes':'Shoes','gloves':'Gloves'}[slot];button.toggle_mode=true;button.button_pressed=st.clothing_slot==slot;tabs.add_child(button)
  button.pressed.connect(func():
   if not st._commit_tool_edits():return
   st.clothing_slot=slot;st._show_category('Clothing'))
 var slot:String=st.clothing_slot
 var state:Dictionary=st.config.clothing.slots[slot]
 var label=Label.new();label.text='Style';box.add_child(label)
 var chooser=OptionButton.new();chooser.set_meta('clothing_control','style');box.add_child(chooser)
 var ids=['none'];chooser.add_item('None')
 for row in Catalog.styles(slot):
  ids.append(row.id);chooser.add_item(row.label);var texture=Catalog.icon(slot,row.id)
  if texture!=null:chooser.set_item_icon(chooser.item_count-1,texture)
 chooser.select(maxi(0,ids.find(state.active_style)))
 chooser.item_selected.connect(func(index):
  if not st._commit_tool_edits():chooser.select(maxi(0,ids.find(state.active_style)));return
  st._push_history();var id=ids[index]
  if id!='none':State.ensure_item(st.config.clothing,slot,id,'garment_%d_%d'%[Time.get_ticks_usec(),randi()])
  st.config.clothing.slots[slot].active_style=id;st._clothing_changed();st._show_category('Clothing'))
 if state.active_style=='none':return
 var item:Dictionary=state.items[state.active_style];var definition=Catalog.style(slot,state.active_style)
 var note=Label.new();note.text=definition.construction;note.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART;box.add_child(note)
 var notice=st._clothing_notice(slot)
 if not notice.is_empty():var warning=Label.new();warning.text=notice;warning.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART;box.add_child(warning)
 for spec in definition.properties:_property(st,box,item,spec)
 var reset=Button.new();reset.text='Reset fit and material (keep artwork)';box.add_child(reset)
 reset.pressed.connect(func():
  if not st._commit_tool_edits():return
  st._push_history()
  for spec in definition.properties:
   var group=str(spec.id).get_slice('.',0);var key=str(spec.id).get_slice('.',1);item[group][key]=spec.default
  st._clothing_changed();st._show_category('Clothing'))
 var paint=Button.new();paint.text='Draw / add images on this garment';box.add_child(paint);paint.pressed.connect(func():st._begin_clothing_paint(slot))
static func _set_property(st,item:Dictionary,spec:Dictionary,value,record_history:bool=true)->bool:
 if not st._commit_tool_edits():return false
 if record_history:st._push_history()
 var group=str(spec.id).get_slice('.',0);var key=str(spec.id).get_slice('.',1);item[group][key]=value;st._clothing_changed();return true
static func _property(st,box:VBoxContainer,item:Dictionary,spec:Dictionary)->void:
 var group=str(spec.id).get_slice('.',0);var key=str(spec.id).get_slice('.',1);var value=item[group][key]
 var row=HBoxContainer.new();box.add_child(row);var label=Label.new();label.text=spec.label;label.size_flags_horizontal=Control.SIZE_EXPAND_FILL;row.add_child(label)
 match spec.type:
  'enum':
   var option=OptionButton.new();option.set_meta('clothing_control',spec.id);row.add_child(option)
   for choice in spec.options:option.add_item(str(choice).capitalize())
   option.select(maxi(0,spec.options.find(value)));option.item_selected.connect(func(index):
    if not _set_property(st,item,spec,spec.options[index]):option.select(maxi(0,spec.options.find(item[group][key]))))
  'color':
   var picker=ColorPickerButton.new();picker.color=Color(str(value));picker.set_meta('clothing_control',spec.id);row.add_child(picker)
   picker.pressed.connect(func():
    if st._commit_tool_edits():st._push_history())
   picker.color_changed.connect(func(color):
    if not _set_property(st,item,spec,'#'+color.to_html(false),false):picker.color=Color(str(item[group][key])))
  'float':
   var spin=SpinBox.new();spin.min_value=spec.min;spin.max_value=spec.max;spin.step=spec.step;spin.value=float(value);spin.set_meta('clothing_control',spec.id);row.add_child(spin)
   var slider=HSlider.new();slider.min_value=spec.min;slider.max_value=spec.max;slider.step=spec.step;slider.value=float(value);slider.custom_minimum_size=Vector2(120,0);row.add_child(slider)
   var drag={'active':false,'allowed':true}
   slider.drag_started.connect(func():
    drag.allowed=st._commit_tool_edits();drag.active=true
    if drag.allowed:st._push_history())
   slider.drag_ended.connect(func(_changed):drag.active=false;drag.allowed=true)
   spin.value_changed.connect(func(number):
    if _set_property(st,item,spec,number):slider.set_value_no_signal(number)
    else:spin.set_value_no_signal(float(item[group][key])))
   slider.value_changed.connect(func(number):
    if drag.allowed and _set_property(st,item,spec,number,not drag.active):spin.set_value_no_signal(number)
    else:slider.set_value_no_signal(float(item[group][key])))
