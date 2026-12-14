extends SceneTree
## Native Item Studio viewport capture. No synthetic renders or visual approval.
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const V=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/ui/ItemViewer.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/VisualConsistencyAudit.gd")
var viewer: V
var output:String="user://item_studio_realism_review"
var report:Array=[]
var failed:int=0
var capture_size:Vector2i=Vector2i(768,640)
var mask_viewport:SubViewport
var mask_world:Node3D
var mask_camera:Camera3D
var mask_material:StandardMaterial3D
func _init()->void:call_deferred("run")

func checkpoint()->void:
	var file:=FileAccess.open(output+"/manifest.json",FileAccess.WRITE)
	if file:
		file.store_string(JSON.stringify({"captures":report,"failures":failed,"visual_approval":false,"renderer":RenderingServer.get_current_rendering_method()},"\t"))
		file.close()

# A small second viewport renders only the actual item geometry with the
# same camera. No ground, shadows or sky can masquerade as a visible item.
func init_mask()->void:
	mask_viewport=SubViewport.new()
	mask_viewport.own_world_3d=true
	mask_viewport.transparent_bg=false
	mask_viewport.render_target_update_mode=SubViewport.UPDATE_DISABLED
	root.add_child(mask_viewport)
	mask_world=Node3D.new();mask_viewport.add_child(mask_world)
	var environment:=WorldEnvironment.new();environment.environment=Environment.new()
	environment.environment.background_mode=Environment.BG_COLOR
	environment.environment.background_color=Color.BLACK
	mask_world.add_child(environment)
	mask_camera=Camera3D.new();mask_world.add_child(mask_camera);mask_camera.current=true
	mask_material=StandardMaterial3D.new()
	mask_material.shading_mode=BaseMaterial3D.SHADING_MODE_UNSHADED
	mask_material.cull_mode=BaseMaterial3D.CULL_DISABLED
	mask_material.albedo_color=Color.WHITE

func subject_mask()->Dictionary:
	if not is_instance_valid(viewer.current):return {"pixels":0}
	var holder:=Node3D.new();mask_world.add_child(holder)
	for node in viewer.current.find_children("*","MeshInstance3D",true,false):
		if not node.mesh or not node.is_visible_in_tree() or viewer._is_coverage(node):continue
		var copy:=MeshInstance3D.new();copy.mesh=node.mesh;copy.material_override=mask_material
		copy.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		holder.add_child(copy);copy.transform=node.global_transform
	var size:Vector2i=viewer.viewport.size
	mask_viewport.size=Vector2i(320,maxi(1,roundi(320.0*float(size.y)/maxf(1.0,float(size.x)))))
	mask_camera.transform=viewer.camera.global_transform
	mask_camera.fov=viewer.camera.fov;mask_camera.keep_aspect=viewer.camera.keep_aspect
	mask_camera.near=viewer.camera.near;mask_camera.far=viewer.camera.far
	mask_viewport.render_target_update_mode=SubViewport.UPDATE_ONCE
	await process_frame
	await RenderingServer.frame_post_draw
	var img:Image=mask_viewport.get_texture().get_image()
	var pixels:int=0;var border:int=0
	var low:=Vector2i(mask_viewport.size.x,mask_viewport.size.y);var high:=Vector2i.ZERO
	if img and not img.is_empty():
		for y in range(img.get_height()):
			for x in range(img.get_width()):
				if img.get_pixel(x,y).r>.40:
					pixels+=1;low=low.min(Vector2i(x,y));high=high.max(Vector2i(x,y))
					if x==0 or y==0 or x==img.get_width()-1 or y==img.get_height()-1:border+=1
	holder.free()
	var dimensions:Vector2i=high-low+Vector2i.ONE if pixels>0 else Vector2i.ZERO
	return {"pixels":pixels,"coverage":float(pixels)/maxi(1,mask_viewport.size.x*mask_viewport.size.y),"border_pixels":border,"bounds_px":[low.x,low.y,dimensions.x,dimensions.y]}

func capture(config:Dictionary,label:String,angles:Array)->void:
	var generated:Dictionary=G.generate(config)
	if generated.root==null or generated.status!="ready":
		failed+=1
		if generated.root:generated.root.free()
		report.append({"item":label,"family":config.blueprint_id,"profile":config.profile_id,"status":"generation_failed","validation":generated.validation})
		print("CATALOG_CAPTURE_FAILURE ",label," status=",generated.status," validation=",generated.validation)
		checkpoint();return
	var audit:=A.inspect(generated.root)
	if not audit.errors.is_empty():
		failed+=1
		print("CATALOG_CAPTURE_FAILURE ",label," invalid geometry ",audit.errors)
		report.append({"item":label,"family":config.blueprint_id,"profile":config.profile_id,"status":"invalid_visual_geometry","audit":audit})
		generated.root.free();G.clear_cache();checkpoint();return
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
		var mask:Dictionary=await subject_mask()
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
			if contrast>.005 and int(mask.get("pixels",0))>0 and (angle=="detail" or int(mask.get("border_pixels",0))==0):err=image.save_png(output+"/"+filename)
		if err!=OK:
			failed+=1
			print("CATALOG_CAPTURE_FAILURE ",label," angle=",angle," error=",err," contrast=",contrast," subject_mask=",mask)
		report.append({"item":label,"family":config.blueprint_id,"profile":config.profile_id,"quality":config.quality,"seed":config.seed,"appearance":config.appearance,"components":config.components,"angle":angle,"capture":filename,"error":err,"image_contrast":contrast,"subject_mask":mask,"visual_consistency":audit,"triangles":generated.triangles,"generation_ms":generated.generation_ms,"memory_bytes":OS.get_static_memory_usage(),"visual_approval":false})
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
	init_mask()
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
			if material_review and str(family.id)=="building_module" and str(profile.id)=="wall":
				var window:Dictionary=cfg.duplicate(true);window.components.window_section.enabled=true;window.components.window_section.material_id="steel"
				await capture(window,label+"_independent_window",["perspective"])
			if material_review and str(family.id)=="crafting_station" and cfg.components.has("lower_shelf"):
				var shelf:Dictionary=cfg.duplicate(true);shelf.components.lower_shelf.enabled=true;shelf.components.lower_shelf.material_id="steel";shelf.components.work_surface.material_id="hardwood"
				await capture(shelf,label+"_independent_shelf",["perspective"])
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
	viewer.queue_free();mask_viewport.queue_free();await process_frame
	print("CATALOG_NATIVE_CAPTURE ",report.size()," records; failures=",failed)
	quit(0 if failed==0 else 1)
