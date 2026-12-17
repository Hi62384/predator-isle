extends Node
## Feeds the original GodotOceanWaves FFT textures to Predator Isle's water passes.

var generator := WaveGenerator.new()
var cascades: Array[WaveCascadeParameters] = []
var displacement := Texture2DArrayRD.new()
var normals := Texture2DArrayRD.new()
var elapsed := 0.0

func _ready() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 1234
	# main.tscn: period, wind speed/direction, fetch, spread, whitecap, foam
	for spec in [[88,10,20,150,0.2,0.5,8], [57,5,15,150,0.4,0.5,0], [16,20,20,550,0.4,0.25,3]]:
		var cascade := WaveCascadeParameters.new()
		cascade.tile_length = Vector2.ONE * spec[0]
		cascade.wind_speed = spec[1]
		cascade.wind_direction = spec[2]
		cascade.fetch_length = spec[3]
		cascade.spread = spec[4]
		cascade.whitecap = spec[5]
		cascade.foam_amount = spec[6]
		cascade.spectrum_seed = Vector2i(rng.randi_range(-10000, 10000), rng.randi_range(-10000, 10000))
		cascade.time = 120.0 + PI * cascades.size()
		cascades.append(cascade)
	generator.map_size = 1024
	generator.init_gpu(cascades.size())
	add_child(generator)
	displacement.texture_rd_rid = generator.descriptors[&"displacement_map"].rid
	normals.texture_rd_rid = generator.descriptors[&"normal_map"].rid

func advance(delta: float) -> bool:
	elapsed += delta
	if elapsed < 1.0 / 50.0:
		return false
	generator.update(elapsed, cascades)
	elapsed = 0.0
	# The generator dispatches the queued cascades during subsequent frames.
	return true

func bind_water(material: ShaderMaterial) -> void:
	if material.shader.resource_path.ends_with("/godot_ocean_waves/water.gdshader"):
		material.set_shader_parameter(&"water_color", Color(0.025, 0.30, 0.405))
		material.set_shader_parameter(&"foam_color", Color(0.68, 0.73, 0.75))
		material.set_shader_parameter(&"displacements", displacement)
		material.set_shader_parameter(&"normals", normals)
		return
	material.set_shader_parameter(&"upstream_ocean_displacements", displacement)
	material.set_shader_parameter(&"upstream_ocean_normals", normals)
	material.set_shader_parameter(&"upstream_ocean_enabled", true)

func _exit_tree() -> void:
	displacement.texture_rd_rid = RID()
	normals.texture_rd_rid = RID()
