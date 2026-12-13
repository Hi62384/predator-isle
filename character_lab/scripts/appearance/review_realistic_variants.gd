extends SceneTree
const Appearance=preload('res://character_lab/scripts/appearance/appearance.gd')
func _initialize():call_deferred('run')
func run():
	var scene:=Node3D.new();root.add_child(scene);root.size=Vector2i(1000,1000)
	var world:=WorldEnvironment.new();var e:=Environment.new();e.background_mode=Environment.BG_COLOR;e.background_color=Color(.09,.10,.11);e.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR;e.ambient_light_color=Color(.78,.84,.9);e.ambient_light_energy=.35;e.tonemap_mode=Environment.TONE_MAPPER_FILMIC;world.environment=e;scene.add_child(world)
	var key:=DirectionalLight3D.new();key.rotation_degrees=Vector3(-25,-30,0);key.light_energy=1.15;scene.add_child(key)
	var fill:=DirectionalLight3D.new();fill.rotation_degrees=Vector3(-10,140,0);fill.light_energy=.5;scene.add_child(fill)
	var camera:=Camera3D.new();scene.add_child(camera);camera.position=Vector3(.20,1.57,.76);camera.look_at(Vector3(0,1.55,.05));camera.fov=30
	var api=load('res://character_lab/scripts/anatomy/character_anatomy.gd').new()
	var human:Node3D=api.load_character();scene.add_child(human);api.apply_morphs(human,{})
	var variants:Array=[{'name':'young','tone':.25,'age':.05,'tint':'#ffffff'},{'name':'dark','tone':.85,'age':.2,'tint':'#ffffff'},{'name':'older','tone':.45,'age':.95,'tint':'#ffffff'},{'name':'fictional','tone':.15,'age':.25,'tint':'#81b3e5'}]
	for variant in variants:
		var config:Dictionary=Appearance.defaults();config.skin.tone=variant.tone;config.skin.age=variant.age;config.skin.tint=variant.tint;config.skin.freckles=.15;config.eyes.iris_color='#766b40'
		var start:int=Time.get_ticks_msec();Appearance.apply(human,config);print(variant.name,' bake_ms=',Time.get_ticks_msec()-start)
		for i in 6:await process_frame
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png('/tmp/realistic_skin_'+variant.name+'.png')
	quit()
