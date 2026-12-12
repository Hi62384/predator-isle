extends Node
## Independent wardrobe artwork UI. Never reads/writes config.paint_layers.
const Context=preload('res://character_lab/scripts/markings/paint_surface_context.gd')
var studio
var adapter
var item={}
var brush={'radius':.015,'hardness':.6,'strength':1.,'pattern':'Circle','erase':false,'rotation':0.}
var hit={}
var previous_point
var drawing=false
var modal=''
var modal_axis=''
var modal_start=Vector2.ZERO
var modal_original={}
var image_cache={}
var overlay:Control
var moving_image=false
var authoring_owner:WeakRef
var authoring_slot=''
var authoring_item=''
class BrushOverlay extends Control:
 var editor
 func _ready():mouse_filter=Control.MOUSE_FILTER_IGNORE;set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
 func _process(_dt):visible=editor!=null and editor.studio!=null and editor.studio.category=='Clothing Paint';if visible:queue_redraw()
 func _draw():
  if editor==null or editor.hit.is_empty() or editor.studio==null:return
  var st=editor.studio;var point:Vector3=st.character.global_transform*editor.hit.position
  if st.camera.is_position_behind(point):return
  var center=st.camera.unproject_position(point);var edge=st.camera.unproject_position(point+st.camera.global_basis.x*float(editor.brush.radius));var radius=center.distance_to(edge)
  if editor.brush.pattern=='Square':draw_rect(Rect2(center-Vector2.ONE*radius,Vector2.ONE*radius*2.),Color('#ffc86a'),false,2.)
  elif editor.brush.pattern=='Line':draw_rect(Rect2(center-Vector2(radius,radius*.2),Vector2(radius*2.,radius*.4)),Color('#ffc86a'),false,2.)
  else:draw_arc(center,radius,0,TAU,64,Color('#ffc86a'),2.,true)
func setup(st,target:Dictionary,record:Dictionary)->Dictionary:
 var done=finish_now()
 if not done.ok:return done
 if adapter==null:adapter=load('res://character_lab/scripts/markings/garment_paint.gd').new();add_child(adapter)
 var next_owner=target.get('paint_owner');var next_manager=next_owner.get_ref() if next_owner is WeakRef else null
 var slot=str(target.get('slot',''));var uuid=str(record.get('item_uuid',''));var same_owner=authoring_owner!=null and authoring_owner.get_ref()==next_manager and authoring_slot==slot and authoring_item==uuid
 if next_manager!=null:
  var prepared=next_manager.prepare_authoring(slot,true,uuid)
  if not prepared.ok:_notice(prepared.error);return prepared
 var old_target=adapter.descriptor;var old_record=adapter.item
 var result=adapter.bind_target(target,record)
 if not result.ok:
  if next_manager!=null and not same_owner:next_manager.end_authoring(slot,uuid)
  _notice(result.error);return result
 if not same_owner:
  var released=_release_authoring()
  if not released.ok:
   adapter.bind_target(old_target,old_record)
   if next_manager!=null:next_manager.end_authoring(slot,uuid)
   _notice(released.error);return released
 authoring_owner=next_owner if next_owner is WeakRef else null;authoring_slot=slot;authoring_item=uuid
 studio=st;item=record
 if overlay==null:
  var canvas=CanvasLayer.new();canvas.layer=25;add_child(canvas);overlay=BrushOverlay.new();overlay.editor=self;canvas.add_child(overlay)
 image_cache={};hit={};previous_point=null;moving_image=false;return {'ok':true}
func _notice(message:String)->void:
 if studio!=null:studio._status(message)
func _settings()->Dictionary:return item.get('paint_layers',{})
func _layer()->Dictionary:
 var settings=_settings();var layers:Array=settings.get('layers',[]);var active=int(settings.get('active',0));return layers[active] if active>=0 and active<layers.size() else {}
func _history()->bool:
 var result=finish_now()
 if not result.ok:_notice(result.error);call_deferred('_rebuild');return false
 studio._push_history();return true
