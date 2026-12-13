extends Control
signal edit_started
signal points_changed(values:Array)
signal point_selected(index:int)
const Profiles=preload("res://character_lab/scripts/curve_profiles.gd")
var profile="arms"
var channel="width"
var points:Array=[]
var selected=1
var dragging=false
var positive_limit=3.0
var negative_limit=.75
func _ready():
 custom_minimum_size=Vector2(275,270)
 mouse_default_cursor_shape=Control.CURSOR_CROSS
 focus_mode=Control.FOCUS_ALL
func configure(p:String,c:String,values:Array,index:int=1):
 profile=p;channel=c;points=values.duplicate();selected=clampi(index,0,points.size()-1);queue_redraw()
func plot()->Rect2:return Rect2(26,30,maxf(210,size.x-40),185)
func _point_position(i:int)->Vector2:
 var r=plot();var v=float(points[i]);var yy=r.get_center().y-v/(positive_limit if v>=0 else negative_limit)*r.size.y*0.5
 return Vector2(r.position.x+float(Profiles.SPECS[profile].knots[i])*r.size.x,yy)
func _draw():
 if points.is_empty():return
 var r=plot();var font=ThemeDB.fallback_font
 draw_style_box(_background(),Rect2(Vector2.ZERO,size))
 for j in 5:
  var yy=r.position.y+r.size.y*j/4.0
  draw_line(Vector2(r.position.x,yy),Vector2(r.end.x,yy),Color("303c4b"),1)
 draw_line(Vector2(r.position.x,r.get_center().y),Vector2(r.end.x,r.get_center().y),Color("7a899b"),1.5)
 draw_string(font,Vector2(5,18),"BOTH SIDES  |  "+channel.to_upper()+" PROFILE",HORIZONTAL_ALIGNMENT_LEFT,-1,12,Color("c9d7e6"))
 var curve=PackedVector2Array()
 for j in 121:
  var t=float(j)/120;var v=Profiles.sample(points,Profiles.SPECS[profile].knots,t)
  curve.append(Vector2(r.position.x+t*r.size.x,r.get_center().y-v/(positive_limit if v>=0 else negative_limit)*r.size.y*0.5))
 draw_polyline(curve,Color("6bc6c9"),2.5,true)
 for i in points.size():
  if profile=="torso" and i==points.size()-1:continue
  var p=_point_position(i)
  draw_line(Vector2(p.x,r.position.y),Vector2(p.x,r.end.y),Color(0.3,0.4,0.5,0.3),1)
  draw_circle(p,7 if i==selected else 5,Color("f6cf83") if i==selected else Color("d3eeee"))
  var label=str(Profiles.SPECS[profile].labels[i])
  draw_string(font,Vector2(p.x-16,r.end.y+18+(i%2)*15),label,HORIZONTAL_ALIGNMENT_LEFT,-1,10,Color("b7c9dc"))
 draw_string(font,Vector2(8,size.y-7),"Drag a point up = fuller, down = slimmer",HORIZONTAL_ALIGNMENT_LEFT,-1,11,Color("a8bdcf"))
func _background()->StyleBoxFlat:
 var style=StyleBoxFlat.new();style.bg_color=Color("121a25");style.set_corner_radius_all(5);return style
func _gui_input(event):
 if event is InputEventMouseButton and event.button_index==MOUSE_BUTTON_LEFT:
  if event.pressed:
   var best=INF
   for i in points.size():
    if profile=="torso" and i==points.size()-1:continue
    var d=_point_position(i).distance_squared_to(event.position)
    if d<best:best=d;selected=i
   grab_focus();edit_started.emit();point_selected.emit(selected);dragging=true;_drag(event.position)
  else:dragging=false
  accept_event()
 elif event is InputEventMouseMotion and dragging:
  _drag(event.position);accept_event()
func _drag(pos:Vector2):
 var r=plot();var normalized=clampf((r.get_center().y-pos.y)/(r.size.y*0.5),-1.0,1.0)
 points[selected]=normalized*(positive_limit if normalized>=0 else negative_limit)
 points_changed.emit(points.duplicate());queue_redraw()
