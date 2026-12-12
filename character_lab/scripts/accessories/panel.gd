extends RefCounted
const D=preload('res://character_lab/scripts/accessories/definitions.gd')
static func build(st)->void:
 var manager=st.accessory_manager;var collection:Dictionary=st.config.accessory_collection
 var category=OptionButton.new()
 for title in D.CATEGORIES:category.add_icon_item(load('res://character_lab/scripts/accessories/design_icons.gd').category_icon(title),title)
 category.select(D.CATEGORIES.find(st.accessory_category));category.item_selected.connect(func(i):st.accessory_category=category.get_item_text(i);st._show_category('Accessories');_focus(st));st.parameter_box.add_child(category)
 var families=D.families(st.accessory_category)
 if not families.is_empty():
  var family=OptionButton.new()
  for name_ in families:
   var preview=D.new_item(name_,'preview').parameters;var icon=load('res://character_lab/scripts/accessories/design_icons.gd').icon(name_,preview)
   if icon==null and name_ in ['Glasses','Sunglasses','Monocle']:icon=_profile_icon(str(preview.frame_shape))
   if icon!=null:family.add_icon_item(icon,name_)
   else:family.add_item(name_)
  st.parameter_box.add_child(family);family.visible=families.size()>1
  if families.size()==1:st._label(str(families[0]),16)
  st._button(st.parameter_box,'Add accessory',func():
   st._push_history();var id='accessory_'+str(collection.next_id);collection.next_id+=1
   var item=D.new_item(family.get_item_text(family.selected),id);collection.items.append(item);collection.active=id;manager.request(id);st._show_category('Accessories'))
 else:st._label('This category is part of the adopted overhaul. Its procedural constructors are still in development; no placeholder items are presented.')
 var list=OptionButton.new();list.add_item('Select equipped accessory…')
 var ids=['']
 for item in collection.items:list.add_item(str(item.name)+(' (hidden)' if not item.enabled else ''));ids.append(item.id)
 list.select(maxi(0,ids.find(collection.active)));list.item_selected.connect(func(i):
  collection.active=ids[i];var selected=manager.item(str(collection.active))
  if not selected.is_empty():st.accessory_category=D.category_for(selected.family)
  st._show_category('Accessories');_focus(st));st.parameter_box.add_child(list)
 var entry:Dictionary=manager.item(str(collection.active))
 if entry.is_empty():
  _legacy(st);return
 D.upgrade_continuous_item(entry)
 var row=HBoxContainer.new();st.parameter_box.add_child(row)
 st._button(row,'Duplicate',func():
  st._push_history();var copy=entry.duplicate(true);copy.id='accessory_'+str(collection.next_id);collection.next_id+=1;copy.name+=' copy';collection.items.append(copy);collection.active=copy.id;manager.request(copy.id);st._show_category('Accessories'))
 st._button(row,'Remove',func():st._push_history();manager.remove(entry.id);collection.items.erase(entry);collection.active='';st._show_category('Accessories'))
 st._button(st.parameter_box,'Reset accessory',func():
  st._push_history();var replacement=D.new_item(entry.family,entry.id);replacement.name=entry.name;replacement.enabled=entry.enabled;var index=collection.items.find(entry);collection.items[index]=replacement;manager.request(replacement.id);st._show_category('Accessories'))
 var enabled=CheckBox.new();enabled.text='Visible';enabled.button_pressed=entry.enabled;enabled.toggled.connect(func(v):st._push_history();entry.enabled=v;manager.update_transform(entry.id));row.add_child(enabled)
 var name_edit=LineEdit.new();name_edit.text=entry.name;name_edit.placeholder_text='Accessory name';name_edit.text_submitted.connect(func(v):st._push_history();entry.name=v.left(80));st.parameter_box.add_child(name_edit)
 if not D.shared_item(entry):
  st._symmetry_row(bool(entry.symmetrical),str(entry.side),func(v):
   st._push_history();entry.symmetrical=v
   manager.request(entry.id)
   st._show_category('Accessories'),func(side):
   entry.side=side
   manager.request(entry.id)
   st._show_category('Accessories'))
 st._label('Click an accessory in the viewport to select it. Right-drag orbits; middle-drag pans.')
 var notice=manager.overlap_notice(entry.id)
 if notice!='':st._label(notice)
 if entry.family=='Hair ornament':st._label('Fits the current hair surface; bare areas fall back to scalp. Hair edits queue a fitted update.')
 if entry.family=='Mask':st._label('Cosmetic accessory only; filter geometry does not imply protective capability.')
 st.accessory_count_label=Label.new();st.parameter_box.add_child(st.accessory_count_label);st._accessory_counts_changed()
 var tabs=OptionButton.new()
 for title in ['Design','Components','Materials','Placement']:tabs.add_item(title)
 tabs.select(['Design','Components','Materials','Placement'].find(st.accessory_tab));tabs.item_selected.connect(func(i):st.accessory_tab=tabs.get_item_text(i);st._show_category('Accessories'));st.parameter_box.add_child(tabs)
 match st.accessory_tab:
  'Design':
   var preset=OptionButton.new();preset.add_item('Starting design…');var names=D.presets(entry.family).keys()
   for name_ in names:
    if entry.family in ['Monocle','Torso ornament','Hair fastener','Body adornment','Leg adornment','Hand chain','Neckwear','Toe rings','Nail ornaments','Head wrap','Headpiece','Eyepatch','Goggles','Earrings','Necklace','Rings','Hat','Mask','Bracelet','Arm band','Anklet','Watch','Piercing','Belt','Hair ornament']:preset.add_icon_item(load('res://character_lab/scripts/accessories/design_icons.gd').icon(entry.family,D.presets(entry.family)[name_]),name_)
    else:preset.add_icon_item(_profile_icon(D.presets(entry.family)[name_].get('frame_shape','Round')),name_)
   preset.item_selected.connect(func(i):
    if i==0:return
    st._push_history();D.apply_preset(entry,names[i-1]);manager.request(entry.id);st._show_category('Accessories'))
   st.parameter_box.add_child(preset)
   var component=OptionButton.new()
   var sections=[]
   for c in D.schema(entry.family):
    if not _applicable(entry,c):continue
    if not _component_toggle(c) and not c.section in sections:sections.append(c.section)
   for title in sections:component.add_item(title)
   component.select(maxi(0,sections.find(st.accessory_design_component)));component.item_selected.connect(func(i):st.accessory_design_component=sections[i];st._show_category('Accessories'))
   if sections.size()>1:st.parameter_box.add_child(component)
   else:component.free()
   var selected_section=str(sections[maxi(0,sections.find(st.accessory_design_component))]) if not sections.is_empty() else ''
   var previous=''
   for c in D.schema(entry.family):
    if not _applicable(entry,c):continue
    if c.section!=selected_section:continue
    if _component_toggle(c):continue
    if str(c.section)!=previous:previous=str(c.section);st._label(previous,16)
    _parameter(st,entry,c)
   if not selected_section.is_empty():
    st._button(st.parameter_box,'Randomize '+selected_section,func():
     st._push_history();var changes=load('res://character_lab/scripts/accessories/randomization.gd').component_values(entry,selected_section,int(st.config.seed))
     for spec in D.schema(entry.family):
      if changes.has(spec.id) and _applicable(entry,spec):_change(st,entry,spec,changes[spec.id])
     st._show_category('Accessories'))
  'Components':
   st._button(st.parameter_box,'Edit component color / roughness / metallic',func():st.accessory_tab='Materials';st._show_category('Accessories'))
   for c in D.schema(entry.family):
    if not _applicable(entry,c):continue
    if _component_toggle(c):_parameter(st,entry,c)
  'Materials':_materials(st,entry)
  'Placement':_placement(st,entry)
 var saves=HBoxContainer.new();st.parameter_box.add_child(saves)
 st._button(saves,'Save design',func():_file_dialog(st,entry,false))
 st._button(saves,'Load design',func():_file_dialog(st,entry,true))
 st._button(st.parameter_box,'Randomize coherent design',func():
  st._push_history();var rng=RandomNumberGenerator.new();rng.seed=int(st.config.seed)+int(collection.next_id)*701+int(entry.get('random_step',0));entry.random_step=int(entry.get('random_step',0))+1
  var names=D.presets(entry.family).keys();D.apply_preset(entry,names[rng.randi_range(0,names.size()-1)]);
  if entry.parameters.has('lens_width'):entry.parameters.lens_width=clampf(float(entry.parameters.lens_width)*rng.randf_range(.92,1.08),28.,70.);entry.parameters.lens_height=clampf(float(entry.parameters.lens_height)*rng.randf_range(.92,1.08),16.,60.)
  manager.request(entry.id);st._show_category('Accessories'))
 _legacy(st)