func _rebuild()->void:studio._show_category('Clothing Paint')
func _label(text:String)->void:studio._label(text)
func _button(text:String,callback:Callable)->Button:return studio._button(studio.parameter_box,text,callback)
func _float(id:String,label:String,min_:float,max_:float,step:float,value:float,callback:Callable)->void:
 var row=HBoxContainer.new();studio.parameter_box.add_child(row);var title=Label.new();title.text=label;title.size_flags_horizontal=Control.SIZE_EXPAND_FILL;row.add_child(title);var spin=SpinBox.new();spin.min_value=min_;spin.max_value=max_;spin.step=step;spin.value=value;spin.set_meta('garment_paint_control',id);row.add_child(spin);spin.value_changed.connect(callback)
func _color(id:String,label:String,value:String,callback:Callable)->void:
 _label(label);var picker=ColorPickerButton.new();picker.color=Color(value);picker.set_meta('garment_paint_control',id);studio.parameter_box.add_child(picker);picker.color_changed.connect(callback)
func _layer_property(key:String,value)->void:
 if not _history():return
 var layer=_layer()
 if layer.is_empty():return
 layer[key]=value;adapter.bind_materials()
func add_layer(kind:String)->bool:
 if kind not in ['Drawing','Image'] or _settings().get('layers',[]).size()>=8 or not _history():return false
 var settings=_settings();settings.layers.append(Context.new_layer(kind,kind+' '+str(settings.layers.size()+1)));settings.active=settings.layers.size()-1;adapter.bind_materials();_rebuild();return true
func select_layer(index:int)->bool:
 if index<0 or index>=_settings().layers.size() or not _history():return false
 _settings().active=index;adapter.clear_preview();moving_image=false;_rebuild();return true
