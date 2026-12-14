extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
var failures:Array[String]=[]
func _init()->void:call_deferred("run")
func run()->void:
	var config:Dictionary=R.default_config("axe","felling")
	var profile:Dictionary=R.get_profile("axe","felling")
	var stick_available:bool=false
	for component in profile.components:
		if component.id=="handle":stick_available="stick" in component.materials
	if not stick_available:failures.append("Stick not available in public handle selector")
	var bark:=M.make("stick",1.0,731,1.0)
	if not bark.albedo_texture or not bark.normal_texture or not bark.roughness_texture:failures.append("Missing bark maps")
	for head in ["steel","granite","hardwood","bronze"]:
		config.components.head.material_id=head
		config.components.handle.material_id="stick"
		config.components.connection.material_id="sinew_cord"
		var result:Dictionary=G.generate(config)
		if result.root==null or result.status!="ready":failures.append(head+" raw-branch item generation failed")
		else:
			if result.root.find_children("HeadLashing*","MeshInstance3D",true,false).size()!=3:failures.append(head+" missing visual bindings")
			result.root.free()
		G.clear_cache()
	var backend:Dictionary={"seed":731,"quality":.5,"materials":{"handle":"steel"},"parameters":{"curvature":.0}}
	var straight:=A.shaft(A.design(backend),.5)
	backend.parameters.curvature=.10
	var curved:=A.shaft(A.design(backend),.5)
	if absf(curved.x-straight.x)<.02:failures.append("Explicit curvature ignored for metal")
	var material_count:int=0
	for id in M.definitions():
		var definition:=M.get_definition(id)
		if not bool(definition.get("public",true)):continue
		var surface:=M.make(id,1.0,731,1.0)
		if id not in ["glass","tempered_glass"]:
			if not surface.albedo_texture or not surface.normal_texture or not surface.roughness_texture:failures.append(id+" missing base PBR maps")
		if not is_finite(surface.roughness) or surface.roughness<0 or surface.roughness>1:failures.append(id+" invalid roughness")
		material_count+=1
	var composite:=M.make("carbon_fiber_composite",1.0,731,1.0)
	var canvas:=M.make("canvas",1.0,731,1.0)
	if composite.albedo_texture==canvas.albedo_texture:failures.append("Carbon composite reused canvas")
	if M.make("granite",1.0,731,1.0).albedo_texture==M.make("obsidian",1.0,731,1.0).albedo_texture:failures.append("Granite and obsidian still share surface")
	var weathered:=M.make("steel",.25,731,1.0)
	if not weathered.get_meta("oxide_roughness_baked",false) or not weathered.metallic_texture or not weathered.roughness_texture:failures.append("Rust does not modify spatial roughness and metal coverage")
	var torch:=R.default_config("torch","small")
	torch.components.handle.material_id="stick"
	var torch_result:=G.generate(torch)
	if torch_result.root==null or torch_result.status!="ready":failures.append("Raw branch torch unavailable")
	else:
		if torch_result.root.get_node_or_null("ShapedTorchHandle")==null:failures.append("Missing raw branch torch assembly")
		torch_result.root.free()
	var obsidian:=M.make("obsidian",1.0,731,1.0)
	if obsidian.albedo_color.get_luminance()>.15:failures.append("Obsidian daylight tint still bright")
	var material_root:=Node3D.new()
	var fixture:=MeshInstance3D.new();fixture.mesh=BoxMesh.new()
	var tailored:StandardMaterial3D=M.make("canvas",.9,12,.8).duplicate()
	tailored.uv1_scale=Vector3(13.0,7.0,1.0);fixture.material_override=tailored;material_root.add_child(fixture)
	M.apply_workmanship(material_root,{"condition":.9,"quality":.8,"seed":12})
	if not fixture.material_override.uv1_scale.is_equal_approx(Vector3(13,7,1)):failures.append("Generated surface UV scale was discarded")
	material_root.free()
	var imported:=StandardMaterial3D.new()
	imported.albedo_color=Color(.31,.28,.24);imported.roughness=.72;imported.metallic=.45
	imported.uv1_scale=Vector3(2,3,1);imported.albedo_texture=canvas.albedo_texture
	var completed:=M.age_authored_station(imported,"iron",1.0,1.0,731)
	if not completed.normal_texture or not completed.roughness_texture:failures.append("Station material fallback did not supply missing maps")
	if completed.albedo_texture!=imported.albedo_texture or not completed.albedo_color.is_equal_approx(imported.albedo_color) or not completed.uv1_scale.is_equal_approx(imported.uv1_scale):failures.append("Authored station material identity was changed")
	if imported.normal_texture or imported.roughness_texture:failures.append("Imported station source mutated")
	var granite:=M.make("granite",1.0,731,1.0)
	if str(granite.get_meta("ambientcg_asset","")).is_empty():failures.append("Bundled ambientCG granite/rock source not used")
	if granite.normal_scale<.5 or not granite.normal_enabled:failures.append("Stone source relief disabled")
	if float(granite.get_meta("physical_tile_m",0))<.5:failures.append("Stone source still repeats at tiny scale")
	for role in [granite.albedo_texture,granite.normal_texture,granite.roughness_texture]:
		if not role or role.get_width()<2048:failures.append("Stone PBR source lost 2K map resolution")
	var worn_granite:=M.make("granite",.9,22,.65)
	if worn_granite.normal_texture!=granite.normal_texture:failures.append("Workmanship replaced scanned stone normal map")
	print("MATERIAL_REALISM_REGRESSION ",material_count," materials; ",failures)
	quit(0 if failures.is_empty() else 1)