# All current boolean schema controls enable optional physical components.
# Classify by meaning/type, not the spelling of a design-section heading.
static func _component_toggle(c:Dictionary)->bool:
 return c.get('type','')=='bool' or c.get('section','')=='Components'
static func _focus(st)->void:
 if not st.camera_auto_fit:return
 var region={'Eyes':'Eyes','Head':'Head','Hair':'Hair','Face':'Face','Neck':'Neck','Ears':'Ears','Arms':'Arms','Wrists':'Hands','Hands':'Hands','Torso & Waist':'Torso','Legs & Feet':'Legs'}.get(st.accessory_category,'Body')
 var original=str(st.category);st.category=region;st._smooth_frame_region();st.category=original
 st.camera_target_yaw=PI*.5 if region=='Ears' else 0.
 var item:Dictionary=st.accessory_manager.item(str(st.config.accessory_collection.active))
 if not item.is_empty() and D.category_for(item.family)==st.accessory_category:
  if region in ['Arms','Hands','Legs']:
   if item.symmetrical:
    st.camera_target_distance=maxf(st.camera_target_distance,absf(st.camera_target_pivot.x)*4.2);st.camera_target_pivot.x=0.
   elif item.side=='Right':st.camera_target_pivot.x=-absf(st.camera_target_pivot.x)
  if region=='Ears':st.camera_target_yaw=0. if item.symmetrical else PI*.5 if item.side=='Left' else -PI*.5
 # Called only by an explicit category/item selection, never by a slider redraw.
