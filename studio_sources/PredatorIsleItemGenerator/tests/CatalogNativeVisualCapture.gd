extends SceneTree
## Native Item Studio viewport capture. No synthetic renders or visual approval.
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const V=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/ui/ItemViewer.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var viewer: V
var output:String="user://item_studio_realism_review"
var report:Array=[]
var failed:int=0
var capture_size:Vector2i=Vector2i(768,640)
func _init()->void:call_deferred("run")

func checkpoint()->void:
	var file:=FileAccess.open(output+"/manifest.json",FileAccess.WRITE)
	if file:
		file.store_string(JSON.stringify({"captures":report,"failures":failed,"visual_approval":false,"renderer":RenderingServer.get_current_rendering_method()},"\t"))
		file.close()

func capture(config:Dictionary,label:String,angles:Array)->void:
	var generated:Dictionary=G.generate(config)
	if generated.root==null or generated.status!="ready":
		failed+=1
		if generated.root:generated.root.free()
		report.append({"item":label,"family":config.blueprint_id,"profile":config.profile_id,"status":"generation_failed","validation":generated.validation})
		print("CATALOG_CAPTURE_FAILURE ",label," status=",generated.status," validation=",generated.validation)
		checkpoint();return
	viewer.display(generated.root)
	viewer.reset_camera()
	for angle in angles:
		if angle=="perspective":viewer.reset_camera()
		elif angle=="detail":
			viewer.reset_camera()
			if not viewer.focus_detail():continue
		else:viewer.set_angle(str(angle))
		# Frame-post-draw is an actual renderer fence, not a guessed timer.
		for i in range(2):await process_frame
		await RenderingServer.frame_post_draw
		var image:Image=viewer.viewport.get_texture().get_image()
		var filename:String=label+"_"+str(angle)+".png"
		var err:int=ERR_CANT_CREATE
		var contrast:float=0.0
		if image and not image.is_empty():
			var minimum:float=1.0;var maximum:float=0.0
			for y in range(0,image.get_height(),maxi(1,image.get_height()/24)):
				for x in range(0,image.get_width(),maxi(1,image.get_width()/24)):
					var lum:float=image.get_pixel(x,y).get_luminance()
					minimum=minf(minimum,lum);maximum=maxf(maximum,lum)
			contrast=maximum-minimum
			if contrast>.005:err=image.save_png(output+"/"+filename)
		if err!=OK:
			failed+=1
			print("CATALOG_CAPTURE_FAILURE ",label," angle=",angle," error=",err," contrast=",contrast)
		report.append({"item":label,"family":config.blueprint_id,"profile":config.profile_id,"quality":config.quality,"seed":config.seed,"appearance":config.appearance,"components":config.components,"angle":angle,"capture":filename,"error":err,"image_contrast":contrast,"triangles":generated.triangles,"generation_ms":generated.generation_ms,"memory_bytes":OS.get_static_memory_usage(),"visual_approval":false})
	viewer.clear();G.clear_cache()
	await process_frame
	checkpoint()
	print("CATALOG_CAPTURE_CASE ",label," triangles=",generated.triangles," failures=",failed)

func material_variants(cfg:Dictionary,profile:Dictionary)->Array:
	var variations:Array=[]
	var seen:Dictionary={}
	for component in profile.get("components",[]):
		if not cfg.components.get(component.id,{}).get("enabled",false) or not component.get("material_editable",true):continue
		var original:String=str(cfg.components[component.id].material_id)
		var original_family:String=M.material_family(original)
		for mid in component.get("materials",[]):
			var family:String=M.material_family(str(mid))
			if family==original_family or seen.has(family) or mid==original:continue
			var variant:Dictionary=cfg.duplicate(true)
			variant.components[component.id].material_id=mid
			if not G.validate(variant).valid:continue
			seen[family]=true
			variations.append({"config":variant,"label":str(component.id)+"_"+str(mid)})
			if variations.size()>=2:return variations
	return variations

func run()->void:
	if DisplayServer.get_name()=="headless":
		push_error("Native visual capture requires a graphical renderer.");quit(2);return
	var args:=OS.get_cmdline_user_args()
	for arg in args:
		if arg.begins_with("--output="):output=arg.trim_prefix("--output=")
		if arg=="--small":capture_size=Vector2i(640,512)
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(output))
	root.size=capture_size
	viewer=V.new();root.add_child(viewer);viewer.size=Vector2(capture_size)
	await process_frame
	viewer.set_preview_hour(14)
	var all_profiles:bool="--profiles" in args
	var variants:bool="--variants" in args
	var material_review:bool="--materials" in args
	for family in R.all():
		for profile in R.profiles(str(family.id)):
			if not all_profiles and str(profile.id)!=str(family.default_profile):continue
			if not bool(profile.get("available",false)):
				report.append({"family":family.id,"profile":profile.id,"status":"unavailable","reason":profile.get("unavailable_reason","Exact asset or generator unavailable")})
				continue
			var cfg:Dictionary=R.default_config(str(family.id),str(profile.id))
			var label:String=str(family.id)+"_"+str(profile.id)
			await capture(cfg,label+"_default",["perspective","detail"] if str(profile.id)==str(family.default_profile) else ["perspective"])
			if str(profile.id)!=str(family.default_profile):continue
			if variants and str(profile.get("generation_method",family.get("method","")))!="premade":
				var refined:Dictionary=cfg.duplicate(true);refined.quality=1.0
				await capture(refined,label+"_q100",["perspective"])
				var crude:Dictionary=cfg.duplicate(true);crude.quality=.15;crude.seed=19
				var forms:Array=profile.get("decorative_forms",[])
				if forms.size()>1:crude.appearance["form"]=str(forms[1])
				await capture(crude,label+"_q15",["perspective"])
			if material_review and str(profile.get("generation_method",family.get("method","")))!="premade":
				for row in material_variants(cfg,profile):
					await capture(row.config,label+"_"+row.label,["perspective"])
			if material_review and str(family.id)=="axe":
				for head in ["steel","granite","slate","obsidian","bronze","hardwood","fired_clay"]:
					var raw:Dictionary=cfg.duplicate(true);raw.components.head.material_id=head;raw.components.handle.material_id="stick";raw.components.connection.material_id="sinew_cord";raw.quality=.40;raw.seed=22
					if G.validate(raw).valid:await capture(raw,label+"_branch_"+head,["perspective","side","detail"])
	checkpoint()
	viewer.queue_free();await process_frame
	print("CATALOG_NATIVE_CAPTURE ",report.size()," records; failures=",failed)
	quit(0 if failed==0 else 1)
