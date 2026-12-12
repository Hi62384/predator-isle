extends SceneTree
var frames=0
var viewport: SubViewport
func _initialize():
 call_deferred("run")
func run():
 viewport=SubViewport.new();viewport.size=Vector2i(1000,1000);viewport.msaa_3d=Viewport.MSAA_4X;viewport.render_target_update_mode=SubViewport.UPDATE_ALWAYS;root.add_child(viewport)
 var world=Node3D.new();viewport.add_child(world)
 var env=WorldEnvironment.new();var e=Environment.new();e.background_mode=Environment.BG_COLOR;e.background_color=Color(0.13,0.15,0.18);e.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR;e.ambient_light_color=Color(0.8,0.85,1);e.ambient_light_energy=0.5;env.environment=e;world.add_child(env)
 var light=DirectionalLight3D.new();light.rotation_degrees=Vector3(-30,-35,0);light.light_energy=1.3;world.add_child(light)
 var anatomy=load("res://character_lab/scripts/anatomy/character_anatomy.gd").new()
 var human=anatomy.load_character();world.add_child(human)
 var info=anatomy.apply_morphs(human,{})
 var body=info.body
 var config={"hair":{"style":OS.get_cmdline_user_args()[0] if OS.get_cmdline_user_args().size()>0 else "Crop","color":"#39291b"},"_anatomy":info,"seed":1234}
 if OS.get_cmdline_user_args().size()>1:config["facial_hair"]={"style":OS.get_cmdline_user_args()[1],"color":"#39291b","length":0.035}
 if OS.get_cmdline_user_args().size()>3:config.hair.quality=OS.get_cmdline_user_args()[3]
 var appearance=load("res://character_lab/scripts/appearance/appearance.gd")
 appearance.apply(human,config)
 var api=load("res://character_lab/scripts/grooming/groom_builder.gd")
 var g=api.build(body,config);human.add_child(g);api.bind_to_skeleton(g,body,info.skeleton)
 if OS.get_cmdline_user_args().size()>2 and OS.get_cmdline_user_args()[2]=="jaw":
  anatomy.set_expression(human,"jawOpen",0.7);api.set_expression(g,"jawOpen",0.7)
 var cam=Camera3D.new();world.add_child(cam);cam.position=Vector3(0.38,1.60,0.75);cam.look_at_from_position(cam.position,Vector3(0,1.57,0.03));cam.fov=42;cam.current=true
 if OS.get_cmdline_user_args().size()>2 and OS.get_cmdline_user_args()[2] in ["side","back"]:
  cam.position=Vector3(0.65,1.60,0.02) if OS.get_cmdline_user_args()[2]=="side" else Vector3(0.32,1.60,-0.68)
  cam.look_at_from_position(cam.position,Vector3(0,1.52,-0.02))
func find(n:Node,s:String):
 if n.name==s:return n
 for c in n.get_children():
  var f=find(c,s)
  if f:return f
 return null
func _process(_dt):
 frames+=1
 if frames==12:
  viewport.get_texture().get_image().save_png('/tmp/groom_'+(OS.get_cmdline_user_args()[0].replace(' ','_') if OS.get_cmdline_user_args().size()>0 else 'Crop')+('_'+OS.get_cmdline_user_args()[1].replace(' ','_') if OS.get_cmdline_user_args().size()>1 else '')+('_'+OS.get_cmdline_user_args()[2] if OS.get_cmdline_user_args().size()>2 else '')+('_'+OS.get_cmdline_user_args()[3] if OS.get_cmdline_user_args().size()>3 else '')+'.png')
  quit()