func build_panel()->void:
 if studio==null or adapter==null:return
 _button('Back to Clothing',func():studio._show_category('Clothing'))
 _label('Artwork belongs only to this garment. Drawing / Image layers, 4K detail; no scars. A-pose is used for accurate picking; your saved pose returns afterward.')
 for kind in ['Drawing','Image']:_button('+ '+kind,func():add_layer(kind))
 var symmetry=CheckButton.new();symmetry.text='Symmetrical';symmetry.button_pressed=bool(_settings().get('mirror',true));symmetry.set_meta('garment_paint_control','mirror');studio.parameter_box.add_child(symmetry);symmetry.toggled.connect(func(value):
  if not _history():symmetry.set_pressed_no_signal(bool(_settings().get('mirror',true)));return
  _settings().mirror=value;_update_image_transform())
 if _settings().get('layers',[]).is_empty():_label('Choose Drawing or Image to start.');return
 var selector=OptionButton.new();selector.set_meta('garment_paint_control','active_layer');studio.parameter_box.add_child(selector)
 for layer in _settings().layers:selector.add_item(str(layer.name))
 selector.select(int(_settings().active));selector.item_selected.connect(func(index):
  if not select_layer(index):selector.select(int(_settings().active)))
 var layer=_layer();var name_edit=LineEdit.new();name_edit.set_meta('garment_paint_control','name');name_edit.text=str(layer.name);name_edit.max_length=40;studio.parameter_box.add_child(name_edit);name_edit.text_submitted.connect(func(value):_layer_property('name',value))
 var enabled=CheckButton.new();enabled.text='Show layer';enabled.set_meta('garment_paint_control','enabled');enabled.button_pressed=bool(layer.enabled);studio.parameter_box.add_child(enabled);enabled.toggled.connect(func(value):_layer_property('enabled',value))
 _color('color','Layer tint',str(layer.color),func(value):_layer_property('color','#'+value.to_html(false)))
 for row in [['opacity','Opacity',0.,1.,.025],['depth','Raised / recessed',-1.,1.,.025],['roughness','Roughness',0.,1.,.025],['metallic','Metallic',0.,1.,.025],['emission_strength','Emission strength',0.,8.,.1]]:_float(row[0],row[1],row[2],row[3],row[4],float(layer.get(row[0],0.)),func(value):_layer_property(row[0],value))
 _color('emission_color','Emission color',str(layer.get('emission_color','#ffffff')),func(value):_layer_property('emission_color','#'+value.to_html(false)))
 if layer.kind=='Drawing':
  _color('brush_color','Brush color',str(layer.get('brush_color','#24303b')),func(value):_layer_property('brush_color','#'+value.to_html(false)))
  _float('radius','Brush diameter (mm)',2.,500.,1.,float(brush.radius)*2000.,func(value):brush.radius=value/2000.)
  _float('hardness','Hardness',0.,.95,.025,float(brush.hardness),func(value):brush.hardness=value)
  _float('strength','Flow',.05,1.,.025,float(brush.strength),func(value):brush.strength=value)
  var pattern=OptionButton.new();pattern.set_meta('garment_paint_control','pattern');var patterns=['Circle','Square','Ring','Star','Line']
  for title in patterns:pattern.add_item(title)
  pattern.select(patterns.find(brush.pattern));studio.parameter_box.add_child(pattern);pattern.item_selected.connect(func(index):brush.pattern=patterns[index])
  var erase=CheckButton.new();erase.text='Erase';erase.set_meta('garment_paint_control','erase');erase.button_pressed=bool(brush.erase);studio.parameter_box.add_child(erase);erase.toggled.connect(func(value):brush.erase=value)
 else:
  _button('Choose image (PNG / JPG / WebP)',_import_dialog)
  var field=LineEdit.new();field.placeholder_text='Text to place on clothing';field.text=str(layer.get('text_source',''));field.max_length=128;studio.parameter_box.add_child(field)
  _button('Create text image',func():_text_image(field.text,Color(str(layer.get('text_color','#182029')))))
  if not str(layer.get('image','')).is_empty():
   var image=_image();var thumbnail=TextureRect.new();thumbnail.texture=ImageTexture.create_from_image(image);thumbnail.custom_minimum_size=Vector2(160,100);thumbnail.expand_mode=TextureRect.EXPAND_IGNORE_SIZE;thumbnail.stretch_mode=TextureRect.STRETCH_KEEP_ASPECT_CENTERED;studio.parameter_box.add_child(thumbnail)
   _button('Move / place image',func():
    if _history():moving_image=true)
   _label('Click to attach. R rotates; S scales; X / Y constrains scale; Enter or right-click confirms; Escape cancels.')
  for row in [['image_size','Image diameter (mm)',2.,500.,1.,2000.],['scale_x','Horizontal scale',.1,4.,.05,1.],['scale_y','Vertical scale',.1,4.,.05,1.],['rotation','Rotation (degrees)',-180.,180.,1.,1.]]:_float(row[0],row[1],row[2],row[3],row[4],float(layer.get(row[0],.05 if row[0]=='image_size' else 0. if row[0]=='rotation' else 1.))*row[5],func(value):
   if not _history():return
   _layer()[row[0]]=value/row[5];_update_image_transform())
 _button('Move layer up',func():_reorder(-1));_button('Move layer down',func():_reorder(1))
 _button('Clear this layer',func():
  if not _history():return
  _layer().tiles={};_layer().erase('placement');adapter.context.sync(_settings());adapter.bind_materials();_rebuild())
 _button('Delete this layer',func():
  if not _history():return
  var settings=_settings();settings.layers.remove_at(int(settings.active));settings.active=clampi(int(settings.active),0,maxi(0,settings.layers.size()-1));adapter.context.sync(settings);adapter.bind_materials();_rebuild())
func _reorder(direction:int)->void:
 var settings=_settings();var a=int(settings.active);var b=a+direction
 if b<0 or b>=settings.layers.size() or not _history():return
 var saved=settings.layers[a];settings.layers[a]=settings.layers[b];settings.layers[b]=saved;settings.active=b;adapter.context.sync(settings);adapter.bind_materials();_rebuild()
