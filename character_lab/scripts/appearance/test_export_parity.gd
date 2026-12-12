extends SceneTree
const Appearance=preload('res://character_lab/scripts/appearance/appearance.gd')
const Wearables=preload('res://character_lab/scripts/wearables/wearables.gd')
var scene:Node3D
func _initialize():call_deferred('run')
func render(path:String)->Image:
	for i in 6:await process_frame
	await RenderingServer.frame_post_draw
	var im:Image=root.get_texture().get_image();im.save_png(path);return im
func run():
	scene=Node3D.new();root.add_child(scene);root.size=Vector2i(700,700)
	var environment:=WorldEnvironment.new();var env:=Environment.new();env.background_mode=Environment.BG_COLOR;env.background_color=Color(0.06,0.07,0.08);env.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR;env.ambient_light_color=Color.WHITE;env.ambient_light_energy=0.35;environment.environment=env;scene.add_child(environment)
	var light:=DirectionalLight3D.new();light.rotation_degrees=Vector3(-25,-25,0);light.light_energy=1;scene.add_child(light)
	var camera:=Camera3D.new();scene.add_child(camera);camera.position=Vector3(0.22,1.57,0.8);camera.look_at(Vector3(0,1.55,0.05));camera.fov=30
	var api=load('res://character_lab/scripts/anatomy/character_anatomy.gd').new()
	var human:Node3D=api.load_character();scene.add_child(human);api.apply_morphs(human,{})
	var config:Dictionary=Appearance.defaults();config.skin.tone=0.65;config.skin.freckles=0.6;config.markings.scars=0.8;config.markings.paint=0.3;config.eyes.iris_color='#5494a6';config.accessories={'glasses':'round','earrings':'hoops','necklace':true}
	Appearance.apply(human,config);Wearables.build(human,config)
	var before:Image=await render('/tmp/appearance_runtime.png')
	var state:=GLTFState.new();var doc:=GLTFDocument.new();var code:int=doc.append_from_scene(human,state);print('APPEND ',code);code=doc.write_to_filesystem(state,'/tmp/appearance_export.glb');print('WRITE ',code)
	scene.remove_child(human);human.free()
	var imported:=GLTFState.new();code=doc.append_from_file('/tmp/appearance_export.glb',imported);print('IMPORT ',code)
	var rebuilt:Node3D=doc.generate_scene(imported);scene.add_child(rebuilt)
	var after:Image=await render('/tmp/appearance_reimport.png')
	var total:float=0;var maximum:float=0;var active:int=0
	for y in before.get_height():
		for x in before.get_width():
			var a:=before.get_pixel(x,y);var b:=after.get_pixel(x,y);var error:float=absf(a.r-b.r)+absf(a.g-b.g)+absf(a.b-b.b);total+=error;maximum=maxf(maximum,error)
			if error>0.1:active+=1
	print('PARITY mean=',total/(before.get_width()*before.get_height()*3),' max=',maximum,' changed_pixels_gt_0.1=',active)
	quit()