static func _legacy(st)->void:
 if not st.wearables_api.has_accessories(st.config):return
 st._button(st.parameter_box,'Retained earlier accessory settings',func():st.accessory_legacy=not st.accessory_legacy;st._show_category('Accessories'))
 if st.accessory_legacy:st._grouped_property_controls('Accessories')
static func _applicable(entry:Dictionary,c:Dictionary)->bool:
 var p:Dictionary=entry.parameters.duplicate()
 if not entry.symmetrical and not D.shared_control(entry,c):p.merge(entry.side_parameters.get('left' if entry.side=='Left' else 'right',{}),true)
 var id=str(c.id);var family=str(entry.family);var construction=str(p.get('construction',''))
 if id=='custom_profile' and p.get('frame_shape','')!='Custom':return false
 if family in ['Rings','Toe rings']:
  if id in ['engraving_depth','engraving_repeat'] and p.get('engraving','None')=='None':return false
  if id in ['setting_shape','setting_size'] and not p.setting:return false
  if id=='setting_height' and not p.setting and not p.gems:return false
  if id in ['gem_count','gem_offset','gem_shape','gem_size','prongs'] and not p.gems:return false
 if family=='Necklace':
  if id in ['link_size','link_spacing','link_shape'] and construction!='Chain':return false
  if id=='beads' and construction=='Beads':return false
  if id in ['bead_count','bead_size','bead_spacing'] and not p.beads and construction!='Beads':return false
  if id.begins_with('pendant_') and not p.pendant:return false
 if family=='Hat':
  if id=='fold_depth' and construction!='Beanie':return false
  if id=='roundness' and p.crown_shape!='Dome' and not construction in ['Cap','Beanie']:return false
  if (id.begins_with('brim_') or id=='front_bias') and not p.brim:return false
  if id in ['band_height','band_width'] and not p.band:return false
  if id in ['panel_count','seam_strength'] and not p.seams:return false
 if family=='Monocle':
  if id.begins_with('chain_') and id!='chain_enabled' and not p.chain_enabled:return false
  if id=='chain_link' and p.chain_style!='Linked':return false
 if family=='Torso ornament':
  if id=='roundness' and p.profile=='Oval':return false
  if id=='rim_width' and not p.rim:return false
  if id in ['ornament_profile','ornament_size'] and not p.ornament:return false
  if id=='fastener_width' and not p.fastener:return false
 if family=='Hair fastener':
  if construction=='Hair sticks' and id in ['target','position','spacing','width','thickness','ruffle_depth','ruffle_count','bead_shape','link_size','wire']:return false
  if id in ['quantity','spacing'] and construction in ['Hair tie','Scrunchie']:return false
  if id=='spacing' and int(p.quantity)<2:return false
  if id in ['ruffle_depth','ruffle_count'] and construction!='Scrunchie':return false
  if id=='bead_shape' and construction!='Beads':return false
  if id in ['link_size','wire'] and construction!='Linked cuffs':return false
  if id=='trim_width' and not p.trim:return false
  if id in ['ornament_count','ornament_size'] and not p.ornaments:return false
 if family=='Body adornment':
  if id in ['strap_width','strap_thickness','waist_width'] and construction=='Chains':return false
  if id in ['link_size','wire'] and construction!='Chains':return false
  if id=='waist_width' and not p.waistband:return false
  if id=='join_height' and p.layout!='V front':return false
  if id=='connector_size' and not p.connectors:return false
  if id in ['ornament_shape','ornament_size'] and not p.ornament:return false
 if family=='Leg adornment':
  if id in ['span','turns'] and construction=='Solid band':return false
  if id in ['link_size','wire'] and construction!='Chain':return false
  if id in ['width','thickness','trim','trim_width'] and construction=='Chain':return false
  if id=='trim_width' and not p.trim:return false
  if id in ['fastener_width','fastener_height'] and not p.fastener:return false
  if id in ['ornament_count','ornament_size'] and not p.ornaments:return false
 if family=='Hand chain':
  if id in ['charm_shape','charm_size','charm_position'] and not p.charm:return false
  if id=='spread' and int(p.strands)==1:return false
 if family=='Neckwear':
  if id=='fold_count' and float(p.fold_depth)<=0.:return false
  if id=='wraps' and construction!='Loop scarf':return false
  if id=='collar_flare' and construction!='Decorative collar':return false
  if id=='length_cm' and construction=='Decorative collar':return false
  if id in ['tail_length','tail_width','tail_spread','tail_stagger'] and (not p.tails or construction=='Decorative collar'):return false
  if id=='tails' and construction=='Decorative collar':return false
  if id=='trim_width' and not p.trim:return false
  if id=='clasp_size' and not p.clasp:return false
 if family=='Nail ornaments':
  if id=='trim_thickness' and not p.edge_trim:return false
  if id in ['gem_shape','gem_size','gem_count','gem_spacing'] and not p.gems:return false
 if family=='Head wrap':
  if id=='layers' and construction!='Turban':return false
  if id=='knot_size' and not p.knot:return false
  if id in ['tail_length','tail_width','tail_spread'] and not p.tails:return false
  if id=='edge_width' and not p.edge_trim:return false
 if family=='Headpiece':
  if id=='arc_coverage' and construction!='Tiara':return false
  if id in ['peak_height','peak_count','peak_roundness'] and not p.crest:return false
  if id in ['jewel_shape','jewel_size','jewel_count'] and not p.jewels:return false
  if id=='trim_thickness' and not p.trim:return false
 if family in ['Eyepatch','Goggles']:
  if id=='roundness' and p.profile not in ['Rectangle','Shield']:return false
  if c.section=='Straps' and id!='straps' and not p.straps:return false
  if id=='strap_spacing' and p.strap_layout!='Double':return false
  if id=='padding_width' and not p.padding:return false
  if id=='edge_width' and not p.edge_trim:return false
  if id=='buckle_size' and not p.buckle:return false
  if id in ['spacing','bridge_height'] and family=='Goggles' and p.construction=='Single visor':return false
 if c.has('construction_options') and not construction in c.construction_options:return false
 if family=='Monocle' and not entry.symmetrical and (c.component=='Bridge' or id in ['brow_bar','double_bridge']):return false
 if family in ['Glasses','Sunglasses','Monocle']:
  if c.component in ['Tips','Hinges'] and not p.temples:return false
  if id=='hinge_size' and not p.hinges:return false
  if id=='tip_taper' and p.tip_profile!='Tapered':return false
  if id=='corner_roundness' and not p.frame_shape in ['Rectangle','Square','Browline','Wayfarer'] and not (float(p.shape_blend)>0. and p.blend_shape in ['Rectangle','Square','Browline','Wayfarer']):return false
  if c.section=='Lenses' and id!='lenses' and not p.lenses:return false
  if c.section=='Temples' and id!='temples' and not p.temples:return false
 if family=='Earrings':
  var kind=str(p.earring_type)
  if id in ['profile','width','curvature'] and kind in ['Stud','Drop','Industrial']:return false
  if id=='diameter' and kind in ['Stud','Drop']:return false
  if id=='thickness' and kind=='Stud':return false
  if id=='orientation' and kind in ['Stud','Industrial']:return false
  if id=='ornaments' and kind=='Stud':return false
  if id in ['ornament_size','ornament_count','ornament_shape'] and not p.ornaments and kind!='Stud':return false
  if id in ['drop_length','links','link_count','link_width'] and p.earring_type!='Drop':return false
  if id in ['link_count','link_width'] and not p.links:return false
 if family in ['Bracelet','Arm band','Anklet','Watch']:
  if id=='opening' and construction!='Open cuff':return false
  if id in ['bead_count','bead_size'] and construction!='Beads':return false
  if id in ['link_size','link_thickness'] and construction!='Chain':return false
  if id in ['ornament_count','ornament_size','ornament_shape'] and not p.ornaments:return false
  if id in ['clasp_style','clasp_thickness','buckle_size'] and not p.clasp:return false
  if id=='width' and construction in ['Beads','Chain'] and not p.edge_trim and not p.clasp:return false
  if id=='corner_roundness' and family=='Watch' and not p.case_shape in ['Square','Rectangle']:return false
 if family=='Watch' and id=='marker_size' and p.face_style=='Digital':return false
 if family=='Piercing':
  if id.begins_with('chain_') and construction!='Facial chain':return false
  if id in ['diameter','curvature','angle','thickness'] and construction=='Facial chain':return false
  if id=='diameter' and construction=='Stud':return false
  if id=='curvature' and not construction in ['Open ring','Curved bar']:return false
  if id in ['ornament','ornament_size','ornament_shape'] and construction=='Hoop':return false
  if id in ['ornament_size','ornament_shape'] and not p.ornament:return false
 if family=='Mask' and construction=='Bandana':
  if id in ['height','chin_coverage','jaw_coverage','lower_edge','fastening','strap_width','strap_thickness','strap_height','strap_spacing','strap_tension','buckle_size','buckles','straps','filters','vents','nose_bridge','eye_lenses','ornaments'] or id.begins_with('filter_') or id.begins_with('vent_') or id.begins_with('eye_') or id.begins_with('lens_') or id.begins_with('ornament_') or id.begins_with('panel_'):return false
  if id in ['tie_width','tie_length'] and not p.get('rear_tie',true):return false
 if family=='Mask' and construction=='Decorative eye mask' and id in ['upper_edge','lower_edge']:return false
 if family=='Mask' and construction!='Bandana':
  if id in ['fastening','strap_width','strap_thickness','strap_spacing','strap_tension'] and not p.straps:return false
  if id=='strap_height' and not p.straps and not p.buckles:return false
  if id=='strap_spacing' and p.fastening=='Head straps':return false
  if id=='buckle_size' and not p.buckles:return false
  # Vent bars are attached using the same filter footprint, including when
  # the cylindrical filters themselves are disabled.
  if id in ['filter_size','filter_depth','filter_spacing'] and not p.filters and not p.vents:return false
  if id=='vent_count' and not p.vents:return false
  if (id.begins_with('lens_') or id=='gradient_tint') and not p.eye_lenses:return false
  if id in ['ornament_count','ornament_size'] and not p.ornaments:return false
 if family=='Mask' and id.begins_with('panel_'):
  if construction in ['Full face rigid','Decorative eye mask']:return false
  if id!='panel_style' and p.get('panel_style','None')=='None':return false
  if id.begins_with('panel_mesh_') and p.panel_style!='Mesh insert':return false
  if id=='panel_thickness' and p.panel_style!='Solid plate':return false
 if family=='Goggles' and id.begins_with('vent_') and not p.get('ventilation',false):return false
 if family=='Goggles' and id=='vent_position' and p.construction=='Single visor':return false
 if family=='Belt':
  var keepers=p.get('keepers',false) and construction!='Waist chain';var slots=p.get('slots',false) and construction=='Leather belt'
  if id in ['buckle_height','buckle_thickness','buckle_shape'] and not p.buckle:return false
  if id=='buckle_height' and p.buckle_shape=='Round':return false
  if id in ['buckle_width','buckle_offset'] and not p.buckle and not keepers and not slots:return false
  if id in ['chain_size','chain_thickness'] and construction!='Waist chain' and not p.drop_chain:return false
  if id=='drop_chain_depth' and not p.drop_chain:return false
  if id=='width' and construction=='Waist chain' and not p.edge_trim:return false
  if (id=='slots' or id.begins_with('slot_')) and construction!='Leather belt':return false
  if id.begins_with('slot_') and not p.get('slots',false):return false
  if id=='slot_spacing' and int(p.slot_count)<2:return false
  if (id=='keepers' or id.begins_with('keeper_')) and p.construction=='Waist chain':return false
  if id.begins_with('keeper_') and not p.get('keepers',false):return false
  if id=='keeper_spacing' and int(p.keeper_count)<2:return false
 if family=='Belt' and id in ['stud_spacing','stud_size'] and not p.studs:return false
 if family=='Hair ornament':
  if id=='teeth' and construction!='Barrette':return false
  if id=='teeth_count' and (construction!='Barrette' or not p.teeth):return false
  if id=='curvature' and not construction in ['Barrette','Hairpin']:return false
  if id=='thickness' and construction=='Bow':return false
  if id in ['ornament_count','ornament_size'] and not p.ornaments:return false
  if id=='ribbon_tail' and not p.ribbon:return false
  if id=='ribbon_fold' and not p.ribbon and construction!='Bow':return false
  if construction=='Headband':
   if id in ['angle','height','tilt'] and not p.ornaments and not p.ribbon:return false
   if id=='length' and (not p.ornaments or int(p.ornament_count)<2):return false
 return true