func _image()->Image:
 var encoded=str(_layer().get('image',''))
 if encoded.is_empty():return null
 var key=hash(encoded)
 if image_cache.has(key):return image_cache[key]
 var image=Image.new()
 if image.load_png_from_buffer(Marshalls.base64_to_raw(encoded))!=OK:return null
 image.convert(Image.FORMAT_RGBA8);image_cache={key:image};return image
func _brush()->Dictionary:
 var b=brush.duplicate();var layer=_layer();b.mirror=bool(_settings().get('mirror',true));b.color=Color(str(layer.get('brush_color','#24303b')))
 if layer.get('kind','')=='Image':
  b.image=_image();b.radius=float(layer.get('image_size',.05));b.scale_x=float(layer.get('scale_x',1.));b.scale_y=float(layer.get('scale_y',1.));b.rotation=float(layer.get('rotation',0.));b.strength=1.;b.erase=false;b.pattern='Square'
 return b
func _pick(screen:Vector2)->Dictionary:
 var inverse:Transform3D=studio.character.global_transform.affine_inverse();return adapter.pick(inverse*studio.camera.project_ray_origin(screen),(inverse.basis*studio.camera.project_ray_normal(screen)).normalized())
func update_hover(screen:Vector2)->void:
 if studio==null or adapter==null:return
 hit=_pick(screen)
 if _layer().get('kind','')=='Image' and (moving_image or not _layer().has('placement')):adapter.preview(hit,_brush(),int(_settings().active) if _layer().has('placement') else -1)
 elif modal.is_empty():adapter.clear_preview()
func global_input(event:InputEvent)->void:
 if studio==null:return
 if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT and not event.pressed and drawing:
  var result=finish_now()
  if not result.ok:_notice(result.error)
 if event is InputEventMouseMotion and studio.get_viewport().gui_get_hovered_control()!=null:previous_point=null;hit={};adapter.clear_preview()
func handle_input(event:InputEvent)->bool:
 if studio==null or adapter==null:return false
 if event is InputEventKey and event.pressed and not event.echo:
  # Save/undo and modified application shortcuts belong to Studio, not R/S tools.
  if event.ctrl_pressed or event.meta_pressed or event.alt_pressed:return false
  if not modal.is_empty():
   if event.keycode==KEY_ESCAPE:_cancel_transform();return true
   if event.keycode in [KEY_ENTER,KEY_KP_ENTER]:_confirm_transform();return true
   if event.keycode in [KEY_X,KEY_Y]:modal_axis='x' if event.keycode==KEY_X else 'y';return true
  if event.keycode in [KEY_R,KEY_S] and _layer().get('kind','')=='Image' and _layer().has('placement'):
   if not _history():return true
   modal='rotate' if event.keycode==KEY_R else 'scale';modal_axis='';modal_start=studio.get_viewport().get_mouse_position();modal_original=_layer().duplicate(true);return true
 if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_RIGHT and event.pressed and not modal.is_empty():_confirm_transform();return true
 if event is InputEventMouseButton and event.button_index in [MOUSE_BUTTON_RIGHT,MOUSE_BUTTON_MIDDLE] and event.pressed:
  if drawing:
   var result=finish_now()
   if not result.ok:_notice(result.error);return true
  hit={};adapter.clear_preview();return false
 if studio.navigation_space or studio.viewport_gesture in ['orbit','pan']:hit={};adapter.clear_preview();return false
 if event is InputEventMouseMotion:
  if not modal.is_empty():_transform_motion(event.position);return true
  update_hover(event.position)
  if drawing and event.button_mask&MOUSE_BUTTON_MASK_LEFT:_sample();return true
  return false
 if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT:
  if not event.pressed:
   if drawing:finish_now()
   return true
  if _layer().is_empty():return true
  update_hover(event.position)
  if hit.is_empty():return true
  if not _history():return true
  if _layer().kind=='Image':
   if _image()==null:_notice('Choose an image first.');return true
   var placement=adapter.make_placement(hit,_brush());_layer().placement=placement;var result=adapter.redraw_placement(placement)
   if not result.ok:_notice(result.error)
   else:
    var done=adapter.finish_stroke_now()
    if not done.ok:_notice(done.error)
   moving_image=false;adapter.clear_preview();return true
  var begun=adapter.begin_stroke()
  if not begun.ok:_notice(begun.error);return true
  drawing=true;previous_point=null;_sample();return true
 return false
