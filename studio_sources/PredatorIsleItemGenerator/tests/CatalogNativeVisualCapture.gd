extends SceneTree
## Run with the actual graphical Godot Mono executable, not --headless.
## Captures actual Item Studio viewport with the game's sky and lighting.
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const V=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/ui/ItemViewer.gd")
func _init()->void:call_deferred("run")
func run()->void:
	if DisplayServer.get_name()=="headless":
		push_error("Native visual capture requires a graphical renderer.");quit(2);return
	var output:String="user://item_studio_realism_review"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(output))
	var all_profiles:bool="--profiles" in OS.get_cmdline_user_args()
	var variants:bool="--variants" in OS.get_cmdline_user_args()
	root.size=Vector2i(960,800)
	var viewer=V.new();viewer.size=Vector2(960,800);root.add_child(viewer)
	await process_frame
	viewer.set_preview_hour(14)
	var report:Array=[]
	var failed:int=0
	for family in R.all():
		for profile in R.profiles(str(family.id)):
			if not bool(profile.get("available",false)):continue
			if not all_profiles and str(profile.id)!=str(family.default_profile):continue
			for quality:float in ([1.0,.25] if variants else [.8]):
				var cfg:Dictionary=R.default_config(str(family.id),str(profile.id))
				cfg.quality=quality;cfg.seed=19 if quality<.5 else 731
				var generated:Dictionary=G.generate(cfg)
				var name:String=str(family.id)+"_"+str(profile.id)+"_q"+str(roundi(quality*100))
				if generated.root==null or generated.status!="ready":
					failed+=1;report.append({"item":name,"status":"generation_failed"});continue
				viewer.display(generated.root)
				viewer.reset_camera()
				for frame in range(6):await process_frame
				await RenderingServer.frame_post_draw
				var image:Image=viewer.viewport.get_texture().get_image()
				var path:String=output+"/"+name+".png"
				var err:int=image.save_png(path) if image and not image.is_empty() else ERR_CANT_CREATE
				if err!=OK:failed+=1
				report.append({"item":name,"capture":path,"error":err,"triangles":generated.triangles,"generation_ms":generated.generation_ms,"visual_approval":false})
				viewer.clear();G.clear_cache();await process_frame
	var file=FileAccess.open(output+"/manifest.json",FileAccess.WRITE)
	if file:file.store_string(JSON.stringify(report,"\t"));file.close()
	viewer.queue_free()
	await process_frame
	print("CATALOG_NATIVE_CAPTURE ",report.size()," failures ",failed)
	quit(0 if failed==0 else 1)
