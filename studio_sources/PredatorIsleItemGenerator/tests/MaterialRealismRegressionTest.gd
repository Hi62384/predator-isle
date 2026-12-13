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
	print("MATERIAL_REALISM_REGRESSION ",failures)
	quit(0 if failures.is_empty() else 1)