func _sample()->void:
 if hit.is_empty():previous_point=null;return
 var b=_brush()
 if previous_point is Vector3 and previous_point.distance_to(hit.position)<float(b.radius)*6.:b.previous_point=previous_point
 var result=adapter.stamp(hit,b)
 if result.get('stale_geometry',false):
  var committed=adapter.finish_stroke_now()
  if not committed.ok:_notice(committed.error);return
  hit=_pick(studio.get_viewport().get_mouse_position());previous_point=null
  if hit.is_empty():drawing=false;return
  var begun=adapter.begin_stroke()
  if not begun.ok:drawing=false;_notice(begun.error);return
  result=adapter.stamp(hit,_brush())
 if not result.ok:_notice(result.error)
 else:previous_point=hit.position
func _update_image_transform()->void:
 var layer=_layer()
 if not layer.has('placement'):return
 var placed:Dictionary=layer.placement
 for pair in [['radius','image_size'],['scale_x','scale_x'],['scale_y','scale_y'],['rotation','rotation']]:placed[pair[0]]=layer[pair[1]]
 placed.mirror=bool(_settings().get('mirror',true));var result=adapter.redraw_placement(placed)
 if result.ok:result=adapter.finish_stroke_now()
 if not result.ok:_notice(result.error)
func _transform_motion(position:Vector2)->void:
 var layer=_layer();var delta=position-modal_start
 if modal=='rotate':layer.rotation=wrapf(float(modal_original.rotation)+delta.x,-180.,180.)
 else:
  var factor=exp(delta.x*.01)
  if modal_axis!='y':layer.scale_x=clampf(float(modal_original.scale_x)*factor,.1,4.)
  if modal_axis!='x':layer.scale_y=clampf(float(modal_original.scale_y)*factor,.1,4.)
 var placed=layer.placement;var anchored=adapter.placement_hit(placed);adapter.preview(anchored,_brush(),int(_settings().active));hit=anchored
func _confirm_transform()->Dictionary:
 if modal.is_empty():return {'ok':true}
 modal='';_update_image_transform();adapter.clear_preview();return adapter.finish_stroke_now()
func _cancel_transform()->void:
 if modal.is_empty():return
 var layer=_layer();layer.clear();layer.merge(modal_original,true);modal='';adapter.clear_preview();adapter.bind_materials()
func finish_now()->Dictionary:
 drawing=false;previous_point=null
 if adapter==null:return {'ok':true}
 if not modal.is_empty():
  var transformed=_confirm_transform()
  if not transformed.ok:return transformed
 return adapter.finish_stroke_now()
func focus_lost()->Dictionary:
 var result=finish_now();hit={}
 if adapter!=null:adapter.clear_preview()
 return result
func _release_authoring()->Dictionary:
 if authoring_owner!=null and authoring_owner.get_ref()!=null:
  var result=authoring_owner.get_ref().end_authoring(authoring_slot,authoring_item)
  if not result.ok:return result
 authoring_owner=null;authoring_slot='';authoring_item='';return {'ok':true}
func close()->Dictionary:
 var result=focus_lost()
 if not result.ok:return result
 result=_release_authoring()
 if not result.ok:return result
 moving_image=false;return result
func reset_character()->Dictionary:
 var result=close()
 if not result.ok:return result
 if adapter!=null:result=adapter.reset_character()
 item={};return result
