extends Control
## Eight independent radial anchors form a smooth, closed, non-crossing outline.
signal edit_started
signal values_changed(values:Array)
var values:Array=[1.,1.,1.,1.,1.,1.,1.,1.]
var selected=-1
var dragging=false
func _ready():
 custom_minimum_size=Vector2(245,200);mouse_default_cursor_shape=Control.CURSOR_CROSS;mouse_filter=Control.MOUSE_FILTER_STOP
func configure(points:Array)->void:values=points.duplicate();queue_redraw()
static func radius(points:Array,angle:float)->float:
 var phase=fposmod(angle,TAU)/TAU*8.;var index=int(phase);var t=phase-index
 var a=float(points[posmod(index-1,8)]);var b=float(points[index%8]);var c=float(points[(index+1)%8]);var d=float(points[(index+2)%8])
 # Periodic Catmull-Rom, positive bounded radius prevents a self-crossing lens.
 return clampf(.5*((2.*b)+(-a+c)*t+(2.*a-5.*b+4.*c-d)*t*t+(-a+3.*b-3.*c+d)*t*t*t),.45,1.5)
func center()->Vector2:return Vector2(size.x*.5,95.)
func screen_point(angle:float,r:float)->Vector2:return center()+Vector2(cos(angle)*75.,-sin(angle)*48.)*r
func _draw():
 var box=StyleBoxFlat.new();box.bg_color=Color('#14202c');box.set_corner_radius_all(5);draw_style_box(box,Rect2(Vector2.ZERO,size))
 draw_line(center()-Vector2(113,0),center()+Vector2(113,0),Color('#3d4b59'));draw_line(center()-Vector2(0,73),center()+Vector2(0,73),Color('#3d4b59'))
 var outline=PackedVector2Array()
 for i in 129:
  var angle=TAU*i/128.;outline.append(screen_point(angle,radius(values,angle)))
 draw_colored_polygon(outline,Color('#294c62'));draw_polyline(outline,Color('#c9d9dc'),2.,true)
 for i in 8:draw_circle(screen_point(TAU*i/8.,float(values[i])),6.,Color('#ffce78') if i==selected else Color('#6bc6c9'))
 draw_string(ThemeDB.fallback_font,Vector2(9,18),'CUSTOM OUTLINE',HORIZONTAL_ALIGNMENT_LEFT,-1,12,Color('#d0dbe4'))
 draw_string(ThemeDB.fallback_font,Vector2(9,187),'Drag a handle • Reset restores a round profile',HORIZONTAL_ALIGNMENT_LEFT,-1,10,Color('#adbfcc'))
func _gui_input(event):
 if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT:
  if event.pressed:
   var best=400.;selected=-1
   for i in 8:
    var distance=screen_point(TAU*i/8.,float(values[i])).distance_squared_to(event.position)
    if distance<best:best=distance;selected=i
   if selected>=0:dragging=true;edit_started.emit();_drag(event.position)
  else:dragging=false
  accept_event()
 elif event is InputEventMouseMotion and dragging:_drag(event.position);accept_event()
func _drag(point:Vector2)->void:
 var offset=point-center();var direction=Vector2(cos(TAU*selected/8.),sin(TAU*selected/8.))
 values[selected]=snappedf(clampf(Vector2(offset.x/75.,-offset.y/48.).dot(direction),.45,1.5),.005)
 values_changed.emit(values.duplicate());queue_redraw()
