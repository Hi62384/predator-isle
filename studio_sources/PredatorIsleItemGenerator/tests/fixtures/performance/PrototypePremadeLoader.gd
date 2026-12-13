extends RefCounted
const Age=preload("res://studio_sources/PredatorIsleItemGenerator/tests/fixtures/performance/ExactAgeTextureCache.gd")
const Materials = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
## Fixed visual assets. Preserves mesh geometry and animation-ready node pivots.
static var measurements:Dictionary={}
static var _scenes: Dictionary = {}
static var _finish_materials: Dictionary = {}

static func clear_cache()->void:
	_scenes.clear()
	_finish_materials.clear()
	Age.clear()

static func generate(bp: Dictionary, cfg: Dictionary) -> Node3D:
	measurements={"material_rows":[]}
	var total_started=Time.get_ticks_usec()
	var load_started=Time.get_ticks_usec()
	var path: String = str(bp.get("asset_path", ""))
	if path.is_empty() or not ResourceLoader.exists(path): return null
	var scene: PackedScene = null
	if _scenes.has(path): scene = _scenes[path]
	else:
		_scenes.clear();_finish_materials.clear();Age.clear()
		var resource = load(path)
		if not resource is PackedScene: return null
		scene = resource
		# Bound resource cache: imported texture resources still use Godot's cache.
		if _scenes.size() >= 1:
			_scenes.clear()
			_finish_materials.clear() # Do not retain prior models' embedded texture sets through finish templates.
		_scenes[path] = scene
	measurements.load_ms=(Time.get_ticks_usec()-load_started)/1000.0
	var instantiate_started=Time.get_ticks_usec()
	var root = scene.instantiate()
	measurements.instantiate_ms=(Time.get_ticks_usec()-instantiate_started)/1000.0
	if not root is Node3D:
		root.free()
		return null
	root.name = str(bp.id).validate_node_name()
	_promote_authored_metadata(root)
	_copy_assembly_metadata(root,root)
	var ids: Array = []
	var prepare_started=Time.get_ticks_usec()
	_prepare(root, ids, float(cfg.get("condition", 1.0)), str(cfg.get("materials",{}).get("finish","steel")),str(cfg.get("materials",{}).get("crystal","")),int(cfg.get("seed",0)),float(cfg.get("quality",1.0)), {})
	measurements.prepare_ms=(Time.get_ticks_usec()-prepare_started)/1000.0
	if str(bp.get("family","")) == "consumable":
		var quantity: int = clampi(int(cfg.get("parameters",{}).get("quantity",1)),1,10)
		if quantity>1:
			var bounds_state={"found":false,"bounds":AABB()}
			_collect_bounds(root,Transform3D.IDENTITY,bounds_state)
			var box: AABB = bounds_state.bounds
			var stack:=Node3D.new()
			stack.name=str(bp.id)+"_stack"
			for index in quantity:
				var item: Node3D = root if index==0 else root.duplicate()
				item.name="Package_%02d"%index
				item.position=Vector3(float(index%3)*maxf(box.size.x,.06)*1.08,0,float(index/3)*maxf(box.size.z,.06)*1.08)
				stack.add_child(item)
			root=stack
	root.set_meta("component_ids", ids)
	root.set_meta("complete", true)
	var sockets:Array=[]
	_crystal_sockets(root,Transform3D.IDENTITY,sockets)
	root.set_meta("sockets", sockets)
	var notes:Array=["Fixed authored visual model. Separate parts provide pivots, not animation clips."]
	if str(root.get_meta("assembly_state",""))=="deployed_inspection":notes.push_front("Deployed inspection configuration; a closed/stowed configuration is not represented.")
	root.set_meta("warnings",notes)
	measurements.exact_texture_reuse_hits=Age.hits
	measurements.loader_total_ms=(Time.get_ticks_usec()-total_started)/1000.0
	return root

