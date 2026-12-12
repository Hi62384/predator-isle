extends SceneTree
const Appearance=preload('res://character_lab/scripts/appearance/appearance.gd')
func _initialize():call_deferred('run')
func run():
 var scene=Node3D.new();root.add_child(scene);root.size=Vector2i(800,800);root.content_scale_size=Vector2i(800,800)
 var world=WorldEnvironment.new();var e=Environment.new();e.background_mode=Environment.BG_COLOR;e.background_color=Color("#171e29");e.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR;e.tonemap_mode=Environment.TONE_MAPPER_FILMIC;world.environment=e;scene.add_child(world)
 var camera=Camera3D.new();scene.add_child(camera);camera.position=Vector3(0,1.56,.76);camera.look_at(Vector3(0,1.55,.05));camera.fov=30
 var api=load('res://character_lab/scripts/anatomy/character_anatomy.gd').new();var human=api.load_character();scene.add_child(human);api.apply_morphs(human,{})
 var cfg=Appearance.defaults();cfg.skin.tone=.38;cfg.skin.age=.18;Appearance.apply(human,cfg)
 var body=human.find_child('Body',true,false)
 for mode in ['app_current_noshadow','app_current','isolated']:
  var lights=Node3D.new();scene.add_child(lights)
  if mode=='isolated':
   e.ambient_light_color=Color(.78,.84,.9);e.ambient_light_energy=.35
   for spec in [[Vector3(-25,-30,0),1.15],[Vector3(-10,140,0),.5]]:
    var light=DirectionalLight3D.new();light.rotation_degrees=spec[0];light.light_energy=spec[1];lights.add_child(light)
  else:
   e.ambient_light_color=Color("c0cee0");e.ambient_light_energy=.32 if mode=='app_previous' else .27
   var energies=[.95,.48,.65] if mode=='app_previous' else [.62,.36,.32]
   var i=0
   for spec in [[Vector3(-3,4,4),Color("fff4e8")],[Vector3(3,2,2),Color("c6d7ec")],[Vector3(0,3,-3),Color("d6e5ff")]]:
    var light=DirectionalLight3D.new();lights.add_child(light);light.position=spec[0];light.look_at(Vector3(0,1,0));light.light_energy=energies[i];light.light_color=spec[1];i+=1
    light.shadow_enabled=mode=='app_current' and spec[0].x<0
    if light.shadow_enabled:light.directional_shadow_max_distance=8;light.shadow_bias=.1;light.shadow_normal_bias=1.5
  for f in 6:await process_frame
  await RenderingServer.frame_post_draw
  root.get_texture().get_image().save_png('/tmp/lighting_'+mode+'.png')
  lights.free()
 quit()