func _import_image(path:String)->Dictionary:
 # Match the body-art 8 MiB input budget BEFORE reading/decoding. Never mutate
 # the prior layer until both decoding and the existing commit barrier succeed.
 var file=FileAccess.open(path,FileAccess.READ)
 if file==null:return {'ok':false,'error':'Could not read that image.'}
 var size_=file.get_length()
 if size_>8388608:return {'ok':false,'error':'Choose an image under 8 MiB.'}
 if size_<=0:return {'ok':false,'error':'Could not read that image.'}
 var bytes=file.get_buffer(size_);var image=Image.new();var extension=path.get_extension().to_lower();var error=ERR_FILE_UNRECOGNIZED
 if extension=='png':error=image.load_png_from_buffer(bytes)
 elif extension in ['jpg','jpeg']:error=image.load_jpg_from_buffer(bytes)
 elif extension=='webp':error=image.load_webp_from_buffer(bytes)
 if error!=OK or image.is_empty():return {'ok':false,'error':'Could not read that image.'}
 var scale_=minf(1.,2048./maxi(image.get_width(),image.get_height()))
 if scale_<1.:image.resize(maxi(1,roundi(image.get_width()*scale_)),maxi(1,roundi(image.get_height()*scale_)),Image.INTERPOLATE_LANCZOS)
 image.convert(Image.FORMAT_RGBA8)
 if not _history():return {'ok':false,'error':'Finish the current stroke before importing an image.'}
 var layer=_layer()
 if layer.get('kind','')!='Image':return {'ok':false,'error':'Choose an Image layer first.'}
 layer.image=Marshalls.raw_to_base64(image.save_png_to_buffer());layer.color='#ffffff';layer.erase('text_source');layer.erase('text_color');moving_image=true;image_cache={};_rebuild();return {'ok':true}
func _import_dialog()->void:
 var done=finish_now()
 if not done.ok:_notice(done.error);return
 var target=Context.key(item);var active=int(_settings().active);var dialog=FileDialog.new();dialog.access=FileDialog.ACCESS_FILESYSTEM;dialog.file_mode=FileDialog.FILE_MODE_OPEN_FILE;dialog.filters=PackedStringArray(['*.png,*.jpg,*.jpeg,*.webp ; Images']);add_child(dialog)
 dialog.file_selected.connect(func(path):
  if Context.key(item)!=target or int(_settings().active)!=active:dialog.queue_free();return
  var result=_import_image(path)
  if not result.ok:_notice(result.error)
  dialog.queue_free())
 dialog.canceled.connect(func():dialog.queue_free());dialog.popup_centered(Vector2i(900,600))
func _text_image(text:String,color:Color)->void:
 text=text.strip_edges().substr(0,128)
 if text.is_empty():_notice('Enter text first.');return
 if not finish_now().ok:return
 var viewport=SubViewport.new();viewport.size=Vector2i(2048,512);viewport.transparent_bg=true;viewport.render_target_update_mode=SubViewport.UPDATE_ONCE;add_child(viewport);var font=ThemeDB.fallback_font;var measured=font.get_string_size(text,HORIZONTAL_ALIGNMENT_LEFT,-1,256);var size_=clampi(floori(256.*minf(1.,1984./maxf(measured.x,1.))),12,256)
 var label=Label.new();label.text=text;label.position=Vector2(32,16);label.size=Vector2(1984,480);label.horizontal_alignment=HORIZONTAL_ALIGNMENT_CENTER;label.vertical_alignment=VERTICAL_ALIGNMENT_CENTER;label.add_theme_font_size_override('font_size',size_);label.add_theme_color_override('font_color',color);viewport.add_child(label);RenderingServer.force_draw(false,0.);RenderingServer.force_draw(false,0.);var image=viewport.get_texture().get_image();viewport.queue_free()
 if image==null or image.is_empty():_notice('The renderer could not return the text image; the existing layer is unchanged.');return
 if not _history():return
 image.convert(Image.FORMAT_RGBA8);var layer=_layer();layer.image=Marshalls.raw_to_base64(image.save_png_to_buffer());layer.text_source=text;layer.text_color='#'+color.to_html(true);layer.color='#ffffff';moving_image=true;image_cache={};_rebuild()
