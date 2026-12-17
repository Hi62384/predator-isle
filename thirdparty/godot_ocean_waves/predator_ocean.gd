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
	# Long swell, crossing wind sea and short ripples. Keep the seed stable
	# across terrain publications so the wave field never restarts.
	for spec in [[173,11,19,175,0.09,0.43,6], [61,7,-34,95,0.22,0.39,4], [19,5,67,40,0.72,0.23,1]]:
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
		var scales := PackedVector4Array()
		var axes := PackedVector2Array()
		for i in cascades.size():
			axes.append(Vector2.from_angle(deg_to_rad(cascades[i].wind_direction)))
			var uv := Vector2.ONE / cascades[i].tile_length
			scales.append(Vector4(uv.x, uv.y, [0.88, 0.68, 0.10][i], [1.0, 0.85, 0.32][i]))
		material.set_shader_parameter(&"spectrum_axis", axes)
		material.set_shader_parameter(&"map_scales", scales)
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