static func _visibility_key(entry:Dictionary)->PackedStringArray:
 var result=PackedStringArray()
 for spec in D.schema(entry.family):
  if _applicable(entry,spec):result.append(str(spec.id))
 return result
static func _refresh_numeric_visibility(st,entry:Dictionary,before:PackedStringArray)->void:
 # Refresh only after editing finishes (or a keyboard step), never discard a
 # slider mid-drag. Most numeric edits leave this small applicability key alone.
 if st.category!='Accessories' or str(st.config.accessory_collection.active)!=str(entry.id):return
 if _visibility_key(entry)!=before:st.call_deferred('_show_category','Accessories')
static func _parameter(st,entry:Dictionary,c:Dictionary)->void:
 var side='left' if entry.side=='Left' else 'right';var value=entry.parameters[c.id]
 if not entry.symmetrical and not D.shared_control(entry,c):value=entry.side_parameters.get(side,{}).get(c.id,value)
 var row=HBoxContainer.new();st.parameter_box.add_child(row);var label=Label.new();label.text=c.label;label.size_flags_horizontal=Control.SIZE_EXPAND_FILL;row.add_child(label)
 st._button(row,'Reset',func():st._push_history();_change(st,entry,c,c.default);st._show_category('Accessories'))
 if c.type=='profile':
  var editor=load('res://character_lab/scripts/accessories/profile_editor.gd').new();st.parameter_box.add_child(editor);editor.configure(value);editor.edit_started.connect(st._push_history);editor.values_changed.connect(func(points):_change(st,entry,c,points))
 elif c.type=='float':
  var h=HBoxContainer.new();st.parameter_box.add_child(h);var slider=HSlider.new();slider.min_value=c.min;slider.max_value=c.max;slider.step=c.step;slider.value=value;slider.size_flags_horizontal=Control.SIZE_EXPAND_FILL;h.add_child(slider)
  var spin=SpinBox.new();spin.min_value=c.min;spin.max_value=c.max;spin.step=c.step;spin.value=value;h.add_child(spin)
  var visible_before=_visibility_key(entry);var dragging=[false]
  slider.drag_started.connect(func():dragging[0]=true;st._push_history());slider.drag_ended.connect(func(_changed):dragging[0]=false;_refresh_numeric_visibility(st,entry,visible_before));spin.get_line_edit().focus_entered.connect(st._push_history)
  slider.value_changed.connect(func(v):spin.set_value_no_signal(v);_change(st,entry,c,v);if not dragging[0]:_refresh_numeric_visibility(st,entry,visible_before))
  spin.value_changed.connect(func(v):slider.set_value_no_signal(v);_change(st,entry,c,v);if not spin.get_line_edit().has_focus():_refresh_numeric_visibility(st,entry,visible_before))
  spin.get_line_edit().focus_exited.connect(func():_refresh_numeric_visibility(st,entry,visible_before));spin.get_line_edit().text_submitted.connect(func(_text):_refresh_numeric_visibility(st,entry,visible_before))
 elif c.type=='bool':
  var toggle=CheckBox.new();toggle.text='Included';toggle.button_pressed=bool(value);toggle.toggled.connect(func(v):st._push_history();_change(st,entry,c,v));st.parameter_box.add_child(toggle)
 elif c.type=='enum':
  var picker=OptionButton.new()
  for option in c.options:
   if c.id=='clasp_style':picker.add_icon_item(load('res://character_lab/scripts/accessories/design_icons.gd').clasp_icon(option),option)
   elif c.id=='tip_profile':picker.add_icon_item(load('res://character_lab/scripts/accessories/design_icons.gd').tip_icon(option),option)
   elif c.id in ['frame_shape','blend_shape','lens_shape']:picker.add_icon_item(_profile_icon(option),option)
   elif c.id in ['construction','earring_type','case_shape','face_style','chain_style'] or (entry.family in ['Eyepatch','Goggles','Nail ornaments'] and c.id=='profile'):
    var preview=entry.parameters.duplicate();preview[c.id]=option;var texture=load('res://character_lab/scripts/accessories/design_icons.gd').icon(entry.family,preview)
    if texture!=null:picker.add_icon_item(texture,option)
    else:picker.add_item(option)
   else:picker.add_item(option)
  picker.select(maxi(0,c.options.find(value)));picker.item_selected.connect(func(i):st._push_history();_change(st,entry,c,picker.get_item_text(i)));st.parameter_box.add_child(picker)
