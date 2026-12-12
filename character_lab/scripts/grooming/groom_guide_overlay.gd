extends Control
var studio:Node
func _ready():mouse_filter=Control.MOUSE_FILTER_IGNORE;set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
func _process(_dt):visible=is_instance_valid(studio) and studio.category in ['Hair Edit','Sculpt','Paint / Scars'];if visible:queue_redraw()
func _draw():
 if not visible or not is_instance_valid(studio):return
 var hint=studio.image_placement_hint()
 if hint!='':
  var origin=Vector2(220,size.y-105);var width=maxf(240.,size.x-575.);draw_style_box(_hint_box(),Rect2(origin-Vector2(8,19),Vector2(width,54)))
  var lines=hint.split('\n')
  for i in lines.size():draw_string(ThemeDB.fallback_font,origin+Vector2(0,i*21),lines[i],HORIZONTAL_ALIGNMENT_LEFT,width-16,13,Color('#dce7f1'))
 if studio.category in ['Sculpt','Paint / Scars','Hair Edit']:
  if studio.tool_interaction=='Navigate' or studio.navigation_space:return
  var settings=studio.hair_mesh_settings if studio.category=='Hair Edit' else studio.sculpt_settings if studio.category=='Sculpt' else studio.paint_brush
  if not studio.sculpt_hit.is_empty():
   var point:Vector3=studio.sculpt_hit.position;var a=studio.camera.unproject_position(point);var b=studio.camera.unproject_position(point+studio.camera.global_basis.x*float(settings.radius));var radius=a.distance_to(b)
   if settings.get('shape',settings.get('pattern','Circle'))=='Square':draw_rect(Rect2(a-Vector2.ONE*radius,Vector2.ONE*radius*2.),Color('#ffc86a'),false,2.)
   else:draw_arc(a,radius,0,TAU,64,Color('#ffc86a'),2.,true)
  return
 for item in studio._guide_display():
  var points:PackedVector2Array=item.screen
  var color=Color('#ffc86a') if item.index==studio.guide_selected else Color('#6acee7')
  if points.size()>1:draw_polyline(points,color,2.,true)
  for i in points.size():draw_circle(points[i],6. if i>0 else 4.,color);draw_arc(points[i],8.,0,TAU,20,Color('#202635'),1.,true)

func _hint_box()->StyleBoxFlat:
 var box=StyleBoxFlat.new();box.bg_color=Color(.04,.07,.10,.9);box.set_corner_radius_all(5);return box