static func _collect_bounds(node: Node, transform: Transform3D, state: Dictionary) -> void:
	if node is Node3D:transform=transform*node.transform
	if node is MeshInstance3D and node.mesh:
		var box: AABB=transform*node.mesh.get_aabb()
		state.bounds=state.bounds.merge(box) if state.found else box
		state.found=true
	for child in node.get_children():_collect_bounds(child,transform,state)

static func _prepare(node: Node, ids: Array, condition: float, finish: String, crystal_id: String="", seed_value:int=0,quality:float=1.0, instance_materials:Dictionary={}) -> void:
	if node is MeshInstance3D:
		var is_crystal:bool=str(node.name).to_lower().contains("crystalmodule") or str(node.get_meta("component_id",""))=="crystal_module"
		var key: String = str(node.name).get_slice("__", 1).to_lower()
		if key.is_empty(): key = str(node.name)
		if is_crystal:key="crystal_module"
		node.set_meta("component_id", key)
		node.set_meta("moving", bool(node.get_meta("moving",false)) or key in ["trigger", "hammer", "slide", "magazine", "cylinder", "bolt", "pump", "lever", "charging_handle", "barrel_assembly"])
		ids.append(key)
		var material_lifetime: Array = []
		# Immutable per-design overrides; never mutate imported meshes/materials.
		for i in node.mesh.get_surface_count():
			var source: Material = node.get_active_material(i)
			if source is StandardMaterial3D:
				var material_key := "%s/%s/%s" % [source.get_instance_id(), is_crystal, crystal_id]
				if not instance_materials.has(material_key):
					var template: StandardMaterial3D = Materials.make(crystal_id,condition,seed_value,quality) if is_crystal and not crystal_id.is_empty() else _finish_material(source, finish, condition,quality,seed_value)
					# Share immutable textures, but never an editable material across generated roots.
					instance_materials[material_key] = template.duplicate()
				var material: StandardMaterial3D = instance_materials[material_key]
				node.set_surface_override_material(i, material)
				material_lifetime.append(material)
		# Metadata is released by Object after MeshInstance native teardown. This
		# also protects instances whose immutable finish cache entry was evicted.
		node.set_meta("_studio_material_refs", material_lifetime)
	for child in node.get_children(): _prepare(child, ids, condition, finish,crystal_id,seed_value,quality,instance_materials)

static func _crystal_sockets(node:Node, transform:Transform3D, sockets:Array)->void:
	if node is Node3D:transform=transform*node.transform
	if node is MeshInstance3D and str(node.get_meta("component_id",""))=="crystal_module":
		var position:Vector3=transform*node.mesh.get_aabb().get_center()
		var rotation:Vector3=transform.basis.get_euler()
		var box:AABB=transform*node.mesh.get_aabb()
		sockets.append({"id":"crystal_"+str(sockets.size()),"category":"crystal","position":[position.x,position.y,position.z],"rotation":[rotation.x,rotation.y,rotation.z],"max_size":box.size.length(),"max_weight":1.0,"configured_effects":{}})
	for child in node.get_children():_crystal_sockets(child,transform,sockets)

static func _authored_material_id(source:StandardMaterial3D,finish:String)->String:
	var label:=source.resource_name.to_lower()
	# Optical surfaces, labels and emissive displays must not receive opaque rust
	# overlays or a changed transparency mode. Unknown surfaces stay conservative.
	if source.transparency!=BaseMaterial3D.TRANSPARENCY_DISABLED or source.emission_enabled:return ""
	for token in ["glass","lens","screen","lcd","legend","label","sight_white","diffuser"]:
		if label.contains(token):return ""
	if label.contains("bamboo"):return "bamboo"
	if label.contains("walnut") or label.contains("wood"):return "hardwood"
	if label.contains("leather") or label.contains("hide"):return "leather"
	if label.contains("rubber"):return "rubber"
	if label.contains("polymer") or label.contains("plastic"):return "polymer"
	if label.contains("canvas") or label.contains("fabric") or label.contains("cloth"):return "heavy_fabric"
	if label.contains("rope") or label.contains("webbing"):return "woven_rope"
	if label.contains("ceramic"):return "ceramic"
	if label.contains("copper") or label.contains("brass") or label.contains("bronze"):return "bronze"
	if label.contains("stainless"):return "stainless_steel"
	if label.contains("alumin") or label.contains("anodized"):return "aluminum_alloy"
	if label.contains("titanium"):return "titanium_alloy"
	for token in ["steel","iron","blued","black_oxide"]:
		if label.contains(token):return finish if finish in ["steel","iron","stainless_steel","aluminum_alloy","titanium_alloy"] else "steel"
	return "stainless_steel" if source.metallic>.5 else "polymer"