static func _change(st,entry:Dictionary,c:Dictionary,value)->void:
 if D.shared_control(entry,c) or entry.symmetrical:
  entry.parameters[c.id]=value
  for side in ['left','right']:entry.side_parameters[side].erase(c.id)
 else:entry.side_parameters['left' if entry.side=='Left' else 'right'][c.id]=value
 if c.id=='construction':
  # Normalize shared construction and selected-side dimensions/materials before
  # queuing a worker snapshot, not later in the deferred panel redraw.
  D.upgrade_continuous_item(entry)
 if c.id=='blend_shape' and float(entry.parameters.get('shape_blend',0.))<.001:
  if entry.symmetrical:entry.parameters.shape_blend=1.
  else:entry.side_parameters['left' if entry.side=='Left' else 'right'].shape_blend=1.
 if c.type in ['enum','bool']:st.call_deferred('_show_category','Accessories')
 if c.id in ['construction','chain_style','panel_style']:D.construction_materials(entry);st.accessory_manager.update_materials(entry.id);st.call_deferred('_show_category','Accessories')
 if entry.family in ['Rings','Toe rings'] and str(c.id).begins_with('engraving'):
  st.accessory_manager.update_materials(entry.id);return
 if c.id in ['lens_tint','lens_transparency','lens_roughness','lens_reflectivity','gradient_tint','glass_tint','glass_transparency']:st.accessory_manager.update_materials(entry.id);return
 var whole=c.component=='All' or c.id in ['frame_shape','lens_shape','blend_shape','shape_blend','frame_width','frame_height','frame_depth','frame_curvature','corner_roundness','upper_curve','lower_curve','lens_spacing','lens_width','lens_height','frame_thickness','lens_thickness','lens_inset']
 var parts:Array=[] if whole else [c.component]
 if not whole:
  if entry.family in ['Glasses','Sunglasses','Monocle'] and c.id in ['rim_coverage','lenses','bridge_position']:parts=[c.component,'Pads']
  elif entry.family=='Headset' and c.component=='Band':parts=['Band','BandPadding','Yokes']
  elif entry.family=='Earrings' and c.id=='thickness':parts=['Frame','Links']
  elif entry.family=='Necklace' and c.id=='thickness':parts=['Chain','Pendant','Beads','Clasp']
  elif entry.family=='Piercing' and c.id=='curvature':parts=['Metal','Ornament']
  elif entry.family=='Hair ornament' and c.id=='ribbon_fold':parts=['Body','Ribbon']
  elif entry.family=='Mask' and c.id=='strap_height':parts=['Straps','Buckles']
  elif entry.family=='Mask' and c.id in ['filter_size','filter_spacing','filter_depth']:parts=['Filters','Vents']
  elif entry.family=='Blindfold' and c.id=='eye_openings':parts=['Fabric','Trim']
  elif entry.family=='Torso ornament' and c.component=='Body':parts=[]
  elif entry.family=='Hair fastener' and c.component=='Band':parts=['Band','Trim','Ornaments','Chain']
  elif entry.family=='Body adornment' and c.id=='strap_thickness':parts=[]
  elif entry.family=='Body adornment' and c.component=='Paths':parts=['Paths','Connectors','Ornament']
  elif entry.family=='Leg adornment' and c.component=='Band':parts=['Band','Trim','Fastener','Ornaments']
  elif entry.family=='Hand chain' and c.component=='Chains':parts=['Chains','Charm']
  elif entry.family=='Neckwear':
   if c.component in ['Wrap','Tails']:parts=[c.component,'Trim','Clasp']
  elif entry.family=='Nail ornaments' and c.id in ['gems','gem_count','gem_size','gem_shape','gem_spacing']:parts=['Stones']
  elif entry.family=='Head wrap':
   if c.id in ['layers','edge_trim','edge_width']:parts=['Bands','Trim','Knot','Tails'] if c.id=='layers' else ['Trim']
   elif c.id=='knot_size':parts=['Knot','Tails']
  elif entry.family=='Headpiece':
   if c.id=='crest':parts=['Crest','Trim']
  elif entry.family in ['Eyepatch','Goggles']:
   if c.id in ['padding','padding_width']:parts=[]
   elif c.component=='Straps':parts=['Straps','Buckle']
   elif c.id=='rim_width':parts=['Frame','Bridge']
  elif entry.family=='Belt' and c.id=='buckle_width':parts=['Buckle','Keepers','Band','SlotEdges']
  elif entry.family=='Watch' and c.component=='Face':parts=['Dial','Hands']
  elif entry.family=='Hat' and c.id in ['crown_taper','roundness','crown_curve','fold_depth']:parts=['Crown','Band','Seams']
  elif entry.family=='Mask' and c.id in ['smoothness','pleat_depth','pleat_count','thickness']:parts=['Body','Edges','Seams','Straps','Buckles','Bridge','Lenses','Ornaments','Panel','PanelFrame']
  elif entry.family in ['Rings','Toe rings'] and c.id=='band_thickness':parts=[]
  elif entry.family in ['Rings','Toe rings'] and c.id in ['gem_size','gem_count','gem_shape','gem_offset','gems']:parts=['Stones','Prongs']
  elif entry.family in ['Glasses','Sunglasses','Monocle'] and c.component=='Temples':parts=['Temples','Tips','Hinges','Accents'] if c.id=='hinge_position' else ['Temples','Tips','Hinges']
  elif c.id=='frame_thickness':parts=['Frame','Accents']
 st.accessory_manager.request(entry.id,parts)
