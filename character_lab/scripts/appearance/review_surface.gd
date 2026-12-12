extends SceneTree
const CharacterAppearance=preload('res://character_lab/scripts/appearance/appearance.gd')
const CharacterWearables=preload('res://character_lab/scripts/wearables/wearables.gd')
var frame:int=0
func _initialize():
	call_deferred('setup')
func setup():
	var scene:=Node3D.new();root.add_child(scene)
	var env:=WorldEnvironment.new();var e:=Environment.new();e.background_mode=Environment.BG_COLOR;e.background_color=Color(0.08,0.09,0.11);e.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR;e.ambient_light_color=Color(0.7,0.75,0.8);e.ambient_light_energy=0.35;e.tonemap_mode=Environment.TONE_MAPPER_FILMIC;env.environment=e;scene.add_child(env)
	var light:=DirectionalLight3D.new();light.rotation_degrees=Vector3(-25,-30,0);light.light_energy=1.2;scene.add_child(light)
	var fill:=DirectionalLight3D.new();fill.rotation_degrees=Vector3(-10,140,0);fill.light_energy=0.6;scene.add_child(fill)
	var camera:=Camera3D.new();scene.add_child(camera);camera.position=Vector3(0.22,1.57,0.8);camera.look_at(Vector3(0,1.55,0.05));camera.fov=30
	var api=load('res://character_lab/scripts/anatomy/character_anatomy.gd').new()
	var human:Node3D=api.load_character();scene.add_child(human)
	human.set_meta('anatomy',api.apply_morphs(human,{}))
	var config:Dictionary=CharacterAppearance.defaults();config.skin.age=0.15;config.accessories={};config.equipment={}
	var start:=Time.get_ticks_msec();CharacterAppearance.apply(human,config);print('Bake ms ',Time.get_ticks_msec()-start)
	CharacterWearables.build(human,config)
	root.size=Vector2i(900,900)
	for i in 8:await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png('/tmp/surface_review.png')
	print('SAVED SURFACE REVIEW');quit()