static func _finish_material(source: StandardMaterial3D, finish: String, condition: float,quality:float=1.0,seed_value:int=0) -> StandardMaterial3D:
	var wear_bucket:=clampi(roundi(condition*20),0,20)
	var material_started=Time.get_ticks_usec()
	var quality_bucket:=clampi(roundi(quality*20),0,20)
	var cache_key := "%s/%s/%s/%s/%s"%[source.get_instance_id(),finish,wear_bucket,quality_bucket,posmod(seed_value,5)]
	if _finish_materials.has(cache_key):
		measurements.material_rows.append({"name":source.resource_name,"cache_hit":true,"ms":(Time.get_ticks_usec()-material_started)/1000.0})
		return _finish_materials[cache_key]
	var mat: StandardMaterial3D = source.duplicate()
	var identity:=_authored_material_id(source,finish)
	if source.metallic>.5 and identity in ["steel","iron","stainless_steel","aluminum_alloy","titanium_alloy"]:
		if finish=="stainless_steel":
			mat.albedo_color=Color(.62,.65,.67,1);mat.roughness=.39
		elif finish=="aluminum_alloy" and identity=="aluminum_alloy":
			mat.albedo_color=Color(.78,.80,.82,1);mat.roughness=.43
		elif finish=="titanium_alloy" and identity=="titanium_alloy":
			mat.albedo_color=Color(.38,.41,.44,1);mat.roughness=.48
		elif finish=="iron" and identity!="stainless_steel":
			mat.albedo_color=source.albedo_color.lerp(Color(.28,.26,.23,1),.50);mat.roughness=maxf(source.roughness,.62)
	if not identity.is_empty():mat=Age.material(mat,identity,float(wear_bucket)/20,float(quality_bucket)/20,seed_value)
	mat.set_meta("authored_material_identity",identity)
	mat.set_meta("authored_source_material",source.resource_name)
	if _finish_materials.size()>=16:_finish_materials.erase(_finish_materials.keys()[0])
	_finish_materials[cache_key]=mat
	measurements.material_rows.append({"name":source.resource_name,"cache_hit":false,"ms":(Time.get_ticks_usec()-material_started)/1000.0,"albedo_width":source.albedo_texture.get_width() if source.albedo_texture else 0,"albedo_height":source.albedo_texture.get_height() if source.albedo_texture else 0})
	return mat

static func _copy_assembly_metadata(node:Node,root:Node3D)->void:
	for key in ["assembly_state","deployment_note","closure_validated"]:
		if node.has_meta(key):root.set_meta(key,node.get_meta(key))
	for child in node.get_children():_copy_assembly_metadata(child,root)

static func _promote_authored_metadata(node:Node)->void:
	# Godot imports glTF extras as one dictionary, not individual metadata keys.
	var extras=node.get_meta("extras",{})
	if extras is Dictionary:
		for key in ["moving","motion_type","hinge_axis","assembly_state","deployment_note","closure_validated","pose"]:
			if extras.has(key):node.set_meta(key,extras[key])
	for child in node.get_children():_promote_authored_metadata(child)