static func _materials(st,entry:Dictionary)->void:
 st._label('Whole accessory palette',16)
 for colors_only in [false,true]:
  st._button(st.parameter_box,'Randomize all colors' if colors_only else 'Randomize all materials',func():
   st._push_history();var keys=[]
   for part_ in D.material_parts(entry.family):
    for key_ in _material_keys(entry,part_):
     if not key_ in keys:keys.append(key_)
   load('res://character_lab/scripts/accessories/randomization.gd').materials(entry,keys,int(st.config.seed),colors_only);st.accessory_manager.update_materials(entry.id)
   if not colors_only:_material_geometry(st,entry,'Body')
   st._show_category('Accessories'))
 st._label('Component material',16)
 var selector=OptionButton.new();var parts=D.material_parts(entry.family)
 for part in parts:selector.add_item({'PanelFrame':'Panel frame','SlotEdges':'Slot edging'}.get(part,part))
 selector.select(maxi(0,parts.find(st.accessory_material_part)));selector.item_selected.connect(func(i):st.accessory_material_part=parts[i];st._show_category('Accessories'));st.parameter_box.add_child(selector)
 var part=parts[selector.selected];st.accessory_material_part=part;var key=part if D.shared_material(entry,part) or entry.symmetrical else part+'_'+entry.side
 if not entry.materials.has(key):key=part
 var actions=HBoxContainer.new();st.parameter_box.add_child(actions)
 for colors_only in [false,true]:
  st._button(actions,'Randomize color' if colors_only else 'Randomize material',func():
   st._push_history();load('res://character_lab/scripts/accessories/randomization.gd').materials(entry,_material_keys(entry,part),int(st.config.seed),colors_only);st.accessory_manager.update_materials(entry.id)
   if not colors_only:_material_geometry(st,entry,part)
   st._show_category('Accessories'))
 var cfg:Dictionary=entry.materials[key];var types=D.MATERIALS.keys();var picker=OptionButton.new()
 for type_ in types:picker.add_icon_item(load('res://character_lab/scripts/accessories/design_icons.gd').material(D.MATERIALS[type_][0]),type_)
 picker.select(maxi(0,types.find(cfg.type)));picker.item_selected.connect(func(i):
  st._push_history();entry.materials_auto=false;var type_=types[i];var preset=D.MATERIALS[type_]
  for target in _material_keys(entry,part):entry.materials[target].merge({'type':type_,'color':preset[0],'metallic':preset[1],'roughness':preset[2]},true)
  st.accessory_manager.update_materials(entry.id);_material_geometry(st,entry,part);st._show_category('Accessories'))
 st.parameter_box.add_child(picker)
 var color=ColorPickerButton.new();color.edit_alpha=false;color.color=Color(str(cfg.color));color.pressed.connect(st._push_history);color.color_changed.connect(func(v):
  entry.materials_auto=false
  for target in _material_keys(entry,part):entry.materials[target].color=v.to_html(false)
  st.accessory_manager.update_materials(entry.id))
 st._label('Color');st.parameter_box.add_child(color)
 for prop in ['metallic','roughness','wear']:
  if prop=='wear' and (str(part).begins_with('Lenses') or str(part).begins_with('Glass')):continue
  st._label(prop.capitalize());var slider=HSlider.new();slider.min_value=0.;slider.max_value=1.;slider.step=.01;slider.value=cfg[prop];slider.drag_started.connect(st._push_history)
  slider.value_changed.connect(func(v):
   entry.materials_auto=false
   for target in _material_keys(entry,part):
    entry.materials[target][prop]=v
    if prop=='roughness':entry.materials[target].manual_roughness=true
   st.accessory_manager.update_materials(entry.id))
  st.parameter_box.add_child(slider)
static func _material_geometry(st,entry:Dictionary,part:String)->void:
 if not entry.materials.has(part):return
 if D.material_construction(entry,part,str(entry.materials[part].type)):
  st.accessory_manager.request(entry.id);st._status('Mask construction matched to material: '+str(entry.parameters.construction))
static func _material_keys(entry:Dictionary,part:String)->Array:return [part,part+'_Left',part+'_Right'] if entry.symmetrical or D.shared_material(entry,part) else [part+'_'+entry.side]
static func _placement(st,entry:Dictionary)->void:
 for group in ['position_mm','rotation_deg']:
  st._label('Position (mm)' if group=='position_mm' else 'Rotation (degrees)',16)
  for axis in 3:
   var row=HBoxContainer.new();st.parameter_box.add_child(row);var label=Label.new();label.text=['X','Y','Z'][axis];row.add_child(label);var spin=SpinBox.new();spin.min_value=-150. if group=='position_mm' else -180.;spin.max_value=-spin.min_value;spin.step=.5;spin.value=entry.placement[group][axis];spin.size_flags_horizontal=Control.SIZE_EXPAND_FILL;row.add_child(spin)
   spin.get_line_edit().focus_entered.connect(st._push_history);spin.value_changed.connect(func(v):entry.placement[group][axis]=v;st.accessory_manager.update_transform(entry.id))
 st._label('Uniform scale');var scale=HSlider.new();scale.min_value=.5;scale.max_value=2.;scale.step=.01;scale.value=entry.placement.scale;scale.drag_started.connect(st._push_history);scale.value_changed.connect(func(v):entry.placement.scale=v;st.accessory_manager.update_transform(entry.id));st.parameter_box.add_child(scale)
 st._button(st.parameter_box,'Reset placement',func():st._push_history();entry.placement={'position_mm':[0.,0.,0.],'rotation_deg':[0.,0.,0.],'scale':1.};st.accessory_manager.update_transform(entry.id);st._show_category('Accessories'))
 st._button(st.parameter_box,'Fit to current anatomy',func():st.accessory_manager.request(entry.id))
static func _file_dialog(st,entry:Dictionary,loading:bool)->void:
 var dialog=FileDialog.new();dialog.access=FileDialog.ACCESS_FILESYSTEM;dialog.file_mode=FileDialog.FILE_MODE_OPEN_FILE if loading else FileDialog.FILE_MODE_SAVE_FILE;dialog.filters=PackedStringArray(['*.accessory.json ; Accessory parameter preset']);dialog.current_file=entry.name.validate_filename()+'.accessory.json';st.add_child(dialog)
 dialog.file_selected.connect(func(path):
  if loading:
   var parsed=JSON.parse_string(FileAccess.get_file_as_string(path));var checked=D.validate(parsed)
   if not checked.ok or checked.data.items.is_empty():st._status(checked.get('error','No accessory in preset.'));dialog.queue_free();return
   st._push_history();var replacement:Dictionary=checked.data.items[0];replacement.id=entry.id;var index=st.config.accessory_collection.items.find(entry);st.config.accessory_collection.items[index]=replacement;st.accessory_manager.request(entry.id);st._show_category('Accessories')
  else:
   var file=FileAccess.open(path,FileAccess.WRITE)
   if file:file.store_string(JSON.stringify({'version':1,'next_id':2,'active':entry.id,'items':[entry]},'\t'));st._status('Accessory parameter preset saved.')
   else:st._status('Could not save accessory preset.')
  dialog.queue_free())
 dialog.canceled.connect(dialog.queue_free);dialog.popup_centered_ratio(.7)

static var icons={}
static func _profile_icon(shape:String)->Texture2D:
 if icons.has(shape):return icons[shape]
 var pts=[]
 for i in 49:
  var p=load('res://character_lab/scripts/accessories/glasses.gd').profile(TAU*i/48,shape,.45,1.)
  pts.append('%.2f,%.2f' % [48.+p.x*35.,35.-p.y*24.])
 var svg='<svg xmlns="http://www.w3.org/2000/svg" width="96" height="70"><rect width="96" height="70" rx="8" fill="#172333"/><polygon points="%s" fill="#426272" stroke="#c6d5e5" stroke-width="3"/></svg>' % ' '.join(pts)
 var image=Image.new();image.load_svg_from_string(svg);var texture=ImageTexture.create_from_image(image);icons[shape]=texture;return texture
